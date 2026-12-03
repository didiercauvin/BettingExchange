using Dapper;

namespace BettingExchange.Api.Dal;

public class AdminDal : BaseDal
{
    public AdminDal(IConfiguration config) : base(config) { }

    // Exécute une liste de lots SQL (déjà découpés sur "GO") dans une seule transaction.
    public void ExecuteBatches(IEnumerable<string> batches)
    {
        using var conn = Open();
        using var tx = conn.BeginTransaction();
        foreach (var batch in batches)
            conn.Execute(batch, transaction: tx);
        tx.Commit();
    }
}
