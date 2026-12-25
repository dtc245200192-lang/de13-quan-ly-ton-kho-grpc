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

        await channel.QueueDeclareAsync("order_created_queue", durable: true, exclusive: false, autoDelete: false, arguments: null, cancellationToken: stoppingToken);

        // Khai báo Fanout Exchange cho mô hình Pub-Sub (Bài 7)
        await channel.ExchangeDeclareAsync("order_events", type: ExchangeType.Fanout, durable: true, cancellationToken: stoppingToken);

        var consumer = new AsyncEventingBasicConsumer(channel);
        consumer.ReceivedAsync += async (_, ea) =>
        {
            var json = Encoding.UTF8.GetString(ea.Body.ToArray());
            var msg = JsonSerializer.Deserialize<OrderMessage>(json);

            if (msg != null)
            {
                using var scope = _scopeFactory.CreateScope();
                var db = scope.ServiceProvider.GetRequiredService<InventoryDbContext>();
                var product = await db.Products.FindAsync(new object[] { msg.ProductId }, stoppingToken);

                string status;
                string message;

                if (product != null && product.Quantity >= msg.Quantity)
                {
                    product.Quantity -= msg.Quantity;
                    await db.SaveChangesAsync(stoppingToken);
                    status = "ACCEPTED";
                    message = $"Đã giữ {msg.Quantity} '{product.Name}'. Tồn kho còn lại: {product.Quantity}.";
                    _logger.LogInformation("[Pub-Sub] Đơn #{OrderId}: {Message}", msg.OrderId, message);
                }
                else
                {
                    status = "REJECTED";
                    message = product == null
                        ? $"Không tìm thấy sản phẩm #{msg.ProductId}."
                        : $"Không đủ hàng! Tồn kho hiện tại của '{product.Name}' chỉ còn {product.Quantity}.";
                    _logger.LogWarning("[Pub-Sub] Đơn #{OrderId}: {Message}", msg.OrderId, message);
                }

                // Publish sự kiện kết quả tới tất cả subscribers (Pub-Sub)
                var resultJson = JsonSerializer.Serialize(new { OrderId = msg.OrderId, Status = status, Message = message });
                var resultBody = Encoding.UTF8.GetBytes(resultJson);
                await channel.BasicPublishAsync(exchange: "order_events", routingKey: string.Empty, body: resultBody, cancellationToken: stoppingToken);
            }

            await channel.BasicAckAsync(ea.DeliveryTag, multiple: false, cancellationToken: stoppingToken);
        };

        await channel.BasicConsumeAsync("order_created_queue", autoAck: false, consumer: consumer, cancellationToken: stoppingToken);
        _logger.LogInformation("OrderConsumerWorker đã khởi động (Queue: order_created_queue | Exchange: order_events)...");

        await Task.Delay(Timeout.Infinite, stoppingToken);
    }
}