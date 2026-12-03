using BettingExchange.Api.Dal;
using BettingExchange.Api.Models;

namespace BettingExchange.Api.Services;

public class AccountService
{
    private readonly AccountDal _accountDal;
    private readonly UserDal _userDal;
    private readonly LedgerDal _ledgerDal;

    public AccountService(AccountDal accountDal, UserDal userDal, LedgerDal ledgerDal)
    {
        _accountDal = accountDal;
        _userDal = userDal;
        _ledgerDal = ledgerDal;
    }

    public AccountSummary? GetSummary(int userId)
    {
        var user = _userDal.GetById(userId);
        var account = _accountDal.Get(userId);
        if (user == null || account == null) return null;

        return new AccountSummary
        {
            UserId = userId,
            Username = user.Username,
            Balance = account.Balance,
            Exposure = account.Exposure,
            Available = account.Balance - account.Exposure
        };
    }

    // Ajout de cash fictif (démo) : pas de moyen de paiement, juste une écriture au ledger.
    public AccountSummary Deposit(int userId, long amount)
    {
        if (amount < 100) throw new BusinessException("Dépôt minimum : 1,00");
        if (amount > 1_000_000) throw new BusinessException("Dépôt maximum : 10 000,00 par opération");

        using (var conn = _accountDal.Open())
        using (var tx = conn.BeginTransaction())
        {
            if (_accountDal.Get(conn, tx, userId) == null)
                throw new BusinessException("Compte inconnu");

            _accountDal.AddBalance(conn, tx, userId, amount);
            _ledgerDal.Insert(conn, tx, new LedgerEntry
            {
                UserId = userId,
                Type = "DEPOSIT",
                Amount = amount,
                Description = "Ajout de cash"
            });
            tx.Commit();
        }

        return GetSummary(userId)!;
    }

    public List<LedgerEntry> GetLedger(int userId)
    {
        return _ledgerDal.GetByUser(userId);
    }
}
