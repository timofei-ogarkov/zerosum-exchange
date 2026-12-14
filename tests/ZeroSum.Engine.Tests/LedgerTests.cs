namespace ZeroSum.Engine.Tests;

public class LedgerTests
{
    [Fact]
    public void Open_NewTrader_ReturnsAccountWithThatId()
    {
        var ledger = new Ledger();
        var account = ledger.Open("anna");
        Assert.Equal("anna", account.Id);
        Assert.Same(account, ledger.Get("anna"));
    }
    [Fact]
    public void Open_ExistingTrader_Throws()
    {
        var ledger = new Ledger();
        ledger.Open("anna");
        Assert.Throws<InvalidOperationException>(() => ledger.Open("anna"));
    }
    [Fact]
    public void Total_TwoAccounts_SumsAvailableAndReserved()
    {
        var ledger = new Ledger();
        var anna = ledger.Open("anna");
        anna.Deposit(Asset.Usd, 10000m);
        anna.Reserve(Asset.Usd, 301.50m);

        var bob = ledger.Open("bob");
        bob.Deposit(Asset.Usd, 5000m);
        Assert.Equal(15000m, ledger.Total(Asset.Usd));
    }
    [Fact]
    public void Settle_Trade_MovesUsdAndGoldBetweenAccounts()
    {
        var ledger = new Ledger();
        var anna = ledger.Open("anna");
        anna.Deposit(Asset.Usd, 10000m);
        anna.Reserve(Asset.Usd, 301.50m);

        var bob = ledger.Open("bob");
        bob.Deposit(Asset.Gold, 10m);
        bob.Reserve(Asset.Gold, 3m);

        var trade = new Trade(1, 2, 100.50m, 3m);

        ledger.Settle("anna", "bob", trade);
        Assert.Equal(0m, anna.Reserved(Asset.Usd));
        Assert.Equal(9698.50m, anna.Available(Asset.Usd));
        Assert.Equal(3m, anna.Available(Asset.Gold));

        Assert.Equal(0m, bob.Reserved(Asset.Gold));
        Assert.Equal(7m, bob.Available(Asset.Gold));
        Assert.Equal(301.50m, bob.Available(Asset.Usd));
    }
    [Fact]
    public void Settle_Trade_KeepsTotalsUnchanged()
    {
        var ledger = new Ledger();
        var anna = ledger.Open("anna");
        anna.Deposit(Asset.Usd, 10000m);
        anna.Reserve(Asset.Usd, 301.50m);
        var bob = ledger.Open("bob");
        bob.Deposit(Asset.Gold, 10m);
        bob.Reserve(Asset.Gold, 3m);

        var trade = new Trade(1, 2, 100.50m, 3m);

        var usdBefore = ledger.Total(Asset.Usd);
        var goldBefore = ledger.Total(Asset.Gold);
        ledger.Settle("anna", "bob", trade);
        Assert.Equal(usdBefore, ledger.Total(Asset.Usd));
        Assert.Equal(goldBefore, ledger.Total(Asset.Gold));
    }
    [Fact]
    public void Settle_SellerHasNoReservedGold_ThrowsAndChangesNothing()
    {
        var ledger = new Ledger();
        var anna = ledger.Open("anna");
        anna.Deposit(Asset.Usd, 10000m);
        anna.Reserve(Asset.Usd, 301.50m);
        var bob = ledger.Open("bob");
        bob.Deposit(Asset.Gold, 10m);

        var trade = new Trade(1, 2, 100.50m, 3m);
        Assert.Throws<InvalidOperationException>(() => ledger.Settle("anna", "bob", trade));
        Assert.Equal(301.50m, anna.Reserved(Asset.Usd));
    }
    [Fact]
    public void Contains_ReturnsTrueOnlyForOpenedTraders()
    {
        var ledger = new Ledger();
        ledger.Open("anna");
        Assert.True(ledger.Contains("anna"));
        Assert.False(ledger.Contains("bob"));
    }
    [Fact]
    public void Fund_MovesMoneyFromBank_TotalStaysZero()
    {
        var ledger = new Ledger();
        ledger.Open("anna");
        ledger.Fund("anna", Asset.Usd, 10000m);

        Assert.Equal(10000m, ledger.Get("anna").Available(Asset.Usd));
        Assert.Equal(-10000m, ledger.Get(Ledger.BankId).Available(Asset.Usd));
        Assert.Equal(0m, ledger.Total(Asset.Usd));
    }
    [Fact]
    public void Withdraw_MoreThanAvailable_Throws()
    {
        var account = new Account("anna");
        account.Deposit(Asset.Usd, 100m);
        Assert.Throws<InvalidOperationException>(() => account.Withdraw(Asset.Usd, 150m));
        Assert.Equal(100m, account.Available(Asset.Usd));
    }
    [Fact]
    public void EveryOperation_EntriesSumToZeroPerAsset()
    {
        var ledger = new Ledger();
        var anna = ledger.Open("anna");
        var bob = ledger.Open("bob");
        var operations = new List<Action>
        {
            () => ledger.Fund("anna", Asset.Usd, 10000m),
            () => ledger.Fund("bob", Asset.Gold, 10m),
            () => anna.Reserve(Asset.Usd, 303.00m),
            () => bob.Reserve(Asset.Gold, 3m),
            () => ledger.Settle("anna", "bob", new Trade(1, 2, 100.50m, 3m)),
            () => anna.Release(Asset.Usd, 1.50m)
        };
        var all = new List<LedgerEntry>();
        foreach (var operation in operations)
        {
            operation();
            var entries = ledger.TakeEntries();
            Assert.NotEmpty(entries);
            Assert.Equal(0m, entries.Where(e => e.Asset == Asset.Usd).Sum(e => e.Amount));
            Assert.Equal(0m, entries.Where(e => e.Asset == Asset.Gold).Sum(e => e.Amount));
            Assert.Empty(ledger.PendingEntries);
            all.AddRange(entries);
        }
        Assert.Equal(anna.Available(Asset.Usd), all.Where(e => e.TraderId == "anna" && e.Asset == Asset.Usd && e.Bucket == Bucket.Available).Sum(e => e.Amount));
        Assert.Equal(3m, all.Where(e => e.TraderId == "anna" && e.Asset == Asset.Gold).Sum(e => e.Amount));
    }
}
