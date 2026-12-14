namespace ZeroSum.Engine;

public enum Bucket
{
    Available,
    Reserved
}

public record LedgerEntry(string TraderId, Asset Asset, Bucket Bucket, decimal Amount, string Reason);
