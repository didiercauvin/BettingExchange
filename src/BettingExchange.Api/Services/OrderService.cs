using BettingExchange.Api.Dal;
using BettingExchange.Api.Models;

namespace BettingExchange.Api.Services;

public class OrderService
{
    // TODO(refacto) : verrou global statique pour la concurrence. Tout le matching est sérialisé.
    public static readonly object MatchingLock = new();

    private readonly OrderDal _orderDal;
    private readonly MarketDal _marketDal;
    private readonly AccountDal _accountDal;
    private readonly MatchDal _matchDal;

    public OrderService(OrderDal orderDal, MarketDal marketDal, AccountDal accountDal, MatchDal matchDal)
    {
        _orderDal = orderDal;
        _marketDal = marketDal;
        _accountDal = accountDal;
        _matchDal = matchDal;
    }

    // Responsabilité d'un ordre LAY (ou gain d'un BACK) : mise * (côte - 1), arrondi au centime.
    public static long Liability(long size, decimal price)
    {
        return (long)Math.Round(size * (price - 1m), 0, MidpointRounding.AwayFromZero);
    }

    // Commission prélevée sur un gain (centimes), arrondie au centime. Même calcul pour le règlement et l'affichage.
    public static long Commission(long gain, decimal percent)
    {
        return (long)Math.Round(gain * percent / 100m, 0, MidpointRounding.AwayFromZero);
    }

    public static decimal CommissionPercent(IConfiguration config)
    {
        return decimal.Parse(config["CommissionPercent"] ?? "5", System.Globalization.CultureInfo.InvariantCulture);
    }

    // TODO(refacto) : méthode trop longue, mélange validation, règles métier, matching et persistance.
    public Order PlaceOrder(int userId, PlaceOrderRequest req)
    {
        if (req.Side != "BACK" && req.Side != "LAY")
            throw new BusinessException("Side doit valoir BACK ou LAY");
        if (req.Price < 1.01m || req.Price > 1000m || decimal.Round(req.Price, 2) != req.Price)
            throw new BusinessException("Côte invalide (1.01 à 1000, 2 décimales max)");
        if (req.Size < 100)
            throw new BusinessException("Mise minimale : 1,00");

        lock (MatchingLock)
        {
            using var conn = _orderDal.Open();
            using var tx = conn.BeginTransaction();

            var selection = _marketDal.GetSelection(conn, tx, req.SelectionId)
                ?? throw new BusinessException("Sélection inconnue");
            var market = _marketDal.GetMarket(conn, tx, selection.MarketId)!;
            if (market.Status == "SUSPENDED")
                throw new BusinessException("Marché suspendu : les paris sont temporairement bloqués");
            if (market.Status != "OPEN")
                throw new BusinessException("Marché non ouvert");

            var account = _accountDal.Get(conn, tx, userId)
                ?? throw new BusinessException("Compte inconnu");

            var order = new Order
            {
                UserId = userId,
                MarketId = market.Id,
                SelectionId = selection.Id,
                Side = req.Side,
                Price = req.Price,
                Size = req.Size,
                Status = "OPEN"
            };
            order.Id = _orderDal.Insert(conn, tx, order);

            var touchedUsers = new HashSet<int> { userId };

            while (order.SizeMatched < order.Size)
            {
                var resting = _orderDal.FindBestOpposite(conn, tx, order);
                if (resting == null) break;

                long matchSize = Math.Min(order.Size - order.SizeMatched, resting.Size - resting.SizeMatched);

                _matchDal.Insert(conn, tx, new Match
                {
                    MarketId = market.Id,
                    SelectionId = selection.Id,
                    BackOrderId = order.Side == "BACK" ? order.Id : resting.Id,
                    LayOrderId = order.Side == "LAY" ? order.Id : resting.Id,
                    Price = resting.Price,   // le prix de l'ordre en attente l'emporte
                    Size = matchSize
                });

                order.SizeMatched += matchSize;
                resting.SizeMatched += matchSize;
                _orderDal.UpdateMatched(conn, tx, resting.Id, resting.SizeMatched,
                    resting.SizeMatched == resting.Size ? "MATCHED" : "OPEN");
                touchedUsers.Add(resting.UserId);
            }

            order.Status = order.SizeMatched == order.Size ? "MATCHED" : "OPEN";
            _orderDal.UpdateMatched(conn, tx, order.Id, order.SizeMatched, order.Status);

            foreach (var u in touchedUsers)
                _accountDal.RecalcExposure(conn, tx, u);

            // Contrôle du solde APRÈS appariement : un ordre qui réduit le risque (couverture, sortie de pari)
            // ne doit pas exiger de fonds supplémentaires. En cas de refus la transaction est annulée (pas de commit).
            account = _accountDal.Get(conn, tx, userId)!;
            if (account.Exposure > account.Balance)
                throw new BusinessException("Solde insuffisant");

            var result = _orderDal.Get(conn, tx, order.Id)!;
            tx.Commit();
            return result;
        }
    }

    public Order CancelOrder(int userId, long orderId)
    {
        lock (MatchingLock)
        {
            using var conn = _orderDal.Open();
            using var tx = conn.BeginTransaction();

            var order = _orderDal.Get(conn, tx, orderId) ?? throw new BusinessException("Ordre inconnu");
            if (order.UserId != userId) throw new BusinessException("Cet ordre ne vous appartient pas");
            if (order.Status != "OPEN") throw new BusinessException("Ordre non annulable");

            _orderDal.Cancel(conn, tx, orderId);
            order.Status = "CANCELLED";
            _accountDal.RecalcExposure(conn, tx, userId);

            tx.Commit();
            return order;
        }
    }

    public List<Order> GetMyOrders(int userId, int? marketId)
    {
        return _orderDal.GetByUser(userId, marketId);
    }
}
