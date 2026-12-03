using System.Reflection;
using System.Text.RegularExpressions;
using BettingExchange.Api.Dal;

namespace BettingExchange.Api.Services;

// Remet la démo à zéro en rejouant db/02-seed.sql (embarqué dans l'assembly : une seule source de vérité).
public class ResetService
{
    private readonly AdminDal _adminDal;

    public ResetService(AdminDal adminDal)
    {
        _adminDal = adminDal;
    }

    public void Reset()
    {
        string script = ReadSeedScript();
        var batches = Regex.Split(script, @"^\s*GO\s*$", RegexOptions.Multiline | RegexOptions.IgnoreCase)
            .Where(b => !string.IsNullOrWhiteSpace(b))
            .ToList();

        // Même verrou que le matching : aucun ordre ne passe pendant le reset
        lock (OrderService.MatchingLock)
        {
            _adminDal.ExecuteBatches(batches);
        }
    }

    private static string ReadSeedScript()
    {
        using var stream = Assembly.GetExecutingAssembly().GetManifestResourceStream("seed.sql")
            ?? throw new InvalidOperationException("Script seed.sql introuvable dans l'assembly");
        using var reader = new StreamReader(stream);
        return reader.ReadToEnd();
    }
}
