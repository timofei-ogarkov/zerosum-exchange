namespace ZeroSum.Engine;

public class SortedDictionaryOrderBook : IOrderBook
{
    private readonly SortedDictionary<decimal, LinkedList<Order>> _bids = new();
    private readonly SortedDictionary<decimal, LinkedList<Order>> _asks = new();
    private readonly Dictionary<long, LinkedListNode<Order>> _orders = new();
    public const decimal TickSize = 0.01m;

    public List<Trade> Add(Order order)
    {
        if (_orders.ContainsKey(order.Id))
        {
            throw new ArgumentException("Order id already exists", nameof(order));
        }
        if (order.Quantity <= 0)
        {
            throw new ArgumentException("Quantity must be positive", nameof(order));
        }

        bool isMarket = order.Type == OrderType.Market;
        if (!isMarket && order.Price is null)
        {
            throw new ArgumentException("Limit orders must have a price", nameof(order));
        }

        decimal price = order.Price ?? 0m;
        if (!isMarket && price <= 0)
        {
            throw new ArgumentException("Price must be positive", nameof(order));
        }
        if (!isMarket && price % TickSize != 0)
        {
            throw new ArgumentException("Price must be a multiple of the tick size", nameof(order));
        }

        var trades = new List<Trade>();
        bool isBuy = order.OrderSide == Side.Buy;
        var opposite = isBuy ? _asks : _bids;

        while (order.RemainingQuantity > 0)
        {
            decimal? best = isBuy ? BestAsk() : BestBid();
            if (best is null)
            {
                break;
            }

            decimal bestPrice = best.Value;
            bool crosses = isMarket || (isBuy ? bestPrice <= price : bestPrice >= price);
            if (!crosses)
            {
                break;
            }

            var queue = opposite[bestPrice];
            var resting = queue.First!.Value;
            decimal quantity = Math.Min(order.RemainingQuantity, resting.RemainingQuantity);
            order.Fill(quantity);
            resting.Fill(quantity);

            var trade = isBuy
                ? new Trade(order.Id, resting.Id, bestPrice, quantity)
                : new Trade(resting.Id, order.Id, bestPrice, quantity);
            trades.Add(trade);

            if (resting.IsFilled)
            {
                queue.RemoveFirst();
                _orders.Remove(resting.Id);
            }

            if (queue.Count == 0)
            {
                opposite.Remove(bestPrice);
            }
        }

        if (order.RemainingQuantity > 0 && !isMarket)
        {
            var own = isBuy ? _bids : _asks;
            if (!own.ContainsKey(price))
            {
                own.Add(price, new LinkedList<Order>());
            }
            var node = own[price].AddLast(order);
            _orders.Add(order.Id, node);
        }

        return trades;
    }

    public decimal? BestBid()
    {
        if (_bids.Count == 0)
        {
            return null;
        }
        return _bids.Keys.Last();
    }

    public decimal? BestAsk()
    {
        if (_asks.Count == 0)
        {
            return null;
        }
        return _asks.Keys.First();
    }

    public decimal QuantityAt(Side side, decimal price)
    {
        var shelf = side == Side.Buy ? _bids : _asks;
        if (!shelf.ContainsKey(price))
        {
            return 0m;
        }
        decimal total = 0m;
        foreach (var order in shelf[price])
        {
            total += order.RemainingQuantity;
        }
        return total;
    }

    public bool Cancel(long orderId)
    {
        if (!_orders.ContainsKey(orderId))
        {
            return false;
        }
        var node = _orders[orderId];
        var order = node.Value;
        var shelf = order.OrderSide == Side.Buy ? _bids : _asks;

        decimal price = order.Price!.Value;

        var level = shelf[price];

        level.Remove(node);

        if (level.Count == 0)
        {
            shelf.Remove(price);
        }
        _orders.Remove(orderId);
        return true;
    }

    public IReadOnlyList<PriceLevel> Levels(Side side, int depth)
    {
        var shelf = side == Side.Buy ? _bids.Reverse() : _asks;
        var result = new List<PriceLevel>();
        foreach (var level in shelf.Take(depth))
        {
            decimal total = 0m;
            foreach (var order in level.Value)
            {
                total += order.RemainingQuantity;
            }
            result.Add(new PriceLevel(level.Key, total));
        }
        return result;
    }
}
