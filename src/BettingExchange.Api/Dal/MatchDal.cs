using BettingExchange.Api.Models;
using Dapper;
using Microsoft.Data.SqlClient;

namespace BettingExchange.Api.Dal;

public class MatchDal : BaseDal
{
    public MatchDal(IConfiguration config) : base(config) { }

    public void Insert(SqlConnection conn, SqlTransaction tx, Match m)
    {
        conn.Execute(@"
INSERT INTO Matches (MarketId, SelectionId, BackOrderId, LayOrderId, Price, Size)
VALUES (@MarketId, @SelectionId, @BackOrderId, @LayOrderId, @Price, @Size)", m, tx);
    }

    public List<Match> GetByMarket(SqlConnection conn, SqlTransaction? tx, int marketId)
    {
        return conn.Query<Match>(@"
SELECT m.*, bo.UserId AS BackUserId, lo.UserId AS LayUserId
FROM Matches m
JOIN Orders bo ON bo.Id = m.BackOrderId
JOIN Orders lo ON lo.Id = m.LayOrderId
WHERE m.MarketId = @marketId", new { marketId }, tx).ToList();
    }

    public List<Match> GetByMarket(int marketId)
    {
        using var conn = Open();
        return GetByMarket(conn, null, marketId);
    }
}
