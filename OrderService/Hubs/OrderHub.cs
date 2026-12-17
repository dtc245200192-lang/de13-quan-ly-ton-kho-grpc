using Microsoft.AspNetCore.SignalR;

namespace OrderService.Hubs;

public class OrderHub : Hub
{
    // Hub dùng để đẩy thông báo trạng thái đơn hàng theo thời gian thực tới client
}