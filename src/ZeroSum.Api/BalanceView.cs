using ZeroSum.Engine;
namespace ZeroSum.Api;

public record BalanceView(decimal UsdAvailable, decimal UsdReserved, decimal GoldAvailable, decimal GoldReserved)
{
    public static BalanceView From(Account account)
    {
        return new BalanceView(account.Available(Asset.Usd), account.Reserved(Asset.Usd), account.Available(Asset.Gold), account.Reserved(Asset.Gold));
    }
}
