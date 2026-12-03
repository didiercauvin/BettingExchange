using BettingExchange.Api.Dal;
using BettingExchange.Api.Models;
using BettingExchange.Api.Services;
using Microsoft.AspNetCore.Mvc;

namespace BettingExchange.Api.Controllers;

[ApiController]
[Route("api/admin")]
public class AdminController : ControllerBase
{
    private readonly SettlementService _settlementService;
    private readonly ResetService _resetService;
    private readonly BotState _botState;
    private readonly SuspensionState _suspensionState;
    private readonly MatchClockState _clockState;
    private readonly MarketDal _marketDal;
    private readonly UserDal _userDal;

    public AdminController(SettlementService settlementService, ResetService resetService,
        BotState botState, SuspensionState suspensionState, MatchClockState clockState,
        MarketDal marketDal, UserDal userDal)
    {
        _settlementService = settlementService;
        _resetService = resetService;
        _botState = botState;
        _suspensionState = suspensionState;
        _clockState = clockState;
        _marketDal = marketDal;
        _userDal = userDal;
    }

    [HttpPost("markets/{id}/settle")]
    public IActionResult Settle(int id, [FromBody] SettleRequest request)
    {
        var denied = CheckAdmin();
        if (denied != null) return denied;

        try
        {
            _settlementService.Settle(id, request.WinnerSelectionId);
            return Ok();
        }
        catch (BusinessException ex)
        {
            return BadRequest(ex.Message);
        }
    }

    [HttpGet("bots")]
    public IActionResult GetBots()
    {
        var denied = CheckAdmin();
        if (denied != null) return denied;
        return Ok(new BotStatus { Enabled = _botState.Enabled });
    }

    [HttpPost("bots")]
    public IActionResult SetBots([FromBody] BotStatus request)
    {
        var denied = CheckAdmin();
        if (denied != null) return denied;
        _botState.Enabled = request.Enabled;
        return Ok(new BotStatus { Enabled = _botState.Enabled });
    }

    [HttpGet("suspensions")]
    public IActionResult GetSuspensions()
    {
        var denied = CheckAdmin();
        if (denied != null) return denied;
        if (!_suspensionState.Available) return NotFound();
        return Ok(new BotStatus { Enabled = _suspensionState.Enabled });
    }

    [HttpPost("suspensions")]
    public IActionResult SetSuspensions([FromBody] BotStatus request)
    {
        var denied = CheckAdmin();
        if (denied != null) return denied;
        if (!_suspensionState.Available) return NotFound();
        _suspensionState.Enabled = request.Enabled;
        return Ok(new BotStatus { Enabled = _suspensionState.Enabled });
    }

    [HttpGet("clock")]
    public IActionResult GetClock()
    {
        var denied = CheckAdmin();
        if (denied != null) return denied;
        return Ok(new BotStatus { Enabled = _clockState.Enabled });
    }

    [HttpPost("clock")]
    public IActionResult SetClock([FromBody] BotStatus request)
    {
        var denied = CheckAdmin();
        if (denied != null) return denied;
        _clockState.Enabled = request.Enabled;
        return Ok(new BotStatus { Enabled = _clockState.Enabled });
    }

    // Coup d'envoi immédiat d'un match qui n'a pas commencé
    [HttpPost("events/{id}/kickoff")]
    public IActionResult Kickoff(int id)
    {
        var denied = CheckAdmin();
        if (denied != null) return denied;

        if (!_marketDal.TryKickoff(id))
            return BadRequest("Ce match a déjà commencé (ou n'existe pas)");
        return Ok();
    }

    // Remet la base dans l'état du seed (comptes, marchés, ordres effacés)
    [HttpPost("reset")]
    public IActionResult Reset()
    {
        var denied = CheckAdmin();
        if (denied != null) return denied;

        _resetService.Reset();
        return Ok();
    }

    // TODO(refacto) : contrôle d'autorisation copié-collé dans les contrôleurs
    private IActionResult? CheckAdmin()
    {
        if (!int.TryParse(Request.Headers["X-User-Id"], out var userId)) return Unauthorized();
        var user = _userDal.GetById(userId);
        if (user == null || !user.IsAdmin) return StatusCode(403, "Réservé aux administrateurs");
        return null;
    }
}
