using System.Collections.Concurrent;
using System.Net.WebSockets;
using System.Security.Claims;
using System.Text;
using System.Text.Json;
using GroCartAPI.Database;
using GroCartAPI.Models.Constants;
using Microsoft.EntityFrameworkCore;

namespace GroCartAPI.Service
{
    public class OrderRealtimeEvent
    {
        public string Type { get; set; } = "order.status";
        public int OrderId { get; set; }
        public string OrderNumber { get; set; } = string.Empty;
        public int Status { get; set; }
        public string StatusText { get; set; } = string.Empty;
        public string? StoreName { get; set; }
        public string? RiderName { get; set; }
        public string? RiderPhone { get; set; }
        public string Title { get; set; } = "Order Update";
        public string Message { get; set; } = string.Empty;
    }

    public interface IOrderRealtimeService
    {
        Task HandleWebSocketAsync(HttpContext context);
        Task NotifyOrderChangedAsync(
            int orderId,
            OrderStatus status,
            string? customerUserId,
            Guid? sellerId,
            string? riderUserId,
            string? storeName,
            string? riderName,
            string? riderPhone,
            string? customerMessage,
            string? sellerMessage,
            string? riderMessage,
            bool broadcastToRidersPool = false);
    }

    public class OrderRealtimeService : IOrderRealtimeService
    {
        private sealed record ClientConnection(
            string ConnectionId,
            WebSocket Socket,
            string UserId,
            Guid? SellerId,
            bool IsRider,
            bool IsAdmin,
            SemaphoreSlim SendLock);

        private readonly ConcurrentDictionary<string, ClientConnection> _clients = new();
        private readonly IServiceScopeFactory _scopeFactory;
        private readonly JsonSerializerOptions _jsonOptions = new() { PropertyNamingPolicy = JsonNamingPolicy.CamelCase };

        public OrderRealtimeService(IServiceScopeFactory scopeFactory)
        {
            _scopeFactory = scopeFactory;
        }

        public async Task HandleWebSocketAsync(HttpContext context)
        {
            if (!context.WebSockets.IsWebSocketRequest)
            {
                context.Response.StatusCode = StatusCodes.Status400BadRequest;
                return;
            }

            string? userId = context.User.FindFirstValue(ClaimTypes.NameIdentifier);
            if (string.IsNullOrWhiteSpace(userId))
            {
                context.Response.StatusCode = StatusCodes.Status401Unauthorized;
                return;
            }

            bool isRider = context.User.IsInRole("Rider");
            bool isAdmin = context.User.IsInRole("Admin");
            Guid? sellerId = null;

            using (var scope = _scopeFactory.CreateScope())
            {
                var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
                var seller = await db.Sellers.AsNoTracking().FirstOrDefaultAsync(s => s.UserId == userId);
                if (seller != null) sellerId = seller.Id;
            }

            using var socket = await context.WebSockets.AcceptWebSocketAsync();
            string connId = Guid.NewGuid().ToString("N");
            var client = new ClientConnection(connId, socket, userId, sellerId, isRider, isAdmin, new SemaphoreSlim(1, 1));
            _clients[connId] = client;

            try
            {
                var buffer = new byte[1024];
                while (socket.State == WebSocketState.Open && !context.RequestAborted.IsCancellationRequested)
                {
                    var result = await socket.ReceiveAsync(new ArraySegment<byte>(buffer), context.RequestAborted);
                    if (result.MessageType == WebSocketMessageType.Close)
                    {
                        break;
                    }
                }
            }
            catch
            {
                // Ignore abrupt disconnects cleanly
            }
            finally
            {
                _clients.TryRemove(connId, out _);
                client.SendLock.Dispose();
                if (socket.State == WebSocketState.Open)
                {
                    try { await socket.CloseAsync(WebSocketCloseStatus.NormalClosure, "Closed", CancellationToken.None); }
                    catch { }
                }
            }
        }

        public async Task NotifyOrderChangedAsync(
            int orderId,
            OrderStatus status,
            string? customerUserId,
            Guid? sellerId,
            string? riderUserId,
            string? storeName,
            string? riderName,
            string? riderPhone,
            string? customerMessage,
            string? sellerMessage,
            string? riderMessage,
            bool broadcastToRidersPool = false)
        {
            if (_clients.IsEmpty) return;

            string orderNum = $"GC-{orderId.ToString().PadLeft(5, '0')}";
            var sendTasks = new List<Task>();

            foreach (var kv in _clients)
            {
                var client = kv.Value;
                if (client.Socket.State != WebSocketState.Open)
                {
                    _clients.TryRemove(kv.Key, out _);
                    continue;
                }

                string? messageForClient = null;
                if (!string.IsNullOrWhiteSpace(customerUserId) && client.UserId == customerUserId && !string.IsNullOrWhiteSpace(customerMessage))
                {
                    messageForClient = customerMessage;
                }
                else if (sellerId.HasValue && client.SellerId == sellerId && !string.IsNullOrWhiteSpace(sellerMessage))
                {
                    messageForClient = sellerMessage;
                }
                else if (!string.IsNullOrWhiteSpace(riderUserId) && client.UserId == riderUserId && !string.IsNullOrWhiteSpace(riderMessage))
                {
                    messageForClient = riderMessage;
                }
                else if (broadcastToRidersPool && client.IsRider && !string.IsNullOrWhiteSpace(riderMessage))
                {
                    messageForClient = riderMessage;
                }

                if (messageForClient == null) continue;

                var payload = new OrderRealtimeEvent
                {
                    Type = "order.status",
                    OrderId = orderId,
                    OrderNumber = orderNum,
                    Status = (int)status,
                    StatusText = status.ToString(),
                    StoreName = storeName,
                    RiderName = riderName,
                    RiderPhone = riderPhone,
                    Title = $"Order {orderNum}",
                    Message = messageForClient
                };

                byte[] bytes = Encoding.UTF8.GetBytes(JsonSerializer.Serialize(payload, _jsonOptions));
                sendTasks.Add(SendSafeAsync(kv.Key, client, bytes));
            }

            if (sendTasks.Count > 0)
            {
                await Task.WhenAll(sendTasks);
            }
        }

        private async Task SendSafeAsync(string connId, ClientConnection client, byte[] bytes)
        {
            try
            {
                await client.SendLock.WaitAsync();
                try
                {
                    if (client.Socket.State == WebSocketState.Open)
                    {
                        await client.Socket.SendAsync(new ArraySegment<byte>(bytes), WebSocketMessageType.Text, true, CancellationToken.None);
                    }
                }
                finally
                {
                    client.SendLock.Release();
                }
            }
            catch
            {
                _clients.TryRemove(connId, out _);
            }
        }
    }
}
