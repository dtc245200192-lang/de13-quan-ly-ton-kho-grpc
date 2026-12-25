using InventoryService.Grpc;
using Microsoft.EntityFrameworkCore;
using OrderService.Data;
using OrderService.Hubs;
using OrderService.Services;

var builder = WebApplication.CreateBuilder(args);
builder.Services.AddHostedService<OrderResultConsumer>();
builder.Services.AddControllers();
builder.Services.AddSignalR();
builder.Services.AddDbContext<OrderDbContext>(options =>
    options.UseSqlite("Data Source=orders.db"));

// Kết nối gRPC Client tới InventoryService (cổng 5001)
builder.Services.AddGrpcClient<InventoryGrpc.InventoryGrpcClient>(options =>
{
    options.Address = new Uri("http://localhost:5001");
});
builder.Services.AddSingleton<RabbitMqProducer>();
builder.Services.AddCors(o => o.AddDefaultPolicy(p =>
    p.AllowAnyHeader()
     .AllowAnyMethod()
     .SetIsOriginAllowed(_ => true)
     .AllowCredentials()));
var app = builder.Build();

using (var scope = app.Services.CreateScope())
{
    var db = scope.ServiceProvider.GetRequiredService<OrderDbContext>();
    db.Database.EnsureCreated();
}

app.MapControllers();
app.UseCors();
app.MapHub<OrderHub>("/hubs/orders");

app.Run("http://localhost:5000");