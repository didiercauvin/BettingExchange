using BettingExchange.Api.Dal;
using BettingExchange.Api.Models;

namespace BettingExchange.Api.Services;

public class MarketService
{
    private readonly MarketDal _marketDal;
    private readonly OrderDal _orderDal;
    private readonly MatchDal _matchDal;
    private readonly decimal _commissionPercent;

    public MarketService(MarketDal marketDal, OrderDal orderDal, MatchDal matchDal, IConfiguration config)
    {
        _marketDal = marketDal;
        _orderDal = orderDal;
        _matchDal = matchDal;
        _commissionPercent = OrderService.CommissionPercent(config);
    }

    public List<MarketSummary> GetMarkets()
    {
        return _marketDal.GetSummaries();
    }

    // TODO(refacto) : N+1 requêtes (2 par sélection) pour construire le carnet.
    public MarketView? GetMarketView(int marketId)
    {
        var market = _marketDal.GetMarket(marketId);
        if (market == null) return null;
        var ev = _marketDal.GetEvent(market.EventId)!;

        var view = new MarketView
        {
            Id = market.Id,
            EventId = ev.Id,
            Phase = ev.Phase,
            GameMinute = ev.GameSeconds / 60,
            HomeGoals = ev.HomeGoals,
            AwayGoals = ev.AwayGoals,
            CommissionPercent = _commissionPercent,
            EventName = ev.Name,
            StartTime = ev.StartTime,
            Name = market.Name,
            Status = market.Status
        };

        foreach (var s in _marketDal.GetSelections(marketId))
        {
            view.Selections.Add(new SelectionView
            {
                Id = s.Id,
                Name = s.Name,
                IsWinner = s.IsWinner,
                Back = _orderDal.GetBestLevels(s.Id, "LAY"),
                Lay = _orderDal.GetBestLevels(s.Id, "BACK")
            });
        }
        return view;
    }

    // Gain/perte de l'utilisateur pour chaque issue possible du marché, avant et après commission.
    // La commission suit le règlement : prélevée sur le résultat NET de l'issue, seulement s'il est positif.
    public List<PositionView> GetPosition(int userId, int marketId)
    {
        var selections = _marketDal.GetSelections(marketId);
        var matches = _matchDal.GetByMarket(marketId)
            .Where(m => m.BackUserId == userId || m.LayUserId == userId)
            .ToList();

        var result = new List<PositionView>();
        foreach (var s in selections)
        {
            long profit = 0;
            foreach (var m in matches)
            {
                bool selectionWins = m.SelectionId == s.Id;
                long gain = OrderService.Liability(m.Size, m.Price);

                if (m.BackUserId == userId)
                    profit += selectionWins ? gain : -m.Size;
                if (m.LayUserId == userId)
                    profit += selectionWins ? -gain : m.Size;
            }

            // Commission du règlement : sur le résultat net de l'issue, jamais sur une perte
            long net = profit - (profit > 0 ? OrderService.Commission(profit, _commissionPercent) : 0);

            result.Add(new PositionView
            {
                SelectionId = s.Id, SelectionName = s.Name, ProfitIfWins = profit, ProfitIfWinsNet = net
            });
        }
        return result;
    }
}
