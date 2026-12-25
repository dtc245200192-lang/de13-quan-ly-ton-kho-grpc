using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.SignalR;
using OrderService.Data;
using OrderService.Hubs;
using RabbitMQ.Client;
using RabbitMQ.Client.Events;

namespace OrderService.Services;

public class OrderResultConsumer : BackgroundService
{
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly ILogger<OrderResultConsumer> _logger;

    public OrderResultConsumer(IServiceScopeFactory scopeFactory, ILogger<OrderResultConsumer> logger)
    {
        _scopeFactory = scopeFactory;
        _logger = logger;
    }

    private record OrderResultEvent(int OrderId, string Status, string Message);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var factory = new ConnectionFactory { HostName = "localhost" };
        var connection = await factory.CreateConnectionAsync(stoppingToken);
        var channel = await connection.CreateChannelAsync(cancellationToken: stoppingToken);

        await channel.ExchangeDeclareAsync("order_events", type: ExchangeType.Fanout, durable: true, cancellationToken: stoppingToken);
        var queueDeclare = await channel.QueueDeclareAsync(cancellationToken: stoppingToken);
        await channel.QueueBindAsync(queue: queueDeclare.QueueName, exchange: "order_events", routingKey: string.Empty, cancellationToken: stoppingToken);

        var consumer = new AsyncEventingBasicConsumer(channel);
        consumer.ReceivedAsync += async (_, ea) =>
        {
            var json = Encoding.UTF8.GetString(ea.Body.ToArray());
            var evt = JsonSerializer.Deserialize<OrderResultEvent>(json);

            if (evt != null)
            {
                using var scope = _scopeFactory.CreateScope();
                var db = scope.ServiceProvider.GetRequiredService<OrderDbContext>();
                var hub = scope.ServiceProvider.GetRequiredService<IHubContext<OrderHub>>();

                var order = await db.Orders.FindAsync(new object[] { evt.OrderId }, stoppingToken);
                if (order != null)
                {
                    order.Status = evt.Status;
                    order.Message = evt.Message;
                    await db.SaveChangesAsync(stoppingToken);

                    // Phát sự kiện real-time tới tất cả Client đang kết nối SignalR
                    await hub.Clients.All.SendAsync("OrderUpdated", order, stoppingToken);
                    _logger.LogInformation("[SignalR Broadcast] Đã gửi cập nhật Đơn #{OrderId} -> {Status}", order.Id, order.Status);
                }
            }

            await Task.CompletedTask;
        };

        await channel.BasicConsumeAsync(queue: queueDeclare.QueueName, autoAck: true, consumer: consumer, cancellationToken: stoppingToken);
        _logger.LogInformation("OrderResultConsumer đã khởi động và đang subscribe 'order_events'...");

        await Task.Delay(Timeout.Infinite, stoppingToken);
    }
}