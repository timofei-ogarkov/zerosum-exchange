using ZeroSum.Engine;
using System.Text.Json.Serialization;
using ZeroSum.Api;

var builder = WebApplication.CreateBuilder(args);
builder.Services.ConfigureHttpJsonOptions(options => options.SerializerOptions.Converters.Add(new JsonStringEnumConverter()));
var app = builder.Build();
var processor = new OrderBookProcessor(new BitmapOrderBook());
var ledger = new Ledger();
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
                var account = ledger.Open(request.TraderId);
                account.Deposit(Asset.Usd, 10000m);
                account.Deposit(Asset.Gold, 10m);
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
            var trades = book.Add(order);
            return new { orderId = order.Id, trades };
        });
        return Results.Ok(result);
    }
    catch (ArgumentException ex)
    {
        return Results.BadRequest(new { error = ex.Message });
    }
});

app.MapDelete("/orders/{id}", async (long id) =>
{
    var cancelled = await processor.ExecuteAsync(book => book.Cancel(id));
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
