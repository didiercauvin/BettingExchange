namespace BettingExchange.Api.Services;

// Modèle de match simulé : buts de Poisson (cadence constante sur 90 minutes).
// Sert à la fois à tirer les buts (MatchClockService) et à calculer les « justes cotes » des bots :
// à chaque but ou chaque minute écoulée, la probabilité de chaque issue change, donc les cotes bougent.
public static class MatchModel
{
    public const int FullSeconds = 90 * 60;

    // Buts attendus sur 90 minutes (léger avantage au domicile)
    public const double HomeRate = 1.6;
    public const double AwayRate = 1.3;

    // Probabilités [domicile, nul, extérieur] sachant le score et le temps de jeu écoulé
    public static double[] Probabilities(int homeGoals, int awayGoals, int gameSeconds)
    {
        double remaining = Math.Clamp(FullSeconds - gameSeconds, 0, FullSeconds) / (double)FullSeconds;
        double lh = HomeRate * remaining, la = AwayRate * remaining;
        int diff = homeGoals - awayGoals;
        double home = 0, draw = 0, away = 0;

        for (int i = 0; i <= 12; i++)
        {
            double pi = Poisson(lh, i);
            for (int j = 0; j <= 12; j++)
            {
                double p = pi * Poisson(la, j);
                int final = diff + i - j;
                if (final > 0) home += p; else if (final == 0) draw += p; else away += p;
            }
        }

        double total = home + draw + away;
        return new[] { home / total, draw / total, away / total };
    }

    // Juste cote d'une issue (plancher/plafond pour rester dans une plage jouable)
    public static decimal FairPrice(double probability) =>
        (decimal)Math.Round(Math.Clamp(1.0 / Math.Max(probability, 1e-6), 1.02, 60.0), 2);

    private static double Poisson(double lambda, int k)
    {
        double p = Math.Exp(-lambda);
        for (int n = 1; n <= k; n++) p *= lambda / n;
        return p;
    }
}
