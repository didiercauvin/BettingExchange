using BettingExchange.Api.Dal;

namespace BettingExchange.Api.Services;

// État partagé (singleton) : active/désactive les suspensions aléatoires depuis l'écran admin.
public class SuspensionState
{
    // Fonctionnalité présente dans cette démo ? (Suspensions:Enabled au démarrage). Si non, l'API Admin
    // correspondante répond 404 et l'écran masque l'interrupteur : la notion de « suspendu » n'existe plus.
    public bool Available { get; init; }

    public volatile bool Enabled;

    // Événements où un but vient d'être marqué : le service de suspension suspend leurs marchés quelques secondes
    public System.Collections.Concurrent.ConcurrentQueue<int> Goals { get; } = new();
}

// Suspend le marché d'un match pendant quelques secondes (puis le rouvre) :
//  - à CHAQUE BUT (Suspensions:GoalSeconds), comme sur Betfair ;
//  - éventuellement au hasard (Suspensions:ProbabilityPerSecond > 0) pour imiter d'autres interruptions (carton rouge, VAR...),
//    uniquement sur un match en cours.
// Réglages dans appsettings.json : Suspensions:Enabled, GoalSeconds, ProbabilityPerSecond, MinSeconds, MaxSeconds.
public class MarketSuspensionService : BackgroundService
{
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly SuspensionState _state;
    private readonly IConfiguration _config;
    private readonly ILogger<MarketSuspensionService> _logger;

    // Marchés suspendus par ce service -> heure de réouverture
    private readonly Dictionary<int, DateTime> _reopenAt = new();
    private readonly Random _rnd = new();

    public MarketSuspensionService(IServiceScopeFactory scopeFactory, SuspensionState state,
        IConfiguration config, ILogger<MarketSuspensionService> logger)
    {
        _scopeFactory = scopeFactory;
        _state = state;
        _config = config;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        // Après un arrêt brutal, des marchés peuvent être restés suspendus : on repart d'un état sain
        try
        {
            using var scope = _scopeFactory.CreateScope();
            lock (OrderService.MatchingLock)
                scope.ServiceProvider.GetRequiredService<MarketDal>().ReopenAllSuspended();
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Impossible de rouvrir les marchés suspendus au démarrage");
        }

        while (!stoppingToken.IsCancellationRequested)
        {
            try { await Task.Delay(1000, stoppingToken); }
            catch (OperationCanceledException) { break; }

            try
            {
                Tick();
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Erreur dans le cycle de suspension des marchés");
            }
        }
    }

    public override async Task StopAsync(CancellationToken cancellationToken)
    {
        await base.StopAsync(cancellationToken);
        // À l'arrêt de l'API, on ne laisse pas de marché bloqué en SUSPENDED
        try { ReopenAll(); } catch { /* arrêt : on ignore */ }
    }

    private void Tick()
    {
        using var scope = _scopeFactory.CreateScope();
        var marketDal = scope.ServiceProvider.GetRequiredService<MarketDal>();
        var now = DateTime.UtcNow;

        // 1. Réouvertures dues (ou toutes, si la fonction vient d'être désactivée)
        foreach (var (marketId, reopenAt) in _reopenAt.ToList())
        {
            if (_state.Enabled && reopenAt > now) continue;
            Reopen(marketDal, marketId);
            _reopenAt.Remove(marketId);
        }

        if (!_state.Enabled)
        {
            _state.Goals.Clear();
            return;
        }

        // 2. But marqué : on suspend les marchés ouverts de l'événement (comme Betfair), le temps que les cotes se réajustent
        int goalSeconds = _config.GetValue("Suspensions:GoalSeconds", 8);
        while (_state.Goals.TryDequeue(out var eventId))
        {
            foreach (var m in marketDal.GetSummaries().Where(m => m.EventId == eventId && m.Status == "OPEN"))
            {
                bool done;
                lock (OrderService.MatchingLock)
                    done = marketDal.TrySetStatus(m.Id, "OPEN", "SUSPENDED");
                if (!done) continue;
                _reopenAt[m.Id] = now.AddSeconds(goalSeconds);
                _logger.LogInformation("But : marché {Market} suspendu pour {Seconds} s", m.EventName, goalSeconds);
            }
        }

        // 3. Suspension aléatoire (hors but), avec une probabilité par seconde : désactivée par défaut (probabilité 0)
        if (!_state.Enabled) return;

        // Nouvelle suspension, avec une probabilité par seconde
        double probability = _config.GetValue("Suspensions:ProbabilityPerSecond", 0.0);
        if (probability <= 0 || _rnd.NextDouble() >= probability) return;

        // Seuls les matchs en cours peuvent être interrompus (pas avant le coup d'envoi, ni à la mi-temps)
        var candidates = marketDal.GetSummaries()
            .Where(m => m.Status == "OPEN"
                        && (m.Phase == "FIRST_HALF" || m.Phase == "SECOND_HALF")
                        && !_reopenAt.ContainsKey(m.Id))
            .ToList();
        if (candidates.Count == 0) return;

        var market = candidates[_rnd.Next(candidates.Count)];
        int min = _config.GetValue("Suspensions:MinSeconds", 5);
        int max = _config.GetValue("Suspensions:MaxSeconds", 15);
        int seconds = _rnd.Next(min, Math.Max(min, max) + 1);

        bool suspended;
        lock (OrderService.MatchingLock)   // pas de suspension en plein milieu d'un ordre
            suspended = marketDal.TrySetStatus(market.Id, "OPEN", "SUSPENDED");

        if (suspended)
        {
            _reopenAt[market.Id] = now.AddSeconds(seconds);
            _logger.LogInformation("Marché {Market} suspendu pour {Seconds} s", market.EventName, seconds);
        }
    }

    private void Reopen(MarketDal marketDal, int marketId)
    {
        bool reopened;
        lock (OrderService.MatchingLock)
            reopened = marketDal.TrySetStatus(marketId, "SUSPENDED", "OPEN");   // sans effet si déjà réglé

        if (reopened)
            _logger.LogInformation("Marché {MarketId} rouvert", marketId);
    }

    private void ReopenAll()
    {
        using var scope = _scopeFactory.CreateScope();
        var marketDal = scope.ServiceProvider.GetRequiredService<MarketDal>();
        foreach (var marketId in _reopenAt.Keys.ToList())
            Reopen(marketDal, marketId);
        _reopenAt.Clear();
    }
}
