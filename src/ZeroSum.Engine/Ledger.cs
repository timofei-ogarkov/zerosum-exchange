namespace ZeroSum.Engine;

public class Ledger
{
    private readonly Dictionary<string, Account> _accounts = new();
    public Account Open(string traderId)
    {
        if (_accounts.ContainsKey(traderId))
        {
            throw new InvalidOperationException("Account already exists");
        }
        var account = new Account(traderId);
        _accounts[traderId] = account;
        return account;
    }
    public Account Get(string traderId)
    {
        return _accounts[traderId];
    }
    public decimal Total(Asset asset)
    {
        decimal total = 0m;
        foreach (var account in _accounts.Values)
        {
            total += account.Available(asset) + account.Reserved(asset);
        }
        return total;
    }

}