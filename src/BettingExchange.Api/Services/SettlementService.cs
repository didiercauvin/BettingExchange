using BettingExchange.Api.Dal;
using BettingExchange.Api.Models;

namespace BettingExchange.Api.Services;

public class SettlementService
{
    private readonly MarketDal _marketDal;
    private readonly OrderDal _orderDal;
    private readonly MatchDal _matchDal;
    private readonly AccountDal _accountDal;
    private readonly LedgerDal _ledgerDal;
    private readonly IConfiguration _config;

    public SettlementService(MarketDal marketDal, OrderDal orderDal, MatchDal matchDal,
        AccountDal accountDal, LedgerDal ledgerDal, IConfiguration config)
    {
        _marketDal = marketDal;
        _orderDal = orderDal;
        _matchDal = matchDal;
        _accountDal = accountDal;
        _ledgerDal = ledgerDal;
        _config = config;
    }

    // Règlement par marché : résultat net de chaque joueur ; commission sur le gain net uniquement (jamais sur une perte).
    public void Settle(int marketId, int winnerSelectionId)
    {
        decimal commissionPercent = decimal.Parse(_config["CommissionPercent"] ?? "5",
            System.Globalization.CultureInfo.InvariantCulture);

        lock (OrderService.MatchingLock)
        {
            using var conn = _marketDal.Open();
            using var tx = conn.BeginTransaction();

            var market = _marketDal.GetMarket(conn, tx, marketId) ?? throw new BusinessException("Marché inconnu");
            if (market.Status == "SETTLED") throw new BusinessException("Marché déjà réglé");

            var selections = _marketDal.GetSelections(conn, tx, marketId);
            if (!selections.Any(s => s.Id == winnerSelectionId))
                throw new BusinessException("Cette sélection n'appartient pas au marché");

            // Les ordres non appariés sont annulés
            var users = new HashSet<int>(_orderDal.CancelAllOpenInMarket(conn, tx, marketId));

            // Résultat net de chaque joueur sur ce marché (somme de tous ses paris appariés)
            var gross = new Dictionary<int, long>();

            foreach (var m in _matchDal.GetByMarket(conn, tx, marketId))
            {
                bool backWins = m.SelectionId == winnerSelectionId;
                int winner = backWins ? m.BackUserId : m.LayUserId;
                int loser = backWins ? m.LayUserId : m.BackUserId;

                // Si le BACK gagne : il touche mise * (côte - 1), payé par le LAY.
                // Sinon le LAY garde la mise du BACK.
                long amount = backWins ? OrderService.Liability(m.Size, m.Price) : m.Size;

                gross[winner] = gross.GetValueOrDefault(winner) + amount;
                gross[loser] = gross.GetValueOrDefault(loser) - amount;
                users.Add(winner);
                users.Add(loser);
            }

            foreach (var userId in gross.Keys)
            {
                long g = gross[userId];

                // Commission sur le RÉSULTAT NET du marché, uniquement s'il est positif :
                // un marché perdant (ou nul) n'est jamais commissionné, même si certains de ses paris étaient gagnants.
                long c = g > 0 ? OrderService.Commission(g, commissionPercent) : 0;

                _accountDal.AddBalance(conn, tx, userId, g - c);
                _ledgerDal.Insert(conn, tx, new LedgerEntry
                {
                    UserId = userId, Type = "SETTLEMENT", Amount = g, MarketId = marketId,
                    Description = $"Règlement marché {marketId}"
                });
                if (c != 0)
                {
                    _ledgerDal.Insert(conn, tx, new LedgerEntry
                    {
                        UserId = userId, Type = "COMMISSION", Amount = -c, MarketId = marketId,
                        Description = $"Commission {commissionPercent}% marché {marketId}"
                    });
                }
            }

            foreach (var s in selections)
                _marketDal.SetWinner(conn, tx, s.Id, s.Id == winnerSelectionId);
            _marketDal.SetStatus(conn, tx, marketId, "SETTLED");

            // Résultat connu : le match est terminé, le chrono s'arrête
            _marketDal.FinishEventIfAllSettled(conn, tx, market.EventId);

            foreach (var userId in users)
                _accountDal.RecalcExposure(conn, tx, userId);

            tx.Commit();
        }
    }
}
