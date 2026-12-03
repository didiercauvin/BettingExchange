using BettingExchange.Api.Models;
using Dapper;
using Microsoft.Data.SqlClient;

namespace BettingExchange.Api.Dal;

public class MarketDal : BaseDal
{
    public MarketDal(IConfiguration config) : base(config) { }

    public List<MarketSummary> GetSummaries()
    {
        using var conn = Open();
        return conn.Query<MarketSummary>(@"
SELECT m.Id, m.EventId, e.Name AS EventName, e.StartTime, m.Name, m.Status,
       e.Phase, e.GameSeconds / 60 AS GameMinute, e.HomeGoals, e.AwayGoals,
       ISNULL((SELECT SUM(x.Size) FROM Matches x WHERE x.MarketId = m.Id), 0) AS TotalMatched
FROM Markets m
JOIN Events e ON e.Id = m.EventId
ORDER BY e.StartTime, m.Id").ToList();
    }

    public Market? GetMarket(int id)
    {
        using var conn = Open();
        return GetMarket(conn, null, id);
    }

    public Market? GetMarket(SqlConnection conn, SqlTransaction? tx, int id)
    {
        return conn.QueryFirstOrDefault<Market>(
            "SELECT Id, EventId, Name, Status FROM Markets WHERE Id = @id", new { id }, tx);
    }

    public Event? GetEvent(int id)
    {
        using var conn = Open();
        return conn.QueryFirstOrDefault<Event>(
            "SELECT Id, Name, StartTime, Phase, GameSeconds, HomeGoals, AwayGoals FROM Events WHERE Id = @id", new { id });
    }

    public List<Event> GetEvents()
    {
        using var conn = Open();
        return conn.Query<Event>("SELECT Id, Name, StartTime, Phase, GameSeconds, HomeGoals, AwayGoals FROM Events ORDER BY Id").ToList();
    }

    public void UpdateScore(int eventId, int homeGoals, int awayGoals)
    {
        using var conn = Open();
        conn.Execute("UPDATE Events SET HomeGoals = @homeGoals, AwayGoals = @awayGoals WHERE Id = @eventId",
            new { eventId, homeGoals, awayGoals });
    }

    public void UpdateClock(int eventId, string phase, int gameSeconds)
    {
        using var conn = Open();
        conn.Execute("UPDATE Events SET Phase = @phase, GameSeconds = @gameSeconds WHERE Id = @eventId",
            new { eventId, phase, gameSeconds });
    }

    // Coup d'envoi manuel : uniquement si le match n'a pas commencé
    public bool TryKickoff(int eventId)
    {
        using var conn = Open();
        return conn.Execute(
            "UPDATE Events SET Phase = 'FIRST_HALF', GameSeconds = 0 WHERE Id = @eventId AND Phase = 'NOT_STARTED'",
            new { eventId }) > 0;
    }

    public List<Selection> GetSelections(int marketId)
    {
        using var conn = Open();
        return GetSelections(conn, null, marketId);
    }

    public List<Selection> GetSelections(SqlConnection conn, SqlTransaction? tx, int marketId)
    {
        return conn.Query<Selection>(
            "SELECT Id, MarketId, Name, IsWinner FROM Selections WHERE MarketId = @marketId ORDER BY Id",
            new { marketId }, tx).ToList();
    }

    public Selection? GetSelection(SqlConnection conn, SqlTransaction? tx, int id)
    {
        return conn.QueryFirstOrDefault<Selection>(
            "SELECT Id, MarketId, Name, IsWinner FROM Selections WHERE Id = @id", new { id }, tx);
    }

    public void SetStatus(SqlConnection conn, SqlTransaction tx, int marketId, string status)
    {
        conn.Execute("UPDATE Markets SET Status = @status WHERE Id = @marketId", new { marketId, status }, tx);
    }

    // Changement de statut conditionnel (atomique) : ne touche pas un marché déjà réglé.
    public bool TrySetStatus(int marketId, string from, string to)
    {
        using var conn = Open();
        return conn.Execute("UPDATE Markets SET Status = @to WHERE Id = @marketId AND Status = @from",
            new { marketId, from, to }) > 0;
    }

    // Le match est terminé dès que tous les marchés de l'événement sont réglés (règlement manuel ou automatique).
    public void FinishEventIfAllSettled(SqlConnection conn, SqlTransaction tx, int eventId)
    {
        conn.Execute(@"
UPDATE Events SET Phase = 'FINISHED', GameSeconds = 5400
WHERE Id = @eventId AND Phase <> 'FINISHED'
  AND NOT EXISTS (SELECT 1 FROM Markets WHERE EventId = @eventId AND Status <> 'SETTLED')",
            new { eventId }, tx);
    }

    public void ReopenAllSuspended()
    {
        using var conn = Open();
        conn.Execute("UPDATE Markets SET Status = 'OPEN' WHERE Status = 'SUSPENDED'");
    }

    public void SetWinner(SqlConnection conn, SqlTransaction tx, int selectionId, bool isWinner)
    {
        conn.Execute("UPDATE Selections SET IsWinner = @isWinner WHERE Id = @selectionId",
            new { selectionId, isWinner }, tx);
    }
}
