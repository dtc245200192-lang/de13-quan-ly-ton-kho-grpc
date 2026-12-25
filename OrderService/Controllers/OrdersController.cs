using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.SignalR;
using OrderService.Data;
using OrderService.Hubs;
using OrderService.Models;
using OrderService.Services;

namespace OrderService.Controllers;

[ApiController]
[Route("orders")]
public class OrdersController : ControllerBase
{
    private readonly OrderDbContext _db;
    private readonly IHubContext<OrderHub> _hubContext;
    private readonly RabbitMqProducer _rabbitMqProducer;

    public OrdersController(
        OrderDbContext db,
        IHubContext<OrderHub> hubContext,
        RabbitMqProducer rabbitMqProducer)
    {
        _db = db;
        _hubContext = hubContext;
        _rabbitMqProducer = rabbitMqProducer;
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
            Message = "Đơn hàng đã được đẩy vào hàng đợi RabbitMQ, đang chờ xử lý..."
        };

        _db.Orders.Add(order);
        await _db.SaveChangesAsync();

        await _hubContext.Clients.All.SendAsync("OrderUpdated", order);

        // Gửi message bất đồng bộ sang RabbitMQ
        await _rabbitMqProducer.PublishOrderAsync(new
        {
            OrderId = order.Id,
            ProductId = order.ProductId,
            Quantity = order.Quantity
        });

        return AcceptedAtAction(nameof(GetOrderById), new { id = order.Id }, order);
    }

    [HttpGet("{id:int}")]
    public async Task<IActionResult> GetOrderById(int id)
    {
        var order = await _db.Orders.FindAsync(id);
        return order == null ? NotFound() : Ok(order);
    }
}