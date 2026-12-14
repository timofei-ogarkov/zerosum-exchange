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
    public bool Contains(string traderId)
    {
        return _accounts.ContainsKey(traderId);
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
    public void Settle(string buyerId, string sellerId, Trade trade)
    {
        var buyer = Get(buyerId);
        var seller = Get(sellerId);

        var cost = trade.Price * trade.Quantity;
        if (buyer.Reserved(Asset.Usd) < cost)
        {
            throw new InvalidOperationException("Buyer has not reserved enough");
        }
        if (seller.Reserved(Asset.Gold) < trade.Quantity)
        {
            throw new InvalidOperationException("Seller has not reserved enough");
        }
        buyer.SpendReserved(Asset.Usd, cost);
        buyer.Deposit(Asset.Gold, trade.Quantity);
        seller.SpendReserved(Asset.Gold, trade.Quantity);
        seller.Deposit(Asset.Usd, cost);
    }
}