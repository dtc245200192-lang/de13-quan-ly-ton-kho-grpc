using System.Text;
using System.Text.Json;
using InventoryService.Data;
using RabbitMQ.Client;
using RabbitMQ.Client.Events;

namespace InventoryService.Services;

public class OrderConsumerWorker : BackgroundService
{
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly ILogger<OrderConsumerWorker> _logger;

    public OrderConsumerWorker(IServiceScopeFactory scopeFactory, ILogger<OrderConsumerWorker> logger)
    {
        _scopeFactory = scopeFactory;
        _logger = logger;
    }

    private record OrderMessage(int OrderId, int ProductId, int Quantity);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var factory = new ConnectionFactory { HostName = "localhost" };
        var connection = await factory.CreateConnectionAsync(stoppingToken);
        var channel = await connection.CreateChannelAsync(cancellationToken: stoppingToken);

        await channel.QueueDeclareAsync(
            queue: "order_created_queue",
            durable: true,
            exclusive: false,
            autoDelete: false,
            arguments: null,
            cancellationToken: stoppingToken);

        var consumer = new AsyncEventingBasicConsumer(channel);
        consumer.ReceivedAsync += async (_, ea) =>
        {
            var body = ea.Body.ToArray();
            var json = Encoding.UTF8.GetString(body);
            var msg = JsonSerializer.Deserialize<OrderMessage>(json);

            if (msg != null)
            {
                using var scope = _scopeFactory.CreateScope();
                var db = scope.ServiceProvider.GetRequiredService<InventoryDbContext>();
                var product = await db.Products.FindAsync(new object[] { msg.ProductId }, stoppingToken);

                if (product != null && product.Quantity >= msg.Quantity)
                {
                    product.Quantity -= msg.Quantity;
                    await db.SaveChangesAsync(stoppingToken);
                    _logger.LogInformation("[RabbitMQ] Đơn #{OrderId}: Đã trừ {Qty} '{Name}'. Tồn kho còn lại: {Left}",
                        msg.OrderId, msg.Quantity, product.Name, product.Quantity);
                }
                else
                {
                    _logger.LogWarning("[RabbitMQ] Đơn #{OrderId}: Không đủ hàng hoặc không tìm thấy sản phẩm #{ProductId}",
                        msg.OrderId, msg.ProductId);
                }
            }

            await channel.BasicAckAsync(ea.DeliveryTag, multiple: false, cancellationToken: stoppingToken);
        };

        await channel.BasicConsumeAsync(
            queue: "order_created_queue",
            autoAck: false,
            consumer: consumer,
            cancellationToken: stoppingToken);

        _logger.LogInformation("OrderConsumerWorker đã khởi động và đang lắng nghe hàng đợi 'order_created_queue'...");

        await Task.Delay(Timeout.Infinite, stoppingToken);
    }
}