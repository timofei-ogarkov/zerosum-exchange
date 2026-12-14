using ZeroSum.Engine;
using System.Text.Json.Serialization;
using ZeroSum.Api;

var builder = WebApplication.CreateBuilder(args);
builder.Services.ConfigureHttpJsonOptions(options => options.SerializerOptions.Converters.Add(new JsonStringEnumConverter()));
var app = builder.Build();
var processor = new OrderBookProcessor(new BitmapOrderBook());
var ledger = new Ledger();
var orders = new Dictionary<long, Order>();
long nextId = 1;

app.MapGet("/book", async () => await processor.ExecuteAsync(book => new {bestBid = book.BestBid(), bestAsk = book.BestAsk()}));
app.MapPost("/orders", async (OrderRequest request) =>
{
    try
    {
        var result = await processor.ExecuteAsync(book =>
        {
            if (!ledger.Contains(request.TraderId))
            {
                var newAccount = ledger.Open(request.TraderId);
                newAccount.Deposit(Asset.Usd, 10000m);
                newAccount.Deposit(Asset.Gold, 10m);
            }
            var order = new Order
            {
                Id = nextId++,
                TraderId = request.TraderId,
                OrderSide = request.Side,
                Type = request.Type,
                Price = request.Price,
                Quantity = request.Quantity,
                Timestamp = DateTimeOffset.UtcNow
            };
            if (order.Type == OrderType.Market && order.OrderSide == Side.Buy)
            {
                throw new ArgumentException("Market buy is not supported yet");
            }
            if (order.Type == OrderType.Limit && order.Price is null)
            {
                throw new ArgumentException("Limit orders must have a price");
            }
            var asset = order.OrderSide == Side.Buy ? Asset.Usd : Asset.Gold;
            var amount = order.OrderSide == Side.Buy ? order.Price!.Value * order.Quantity : order.Quantity;
            var account = ledger.Get(request.TraderId);
            account.Reserve(asset, amount);
            orders[order.Id] = order;
            List<Trade> trades;
            try
            {
                trades = book.Add(order);
            }
            catch (ArgumentException)
            {
                account.Release(asset, amount);
                orders.Remove(order.Id);
                throw;
            }
            foreach (var trade in trades)
            {
                var buy = orders[trade.BuyOrderId];
                var sell = orders[trade.SellOrderId];
                ledger.Settle(buy.TraderId, sell.TraderId, trade);
                if (buy.Price!.Value > trade.Price)
                {
                    ledger.Get(buy.TraderId).Release(Asset.Usd, (buy.Price.Value - trade.Price) * trade.Quantity);
                }
                if (buy.IsFilled)
                {
                    orders.Remove(buy.Id);
                }
                if (sell.IsFilled)
                {
                    orders.Remove(sell.Id);
                }
            }
            if (order.Type == OrderType.Market && order.RemainingQuantity > 0)
            {
                account.Release(Asset.Gold, order.RemainingQuantity);
                orders.Remove(order.Id);
            }
            return new { orderId = order.Id, trades };
        });
        return Results.Ok(result);
    }
    catch (ArgumentException ex)
    {
        return Results.BadRequest(new { error = ex.Message });
    }
    catch (InvalidOperationException ex)
    {
        return Results.BadRequest(new { error = ex.Message });
    }
});

app.MapDelete("/orders/{id}", async (long id) =>
{
    var cancelled = await processor.ExecuteAsync(book =>
    {
        if (!orders.TryGetValue(id, out var order))
        {
            return false;
        }
        if (!book.Cancel(id))
        {
            return false;
        }
        var account = ledger.Get(order.TraderId);
        if (order.OrderSide == Side.Buy)
        {
            account.Release(Asset.Usd, order.Price!.Value * order.RemainingQuantity);
        }
        else
        {
            account.Release(Asset.Gold, order.RemainingQuantity);
        }
        orders.Remove(id);
        return true;
    });
    if (cancelled)
    {
        return Results.Ok();
    }
    return Results.NotFound();
});

app.MapGet("/accounts/{traderId}", async (string traderId) =>
{
    return await processor.ExecuteAsync(book =>
    {
        if (!ledger.Contains(traderId))
        {
            return Results.NotFound();
        }
        var account = ledger.Get(traderId);
        return Results.Ok(new
        {
            usdAvailable = account.Available(Asset.Usd),
            usdReserved = account.Reserved(Asset.Usd),
            goldAvailable = account.Available(Asset.Gold),
            goldReserved = account.Reserved(Asset.Gold)
        });
    });
});
app.Run();
public partial class Program
{
}
