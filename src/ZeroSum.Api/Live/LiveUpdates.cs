using System.Threading.Channels;
using Microsoft.AspNetCore.SignalR;

namespace ZeroSum.Api.Live;

public class LiveUpdates
{
    private readonly IHubContext<MarketHub> _hub;
    private readonly ILogger<LiveUpdates> _logger;
    private readonly Channel<Func<IHubContext<MarketHub>, Task>> _queue =
        Channel.CreateUnbounded<Func<IHubContext<MarketHub>, Task>>(new UnboundedChannelOptions { SingleReader = true });

    public LiveUpdates(IHubContext<MarketHub> hub, ILogger<LiveUpdates> logger)
    {
        _hub = hub;
        _logger = logger;
        Task.Run(SendQueuedAsync);
    }

    public void ToAll(string method, object payload)
    {
        _queue.Writer.TryWrite(hub => hub.Clients.All.SendAsync(method, payload));
    }

    public void ToUser(string userName, string method, object payload)
    {
        _queue.Writer.TryWrite(hub => hub.Clients.User(userName).SendAsync(method, payload));
    }

    private async Task SendQueuedAsync()
    {
        await foreach (var send in _queue.Reader.ReadAllAsync())
        {
            try
            {
                await send(_hub);
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Could not send a live update");
            }
        }
    }
}
