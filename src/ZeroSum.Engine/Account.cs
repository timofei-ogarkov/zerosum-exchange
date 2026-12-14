namespace ZeroSum.Engine;

public enum Asset
{
    Usd,
    Gold
}
public class Account
{
    public string Id { get; }
    public bool CanGoNegative { get; }
    private readonly Dictionary<Asset, decimal> _available = new();
    private readonly Dictionary<Asset, decimal> _reserved = new();
    private readonly List<LedgerEntry>? _journal;
    public Account(string id) : this(id, null)
    {
    }
    public Account(string id, List<LedgerEntry>? journal, bool canGoNegative = false)
    {
        Id = id;
        _journal = journal;
        CanGoNegative = canGoNegative;
    }
    public decimal Available(Asset asset)
    {
        return _available.GetValueOrDefault(asset);
    }
    public decimal Reserved(Asset asset)
    {
        return _reserved.GetValueOrDefault(asset);
    }
    public void Deposit(Asset asset, decimal amount, string reason = "deposit")
    {
        RequirePositive(amount);
        _available[asset] = Available(asset) + amount;
        Record(asset, Bucket.Available, amount, reason);
    }
    public void Withdraw(Asset asset, decimal amount, string reason = "withdraw")
    {
        RequirePositive(amount);
        if (!CanGoNegative && amount > Available(asset))
        {
            throw new InvalidOperationException("Insufficient funds");
        }
        _available[asset] = Available(asset) - amount;
        Record(asset, Bucket.Available, -amount, reason);
    }
    public void Reserve(Asset asset, decimal amount)
    {
        RequirePositive(amount);
        if (amount > Available(asset))
        {
            throw new InvalidOperationException("Insufficient funds");
        }
        _available[asset] = Available(asset) - amount;
        _reserved[asset] = Reserved(asset) + amount;
        Record(asset, Bucket.Available, -amount, "reserve");
        Record(asset, Bucket.Reserved, amount, "reserve");
    }
    public void Release(Asset asset, decimal amount)
    {
        RequirePositive(amount);
        if (amount > Reserved(asset))
        {
            throw new InvalidOperationException("Not enough reserved");
        }
        _reserved[asset] = Reserved(asset) - amount;
        _available[asset] = Available(asset) + amount;
        Record(asset, Bucket.Reserved, -amount, "release");
        Record(asset, Bucket.Available, amount, "release");
    }
    public void SpendReserved(Asset asset, decimal amount, string reason = "spend")
    {
        RequirePositive(amount);
        if (amount > Reserved(asset))
        {
            throw new InvalidOperationException("Not enough reserved");
        }
        _reserved[asset] = Reserved(asset) - amount;
        Record(asset, Bucket.Reserved, -amount, reason);
    }
    public void Restore(Asset asset, decimal available, decimal reserved)
    {
        _available[asset] = available;
        _reserved[asset] = reserved;
    }
    private static void RequirePositive(decimal amount)
    {
        if (amount <= 0)
        {
            throw new ArgumentException("Amount must be positive");
        }
    }
    private void Record(Asset asset, Bucket bucket, decimal amount, string reason)
    {
        _journal?.Add(new LedgerEntry(Id, asset, bucket, amount, reason));
    }
}
