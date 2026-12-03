using BettingExchange.Api.Models;
using BettingExchange.Api.Services;
using Microsoft.AspNetCore.Mvc;

namespace BettingExchange.Api.Controllers;

[ApiController]
[Route("api/markets")]
public class MarketsController : ControllerBase
{
    private readonly MarketService _marketService;

    public MarketsController(MarketService marketService)
    {
        _marketService = marketService;
    }

    [HttpGet]
    public List<MarketSummary> GetAll()
    {
        return _marketService.GetMarkets();
    }

    [HttpGet("{id}")]
    public IActionResult Get(int id)
    {
        var view = _marketService.GetMarketView(id);
        if (view == null) return NotFound();
        return Ok(view);
    }

    [HttpGet("{id}/position")]
    public IActionResult GetPosition(int id)
    {
        // TODO(refacto) : "authentification" par simple header, dupliquée dans chaque contrôleur
        if (!int.TryParse(Request.Headers["X-User-Id"], out var userId)) return Unauthorized();
        return Ok(_marketService.GetPosition(userId, id));
    }
}
