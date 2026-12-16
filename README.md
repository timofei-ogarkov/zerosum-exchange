# ZeroSum Exchange

**A real-time trading exchange where money never appears or disappears, and the tests prove it.**

> Status: in development. Features below marked *planned* are not built yet.

ZeroSum Exchange is a simulated exchange with a real order-matching engine. People and bots trade a fictional asset (GOLD) for fictional money (USD). The order book and trades update live for everyone, and the total of all balances in the system stays the same after every single trade.

No real money, no crypto. It is a training ground and an engineering showcase.

- **Live demo:** *planned*
- **Stack:** C# / .NET 10, ASP.NET Core, SignalR, PostgreSQL, SvelteKit

![The trading screen: account panel, live price chart, order book and order form](docs/screenshots/trade.png)

| Intro | Portfolio | Chat |
|---|---|---|
| ![Intro screen with the live zero-sum check](docs/screenshots/intro.png) | ![Portfolio: total value, USD and GOLD, open orders](docs/screenshots/portfolio.png) | ![Global chat between players](docs/screenshots/chat.png) |

*Screenshots use demo players.*

## Run it on your computer

This part is for people who have never run a project like this. No programming knowledge is needed. The first time takes about 15 minutes, mostly downloads.

### 1. Install four programs

| Program | What it does here | Where to get it |
|---|---|---|
| Git | downloads the project | Mac: open Terminal and run `xcode-select --install`. Windows: [git-scm.com](https://git-scm.com/downloads) |
| .NET 10 SDK | runs the exchange server | [dotnet.microsoft.com/download/dotnet/10.0](https://dotnet.microsoft.com/download/dotnet/10.0), take the **SDK** for your system |
| Docker Desktop | runs the database | [docker.com/products/docker-desktop](https://www.docker.com/products/docker-desktop/). On a Mac, [OrbStack](https://orbstack.dev) works too |
| Node.js | builds the website | [nodejs.org](https://nodejs.org), the **LTS** version (20 or newer) |

Open a terminal: on a Mac press Cmd+Space, type *Terminal* and press Enter; on Windows open *PowerShell*. Check that everything is installed:

```
git --version
dotnet --version
docker --version
node --version
```

Each command should print a version number. The one from `dotnet` must start with `10`. If a command answers *command not found*, install that program again and open a new terminal window.

### 2. Download the project

```
git clone https://github.com/timofei-ogarkov/zerosum-exchange.git
cd zerosum-exchange
```

The project is now in a folder called `zerosum-exchange` in your home folder. Every command below runs from this folder.

### 3. Start Docker

Open Docker Desktop (or OrbStack) like any other app and wait until it says it is running. To check, run `docker ps`: it should print a table header, not an error.

### 4. Build the website

```
cd web
npm install
npm run build
cd ..
```

Do this once now, and again each time you download a new version of the project.

### 5. Start the exchange

```
docker compose up -d db
dotnet run --project src/ZeroSum.Api
```

The first command starts the database, the second starts the exchange. Wait for the line `Now listening on: http://localhost:5068`. Leave this window open: closing it stops the exchange.

### 6. Open the site

Open [http://localhost:5068](http://localhost:5068) in your browser, press **Enter the exchange**, then **Create account**. You get 10,000 USD and 10 GOLD of play money.

A trade needs two people, a buyer and a seller. To try it alone, open a private window (Cmd+Shift+N in Chrome, Cmd+Shift+P in Safari), create a second account there and sell GOLD from it; then buy it from the first window.

### Stop and start again

To stop, press Ctrl+C in the terminal window with the exchange, then run `docker compose stop db`. Your accounts and balances are kept.

To start again later: open Docker, open a terminal, run `cd zerosum-exchange`, then step 5.

To get the newest version: `git pull`, then steps 4 and 5.

### If something goes wrong

| What you see | What it means | What to do |
|---|---|---|
| `Cannot connect to the Docker daemon` | Docker is not running | Open Docker Desktop or OrbStack, wait a minute, try again |
| `address already in use` with `5068` | The exchange is already running in another window | Use that window, or close it and start again |
| The page at localhost:5068 is blank or *not found* | The website was not built | Do step 4, then refresh the page |
| *Offline* in the corner of the site | The exchange window was closed or stopped | Do step 5 again |
| `The current .NET SDK does not support targeting .NET 10.0` | An older .NET is installed | Install the .NET 10 SDK from step 1 |
| `User name is taken` | Someone already has that name | Pick another name |
| The site looks old after an update | The browser kept the old version | Refresh with Cmd+Shift+R (Ctrl+Shift+R on Windows) |

## Where it is now

- `Order`: an order with side, type, price and quantities. Filling more than the remaining quantity is rejected.
- `IOrderBook`: the contract every order book implements. All order book tests run against it, so another implementation can be swapped in and checked by the same tests.
- `SortedDictionaryOrderBook`: price levels stored in a sorted dictionary, each level a FIFO queue. Incoming limit orders are matched against the opposite side with price-time priority, can walk several price levels, and any unfilled remainder rests in the book. Market orders take the best available price level by level; whatever cannot be filled is dropped, because a market order never rests. Reports the best bid, the best ask and the total quantity at a price level (`QuantityAt`). A resting order can be cancelled by id (`Cancel`): each price level is a `LinkedList<Order>`, and the id index stores the list node, so a cancel is one dictionary lookup and one node removal, whatever the depth of the level.
- Input validation in `Add`: a duplicate order id, a non-positive quantity, a limit order without a price, a non-positive price or a price that is not on the 0.01 tick are all rejected before the book is touched.
- `Trade`: buyer order, seller order, price and quantity. Every `Add` returns the trades it produced.
- `BitmapOrderBook`: the same contract on a fixed price grid. A price becomes a cell index with one subtraction and one division (262,144 levels at a 0.01 tick, 0.00 to 2621.43; an order above the grid is rejected). Occupied levels live in a dictionary keyed by cell index. A three-level bitmap marks occupied cells: 4,096 `ulong` words, 64 summary words above them, one top word above those. The best bid or ask is three `TrailingZeroCount`/`LeadingZeroCount` calls, one per level, whatever the distance between occupied prices. Matching, market orders, `QuantityAt` and `Cancel` behave exactly as in the first book.
- One test suite, two books: `OrderBookTests` is abstract and only its `CreateBook()` differs between the two subclasses, so every order book test runs against both implementations. 83 engine tests with xUnit, all green: order fills, best prices, matching in both directions, multi-level matching, partial fills, first-in-first-out at the same price, quantity per level, cancellation, input validation, market orders, the grid boundary, best prices across far-apart summary words, price levels, the order book processor, accounts, the ledger and candles.
- Benchmark (BenchmarkDotNet, Apple M5, .NET 10, Release). Three scenarios. *Narrow* and *Wide*: 1,000 resting limit orders on 100 price levels per side, then 1,000 crossing orders that produce 1,000 trades; levels 0.01 apart inside one summary word, or 5.00 apart across about 25 summary words. *Cancel*: 1,000 orders on one price level, then 500 cancels from the middle of that level.

  | Order book | Narrow | Wide | Cancel |
  |---|---:|---:|---:|
  | `BitmapOrderBook` | 374 µs | 375 µs | 109 µs |
  | `SortedDictionaryOrderBook` | 1,236 µs | 1,212 µs | 107 µs |

  The bitmap book is 3.3x faster on matching because each `Add` costs integer arithmetic and three bit instructions instead of `decimal` comparisons down a tree; spreading prices across summary words costs about 1 ns per order. The cancel scenario took 2,400 µs on both books while levels were `Queue<Order>` and every cancel rebuilt the queue; with linked lists it is 22x cheaper, and most of the remaining time is the 1,000 inserts. With many orders on a single price level the matching scenarios converge, since both books then walk the same list. Run it yourself: `dotnet run -c Release --project bench/ZeroSum.Benchmarks`.
- `OrderBookProcessor`: all work on a book goes through one `Channel<Action>` and runs on a single reader thread, so the book itself stays single-threaded and needs no locks. `ExecuteAsync` puts the work in the queue and returns a task that completes with the result, or with the exception the book threw.
- HTTP API (ASP.NET Core Minimal API) on top of one `BitmapOrderBook`. Routes marked 🔒 need the login cookie and answer `401` without it:

  | Method | Route | Result |
  |---|---|---|
  | `POST` | `/auth/register` | `{ userName, email, password }` → `201` and the login cookie; `400` for an invalid name, email or password, `409` if the name or email is taken |
  | `POST` | `/auth/login` | `{ userName, password }` (the name or the email) → `200` and the cookie; `401` for a wrong name or password, the same answer in both cases |
  | `POST` | `/auth/logout` | clears the cookie |
  | `GET` | `/book` | `{ bids, asks }`: up to 10 price levels per side, best first, each `{ price, quantity }`; open to everyone |
  | `GET` | `/candles?minutes=60` | the last 60 one-minute candles `{ minute, open, high, low, close, volume }`; open to everyone |
  | `POST` | `/orders` 🔒 | `{ side, type, price, quantity }` → `{ orderId, trades }`; `400` with the error message for an invalid order or a short balance |
  | `DELETE` | `/orders/{id}` 🔒 | `200` if the order was cancelled, `403` if it belongs to someone else, `404` if there is no such resting order |
  | `GET` | `/orders/mine` 🔒 | my open orders: id, side, type, price, quantity, remaining quantity, time |
  | `GET` | `/me` 🔒 | `{ userName, usdAvailable, usdReserved, goldAvailable, goldReserved }` |
  | `POST` | `/me/password` 🔒 | `{ oldPassword, newPassword }`; `401` if the old password is wrong |
  | `DELETE` | `/me` 🔒 | cancels my orders, returns their reserves, closes the account and logs out |

  The server sets the order id and the timestamp, so a client cannot claim an earlier place in the queue. The trader is never part of the request body: it is the name in the login cookie, so nobody can spend someone else's money by typing their name.
- The race the processor fixed. A test sends 1,000 orders at once. While the routes called the book directly from request threads, one run gave 997 unique order ids out of 1,000 (`nextId++` is a read and a write, and two threads read the same value), and another run returned `500` because two threads wrote to the same `Dictionary` at once. With every call going through `OrderBookProcessor`, the test passes on every run. API tests start the app in memory with `WebApplicationFactory` and send real HTTP requests: 52 API tests, 135 in total.
- Accounts, reserves and settlement. `Account` keeps an *available* and a *reserved* balance per asset (USD and GOLD); `Ledger` holds one account per trader. Signing up opens an account with 10,000 USD and 10 GOLD. Every order reserves its funds before it reaches the book: a buy of 3 GOLD at 100.50 moves 301.50 USD to *reserved*, a sell of 5 GOLD moves 5 GOLD. If the balance is short, the order is rejected with `400` and the book never sees it, so two orders of 150 USD on a 200 USD balance cannot both pass. Each trade is settled with double entry (`Ledger.Settle`): the buyer's reserved USD goes to the seller, the seller's reserved GOLD goes to the buyer, and the total of each asset stays the same. A buy that fills below its limit gets the difference back; the unfilled part of a market sell is returned; a cancel returns the reserve of the remaining quantity. All of this runs inside the same queue as the book, so balances are never touched from two threads.
- Market buys are rejected for now: how much USD they will spend is unknown until they fill.
- Sign-up and log-in with ASP.NET Core cookie authentication. Passwords are stored only as `PasswordHasher` hashes (PBKDF2), and a wrong password and an unknown name get the same `401`, so the answer does not reveal who has an account. The cookie is `HttpOnly`: scripts on the page cannot read it. The site and the API will live on one domain, so a cookie is simpler and safer here than a JWT kept in the browser. A deleted account keeps its ledger history, because removing it would change the sum of balances; its email and password hash are erased and it can no longer log in.
- Tests run on GitHub Actions on every push.
- PostgreSQL is the journal; the engine stays in memory. Every piece of work in the queue ends with one `SaveChanges`, which EF Core runs in one transaction: the new order, the resting orders it filled, the trades and the ledger entries are saved together or not at all. Money is recorded as double entry in `ledger_entries`: every operation writes rows whose sum per asset is zero. A reserve of 301.50 USD writes *anna, USD, available, −301.50* and *anna, USD, reserved, +301.50*; the starting 10,000 USD comes from a service account `bank`, whose balance goes negative (*anna, available, +10,000* and *bank, available, −10,000*). So one query checks the whole exchange:

  ```sql
  SELECT asset, SUM(amount) FROM ledger_entries GROUP BY asset;  -- 0 for every asset, always
  ```

  On startup the API rebuilds the engine from the journal: balances are the sums of the entries per trader, asset and bucket; open orders are put back into the book in id order with their filled quantity, and they cannot cross because they did not cross before; the next order id continues from the largest saved one. A test restarts the server in the middle of trading and checks that the book, both traders' balances, their open orders and the next order id are the same as before.
- Numbers are `decimal` in C# and `numeric` in PostgreSQL, never floating point: prices `numeric(18,2)`, GOLD quantities `numeric(18,4)` (quantities must be a multiple of 0.0001), ledger amounts `numeric(24,6)`, because a price with 2 decimals times a quantity with 4 has up to 6. In JSON (REST and SignalR) every number is written without trailing zeros, `10301.5` rather than `10301.50` or `10301.500000`: a C# `decimal` keeps the scale of whatever produced it, and a sum read back from PostgreSQL has six decimals, so without this the same balance would look different before and after a restart. Rounding for display (two decimals for USD) is the site's job. Order times are kept to the microsecond, the precision PostgreSQL stores. The restart test compares the API's answers byte for byte.
- API tests run against a real PostgreSQL in a container (Testcontainers): one container for the whole run, a fresh database for every test.
- Live updates over SignalR. A client connects once to `/hubs/market` and receives changes as they happen, so the site never has to poll. Watching the market needs no login; private events go only to the logged-in owner, whom SignalR finds by the name in the login cookie:

  | Event | Who gets it | Payload |
  |---|---|---|
  | `BookUpdated` | everyone | `{ bids, asks }`, the same 10 levels per side as `GET /book` |
  | `TradeExecuted` | everyone | `{ price, quantity, side, time }`; `side` is the side of the incoming order |
  | `BalanceChanged` | each trader whose balance changed (both sides of a trade) | `{ usdAvailable, usdReserved, goldAvailable, goldReserved }` |
  | `OrderChanged` | the owner of the order | `{ orderId, side, type, price, quantity, remaining, status, createdAt }`; `status` is `Open`, `Filled` or `Cancelled` |

  Events are produced inside the same piece of work that changed the book, and one sender sends them in that order, so a client never sees an older book after a newer one.
- One-minute candles: `CandleBuilder` puts each trade into the candle of its minute (open, high, low, close, volume). On startup the candles are rebuilt from the `trades` table.
- The website (SvelteKit) in `web/`: live order book, chart, order form, portfolio, leaderboard and chat. See [Run it on your computer](#run-it-on-your-computer).
- **Next:** bots.

The walkthrough below describes how the finished exchange will behave.

---

## How it works: one trading session

### Who trades

Every new account starts with **10,000 USD and 10 GOLD**.

| Participant | What it does |
|---|---|
| **People** | Sign up and trade by hand in the browser. |
| **Market-maker bot** | Always keeps buy orders slightly below the fair price and sell orders slightly above it, and earns the spread. Thanks to it, a person always has someone to trade with. |
| **Noise-trader bot** | Places small market orders from time to time so that trades happen and the price chart moves. |
| **News bot** | Every 10 minutes publishes a fictional headline ("New gold deposit found") and shifts the fair price by 3–5%. The market maker re-quotes, and the market starts to move. |

### 1. The market opens

The market maker has placed its orders. The order book looks like this:

| Sell (ask) | Price | Buy (bid) |
|---|---|---|
| 10 GOLD | 101.00 | |
| 5 GOLD | 100.50 | |
| | 99.50 | 5 GOLD |
| | 99.00 | 10 GOLD |

### 2. Anna buys 3 GOLD with a limit order at 100.50

1. The system **reserves 301.50 USD** from Anna's balance first, so she cannot spend the same money twice.
2. The engine finds the matching sell order at 100.50 and executes **3 GOLD @ 100.50**. The 100.50 level now has 2 GOLD left.
3. The trade is settled with **double-entry bookkeeping** in one database transaction:
   - Anna: −301.50 USD, +3 GOLD
   - Market-maker bot: +301.50 USD, −3 GOLD
4. Within milliseconds every browser shows the new trade ("3 @ 100.50") and the updated order book.

### 3. Person 2 places a buy order for 2 GOLD at 100.00

No one is selling at that price, so Person 2's order **rests in the book** as the new best bid. 200 USD of their balance is reserved: their available balance goes down, but the money is still theirs.

### 4. Bad news hits the market

The news bot publishes "Gold demand is falling". The fair price drops, and Anna sells 4 GOLD with a market order. Her order **walks the book**:

- 2 GOLD @ 100.00 (Person 2's order, Person 2 now owns the GOLD)
- 2 GOLD @ 99.50 (the market-maker bot)

One order, filled across two price levels. A red candle appears on the chart.

### 5. Trying to break it

These are the cases the project is built to survive:

| Attempt | What happens |
|---|---|
| Person 2 has 200 USD free and sends two 150 USD orders at the same moment from two tabs | The first is accepted, the second is rejected: *insufficient funds*. No money is created. |
| The network drops and the browser resends the same order | Same idempotency key, so no duplicate order. |
| The server crashes in the middle of trading | On restart the engine rebuilds the order book from its journal, and every balance matches to the cent. |

### 6. Leaderboard

Each participant's portfolio is valued at the current price, so you can see who made the most money today: the people or the bots.

---

## Guarantees

These invariants are the target of the project. Each one will be checked by automated tests after every scenario:

1. **Zero-sum:** the total of all balances per asset never changes.
2. **No crossed book:** the best bid is always below the best ask.
3. **Reservations match:** reserved funds always equal the sum of open orders.
4. **Price-time priority:** better price first; at the same price, earlier order first.

*Planned:* property-based tests (FsCheck), a 100-client race test, a crash-recovery test and a BenchmarkDotNet report with hardware and conditions stated.

## Architecture

```
Browser (SvelteKit) / Bots
        │  REST, login cookie
        ▼
  ASP.NET Core API ── validation, who is the trader (from the cookie)
        │
  One queue ───────── OrderBookProcessor, System.Threading.Channels, strict order
        │
  In one piece of work, on one thread:
    Fund reservation ── available → reserved, or reject
    Matching engine ─── order book in memory
    Settlement ──────── double entry, entries sum to zero
    Journal ─────────── orders, trades, entries: one SaveChanges, one transaction
        │
  SignalR hub ─────── order book and trades pushed to every client
```

**Key decision:** the book and the balances are changed by a single thread, so they need no locks and have no races. PostgreSQL is the journal of everything that thread did, and after a restart the engine is rebuilt from it.

## Tech stack

| Layer | Technology |
|---|---|
| Engine | C#, .NET 10, System.Threading.Channels |
| API | ASP.NET Core, cookie authentication |
| Real-time | SignalR |
| Database | PostgreSQL, EF Core |
| Frontend | SvelteKit (Svelte 5), TypeScript, Lightweight Charts |
| Tests | xUnit, FsCheck, Testcontainers, BenchmarkDotNet, k6 |
| Infrastructure | Docker Compose, GitHub Actions |

## Roadmap

- [x] Order model and order book with unit tests
- [x] Order matching for limit orders with price-time priority
- [x] Price tick rule, market orders, cancellation
- [x] Price-grid order book with bitmap search, benchmarked against `SortedDictionaryOrderBook`
- [x] HTTP API: order book, placing and cancelling orders, one queue per book
- [x] Accounts, fund reservation, double-entry settlement
- [x] Sign-up and log-in with a cookie; orders only for logged-in users
- [x] PostgreSQL journal and recovery after a restart
- [x] Live updates over SignalR, order book depth, one-minute candles
- [x] Live UI: order book, trades, order form, balances, chat
- [ ] Bots and public demo
- [ ] Race test, crash-recovery test, benchmarks
- [x] Candlestick chart on the site and leaderboard

## Accounts

With `curl`, `-c cookies.txt` saves the login cookie and `-b cookies.txt` sends it back:

```
curl -c cookies.txt -X POST http://localhost:5068/auth/register -H "Content-Type: application/json" -d '{"userName":"anna","email":"anna@example.com","password":"secret123"}'
curl -c cookies.txt -X POST http://localhost:5068/auth/login -H "Content-Type: application/json" -d '{"userName":"anna","password":"secret123"}'
curl -b cookies.txt -X POST http://localhost:5068/orders -H "Content-Type: application/json" -d '{"side":"Buy","type":"Limit","price":100.50,"quantity":3}'
curl -b cookies.txt http://localhost:5068/me
curl -b cookies.txt http://localhost:5068/orders/mine
```

## Getting started

You need the .NET 10 SDK and Docker. Run the tests (the API tests start their own PostgreSQL container):

```
dotnet test
```

Start the development database and apply the migrations (the API also applies them on startup):

```
docker compose up -d db
dotnet tool restore
dotnet ef database update --project src/ZeroSum.Api
```

Run the API and send an order:

```
dotnet run --project src/ZeroSum.Api
curl -c cookies.txt -X POST http://localhost:5068/auth/register -H "Content-Type: application/json" -d '{"userName":"anna","email":"anna@example.com","password":"secret123"}'
curl -b cookies.txt -X POST http://localhost:5068/orders -H "Content-Type: application/json" -d '{"side":"Sell","type":"Limit","price":100.50,"quantity":5}'
curl http://localhost:5068/book
curl -b cookies.txt -X DELETE http://localhost:5068/orders/1
```

## Website

The site lives in `web/` (SvelteKit). You need Node.js 20 or newer.

For development, keep the API running in one terminal (`dotnet run --project src/ZeroSum.Api`) and start the site in another:

```
cd web
npm install
npm run dev
```

Open http://localhost:5173. Requests to the API and the SignalR hub go through the Vite proxy to http://localhost:5068 (set `ZEROSUM_API` to use another address).

To serve the site from the API itself, build it once:

```
cd web
npm run build
```

The build goes to `src/ZeroSum.Api/wwwroot`, and the site opens at http://localhost:5068.

Chat history is kept in memory and is lost when the API restarts.

*Coming soon:* `docker compose up` will start the API, the frontend and the database.

## License

MIT
