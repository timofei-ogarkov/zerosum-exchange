namespace ZeroSum.Api.Data;

public class TradeRow
{
    public long Id { get; set; }
    public long BuyOrderId { get; set; }
    public long SellOrderId { get; set; }
    public required string BuyerId { get; set; }
    public required string SellerId { get; set; }
    public decimal Price { get; set; }
    public decimal Quantity { get; set; }
    public DateTimeOffset ExecutedAt { get; set; }
}
