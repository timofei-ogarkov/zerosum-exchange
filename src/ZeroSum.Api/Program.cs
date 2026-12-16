using System.Security.Claims;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using ZeroSum.Api;
using ZeroSum.Api.Auth;
using ZeroSum.Api.Data;
using ZeroSum.Api.Live;
using ZeroSum.Engine;

var builder = WebApplication.CreateBuilder(args);
builder.Services.ConfigureHttpJsonOptions(options =>
{
    options.SerializerOptions.Converters.Add(new JsonStringEnumConverter());
    options.SerializerOptions.Converters.Add(new DecimalJsonConverter());
});
builder.Services.AddAuthentication(CookieAuthenticationDefaults.AuthenticationScheme).AddCookie(options =>
{
    options.Cookie.Name = "zerosum.auth";
    options.Events.OnRedirectToLogin = context =>
    {
        context.Response.StatusCode = StatusCodes.Status401Unauthorized;
        return Task.CompletedTask;
    };
    options.Events.OnRedirectToAccessDenied = context =>
    {
        context.Response.StatusCode = StatusCodes.Status403Forbidden;
        return Task.CompletedTask;
    };
    options.Events.OnValidatePrincipal = context =>
    {
        var userName = context.Principal?.Identity?.Name;
        if (userName is not null && context.HttpContext.RequestServices.GetRequiredService<DeletedUsers>().Contains(userName))
        {
            context.RejectPrincipal();
        }
        return Task.CompletedTask;
    };
});
builder.Services.AddSingleton<DeletedUsers>();
builder.Services.AddAuthorization();
builder.Services.AddSignalR().AddJsonProtocol(options =>
{
    options.PayloadSerializerOptions.Converters.Add(new JsonStringEnumConverter());
    options.PayloadSerializerOptions.Converters.Add(new DecimalJsonConverter());
});
builder.Services.AddSingleton<LiveUpdates>();
builder.Services.AddSingleton<ChatStore>();
builder.Services.AddSingleton<Presence>();
builder.Services.AddDbContextFactory<ExchangeDbContext>((services, options) =>
    options.UseNpgsql(services.GetRequiredService<IConfiguration>().GetConnectionString("Exchange")));
var app = builder.Build();
app.UseDefaultFiles();
app.UseStaticFiles();
app.UseAuthentication();
app.UseAuthorization();

var dbFactory = app.Services.GetRequiredService<IDbContextFactory<ExchangeDbContext>>();
using (var db = dbFactory.CreateDbContext())
{
    db.Database.Migrate();
}

app.MapHub<MarketHub>("/hubs/market");

var live = app.Services.GetRequiredService<LiveUpdates>();
var deletedUsers = app.Services.GetRequiredService<DeletedUsers>();
var processor = new OrderBookProcessor(new BitmapOrderBook());
var ledger = new Ledger();
var orders = new Dictionary<long, Order>();
var candles = new CandleBuilder();
var hasher = new PasswordHasher<User>();
var userNamePattern = new Regex("^[A-Za-z0-9]{3,20}$");
long nextId = 1;

app.MapPost("/auth/register", async (RegisterRequest request, HttpContext http) =>
{
    if (request.UserName is null || !userNamePattern.IsMatch(request.UserName))
    {
        return Results.BadRequest(new { error = "User name must be 3 to 20 letters or digits" });
    }
    if (request.Email is null || !request.Email.Contains('@'))
    {
        return Results.BadRequest(new { error = "Email is not valid" });
    }
    if (request.Password is null || request.Password.Length < 8)
    {
        return Results.BadRequest(new { error = "Password must be at least 8 characters" });
    }
    var user = new User { UserName = request.UserName, Email = request.Email.Trim().ToLowerInvariant() };
    user.PasswordHash = hasher.HashPassword(user, request.Password);
    string? error = await RunAsync<string?>((book, db) =>
    {
        var lowerName = user.UserName.ToLowerInvariant();
        if (lowerName == Ledger.BankId || db.Users.Any(u => u.UserName.ToLower() == lowerName))
        {
            return "User name is taken";
        }
        if (db.Users.Any(u => u.Email == user.Email))
        {
            return "Email is already registered";
        }
        db.Users.Add(user);
        ledger.Open(user.UserName);
        ledger.Fund(user.UserName, Asset.Usd, StartUsd);
        ledger.Fund(user.UserName, Asset.Gold, StartGold);
        return null;
    });
    if (error is not null)
    {
        return Results.Conflict(new { error });
    }
    await http.SignInAsync(CreatePrincipal(user.UserName));
    return Results.Created("/me", new { userName = user.UserName });
});

app.MapPost("/auth/login", async (LoginRequest request) =>
{
    var user = await FindUserAsync(request.UserName);
    if (user is null || user.PasswordHash is null || request.Password is null
        || hasher.VerifyHashedPassword(user, user.PasswordHash, request.Password) == PasswordVerificationResult.Failed)
    {
        return Results.Json(new { error = "Wrong user name or password" }, statusCode: StatusCodes.Status401Unauthorized);
    }
    return Results.SignIn(CreatePrincipal(user.UserName));
});

app.MapPost("/auth/logout", () => Results.SignOut());

Task<T> RunAsync<T>(Func<IOrderBook, ExchangeDbContext, T> work)
{
    return processor.ExecuteAsync(book =>
    {
        using var db = dbFactory.CreateDbContext();
        try
        {
            var result = work(book, db);
            SaveEntries(db);
            db.SaveChanges();
            return result;
        }
        catch
        {
            if (ledger.PendingEntries.Count > 0)
            {
                using var journal = dbFactory.CreateDbContext();
                SaveEntries(journal);
                journal.SaveChanges();
            }
            throw;
        }
    });
}

void SaveEntries(ExchangeDbContext db)
{
    var now = DateTimeOffset.UtcNow;
    foreach (var entry in ledger.TakeEntries())
    {
        db.LedgerEntries.Add(new LedgerEntryRow
        {
            TraderId = entry.TraderId,
            Asset = entry.Asset,
            Bucket = entry.Bucket,
            Amount = entry.Amount,
            Reason = entry.Reason,
            CreatedAt = now
        });
    }
}

async Task<User?> FindUserAsync(string? nameOrEmail)
{
    if (string.IsNullOrWhiteSpace(nameOrEmail))
    {
        return null;
    }
    await using var db = await dbFactory.CreateDbContextAsync();
    var key = nameOrEmail.Trim().ToLowerInvariant();
    if (key.Contains('@'))
    {
        return await db.Users.FirstOrDefaultAsync(u => u.Email == key && !u.IsDeleted);
    }
    return await db.Users.FirstOrDefaultAsync(u => u.UserName.ToLower() == key && !u.IsDeleted);
}

app.MapGet("/book", async () => await processor.ExecuteAsync(BookView.From));
app.MapGet("/candles", async (int? minutes) =>
{
    var count = Math.Clamp(minutes ?? 60, 1, CandleBuilder.MaxCandles);
    return await processor.ExecuteAsync(book => candles.Last(count));
});

app.MapGet("/trades", async (int? limit) =>
{
    var count = Math.Clamp(limit ?? 50, 1, 200);
    await using var db = await dbFactory.CreateDbContextAsync();
    var rows = await db.Trades.OrderByDescending(t => t.Id).Take(count).ToListAsync();
    // The order that arrived later took liquidity, so its side is the side of the trade.
    return rows.Select(t => new TradeView(t.Price, t.Quantity, t.BuyOrderId > t.SellOrderId ? Side.Buy : Side.Sell, t.ExecutedAt)).ToList();
});

app.MapGet("/ledger/check", async () =>
{
    await using var db = await dbFactory.CreateDbContextAsync();
    var sums = await db.LedgerEntries
        .GroupBy(e => e.Asset)
        .Select(g => new { Asset = g.Key, Amount = g.Sum(e => e.Amount) })
        .ToListAsync();
    var usd = sums.Where(s => s.Asset == Asset.Usd).Sum(s => s.Amount);
    var gold = sums.Where(s => s.Asset == Asset.Gold).Sum(s => s.Amount);
    return new { usd, gold, balanced = usd == 0 && gold == 0, checkedAt = DateTimeOffset.UtcNow };
});

app.MapGet("/leaderboard", async () =>
{
    await using var db = await dbFactory.CreateDbContextAsync();
    var price = await db.Trades.OrderByDescending(t => t.Id).Select(t => (decimal?)t.Price).FirstOrDefaultAsync();
    var deleted = await db.Users.Where(u => u.IsDeleted).Select(u => u.UserName).ToListAsync();
    var sums = await db.LedgerEntries
        .Where(e => e.TraderId != Ledger.BankId)
        .GroupBy(e => new { e.TraderId, e.Asset })
        .Select(g => new { g.Key.TraderId, g.Key.Asset, Amount = g.Sum(e => e.Amount) })
        .ToListAsync();
    var goldPrice = price ?? 0m;
    var entries = sums
        .Where(s => !deleted.Contains(s.TraderId))
        .GroupBy(s => s.TraderId)
        .Select(g =>
        {
            var usd = g.Where(s => s.Asset == Asset.Usd).Sum(s => s.Amount);
            var gold = g.Where(s => s.Asset == Asset.Gold).Sum(s => s.Amount);
            var value = usd + gold * goldPrice;
            return new { UserName = g.Key, Value = value, Profit = value - (StartUsd + StartGold * goldPrice) };
        })
        .OrderByDescending(e => e.Value)
        .ThenBy(e => e.UserName)
        .Select((e, i) => new { rank = i + 1, userName = e.UserName, value = e.Value, profit = e.Profit })
        .ToList();
    return new { price, entries };
});

app.MapGet("/presence", (Presence presence) => presence.Snapshot());

app.MapGet("/chat/global", (ChatStore chat) => chat.Global());

app.MapGet("/chat/direct", (ChatStore chat, ClaimsPrincipal user) => chat.DirectFor(user.Identity!.Name!)).RequireAuthorization();

app.MapPost("/orders", async (OrderRequest request, ClaimsPrincipal user) =>
{
    var traderId = user.Identity!.Name!;
    try
    {
        var result = await RunAsync((book, db) =>
        {
            var order = new Order
            {
                Id = nextId++,
                TraderId = traderId,
                OrderSide = request.Side,
                Type = request.Type,
                Price = request.Price,
                Quantity = request.Quantity,
                Timestamp = MicrosecondClock.UtcNow()
            };
            if (order.Type == OrderType.Market && order.OrderSide == Side.Buy)
            {
                throw new ArgumentException("Market buy is not supported yet");
            }
            if (order.Type == OrderType.Limit && order.Price is null)
            {
                throw new ArgumentException("Limit orders must have a price");
            }
            if (order.Quantity % QuantityStep != 0)
            {
                throw new ArgumentException($"Quantity must be a multiple of {QuantityStep}");
            }
            var asset = order.OrderSide == Side.Buy ? Asset.Usd : Asset.Gold;
            var amount = order.OrderSide == Side.Buy ? order.Price!.Value * order.Quantity : order.Quantity;
            var account = ledger.Get(traderId);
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
            var touched = new Dictionary<long, Order>();
            foreach (var trade in trades)
            {
                var buy = orders[trade.BuyOrderId];
                var sell = orders[trade.SellOrderId];
                touched[buy.Id] = buy;
                touched[sell.Id] = sell;
                ledger.Settle(buy.TraderId, sell.TraderId, trade);
                db.Trades.Add(new TradeRow
                {
                    BuyOrderId = buy.Id,
                    SellOrderId = sell.Id,
                    BuyerId = buy.TraderId,
                    SellerId = sell.TraderId,
                    Price = trade.Price,
                    Quantity = trade.Quantity,
                    ExecutedAt = order.Timestamp
                });
                candles.Add(trade.Price, trade.Quantity, order.Timestamp);
                live.ToAll("TradeExecuted", new TradeView(trade.Price, trade.Quantity, order.OrderSide, order.Timestamp));
                if (buy.Price!.Value > trade.Price)
                {
                    ledger.Get(buy.TraderId).Release(Asset.Usd, (buy.Price.Value - trade.Price) * trade.Quantity);
                }
            }
            foreach (var filled in touched.Values.Where(o => o.IsFilled))
            {
                orders.Remove(filled.Id);
            }
            var status = order.IsFilled ? OrderStatus.Filled : OrderStatus.Open;
            if (order.Type == OrderType.Market && order.RemainingQuantity > 0)
            {
                account.Release(Asset.Gold, order.RemainingQuantity);
                orders.Remove(order.Id);
                status = OrderStatus.Cancelled;
            }
            db.Orders.Add(OrderRow.From(order, status));
            touched.Remove(order.Id);
            foreach (var resting in touched.Values)
            {
                SaveOrderState(db, resting, resting.IsFilled ? OrderStatus.Filled : OrderStatus.Open);
            }
            live.ToAll("BookUpdated", BookView.From(book));
            live.ToUser(traderId, "OrderChanged", OrderView.From(order, status));
            foreach (var resting in touched.Values)
            {
                live.ToUser(resting.TraderId, "OrderChanged", OrderView.From(resting, resting.IsFilled ? OrderStatus.Filled : OrderStatus.Open));
            }
            foreach (var changed in touched.Values.Select(o => o.TraderId).Append(traderId).Distinct())
            {
                live.ToUser(changed, "BalanceChanged", BalanceView.From(ledger.Get(changed)));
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
}).RequireAuthorization();

app.MapDelete("/orders/{id}", async (long id, ClaimsPrincipal user) =>
{
    var traderId = user.Identity!.Name!;
    var outcome = await RunAsync((book, db) =>
    {
        if (!orders.TryGetValue(id, out var order))
        {
            return CancelOutcome.NotFound;
        }
        if (order.TraderId != traderId)
        {
            return CancelOutcome.Forbidden;
        }
        if (!CancelOrder(book, db, order))
        {
            return CancelOutcome.NotFound;
        }
        live.ToAll("BookUpdated", BookView.From(book));
        live.ToUser(traderId, "OrderChanged", OrderView.From(order, OrderStatus.Cancelled));
        live.ToUser(traderId, "BalanceChanged", BalanceView.From(ledger.Get(traderId)));
        return CancelOutcome.Cancelled;
    });
    return outcome switch
    {
        CancelOutcome.Cancelled => Results.Ok(),
        CancelOutcome.Forbidden => Results.Forbid(),
        _ => Results.NotFound()
    };
}).RequireAuthorization();

bool CancelOrder(IOrderBook book, ExchangeDbContext db, Order order)
{
    if (!book.Cancel(order.Id))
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
    orders.Remove(order.Id);
    SaveOrderState(db, order, OrderStatus.Cancelled);
    return true;
}

void SaveOrderState(ExchangeDbContext db, Order order, OrderStatus status)
{
    var row = new OrderRow { Id = order.Id, TraderId = order.TraderId };
    db.Orders.Attach(row);
    row.Filled = order.FilledQuantity;
    row.Status = status;
    db.Entry(row).Property(r => r.Filled).IsModified = true;
    db.Entry(row).Property(r => r.Status).IsModified = true;
}

app.MapGet("/orders/mine", async (ClaimsPrincipal user) =>
{
    var traderId = user.Identity!.Name!;
    return await processor.ExecuteAsync(book => orders.Values
        .Where(o => o.TraderId == traderId)
        .OrderBy(o => o.Id)
        .Select(OrderView.From)
        .ToList());
}).RequireAuthorization();

app.MapGet("/me", async (ClaimsPrincipal user) =>
{
    var traderId = user.Identity!.Name!;
    return await processor.ExecuteAsync(book =>
    {
        var balance = BalanceView.From(ledger.Get(traderId));
        return new
        {
            userName = traderId,
            balance.UsdAvailable,
            balance.UsdReserved,
            balance.GoldAvailable,
            balance.GoldReserved
        };
    });
}).RequireAuthorization();

app.MapPost("/me/password", async (ChangePasswordRequest request, ClaimsPrincipal user) =>
{
    var userName = user.Identity!.Name!;
    if (request.NewPassword is null || request.NewPassword.Length < 8)
    {
        return Results.BadRequest(new { error = "Password must be at least 8 characters" });
    }
    await using var db = await dbFactory.CreateDbContextAsync();
    var account = await db.Users.FirstOrDefaultAsync(u => u.UserName == userName && !u.IsDeleted);
    if (account is null || account.PasswordHash is null || request.OldPassword is null
        || hasher.VerifyHashedPassword(account, account.PasswordHash, request.OldPassword) == PasswordVerificationResult.Failed)
    {
        return Results.Json(new { error = "Current password is wrong" }, statusCode: StatusCodes.Status401Unauthorized);
    }
    account.PasswordHash = hasher.HashPassword(account, request.NewPassword);
    await db.SaveChangesAsync();
    return Results.Ok();
}).RequireAuthorization();

app.MapDelete("/me", async (ClaimsPrincipal user) =>
{
    var userName = user.Identity!.Name!;
    await RunAsync((book, db) =>
    {
        foreach (var order in orders.Values.Where(o => o.TraderId == userName).ToList())
        {
            CancelOrder(book, db, order);
        }
        live.ToAll("BookUpdated", BookView.From(book));
        var account = db.Users.Single(u => u.UserName == userName);
        account.IsDeleted = true;
        account.Email = null;
        account.PasswordHash = null;
        return true;
    });
    deletedUsers.Add(userName);
    return Results.SignOut();
}).RequireAuthorization();

await processor.ExecuteAsync(book =>
{
    using var db = dbFactory.CreateDbContext();
    var balances = db.LedgerEntries
        .GroupBy(e => new { e.TraderId, e.Asset, e.Bucket })
        .Select(g => new { g.Key.TraderId, g.Key.Asset, g.Key.Bucket, Amount = g.Sum(e => e.Amount) })
        .ToList();
    foreach (var balance in balances.GroupBy(b => (b.TraderId, b.Asset)))
    {
        var (traderId, asset) = balance.Key;
        var account = ledger.Contains(traderId) ? ledger.Get(traderId) : ledger.Open(traderId);
        var available = balance.Where(b => b.Bucket == Bucket.Available).Sum(b => b.Amount);
        var reserved = balance.Where(b => b.Bucket == Bucket.Reserved).Sum(b => b.Amount);
        account.Restore(asset, available, reserved);
    }
    foreach (var row in db.Orders.Where(o => o.Status == OrderStatus.Open).OrderBy(o => o.Id).ToList())
    {
        var order = new Order
        {
            Id = row.Id,
            TraderId = row.TraderId,
            OrderSide = row.Side,
            Type = row.Type,
            Price = row.Price,
            Quantity = row.Quantity,
            Timestamp = row.CreatedAt
        };
        if (row.Filled > 0)
        {
            order.Fill(row.Filled);
        }
        book.Add(order);
        orders[order.Id] = order;
    }
    nextId = (db.Orders.Max(o => (long?)o.Id) ?? 0) + 1;
    foreach (var userName in db.Users.Where(u => u.IsDeleted).Select(u => u.UserName).ToList())
    {
        deletedUsers.Add(userName);
    }
    foreach (var trade in db.Trades.OrderBy(t => t.Id).Select(t => new { t.Price, t.Quantity, t.ExecutedAt }).ToList())
    {
        candles.Add(trade.Price, trade.Quantity, trade.ExecutedAt);
    }
    return true;
});

app.Run();

static ClaimsPrincipal CreatePrincipal(string userName)
{
    var claims = new[] { new Claim(ClaimTypes.Name, userName), new Claim(ClaimTypes.NameIdentifier, userName) };
    return new ClaimsPrincipal(new ClaimsIdentity(claims, CookieAuthenticationDefaults.AuthenticationScheme));
}

public partial class Program
{
    public const decimal QuantityStep = 0.0001m;
    public const decimal StartUsd = 10_000m;
    public const decimal StartGold = 10m;
}

enum CancelOutcome
{
    Cancelled,
    NotFound,
    Forbidden
}
