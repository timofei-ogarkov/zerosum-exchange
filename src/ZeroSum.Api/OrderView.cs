using ZeroSum.Engine;
namespace ZeroSum.Api;

public record OrderView(long OrderId, Side Side, OrderType Type, decimal? Price, decimal Quantity, decimal Remaining, DateTimeOffset CreatedAt)
{
    public static OrderView From(Order order)
    {
        return new OrderView(order.Id, order.OrderSide, order.Type, order.Price, order.Quantity, order.RemainingQuantity, order.Timestamp);
    }
}
