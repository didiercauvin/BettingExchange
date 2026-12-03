using BettingExchange.Api.Models;
using BettingExchange.Api.Services;
using Microsoft.AspNetCore.Mvc;

namespace BettingExchange.Api.Controllers;

[ApiController]
[Route("api")]
public class CashOutController : ControllerBase
{
    private readonly CashOutService _cashOutService;

    public CashOutController(CashOutService cashOutService)
    {
        _cashOutService = cashOutService;
    }

    // Possibilités de sortie pour chaque sélection d'un marché
    [HttpGet("markets/{marketId}/cashout")]
    public IActionResult GetOptions(int marketId)
    {
        if (!int.TryParse(Request.Headers["X-User-Id"], out var userId)) return Unauthorized();
        return Ok(_cashOutService.GetOptions(userId, marketId));
    }

    // Bouton « Cash Out » du marché : sort de toutes les sélections où le joueur a une position
    [HttpPost("markets/{marketId}/cashout")]
    public IActionResult CashOutMarket(int marketId)
    {
        if (!int.TryParse(Request.Headers["X-User-Id"], out var userId)) return Unauthorized();
        try
        {
            return Ok(_cashOutService.CashOutMarket(userId, marketId));
        }
        catch (BusinessException ex)
        {
            return BadRequest(ex.Message);
        }
    }

    [HttpPost("orders/cashout")]
    public IActionResult CashOut([FromBody] CashOutRequest request)
    {
        if (!int.TryParse(Request.Headers["X-User-Id"], out var userId)) return Unauthorized();
        try
        {
            return Ok(_cashOutService.CashOut(userId, request));
        }
        catch (BusinessException ex)
        {
            return BadRequest(ex.Message);
        }
    }
}
