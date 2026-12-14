using System.Collections.Concurrent;

namespace ZeroSum.Api.Auth;

public class DeletedUsers
{
    private readonly ConcurrentDictionary<string, bool> _names = new();

    public void Add(string userName)
    {
        _names[userName] = true;
    }

    public bool Contains(string userName)
    {
        return _names.ContainsKey(userName);
    }
}
