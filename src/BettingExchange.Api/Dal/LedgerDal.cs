using BettingExchange.Api.Models;
using Dapper;
using Microsoft.Data.SqlClient;

namespace BettingExchange.Api.Dal;

public class LedgerDal : BaseDal
{
    public LedgerDal(IConfiguration config) : base(config) { }

    public void Insert(SqlConnection conn, SqlTransaction tx, LedgerEntry e)
    {
        conn.Execute(@"
INSERT INTO LedgerEntries (UserId, Type, Amount, MarketId, Description)
VALUES (@UserId, @Type, @Amount, @MarketId, @Description)", e, tx);
    }

    public List<LedgerEntry> GetByUser(int userId)
    {
        using var conn = Open();
        return conn.Query<LedgerEntry>(
            "SELECT TOP 100 * FROM LedgerEntries WHERE UserId = @userId ORDER BY Id DESC", new { userId }).ToList();
    }
}
