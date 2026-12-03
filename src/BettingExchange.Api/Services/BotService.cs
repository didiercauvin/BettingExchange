using BettingExchange.Api.Dal;
using BettingExchange.Api.Models;

namespace BettingExchange.Api.Services;

// État partagé (singleton) : permet d'activer/suspendre les bots depuis l'écran admin.
public class BotState
{
    public volatile bool Enabled;
}

// Bots de liquidité : font vivre les carnets pour les démos.
// À chaque cycle, chaque bot choisit un marché ouvert, annule quelques ordres, en repose autour
// du "juste prix" de chaque sélection et, de temps en temps, traverse le spread pour créer des appariements.
// TODO(refacto) : passe par OrderService (donc par le verrou global) ; logique et accès DAL mélangés.
public class BotService : BackgroundService
{
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly BotState _state;
    private readonly IConfiguration _config;
    private readonly ILogger<BotService> _logger;

    private readonly Dictionary<int, decimal> _noise = new();
    private readonly Dictionary<int, (int, int)> _scores = new();   // dernier score vu par événement
    private readonly Random _rnd = new();

    public BotService(IServiceScopeFactory scopeFactory, BotState state, IConfiguration config, ILogger<BotService> logger)
    {
        _scopeFactory = scopeFactory;
        _state = state;
        _config = config;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        int intervalMs = _config.GetValue("Bots:IntervalMs", 1500);

        try { await Task.Delay(3000, stoppingToken); }
        catch (OperationCanceledException) { return; }

        while (!stoppingToken.IsCancellationRequested)
        {
            if (_state.Enabled)
            {
                try
                {
                    RunOnce();
                }
                catch (Exception ex)
                {
                    _logger.LogWarning(ex, "Erreur dans le cycle des bots");
                }
            }

            try { await Task.Delay(intervalMs, stoppingToken); }
            catch (OperationCanceledException) { break; }
        }
    }

    private void RunOnce()
    {
        using var scope = _scopeFactory.CreateScope();
        var userDal = scope.ServiceProvider.GetRequiredService<UserDal>();
        var marketDal = scope.ServiceProvider.GetRequiredService<MarketDal>();
        var orderService = scope.ServiceProvider.GetRequiredService<OrderService>();

        var bots = userDal.GetAll().Where(u => u.IsBot).ToList();
        var markets = marketDal.GetSummaries().Where(m => m.Status == "OPEN").ToList();
        if (bots.Count == 0 || markets.Count == 0) return;

        // But marqué : les cotes bougent d'un coup. On retire les ordres des bots sur ce marché et ils recotent tout de suite.
        foreach (var market in markets)
        {
            var score = (market.HomeGoals, market.AwayGoals);
            bool goal = _scores.TryGetValue(market.EventId, out var previous) && previous != score;
            _scores[market.EventId] = score;
            if (!goal) continue;

            foreach (var bot in bots)
            {
                foreach (var o in orderService.GetMyOrders(bot.Id, market.Id).Where(o => o.Status == "OPEN"))
                {
                    try { orderService.CancelOrder(bot.Id, o.Id); }
                    catch (BusinessException) { }
                }
                Quote(orderService, marketDal, bot, market);
            }
        }

        foreach (var bot in bots)
            Quote(orderService, marketDal, bot, markets[_rnd.Next(markets.Count)]);
    }

    // Un cycle de cotation d'un bot sur un marché, autour des justes cotes du moment (score + temps de jeu)
    private void Quote(OrderService orderService, MarketDal marketDal, User bot, MarketSummary market)
    {
        var selections = marketDal.GetSelections(market.Id);
        var myOpen = orderService.GetMyOrders(bot.Id, market.Id).Where(o => o.Status == "OPEN").ToList();
        var probabilities = MatchModel.Probabilities(market.HomeGoals, market.AwayGoals, market.GameMinute * 60);

        for (int i = 0; i < selections.Count; i++)
        {
            var sel = selections[i];
            decimal fair = NextFairPrice(sel.Id, MatchModel.FairPrice(probabilities[Math.Min(i, 2)]));
            decimal step = Step(fair);
            var selOpen = myOpen.Where(o => o.SelectionId == sel.Id).ToList();

            // Les ordres devenus trop éloignés de la juste cote (le temps passe, le score change) sont retirés
            foreach (var stale in selOpen.Where(o => Math.Abs(o.Price - fair) / fair > 0.06m).ToList())
            {
                try { orderService.CancelOrder(bot.Id, stale.Id); }
                catch (BusinessException) { }
                selOpen.Remove(stale);
            }

            // Annulation d'un ordre ouvert (toujours si trop nombreux)
            if (selOpen.Count >= 3 || (selOpen.Count > 0 && _rnd.NextDouble() < 0.3))
            {
                var victim = selOpen[_rnd.Next(selOpen.Count)];
                try { orderService.CancelOrder(bot.Id, victim.Id); }
                catch (BusinessException) { /* déjà apparié ou annulé */ }
            }

            // Liquidité passive : LAY sous le juste prix (on peut backer), BACK au-dessus (on peut layer)
            Place(orderService, bot.Id, sel.Id, "LAY", fair - step * _rnd.Next(1, 4));
            Place(orderService, bot.Id, sel.Id, "BACK", fair + step * _rnd.Next(1, 4));

            // De temps en temps : ordre agressif qui traverse le spread et crée un appariement
            if (_rnd.NextDouble() < 0.04)
            {
                if (_rnd.Next(2) == 0)
                    Place(orderService, bot.Id, sel.Id, "BACK", fair - step * 4, 5, 20);
                else
                    Place(orderService, bot.Id, sel.Id, "LAY", fair + step * 4, 5, 20);
            }
        }
    }

    private void Place(OrderService orderService, int userId, int selectionId, string side, decimal price,
        int minEuros = 10, int maxEuros = 60)
    {
        try
        {
            orderService.PlaceOrder(userId, new PlaceOrderRequest
            {
                SelectionId = selectionId,
                Side = side,
                Price = RoundToStep(price),
                Size = _rnd.Next(minEuros, maxEuros + 1) * 100L
            });
        }
        catch (BusinessException)
        {
            // Solde insuffisant ou marché fermé : le bot passe son tour
        }
    }

    // Juste cote du modèle de match, avec un léger bruit (marche aléatoire de +/- 3 %) pour que le carnet vive
    private decimal NextFairPrice(int selectionId, decimal modelPrice)
    {
        _noise.TryGetValue(selectionId, out var noise);
        if (_rnd.NextDouble() < 0.4)
            noise = Math.Clamp(noise + (_rnd.Next(2) == 0 ? -0.005m : 0.005m), -0.03m, 0.03m);
        _noise[selectionId] = noise;

        return Math.Clamp(Math.Round(modelPrice * (1 + noise), 2), 1.02m, 60m);
    }

    private static decimal Step(decimal price) => price < 2m ? 0.02m : price < 4m ? 0.05m : 0.1m;

    private static decimal RoundToStep(decimal price)
    {
        decimal step = Step(price);
        decimal rounded = Math.Round(Math.Round(price / step) * step, 2);
        return Math.Max(1.01m, rounded);
    }
}
