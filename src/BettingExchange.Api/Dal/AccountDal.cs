using BettingExchange.Api.Models;
using Dapper;
using Microsoft.Data.SqlClient;

namespace BettingExchange.Api.Dal;

public class AccountDal : BaseDal
{
    public AccountDal(IConfiguration config) : base(config) { }

    public Account? Get(int userId)
    {
        using var conn = Open();
        return Get(conn, null, userId);
    }

    public Account? Get(SqlConnection conn, SqlTransaction? tx, int userId)
    {
        return conn.QueryFirstOrDefault<Account>(
            "SELECT UserId, Balance, Exposure FROM Accounts WHERE UserId = @userId", new { userId }, tx);
    }

    public void Create(SqlConnection conn, SqlTransaction tx, int userId, long balance)
    {
        conn.Execute("INSERT INTO Accounts (UserId, Balance, Exposure) VALUES (@userId, @balance, 0)",
            new { userId, balance }, tx);
    }

    public void AddBalance(SqlConnection conn, SqlTransaction tx, int userId, long delta)
    {
        conn.Execute("UPDATE Accounts SET Balance = Balance + @delta WHERE UserId = @userId",
            new { userId, delta }, tx);
    }

    // L'exposition est recalculée from scratch :
    //  - ordres ouverts : part non appariée, comptée en brut (mise pour un BACK, responsabilité pour un LAY) ;
    //  - paris appariés des marchés non réglés : PERTE MAXIMALE par marché, c'est-à-dire le pire résultat
    //    parmi toutes les issues possibles. Les paris opposés se compensent : un BACK et le LAY qui le couvre
    //    ne bloquent pas deux fois les fonds (indispensable pour pouvoir sortir d'un pari).
    // TODO(refacto) : règle métier calculée dans la DAL ; devrait vivre dans le domaine.
    public void RecalcExposure(SqlConnection conn, SqlTransaction tx, int userId)
    {
        long exposure = 0;

        var openOrders = conn.Query<OpenOrderRow>(@"
SELECT Side, Size - SizeMatched AS Remaining, Price
FROM Orders WHERE UserId = @userId AND Status = 'OPEN'", new { userId }, tx);
        foreach (var o in openOrders)
            exposure += o.Side == "BACK" ? o.Remaining : Services.OrderService.Liability(o.Remaining, o.Price);

        var matched = conn.Query<MatchedRow>(@"
SELECT m.MarketId, m.SelectionId, m.Size, m.Price, 'BACK' AS Side
FROM Matches m
JOIN Orders o ON o.Id = m.BackOrderId
JOIN Markets mk ON mk.Id = m.MarketId
WHERE o.UserId = @userId AND mk.Status <> 'SETTLED'
UNION ALL
SELECT m.MarketId, m.SelectionId, m.Size, m.Price, 'LAY'
FROM Matches m
JOIN Orders o ON o.Id = m.LayOrderId
JOIN Markets mk ON mk.Id = m.MarketId
WHERE o.UserId = @userId AND mk.Status <> 'SETTLED'", new { userId }, tx).ToList();

        if (matched.Count > 0)
        {
            var marketIds = matched.Select(r => r.MarketId).Distinct().ToList();
            var selections = conn.Query<SelectionRow>(
                "SELECT Id, MarketId FROM Selections WHERE MarketId IN @marketIds", new { marketIds }, tx).ToList();

            foreach (var market in matched.GroupBy(r => r.MarketId))
            {
                var outcomes = selections.Where(s => s.MarketId == market.Key).Select(s => s.Id).ToList();
                var profit = outcomes.ToDictionary(id => id, _ => 0L);   // résultat du joueur si cette sélection gagne

                foreach (var r in market)
                {
                    long win = Services.OrderService.Liability(r.Size, r.Price);
                    foreach (var outcome in outcomes)
                    {
                        bool selectionWins = outcome == r.SelectionId;
                        if (r.Side == "BACK") profit[outcome] += selectionWins ? win : -r.Size;
                        else profit[outcome] += selectionWins ? -win : r.Size;
                    }
                }

                long worst = profit.Values.Min();
                if (worst < 0) exposure += -worst;
            }
        }

        conn.Execute("UPDATE Accounts SET Exposure = @exposure WHERE UserId = @userId",
            new { userId, exposure }, tx);
    }

    private class OpenOrderRow
    {
        public string Side { get; set; } = "";
        public long Remaining { get; set; }
        public decimal Price { get; set; }
    }

    private class MatchedRow
    {
        public int MarketId { get; set; }
        public int SelectionId { get; set; }
        public long Size { get; set; }
        public decimal Price { get; set; }
        public string Side { get; set; } = "";
    }

    private class SelectionRow
    {
        public int Id { get; set; }
        public int MarketId { get; set; }
    }
}
