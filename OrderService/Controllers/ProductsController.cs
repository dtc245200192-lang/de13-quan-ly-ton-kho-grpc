using InventoryService.Grpc;
using Microsoft.AspNetCore.Mvc;

namespace OrderService.Controllers;

[ApiController]
[Route("products")]
public class ProductsController : ControllerBase
{
    private readonly InventoryGrpc.InventoryGrpcClient _inventoryClient;

    public ProductsController(InventoryGrpc.InventoryGrpcClient inventoryClient)
    {
        _inventoryClient = inventoryClient;
    }

    [HttpGet]
    public async Task<IActionResult> GetProducts()
    {
        var response = await _inventoryClient.GetProductsAsync(new EmptyRequest());
        return Ok(response.Products);
    }
}