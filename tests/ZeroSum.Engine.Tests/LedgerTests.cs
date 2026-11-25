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
}