using ZeroSum.Engine;

namespace ZeroSum.Api.Data;

public enum OrderStatus
{
    Open,
    Filled,
    Cancelled
}

public class OrderRow
{
    public long Id { get; set; }
    public required string TraderId { get; set; }
    public Side Side { get; set; }
    public OrderType Type { get; set; }
    public decimal? Price { get; set; }
    public decimal Quantity { get; set; }
    public decimal Filled { get; set; }
    public OrderStatus Status { get; set; }
    public DateTimeOffset CreatedAt { get; set; }

    public static OrderRow From(Order order, OrderStatus status)
    {
        return new OrderRow
        {
            Id = order.Id,
            TraderId = order.TraderId,
            Side = order.OrderSide,
            Type = order.Type,
            Price = order.Price,
            Quantity = order.Quantity,
            Filled = order.FilledQuantity,
            Status = status,
            CreatedAt = order.Timestamp
        };
    }
}
