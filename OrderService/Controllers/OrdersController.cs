using InventoryService.Grpc;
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
    private readonly InventoryGrpc.InventoryGrpcClient _inventoryClient;

    public OrdersController(
        OrderDbContext db,
        IHubContext<OrderHub> hubContext,
        InventoryGrpc.InventoryGrpcClient inventoryClient)
    {
        _db = db;
        _hubContext = hubContext;
        _inventoryClient = inventoryClient;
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
            Message = "Đang kiểm tra tồn kho..."
        };

        _db.Orders.Add(order);
        await _db.SaveChangesAsync();

        try
        {
            // Gọi gRPC sang InventoryService
            var grpcResponse = await _inventoryClient.CheckAndReserveAsync(new ReserveRequest
            {
                ProductId = request.ProductId,
                Quantity = request.Quantity
            });

            order.Status = grpcResponse.Success ? "ACCEPTED" : "REJECTED";
            order.Message = grpcResponse.Message;
        }
        catch (Exception ex)
        {
            order.Status = "REJECTED";
            order.Message = $"Lỗi kết nối InventoryService: {ex.Message}";
        }

        await _db.SaveChangesAsync();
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