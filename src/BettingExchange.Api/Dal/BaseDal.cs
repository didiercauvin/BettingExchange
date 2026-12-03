using Microsoft.Data.SqlClient;

namespace BettingExchange.Api.Dal;

public class BaseDal
{
    private readonly string _connectionString;

    public BaseDal(IConfiguration config)
    {
        _connectionString = config.GetConnectionString("Default")!;
    }

    // Une connexion par appel ; les services qui ont besoin d'une transaction
    // ouvrent la connexion eux-mêmes et la passent aux méthodes de la DAL.
    public SqlConnection Open()
    {
        var conn = new SqlConnection(_connectionString);
        conn.Open();
        return conn;
    }
}
