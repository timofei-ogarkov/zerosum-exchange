using ZeroSum.Engine;
namespace ZeroSum.Api;
public record OrderRequest(string TraderId, Side Side, OrderType Type, decimal? Price, decimal Quantity);
