using BettingExchange.Api.Models;
using BettingExchange.Api.Services;
using Microsoft.AspNetCore.Mvc;

namespace BettingExchange.Api.Controllers;

[ApiController]
[Route("api/orders")]
public class OrdersController : ControllerBase
{
    private readonly OrderService _orderService;

    public OrdersController(OrderService orderService)
    {
        _orderService = orderService;
    }

    [HttpGet]
    public IActionResult GetMine([FromQuery] int? marketId)
    {
        if (!int.TryParse(Request.Headers["X-User-Id"], out var userId)) return Unauthorized();
        return Ok(_orderService.GetMyOrders(userId, marketId));
    }

    [HttpPost]
    public IActionResult Place([FromBody] PlaceOrderRequest request)
    {
        if (!int.TryParse(Request.Headers["X-User-Id"], out var userId)) return Unauthorized();
        try
        {
            var order = _orderService.PlaceOrder(userId, request);
            return Ok(order);
        }
        catch (BusinessException ex)
        {
            return BadRequest(ex.Message);
        }
    }

    [HttpDelete("{id}")]
    public IActionResult Cancel(long id)
    {
        if (!int.TryParse(Request.Headers["X-User-Id"], out var userId)) return Unauthorized();
        try
        {
            return Ok(_orderService.CancelOrder(userId, id));
        }
        catch (BusinessException ex)
        {
            return BadRequest(ex.Message);
        }
    }
}
