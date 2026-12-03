namespace BettingExchange.Api.Models;

// Modèles anémiques partagés entre la DB, les services et l'API (pas de DTO).
// Statuts et côtés en chaînes magiques : "OPEN", "MATCHED", "CANCELLED", "SETTLED", "BACK", "LAY"...

public class User
{
    public int Id { get; set; }
    public string Username { get; set; } = "";
    public bool IsAdmin { get; set; }
    public bool IsBot { get; set; }
}

public class Account
{
    public int UserId { get; set; }
    public long Balance { get; set; }
    public long Exposure { get; set; }
}

public class Event
{
    public int Id { get; set; }
    public string Name { get; set; } = "";
    public DateTime StartTime { get; set; }
    public string Phase { get; set; } = "NOT_STARTED";   // NOT_STARTED / FIRST_HALF / HALF_TIME / SECOND_HALF / FINISHED
    public int GameSeconds { get; set; }                 // temps de jeu simulé écoulé
    public int HomeGoals { get; set; }
    public int AwayGoals { get; set; }
}

public class Market
{
    public int Id { get; set; }
    public int EventId { get; set; }
    public string Name { get; set; } = "";
    public string Status { get; set; } = "OPEN";
}

public class Selection
{
    public int Id { get; set; }
    public int MarketId { get; set; }
    public string Name { get; set; } = "";
    public bool? IsWinner { get; set; }
}

public class Order
{
    public long Id { get; set; }
    public int UserId { get; set; }
    public int MarketId { get; set; }
    public int SelectionId { get; set; }
    public string Side { get; set; } = "";
    public decimal Price { get; set; }
    public long Size { get; set; }
    public long SizeMatched { get; set; }
    public string Status { get; set; } = "OPEN";
    public DateTime CreatedAt { get; set; }
}

public class Match
{
    public long Id { get; set; }
    public int MarketId { get; set; }
    public int SelectionId { get; set; }
    public long BackOrderId { get; set; }
    public long LayOrderId { get; set; }
    public decimal Price { get; set; }
    public long Size { get; set; }
    public DateTime MatchedAt { get; set; }

    // Renseignés par jointure (pratique, mais mélange les préoccupations)
    public int BackUserId { get; set; }
    public int LayUserId { get; set; }
}

public class LedgerEntry
{
    public long Id { get; set; }
    public int UserId { get; set; }
    public string Type { get; set; } = "";
    public long Amount { get; set; }
    public int? MarketId { get; set; }
    public string? Description { get; set; }
    public DateTime CreatedAt { get; set; }
}
