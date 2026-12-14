using ZeroSum.Engine;
namespace ZeroSum.Api;

public record BookView(IReadOnlyList<PriceLevel> Bids, IReadOnlyList<PriceLevel> Asks)
{
    public const int Depth = 10;

    public static BookView From(IOrderBook book)
    {
        return new BookView(book.Levels(Side.Buy, Depth), book.Levels(Side.Sell, Depth));
    }
}
