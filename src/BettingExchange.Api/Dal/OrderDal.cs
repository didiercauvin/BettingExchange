using BettingExchange.Api.Models;
using Dapper;
using Microsoft.Data.SqlClient;

namespace BettingExchange.Api.Dal;

public class OrderDal : BaseDal
{
    public OrderDal(IConfiguration config) : base(config) { }

    public long Insert(SqlConnection conn, SqlTransaction tx, Order o)
    {
        return conn.ExecuteScalar<long>(@"
INSERT INTO Orders (UserId, MarketId, SelectionId, Side, Price, Size, SizeMatched, Status)
OUTPUT INSERTED.Id
VALUES (@UserId, @MarketId, @SelectionId, @Side, @Price, @Size, 0, 'OPEN')", o, tx);
    }

    public Order? Get(SqlConnection conn, SqlTransaction? tx, long id)
    {
        return conn.QueryFirstOrDefault<Order>("SELECT * FROM Orders WHERE Id = @id", new { id }, tx);
    }

    // Meilleur ordre en attente de l'autre côté, compatible avec le prix de l'ordre entrant.
    // BACK entrant : on prend les LAY dont le prix >= prix demandé, le plus élevé d'abord.
    // LAY entrant  : on prend les BACK dont le prix <= prix demandé, le plus bas d'abord.
    // Priorité prix puis temps. On ne s'apparie pas avec soi-même.
    public Order? FindBestOpposite(SqlConnection conn, SqlTransaction tx, Order incoming)
    {
        string sql = incoming.Side == "BACK"
            ? @"SELECT TOP 1 * FROM Orders WITH (UPDLOCK)
                WHERE SelectionId = @SelectionId AND Status = 'OPEN' AND UserId <> @UserId
                  AND Side = 'LAY' AND Price >= @Price
                ORDER BY Price DESC, CreatedAt, Id"
            : @"SELECT TOP 1 * FROM Orders WITH (UPDLOCK)
                WHERE SelectionId = @SelectionId AND Status = 'OPEN' AND UserId <> @UserId
                  AND Side = 'BACK' AND Price <= @Price
                ORDER BY Price ASC, CreatedAt, Id";
        return conn.QueryFirstOrDefault<Order>(sql, incoming, tx);
    }

    public void UpdateMatched(SqlConnection conn, SqlTransaction tx, long id, long sizeMatched, string status)
    {
        conn.Execute("UPDATE Orders SET SizeMatched = @sizeMatched, Status = @status WHERE Id = @id",
            new { id, sizeMatched, status }, tx);
    }

    public void Cancel(SqlConnection conn, SqlTransaction tx, long id)
    {
        conn.Execute("UPDATE Orders SET Status = 'CANCELLED' WHERE Id = @id", new { id }, tx);
    }

    public List<int> CancelAllOpenInMarket(SqlConnection conn, SqlTransaction tx, int marketId)
    {
        var users = conn.Query<int>(
            "SELECT DISTINCT UserId FROM Orders WHERE MarketId = @marketId AND Status = 'OPEN'",
            new { marketId }, tx).ToList();
        conn.Execute("UPDATE Orders SET Status = 'CANCELLED' WHERE MarketId = @marketId AND Status = 'OPEN'",
            new { marketId }, tx);
        return users;
    }

    public List<Order> GetByUser(int userId, int? marketId)
    {
        using var conn = Open();
        return conn.Query<Order>(@"
SELECT TOP 200 * FROM Orders
WHERE UserId = @userId AND (@marketId IS NULL OR MarketId = @marketId)
ORDER BY Id DESC", new { userId, marketId }).ToList();
    }

    // Meilleur prix disponible en face pour un joueur (ses propres ordres sont exclus : pas d'auto-appariement).
    // restingSide = côté des ordres en attente que l'on veut prendre : LAY (le plus haut) si on veut BACKER,
    // BACK (le plus bas) si on veut LAYER.
    public PriceLevel? GetBestPriceExcluding(int selectionId, string restingSide, int excludeUserId)
    {
        using var conn = Open();
        string order = restingSide == "LAY" ? "DESC" : "ASC";
        string sql = $@"
SELECT TOP 1 Price, SUM(Size - SizeMatched) AS Size
FROM Orders
WHERE SelectionId = @selectionId AND Status = 'OPEN' AND Side = @restingSide AND UserId <> @excludeUserId
GROUP BY Price
ORDER BY Price {order}";
        return conn.QueryFirstOrDefault<PriceLevel>(sql, new { selectionId, restingSide, excludeUserId });
    }

    // Meilleurs niveaux (agrégés) d'un côté en attente, hors ordres du joueur : sert à parcourir le carnet pour un cash-out.
    public List<PriceLevel> GetLevelsExcluding(int selectionId, string restingSide, int excludeUserId, int top = 10)
    {
        using var conn = Open();
        string order = restingSide == "LAY" ? "DESC" : "ASC";
        string sql = $@"
SELECT TOP (@top) Price, SUM(Size - SizeMatched) AS Size
FROM Orders
WHERE SelectionId = @selectionId AND Status = 'OPEN' AND Side = @restingSide AND UserId <> @excludeUserId
GROUP BY Price
ORDER BY Price {order}";
        return conn.Query<PriceLevel>(sql, new { selectionId, restingSide, excludeUserId, top }).ToList();
    }

    // Niveaux agrégés du carnet : 3 meilleurs prix pour un côté donné.
    public List<PriceLevel> GetBestLevels(int selectionId, string side)
    {
        using var conn = Open();
        string order = side == "LAY" ? "DESC" : "ASC";   // LAY en attente : le plus haut est le meilleur pour qui veut backer
        string sql = $@"
SELECT TOP 3 Price, SUM(Size - SizeMatched) AS Size
FROM Orders
WHERE SelectionId = @selectionId AND Status = 'OPEN' AND Side = @side
GROUP BY Price
ORDER BY Price {order}";
        return conn.Query<PriceLevel>(sql, new { selectionId, side }).ToList();
    }
}
