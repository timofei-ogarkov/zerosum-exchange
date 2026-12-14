using System.Numerics;
namespace ZeroSum.Engine;

public class BitmapOrderBook : IOrderBook
{
    public const decimal LowPrice = 0.00m;
    public const int GridSize = 262144;

    private readonly Dictionary<int, LinkedList<Order>> _bidLevels = new();
    private readonly ulong[] _bidWords = new ulong[4096];
    private readonly ulong[] _bidSummaries = new ulong[64];
    private ulong _bidTop;

    private readonly Dictionary<int, LinkedList<Order>> _askLevels = new();
    private readonly ulong[] _askWords = new ulong[4096];
    private readonly ulong[] _askSummaries = new ulong[64];
    private ulong _askTop;

    private readonly Dictionary<long, LinkedListNode<Order>> _orders = new();

    private static int ToPosition(decimal price) => (int)((price - LowPrice) / SortedDictionaryOrderBook.TickSize);
    private static decimal ToPrice(int position) => LowPrice + position * SortedDictionaryOrderBook.TickSize;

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
        if (!isMarket && price % SortedDictionaryOrderBook.TickSize != 0)
        {
            throw new ArgumentException("Price must be a multiple of the tick size", nameof(order));
        }
        int position = ToPosition(price);
        if (!isMarket && (position < 0 || position >= GridSize))
        {
            throw new ArgumentException("Price is outside the book's price grid", nameof(order));
        }
        bool isBuy = order.OrderSide == Side.Buy;
        var trades = new List<Trade>();
        var oppositeLevels = isBuy ? _askLevels : _bidLevels;
        var oppositeSide = isBuy ? Side.Sell : Side.Buy;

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

            var level = oppositeLevels[ToPosition(bestPrice)];
            var resting = level.First!.Value;
            decimal quantity = Math.Min(order.RemainingQuantity, resting.RemainingQuantity);
            order.Fill(quantity);
            resting.Fill(quantity);

            var trade = isBuy
                ? new Trade(order.Id, resting.Id, bestPrice, quantity)
                : new Trade(resting.Id, order.Id, bestPrice, quantity);
            trades.Add(trade);

            if (resting.IsFilled)
            {
                level.RemoveFirst();
                _orders.Remove(resting.Id);
            }

            if (level.Count == 0)
            {
                oppositeLevels.Remove(ToPosition(bestPrice));
                ClearBit(oppositeSide, ToPosition(bestPrice));
            }
        }
        if (order.RemainingQuantity > 0 && !isMarket)
        {
            var levels = isBuy ? _bidLevels : _askLevels;
            if (!levels.ContainsKey(position))
            {
                levels.Add(position, new LinkedList<Order>());
                SetBit(order.OrderSide, position);
            }
            var node = levels[position].AddLast(order);
            _orders.Add(order.Id, node);
        }

        return trades;
    }

    public decimal? BestBid()
    {
        if (_bidTop == 0)
        {
            return null;
        }
        int summaryIndex = 63 - BitOperations.LeadingZeroCount(_bidTop);
        int summaryBit = 63 - BitOperations.LeadingZeroCount(_bidSummaries[summaryIndex]);
        int wordIndex = summaryIndex * 64 + summaryBit;
        int bitIndex = 63 - BitOperations.LeadingZeroCount(_bidWords[wordIndex]);
        int position = wordIndex * 64 + bitIndex;
        return ToPrice(position);
    }

    public decimal? BestAsk()
    {
        if (_askTop == 0)
        {
            return null;
        }
        int summaryIndex = BitOperations.TrailingZeroCount(_askTop);
        int summaryBit = BitOperations.TrailingZeroCount(_askSummaries[summaryIndex]);
        int wordIndex = summaryIndex * 64 + summaryBit;
        int bitIndex = BitOperations.TrailingZeroCount(_askWords[wordIndex]);
        int position = wordIndex * 64 + bitIndex;
        return ToPrice(position);
    }

    public decimal QuantityAt(Side side, decimal price)
    {
        int position = ToPosition(price);
        bool isBuy = side == Side.Buy;
        var levels = isBuy ? _bidLevels : _askLevels;
        if (!levels.ContainsKey(position))
        {
            return 0m;
        }
        decimal total = 0m;
        foreach (var order in levels[position])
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
        bool isBuy = order.OrderSide == Side.Buy;
        var levels = isBuy ? _bidLevels : _askLevels;
        int position = ToPosition(order.Price!.Value);
        var level = levels[position];

        level.Remove(node);
        if (level.Count == 0)
        {
            levels.Remove(position);
            ClearBit(order.OrderSide, position);
        }
        _orders.Remove(orderId);
        return true;
    }

    public IReadOnlyList<PriceLevel> Levels(Side side, int depth)
    {
        bool isBuy = side == Side.Buy;
        var levels = isBuy ? _bidLevels : _askLevels;
        var positions = isBuy ? levels.Keys.OrderDescending() : levels.Keys.Order();
        var result = new List<PriceLevel>();
        foreach (var position in positions.Take(depth))
        {
            decimal total = 0m;
            foreach (var order in levels[position])
            {
                total += order.RemainingQuantity;
            }
            result.Add(new PriceLevel(ToPrice(position), total));
        }
        return result;
    }

    private void SetBit(Side side, int position)
    {
        int wordIndex = position / 64;
        int bitIndex = position % 64;
        int summaryIndex = wordIndex / 64;
        int summaryBit = wordIndex % 64;
        var words = side == Side.Buy ? _bidWords : _askWords;
        var summaries = side == Side.Buy ? _bidSummaries : _askSummaries;
        words[wordIndex] |= 1UL << bitIndex;
        summaries[summaryIndex] |= 1UL << summaryBit;
        if (side == Side.Buy)
        {
            _bidTop |= 1UL << summaryIndex;
        }
        else
        {
            _askTop |= 1UL << summaryIndex;
        }
    }

    private void ClearBit(Side side, int position)
    {
        int wordIndex = position / 64;
        int bitIndex = position % 64;
        int summaryIndex = wordIndex / 64;
        int summaryBit = wordIndex % 64;
        var words = side == Side.Buy ? _bidWords : _askWords;
        var summaries = side == Side.Buy ? _bidSummaries : _askSummaries;
        words[wordIndex] &= ~(1UL << bitIndex);
        if (words[wordIndex] == 0)
        {
            summaries[summaryIndex] &= ~(1UL << summaryBit);
            if (summaries[summaryIndex] == 0)
            {
                if (side == Side.Buy)
                {
                    _bidTop &= ~(1UL << summaryIndex);
                }
                else
                {
                    _askTop &= ~(1UL << summaryIndex);
                }
            }
        }
    }

}