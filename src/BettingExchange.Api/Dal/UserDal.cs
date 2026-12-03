using BettingExchange.Api.Models;
using Dapper;
using Microsoft.Data.SqlClient;

namespace BettingExchange.Api.Dal;

public class UserDal : BaseDal
{
    public UserDal(IConfiguration config) : base(config) { }

    public List<User> GetAll()
    {
        using var conn = Open();
        return conn.Query<User>("SELECT Id, Username, IsAdmin, IsBot FROM Users ORDER BY Id").ToList();
    }

    public User? GetByUsername(string username)
    {
        using var conn = Open();
        return conn.QueryFirstOrDefault<User>(
            "SELECT Id, Username, IsAdmin, IsBot FROM Users WHERE Username = @username", new { username });
    }

    public int Create(SqlConnection conn, SqlTransaction tx, string username)
    {
        return conn.ExecuteScalar<int>(
            "INSERT INTO Users (Username, IsAdmin, IsBot) OUTPUT INSERTED.Id VALUES (@username, 0, 0)",
            new { username }, tx);
    }

    public User? GetById(int id)
    {
        using var conn = Open();
        return conn.QueryFirstOrDefault<User>(
            "SELECT Id, Username, IsAdmin, IsBot FROM Users WHERE Id = @id", new { id });
    }
}
