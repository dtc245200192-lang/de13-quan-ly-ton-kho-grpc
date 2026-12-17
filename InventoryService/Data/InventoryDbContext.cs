using InventoryService.Models;
using Microsoft.EntityFrameworkCore;

namespace InventoryService.Data;

public class InventoryDbContext : DbContext
{
    public InventoryDbContext(DbContextOptions<InventoryDbContext> options) : base(options) { }
    public DbSet<Product> Products => Set<Product>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<Product>().HasData(
            new Product { Id = 1, Name = "Laptop Dell XPS", Quantity = 10 },
            new Product { Id = 2, Name = "Chuột không dây Logitech", Quantity = 25 },
            new Product { Id = 3, Name = "Bàn phím cơ Keychron", Quantity = 5 }
        );
    }
}