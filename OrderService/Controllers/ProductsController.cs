using Microsoft.AspNetCore.Mvc;

namespace OrderService.Controllers;

[ApiController]
[Route("products")]
public class ProductsController : ControllerBase
{
    [HttpGet]
    public IActionResult GetProducts()
    {
        // Dữ liệu mẫu tạm cho Bài 2 (sẽ thay bằng gọi gRPC ở Bài 5)
        var products = new[]
        {
            new { id = 1, name = "Laptop Dell XPS", quantity = 10 },
            new { id = 2, name = "Chuột không dây Logitech", quantity = 25 },
            new { id = 3, name = "Bàn phím cơ Keychron", quantity = 5 }
        };
        return Ok(products);
    }
}