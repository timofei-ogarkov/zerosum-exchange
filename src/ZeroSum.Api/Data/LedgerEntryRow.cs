using ZeroSum.Engine;

namespace ZeroSum.Api.Data;

public class LedgerEntryRow
{
    public long Id { get; set; }
    public required string TraderId { get; set; }
    public Asset Asset { get; set; }
    public Bucket Bucket { get; set; }
    public decimal Amount { get; set; }
    public required string Reason { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
}
