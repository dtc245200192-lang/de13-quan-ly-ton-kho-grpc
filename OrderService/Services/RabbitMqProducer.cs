using System.Text;
using System.Text.Json;
using RabbitMQ.Client;

namespace OrderService.Services;

public class RabbitMqProducer
{
    private readonly ConnectionFactory _factory = new() { HostName = "localhost" };

    public async Task PublishOrderAsync(object orderMessage)
    {
        await using var connection = await _factory.CreateConnectionAsync();
        await using var channel = await connection.CreateChannelAsync();

        await channel.QueueDeclareAsync(
            queue: "order_created_queue",
            durable: true,
            exclusive: false,
            autoDelete: false,
            arguments: null);

        var json = JsonSerializer.Serialize(orderMessage);
        var body = Encoding.UTF8.GetBytes(json);

        await channel.BasicPublishAsync(
            exchange: string.Empty,
            routingKey: "order_created_queue",
            body: body);
    }
}