using Microsoft.AspNetCore.SignalR;

namespace ZeroSum.Api.Live;

public record ChatMessage(long Id, string From, string? To, string Text, DateTimeOffset Time);

public class ChatStore
{
    public const int MaxLength = 500;
    public const int GlobalKept = 100;
    public const int DirectKept = 1000;

    private readonly object _lock = new();
    private readonly List<ChatMessage> _global = new();
    private readonly List<ChatMessage> _direct = new();
    private long _nextId = 1;

    public ChatMessage AddGlobal(string from, string text)
    {
        lock (_lock)
        {
            var message = new ChatMessage(_nextId++, from, null, text, MicrosecondClock.UtcNow());
            Append(_global, message, GlobalKept);
            return message;
        }
    }

    public ChatMessage AddDirect(string from, string to, string text)
    {
        lock (_lock)
        {
            var message = new ChatMessage(_nextId++, from, to, text, MicrosecondClock.UtcNow());
            Append(_direct, message, DirectKept);
            return message;
        }
    }

    public IReadOnlyList<ChatMessage> Global()
    {
        lock (_lock)
        {
            return _global.ToList();
        }
    }

    public IReadOnlyList<ChatMessage> DirectFor(string userName)
    {
        lock (_lock)
        {
            return _direct.Where(m => m.From == userName || m.To == userName).ToList();
        }
    }

    public static string Clean(string? text)
    {
        var trimmed = text?.Trim() ?? "";
        if (trimmed.Length == 0)
        {
            throw new HubException("Message is empty");
        }
        if (trimmed.Length > MaxLength)
        {
            throw new HubException($"Message is longer than {MaxLength} characters");
        }
        return trimmed;
    }

    private static void Append(List<ChatMessage> list, ChatMessage message, int kept)
    {
        list.Add(message);
        if (list.Count > kept)
        {
            list.RemoveAt(0);
        }
    }
}
