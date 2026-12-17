using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.SignalR;
using OrderService.Data;
using OrderService.Hubs;
using OrderService.Models;

namespace OrderService.Controllers;

[ApiController]
[Route("orders")]
public class OrdersController : ControllerBase
{
    private readonly OrderDbContext _db;
    private readonly IHubContext<OrderHub> _hubContext;

    public OrdersController(OrderDbContext db, IHubContext<OrderHub> hubContext)
    {
        _db = db;
        _hubContext = hubContext;
    }

    public record CreateOrderRequest(int ProductId, int Quantity);

    [HttpPost]
    public async Task<IActionResult> CreateOrder([FromBody] CreateOrderRequest request)
    {
        var order = new Order
        {
            ProductId = request.ProductId,
            Quantity = request.Quantity,
            Status = "PENDING",
            Message = "Đã tạo đơn hàng (chưa kết nối InventoryService qua gRPC)."
        };

        _db.Orders.Add(order);
        await _db.SaveChangesAsync();

        // Gửi thông báo real-time qua SignalR
        await _hubContext.Clients.All.SendAsync("OrderUpdated", order);

        return CreatedAtAction(nameof(GetOrderById), new { id = order.Id }, order);
    }

    [HttpGet("{id:int}")]
    public async Task<IActionResult> GetOrderById(int id)
    {
        var order = await _db.Orders.FindAsync(id);
        return order == null ? NotFound() : Ok(order);
    }
}