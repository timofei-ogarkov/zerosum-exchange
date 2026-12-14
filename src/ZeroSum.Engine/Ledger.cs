namespace ZeroSum.Engine;

public class Ledger
{
    public const string BankId = "bank";
    private readonly Dictionary<string, Account> _accounts = new();
    private readonly List<LedgerEntry> _pendingEntries = new();

    public Ledger()
    {
        _accounts[BankId] = new Account(BankId, _pendingEntries, canGoNegative: true);
    }
    public IReadOnlyList<LedgerEntry> PendingEntries => _pendingEntries;
    public IEnumerable<Account> Accounts => _accounts.Values;
    public Account Open(string traderId)
    {
        if (_accounts.ContainsKey(traderId))
        {
            throw new InvalidOperationException("Account already exists");
        }
        var account = new Account(traderId, _pendingEntries);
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
    public void Fund(string traderId, Asset asset, decimal amount)
    {
        var account = Get(traderId);
        Get(BankId).Withdraw(asset, amount, "fund");
        account.Deposit(asset, amount, "fund");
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
        buyer.SpendReserved(Asset.Usd, cost, "trade");
        seller.Deposit(Asset.Usd, cost, "trade");
        seller.SpendReserved(Asset.Gold, trade.Quantity, "trade");
        buyer.Deposit(Asset.Gold, trade.Quantity, "trade");
    }
    public List<LedgerEntry> TakeEntries()
    {
        var entries = _pendingEntries.ToList();
        _pendingEntries.Clear();
        return entries;
    }
}
