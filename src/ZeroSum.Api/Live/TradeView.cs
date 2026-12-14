using ZeroSum.Engine;

namespace ZeroSum.Api.Live;

public record TradeView(decimal Price, decimal Quantity, Side Side, DateTimeOffset Time);
