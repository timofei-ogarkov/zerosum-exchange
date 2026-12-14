using ZeroSum.Api.Data;
using ZeroSum.Engine;
namespace ZeroSum.Api;

public record OrderView(long OrderId, Side Side, OrderType Type, decimal? Price, decimal Quantity, decimal Remaining, OrderStatus Status, DateTimeOffset CreatedAt)
{
    public static OrderView From(Order order)
    {
        return From(order, OrderStatus.Open);
    }

    public static OrderView From(Order order, OrderStatus status)
    {
        return new OrderView(order.Id, order.OrderSide, order.Type, order.Price, order.Quantity, order.RemainingQuantity, status, order.Timestamp);
    }
}
