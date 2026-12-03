using BettingExchange.Api.Dal;
using BettingExchange.Api.Models;

namespace BettingExchange.Api.Services;

// État partagé (singleton) : met en marche / en pause l'horloge des matchs depuis l'écran admin.
public class MatchClockState
{
    public volatile bool Enabled;
}

// Fait vivre les matchs : coup d'envoi, 1re mi-temps, pause, 2e mi-temps, fin.
// Le temps de jeu est SIMULÉ et accéléré (par défaut 1 minute de jeu = 2 s réelles, soit un match en ~3 min).
// Des buts sont tirés au fil du match (voir MatchModel) ; à la fin, les marchés sont réglés selon le score final.
// Réglages dans appsettings.json (section MatchClock) :
//   Enabled, AutoStart, StartDelaySeconds, StaggerSeconds, SecondsPerGameMinute, HalfTimeSeconds
public class MatchClockService : BackgroundService
{
    private const int HalfSeconds = 45 * 60;
    private const int FullSeconds = 90 * 60;

    private readonly IServiceScopeFactory _scopeFactory;
    private readonly MatchClockState _state;
    private readonly SuspensionState _suspensions;
    private readonly IConfiguration _config;
    private readonly ILogger<MatchClockService> _logger;
    private readonly Random _rnd = new();

    // Première fois où on a vu l'événement "pas commencé" ; fin de la mi-temps (heure réelle)
    private readonly Dictionary<int, DateTime> _firstSeen = new();
    private readonly Dictionary<int, DateTime> _halfTimeEnds = new();

    public MatchClockService(IServiceScopeFactory scopeFactory, MatchClockState state, SuspensionState suspensions,
        IConfiguration config, ILogger<MatchClockService> logger)
    {
        _scopeFactory = scopeFactory;
        _state = state;
        _suspensions = suspensions;
        _config = config;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            try { await Task.Delay(1000, stoppingToken); }
            catch (OperationCanceledException) { break; }

            if (!_state.Enabled) continue;

            try
            {
                Tick();
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Erreur dans l'horloge des matchs");
            }
        }
    }

    private void Tick()
    {
        using var scope = _scopeFactory.CreateScope();
        var marketDal = scope.ServiceProvider.GetRequiredService<MarketDal>();

        double secondsPerGameMinute = Math.Max(0.01, _config.GetValue("MatchClock:SecondsPerGameMinute", 2.0));
        int gameSecondsPerTick = Math.Max(1, (int)Math.Round(60.0 / secondsPerGameMinute));
        bool autoStart = _config.GetValue("MatchClock:AutoStart", true);
        int startDelay = _config.GetValue("MatchClock:StartDelaySeconds", 20);
        int stagger = _config.GetValue("MatchClock:StaggerSeconds", 40);
        int halfTimeSeconds = _config.GetValue("MatchClock:HalfTimeSeconds", 10);
        var now = DateTime.UtcNow;

        // Événements dont tous les marchés sont réglés (ex. réglés à la main) : le match est terminé
        var summaries = marketDal.GetSummaries();
        var settledEvents = summaries.GroupBy(m => m.EventId)
            .Where(g => g.All(m => m.Status == "SETTLED"))
            .Select(g => g.Key)
            .ToHashSet();

        var events = marketDal.GetEvents();
        for (int position = 0; position < events.Count; position++)
        {
            var e = events[position];

            if (e.Phase != "NOT_STARTED") _firstSeen.Remove(e.Id);
            if (e.Phase != "HALF_TIME") _halfTimeEnds.Remove(e.Id);

            if (e.Phase != "FINISHED" && settledEvents.Contains(e.Id))
            {
                marketDal.UpdateClock(e.Id, "FINISHED", FullSeconds);
                _logger.LogInformation("Match terminé (marchés réglés) : {Event}", e.Name);
                continue;
            }

            switch (e.Phase)
            {
                case "NOT_STARTED":
                    if (!autoStart) break;
                    if (!_firstSeen.TryGetValue(e.Id, out var seen)) _firstSeen[e.Id] = seen = now;
                    // Coups d'envoi échelonnés : un événement après l'autre
                    if (now >= seen.AddSeconds(startDelay + position * stagger))
                    {
                        marketDal.UpdateClock(e.Id, "FIRST_HALF", 0);
                        _logger.LogInformation("Coup d'envoi : {Event}", e.Name);
                    }
                    break;

                case "FIRST_HALF":
                    int firstHalf = Math.Min(HalfSeconds, e.GameSeconds + gameSecondsPerTick);
                    if (firstHalf >= HalfSeconds)
                    {
                        marketDal.UpdateClock(e.Id, "HALF_TIME", HalfSeconds);
                        _halfTimeEnds[e.Id] = now.AddSeconds(halfTimeSeconds);
                        _logger.LogInformation("Mi-temps : {Event}", e.Name);
                    }
                    else
                    {
                        marketDal.UpdateClock(e.Id, "FIRST_HALF", firstHalf);
                        MaybeScore(marketDal, e, gameSecondsPerTick);
                    }
                    break;

                case "HALF_TIME":
                    // Après un redémarrage de l'API, on ne connaît plus l'heure de reprise : on la recalcule
                    if (!_halfTimeEnds.TryGetValue(e.Id, out var resume))
                        _halfTimeEnds[e.Id] = resume = now.AddSeconds(halfTimeSeconds);
                    if (now >= resume)
                    {
                        marketDal.UpdateClock(e.Id, "SECOND_HALF", HalfSeconds);
                        _logger.LogInformation("Reprise : {Event}", e.Name);
                    }
                    break;

                case "SECOND_HALF":
                    int secondHalf = Math.Min(FullSeconds, e.GameSeconds + gameSecondsPerTick);
                    if (secondHalf >= FullSeconds)
                    {
                        // On règle d'abord : si le règlement échoue, le match reste en cours et on réessaie
                        SettleEvent(scope.ServiceProvider, marketDal, e);
                        marketDal.UpdateClock(e.Id, "FINISHED", FullSeconds);
                        _logger.LogInformation("Fin du match : {Event}", e.Name);
                    }
                    else
                    {
                        marketDal.UpdateClock(e.Id, "SECOND_HALF", secondHalf);
                        MaybeScore(marketDal, e, gameSecondsPerTick);
                    }
                    break;
            }
        }
    }

    // Tire les buts de cette tranche de temps de jeu (cadence de MatchModel) ; les bots réagissent au changement de score.
    private void MaybeScore(MarketDal marketDal, Event e, int gameSeconds)
    {
        int home = e.HomeGoals, away = e.AwayGoals;
        if (_rnd.NextDouble() < MatchModel.HomeRate * gameSeconds / MatchModel.FullSeconds) home++;
        if (_rnd.NextDouble() < MatchModel.AwayRate * gameSeconds / MatchModel.FullSeconds) away++;
        if (home == e.HomeGoals && away == e.AwayGoals) return;

        marketDal.UpdateScore(e.Id, home, away);
        if (_suspensions.Enabled) _suspensions.Goals.Enqueue(e.Id);   // les marchés sont suspendus quelques secondes
        _logger.LogInformation("BUT ! {Event} : {Home}-{Away} ({Minute}')", e.Name, home, away, e.GameSeconds / 60);
    }

    // Règle les marchés de l'événement selon le score final : victoire domicile, nul ou victoire extérieur.
    private void SettleEvent(IServiceProvider sp, MarketDal marketDal, Event e)
    {
        var settlement = sp.GetRequiredService<SettlementService>();
        var score = marketDal.GetEvent(e.Id) ?? e;

        foreach (var market in marketDal.GetSummaries().Where(m => m.EventId == e.Id && m.Status != "SETTLED"))
        {
            var selections = marketDal.GetSelections(market.Id);
            if (selections.Count == 0) continue;

            var winner = score.HomeGoals > score.AwayGoals ? selections[0]
                : score.HomeGoals == score.AwayGoals ? selections[Math.Min(1, selections.Count - 1)]
                : selections[^1];

            try
            {
                settlement.Settle(market.Id, winner.Id);
                _logger.LogInformation("Marché {Event} réglé ({Home}-{Away}) : {Winner}", e.Name, score.HomeGoals, score.AwayGoals, winner.Name);
            }
            catch (BusinessException)
            {
                // déjà réglé manuellement entre-temps
            }
        }
    }
}
