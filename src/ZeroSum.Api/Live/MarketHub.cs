using Microsoft.AspNetCore.SignalR;
using Microsoft.EntityFrameworkCore;
using ZeroSum.Api.Data;

namespace ZeroSum.Api.Live;

public class MarketHub : Hub
{
    private readonly ChatStore _chat;
    private readonly Presence _presence;
    private readonly IDbContextFactory<ExchangeDbContext> _dbFactory;

    public MarketHub(ChatStore chat, Presence presence, IDbContextFactory<ExchangeDbContext> dbFactory)
    {
        _chat = chat;
        _presence = presence;
        _dbFactory = dbFactory;
    }

    public override async Task OnConnectedAsync()
    {
        _presence.Add(Context.ConnectionId, SignedInName());
        await Clients.All.SendAsync("PresenceChanged", _presence.Snapshot());
        await base.OnConnectedAsync();
    }

    public override async Task OnDisconnectedAsync(Exception? exception)
    {
        _presence.Remove(Context.ConnectionId);
        await Clients.All.SendAsync("PresenceChanged", _presence.Snapshot());
        await base.OnDisconnectedAsync(exception);
    }

    public async Task<ChatMessage> SendGlobal(string text)
    {
        var from = RequireName();
        var message = _chat.AddGlobal(from, ChatStore.Clean(text));
        await Clients.All.SendAsync("ChatMessage", message);
        return message;
    }

    public async Task<ChatMessage> SendDirect(string to, string text)
    {
        var from = RequireName();
        var clean = ChatStore.Clean(text);
        var key = (to ?? "").Trim().ToLowerInvariant();
        await using var db = await _dbFactory.CreateDbContextAsync();
        var recipient = await db.Users
            .Where(u => u.UserName.ToLower() == key && !u.IsDeleted)
            .Select(u => u.UserName)
            .FirstOrDefaultAsync();
        if (recipient is null)
        {
            throw new HubException("No such player");
        }
        if (recipient == from)
        {
            throw new HubException("You cannot message yourself");
        }
        var message = _chat.AddDirect(from, recipient, clean);
        await Clients.Users(new[] { from, recipient }).SendAsync("DirectMessage", message);
        return message;
    }

    private string? SignedInName()
    {
        return Context.User?.Identity?.IsAuthenticated == true ? Context.User.Identity.Name : null;
    }

    private string RequireName()
    {
        return SignedInName() ?? throw new HubException("Log in to chat");
    }
}
