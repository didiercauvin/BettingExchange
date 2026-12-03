using System.Text.RegularExpressions;
using BettingExchange.Api.Dal;
using BettingExchange.Api.Models;

namespace BettingExchange.Api.Services;

// Connexion « sans mot de passe » pour la démo : le pseudo suffit, et un pseudo inconnu crée un compte.
// TODO(refacto) : pas de jeton ni de session ; le client renvoie ensuite son id en clair dans X-User-Id.
public class AuthService
{
    private const long NewUserBalance = 100000;   // 1 000,00 en centimes
    private static readonly Regex UsernamePattern = new("^[A-Za-z0-9_]{3,20}$");
    private static readonly object CreateLock = new();

    private readonly UserDal _userDal;
    private readonly AccountDal _accountDal;
    private readonly LedgerDal _ledgerDal;

    public AuthService(UserDal userDal, AccountDal accountDal, LedgerDal ledgerDal)
    {
        _userDal = userDal;
        _accountDal = accountDal;
        _ledgerDal = ledgerDal;
    }

    public LoginResponse Login(string? rawUsername)
    {
        string username = (rawUsername ?? "").Trim();
        if (!UsernamePattern.IsMatch(username))
            throw new BusinessException("Pseudo invalide : 3 à 20 caractères (lettres, chiffres, _)");

        lock (CreateLock)
        {
            var existing = _userDal.GetByUsername(username);
            if (existing != null)
            {
                if (existing.IsBot)
                    throw new BusinessException("Ce compte est réservé aux bots");
                return ToResponse(existing, created: false);
            }

            using var conn = _userDal.Open();
            using var tx = conn.BeginTransaction();

            int id = _userDal.Create(conn, tx, username);
            _accountDal.Create(conn, tx, id, NewUserBalance);
            _ledgerDal.Insert(conn, tx, new LedgerEntry
            {
                UserId = id,
                Type = "DEPOSIT",
                Amount = NewUserBalance,
                Description = "Dépôt initial"
            });
            tx.Commit();

            return ToResponse(new User { Id = id, Username = username }, created: true);
        }
    }

    private static LoginResponse ToResponse(User user, bool created) => new()
    {
        Id = user.Id,
        Username = user.Username,
        IsAdmin = user.IsAdmin,
        IsBot = user.IsBot,
        Created = created
    };
}
