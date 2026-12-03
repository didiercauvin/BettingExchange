using BettingExchange.Api.Dal;
using BettingExchange.Api.Models;

namespace BettingExchange.Api.Services;

// Sortie de pari (cash-out) : on prend la position inverse sur la même sélection, au meilleur prix disponible,
// de façon à égaliser le résultat quelle que soit l'issue.
//
// Soit W le résultat (brut) si la sélection gagne et L le résultat si elle ne gagne pas, c le prix de sortie :
//   - W > L : on LAY une mise H = (W - L) / c   -> W' = W - H(c-1) ; L' = L + H
//   - W < L : on BACK une mise H = (L - W) / c  -> W' = W + H(c-1) ; L' = L - H
// Si la cote a évolué en faveur du joueur, le résultat égalisé est un gain ; sinon la perte est limitée.
// Commission : prélevée sur le résultat net du marché, seulement s'il est positif (jamais sur une perte). C'est une fonction
// strictement croissante du résultat : égaliser les résultats bruts égalise donc aussi les résultats nets.
// TODO(refacto) : appelle OrderService (donc le verrou global) ; calcul et exécution non atomiques.
public class CashOutService
{
    private const long MinOrderSize = 100;   // mise minimale d'un ordre (1,00)
    private const int MaxSweepRounds = 10;   // niveaux du carnet parcourus au maximum pour une sélection

    private readonly MarketDal _marketDal;
    private readonly OrderDal _orderDal;
    private readonly MatchDal _matchDal;
    private readonly OrderService _orderService;

    public CashOutService(MarketDal marketDal, OrderDal orderDal, MatchDal matchDal, OrderService orderService)
    {
        _marketDal = marketDal;
        _orderDal = orderDal;
        _matchDal = matchDal;
        _orderService = orderService;
    }

    public List<CashOutOption> GetOptions(int userId, int marketId)
    {
        var options = new List<CashOutOption>();
        var market = _marketDal.GetMarket(marketId);
        if (market == null) return options;

        var matches = _matchDal.GetByMarket(marketId)
            .Where(m => m.BackUserId == userId || m.LayUserId == userId)
            .ToList();

        foreach (var selection in _marketDal.GetSelections(marketId))
        {
            var option = new CashOutOption { SelectionId = selection.Id, SelectionName = selection.Name };
            options.Add(option);

            // Position du joueur sur cette sélection (brute, avant commission)
            long win = 0, lose = 0;
            bool any = false;
            foreach (var m in matches.Where(m => m.SelectionId == selection.Id))
            {
                any = true;
                long gain = OrderService.Liability(m.Size, m.Price);
                if (m.BackUserId == userId) { win += gain; lose -= m.Size; }
                if (m.LayUserId == userId) { win -= gain; lose += m.Size; }
            }
            option.HasPosition = any;
            option.WinResult = win;
            option.LoseResult = lose;
            if (!any) continue;

            if (market.Status == "SUSPENDED") { option.Reason = "Marché suspendu"; continue; }
            if (market.Status != "OPEN") { option.Reason = "Marché terminé"; continue; }
            // Équilibrée, à l'arrondi près : chaque pari arrondit ses montants au centime
            if (Math.Abs(win - lose) <= 2) { option.Reason = "Position déjà équilibrée"; continue; }

            // W > L : on est exposé à la victoire de la sélection -> on LAY (on prend un BACK en attente)
            // W < L : on est exposé à sa défaite -> on BACK (on prend un LAY en attente)
            option.Side = win > lose ? "LAY" : "BACK";
            string restingSide = option.Side == "LAY" ? "BACK" : "LAY";

            option.Levels = _orderDal.GetLevelsExcluding(selection.Id, restingSide, userId);
            var best = option.Levels.FirstOrDefault();
            if (best == null) { option.Reason = "Pas de liquidité sur le marché"; continue; }

            option.Price = best.Price;
            option.MaxSize = best.Size;
            option.FullSize = (long)Math.Round(Math.Abs(win - lose) / best.Price, 0, MidpointRounding.AwayFromZero);
            option.Size = Math.Min(option.FullSize, option.MaxSize);

            if (option.FullSize < MinOrderSize) { option.Reason = "Position trop petite pour sortir"; continue; }
            if (option.Size < MinOrderSize) { option.Reason = "Liquidité insuffisante au meilleur prix"; continue; }

            option.CanExit = true;
        }

        return options;
    }

    // Cash-out du marché entier, comme le bouton « Cash Out » de Betfair : on sort à 100 % de chaque sélection où le
    // joueur a une position. Les positions étant additives, chaque sortie égalise sa sélection et le résultat final
    // est identique quelle que soit l'issue du marché.
    // TODO(refacto) : une sortie après l'autre, non atomique ; si la liquidité manque en cours de route,
    // les sorties déjà passées restent acquises et l'erreur est remontée.
    public MarketCashOutResult CashOutMarket(int userId, int marketId)
    {
        var options = GetOptions(userId, marketId).Where(o => o.HasPosition).ToList();
        if (options.Count == 0)
            throw new BusinessException("Vous n'avez aucun pari apparié sur ce marché");

        var exits = options.Where(o => o.CanExit).ToList();
        if (exits.Count == 0)
        {
            // Rien à faire : soit déjà équilibré, soit impossible (liquidité, marché fermé...)
            var reasons = options.Select(o => o.Reason).Where(r => r != null).Distinct().ToList();
            throw new BusinessException(reasons.Count > 0 ? string.Join(" · ", reasons) : "Sortie impossible");
        }

        // Comme sur Betfair : le cash out annule d'abord la part non appariée des ordres encore ouverts du marché,
        // sinon elle pourrait s'apparier après coup et défaire l'équilibre obtenu.
        int cancelled = 0;
        foreach (var open in _orderService.GetMyOrders(userId, marketId).Where(o => o.Status == "OPEN"))
        {
            try { _orderService.CancelOrder(userId, open.Id); cancelled++; }
            catch (BusinessException) { /* apparié ou annulé entre-temps */ }
        }

        var result = new MarketCashOutResult();
        foreach (var first in exits)
        {
            // On parcourt le carnet niveau par niveau : à chaque tour on recalcule la position restante,
            // et on prend ce qu'il y a au meilleur prix, puis au suivant, jusqu'à être équilibré (ou plus de liquidité).
            var option = first;
            for (int round = 0; round < MaxSweepRounds; round++)
            {
                try
                {
                    result.Orders.Add(CashOut(userId, new CashOutRequest { SelectionId = option.SelectionId, Percent = 100 }));
                }
                catch (BusinessException ex)
                {
                    result.Errors.Add($"{option.SelectionName} : {ex.Message}");
                    break;
                }

                option = GetOptions(userId, marketId).First(o => o.SelectionId == first.SelectionId);
                if (!option.CanExit)
                {
                    // Équilibrée : tout va bien. Sinon (plus de liquidité...), la sortie reste partielle.
                    if (option.Reason != "Position déjà équilibrée")
                        result.Errors.Add($"{option.SelectionName} : {option.Reason}");
                    break;
                }
            }
        }

        // Sélections avec une position qu'on n'a pas pu sortir (pas de liquidité, position trop petite...) :
        // sans cela, le cash out semblerait complet alors que le résultat n'est pas égalisé.
        foreach (var skipped in options.Where(o => !o.CanExit && o.Reason != "Position déjà équilibrée"))
            result.Errors.Add($"{skipped.SelectionName} : {skipped.Reason}");

        if (result.Orders.Count == 0)
            throw new BusinessException(string.Join(" · ", result.Errors));

        string cancelledText = cancelled > 0 ? $" {cancelled} ordre(s) en attente annulé(s)." : "";
        result.Message = result.Errors.Count == 0
            ? $"Cash out effectué : {result.Orders.Count} ordre(s) de sortie apparié(s).{cancelledText}"
            : $"Cash out partiel : {result.Orders.Count} ordre(s) apparié(s), {result.Errors.Count} sortie(s) impossible(s).{cancelledText}";
        return result;
    }

    public CashOutResult CashOut(int userId, CashOutRequest request)
    {
        if (request.Percent < 1 || request.Percent > 100)
            throw new BusinessException("Le pourcentage doit être compris entre 1 et 100");

        int marketId;
        using (var conn = _marketDal.Open())
        {
            var selection = _marketDal.GetSelection(conn, null, request.SelectionId)
                ?? throw new BusinessException("Sélection inconnue");
            marketId = selection.MarketId;
        }

        var option = GetOptions(userId, marketId).First(o => o.SelectionId == request.SelectionId);
        if (!option.CanExit)
            throw new BusinessException(option.Reason ?? "Sortie impossible");

        long size = Math.Min(
            (long)Math.Round(option.FullSize * request.Percent / 100m, 0, MidpointRounding.AwayFromZero),
            option.MaxSize);
        if (size < MinOrderSize)
            throw new BusinessException("Montant trop faible pour cette sortie partielle");

        // Ordre au meilleur prix du marché : il s'apparie immédiatement
        var order = _orderService.PlaceOrder(userId, new PlaceOrderRequest
        {
            SelectionId = option.SelectionId,
            Side = option.Side!,
            Price = option.Price,
            Size = size
        });

        // Pas d'ordre résiduel : si la liquidité a bougé entre-temps, on annule ce qui n'a pas été apparié
        if (order.Status == "OPEN")
        {
            try { _orderService.CancelOrder(userId, order.Id); }
            catch (BusinessException) { /* déjà apparié entre-temps */ }
        }

        if (order.SizeMatched == 0)
            throw new BusinessException("Le marché a bougé : aucune sortie possible à ce prix, réessayez");

        string verb = option.Side == "LAY" ? "Lay" : "Back";
        return new CashOutResult
        {
            OrderId = order.Id,
            Side = option.Side!,
            Price = option.Price,
            Matched = order.SizeMatched,
            Message = $"Sortie : {verb} de {order.SizeMatched / 100m:0.00} à {option.Price:0.00} apparié."
        };
    }
}
