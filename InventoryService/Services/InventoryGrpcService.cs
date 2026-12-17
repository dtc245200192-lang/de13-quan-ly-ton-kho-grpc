using Grpc.Core;
using InventoryService.Data;
using InventoryService.Grpc;
using Microsoft.EntityFrameworkCore;

namespace InventoryService.Services;

public class InventoryGrpcService : InventoryGrpc.InventoryGrpcBase
{
    private readonly InventoryDbContext _db;

    public InventoryGrpcService(InventoryDbContext db) => _db = db;

    public override async Task<ProductListResponse> GetProducts(EmptyRequest request, ServerCallContext context)
    {
        var products = await _db.Products.ToListAsync();
        var response = new ProductListResponse();
        foreach (var p in products)
        {
            response.Products.Add(new ProductItem
            {
                Id = p.Id,
                Name = p.Name,
                Quantity = p.Quantity
            });
        }
        return response;
    }

    public override async Task<ReserveResponse> CheckAndReserve(ReserveRequest request, ServerCallContext context)
    {
        var product = await _db.Products.FindAsync(request.ProductId);
        if (product == null)
        {
            return new ReserveResponse
            {
                Success = false,
                Message = $"Không tìm thấy sản phẩm có ID = {request.ProductId}.",
                RemainingStock = 0
            };
        }

        if (product.Quantity < request.Quantity)
        {
            return new ReserveResponse
            {
                Success = false,
                Message = $"Không đủ hàng! Tồn kho hiện tại của '{product.Name}' chỉ còn {product.Quantity}.",
                RemainingStock = product.Quantity
            };
        }

        product.Quantity -= request.Quantity;
        await _db.SaveChangesAsync();

        return new ReserveResponse
        {
            Success = true,
            Message = $"Đã giữ {request.Quantity} '{product.Name}'. Tồn kho còn lại: {product.Quantity}.",
            RemainingStock = product.Quantity
        };
    }
}