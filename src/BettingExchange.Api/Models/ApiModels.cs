namespace BettingExchange.Api.Models;

public class BusinessException : Exception
{
    public BusinessException(string message) : base(message) { }
}

public class PlaceOrderRequest
{
    public int SelectionId { get; set; }
    public string Side { get; set; } = "";   // BACK ou LAY
    public decimal Price { get; set; }       // côte décimale, ex. 2.50
    public long Size { get; set; }           // mise en centimes
}

public class LoginRequest
{
    public string Username { get; set; } = "";
}

public class LoginResponse
{
    public int Id { get; set; }
    public string Username { get; set; } = "";
    public bool IsAdmin { get; set; }
    public bool IsBot { get; set; }
    public bool Created { get; set; }   // true si le compte vient d'être créé
}

public class DepositRequest
{
    public long Amount { get; set; }   // centimes
}

public class SettleRequest
{
    public int WinnerSelectionId { get; set; }
}

public class BotStatus
{
    public bool Enabled { get; set; }
}

public class PriceLevel
{
    public decimal Price { get; set; }
    public long Size { get; set; }
}

public class SelectionView
{
    public int Id { get; set; }
    public string Name { get; set; } = "";
    public bool? IsWinner { get; set; }
    // "Back" = prix auxquels on peut parier POUR (ordres LAY en attente), meilleur prix en premier
    public List<PriceLevel> Back { get; set; } = new();
    // "Lay" = prix auxquels on peut parier CONTRE (ordres BACK en attente), meilleur prix en premier
    public List<PriceLevel> Lay { get; set; } = new();
}

public class MarketSummary
{
    public int Id { get; set; }
    public int EventId { get; set; }
    public string EventName { get; set; } = "";
    public DateTime StartTime { get; set; }
    public string Name { get; set; } = "";
    public string Status { get; set; } = "";
    public long TotalMatched { get; set; }
    public string Phase { get; set; } = "NOT_STARTED";
    public int GameMinute { get; set; }
    public int HomeGoals { get; set; }
    public int AwayGoals { get; set; }
}

public class MarketView
{
    public int Id { get; set; }
    public int EventId { get; set; }
    public string EventName { get; set; } = "";
    public string Phase { get; set; } = "NOT_STARTED";
    public int GameMinute { get; set; }
    public int HomeGoals { get; set; }
    public int AwayGoals { get; set; }
    public decimal CommissionPercent { get; set; }
    public DateTime StartTime { get; set; }
    public string Name { get; set; } = "";
    public string Status { get; set; } = "";
    public List<SelectionView> Selections { get; set; } = new();
}

public class AccountSummary
{
    public int UserId { get; set; }
    public string Username { get; set; } = "";
    public long Balance { get; set; }
    public long Exposure { get; set; }
    public long Available { get; set; }
}

// Possibilité de sortir (cash-out) de la position d'un joueur sur une sélection.
// Sortir = prendre la position inverse au prix actuel du marché, pour égaliser le résultat quelle que soit l'issue.
public class CashOutOption
{
    public int SelectionId { get; set; }
    public string SelectionName { get; set; } = "";
    public bool HasPosition { get; set; }
    public long WinResult { get; set; }      // résultat brut des paris sur cette sélection si elle gagne (sert au calcul de sortie)
    public long LoseResult { get; set; }     // idem si elle ne gagne pas
    public bool CanExit { get; set; }
    public string? Reason { get; set; }      // pourquoi la sortie est impossible
    public string? Side { get; set; }        // ordre de sortie : BACK ou LAY
    public decimal Price { get; set; }       // meilleur prix disponible en face
    public long FullSize { get; set; }       // mise qui égalise exactement le résultat (sortie à 100 %)
    public long MaxSize { get; set; }        // liquidité disponible à ce prix
    public long Size { get; set; }           // mise de sortie à 100 % = min(FullSize, MaxSize)
    public List<PriceLevel> Levels { get; set; } = new();   // niveaux du carnet en face (meilleur d'abord), hors ordres du joueur
}

public class CashOutRequest
{
    public int SelectionId { get; set; }
    public int Percent { get; set; } = 100;   // part de la position à sortir (1 à 100)
}

// Cash-out de tout le marché : une sortie par sélection où le joueur a une position
public class MarketCashOutResult
{
    public List<CashOutResult> Orders { get; set; } = new();
    public List<string> Errors { get; set; } = new();
    public string Message { get; set; } = "";
}

public class CashOutResult
{
    public long OrderId { get; set; }
    public string Side { get; set; } = "";
    public decimal Price { get; set; }
    public long Matched { get; set; }
    public string Message { get; set; } = "";
}

public class PositionView
{
    public int SelectionId { get; set; }
    public string SelectionName { get; set; } = "";
    public long ProfitIfWins { get; set; }      // avant commission
    public long ProfitIfWinsNet { get; set; }   // après commission (celle du règlement, prélevée sur les gains)
}
