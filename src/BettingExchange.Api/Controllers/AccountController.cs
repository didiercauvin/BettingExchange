using BettingExchange.Api.Models;
using BettingExchange.Api.Services;
using Microsoft.AspNetCore.Mvc;

namespace BettingExchange.Api.Controllers;

[ApiController]
[Route("api/account")]
public class AccountController : ControllerBase
{
    private readonly AccountService _accountService;

    public AccountController(AccountService accountService)
    {
        _accountService = accountService;
    }

    [HttpGet]
    public IActionResult Get()
    {
        if (!int.TryParse(Request.Headers["X-User-Id"], out var userId)) return Unauthorized();
        var summary = _accountService.GetSummary(userId);
        if (summary == null) return NotFound();
        return Ok(summary);
    }

    [HttpPost("deposit")]
    public IActionResult Deposit([FromBody] DepositRequest request)
    {
        if (!int.TryParse(Request.Headers["X-User-Id"], out var userId)) return Unauthorized();
        try
        {
            return Ok(_accountService.Deposit(userId, request.Amount));
        }
        catch (BusinessException ex)
        {
            return BadRequest(ex.Message);
        }
    }

    [HttpGet("ledger")]
    public IActionResult GetLedger()
    {
        if (!int.TryParse(Request.Headers["X-User-Id"], out var userId)) return Unauthorized();
        return Ok(_accountService.GetLedger(userId));
    }
}
