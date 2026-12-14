using System.Text;
using Microsoft.EntityFrameworkCore;
using ZeroSum.Api.Auth;

namespace ZeroSum.Api.Data;

public class ExchangeDbContext : DbContext
{
    public ExchangeDbContext(DbContextOptions<ExchangeDbContext> options) : base(options)
    {
    }

    public DbSet<User> Users => Set<User>();
    public DbSet<LedgerEntryRow> LedgerEntries => Set<LedgerEntryRow>();
    public DbSet<OrderRow> Orders => Set<OrderRow>();
    public DbSet<TradeRow> Trades => Set<TradeRow>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<User>(user =>
        {
            user.ToTable("users");
            user.Property(u => u.UserName).HasMaxLength(20);
            user.Property(u => u.Email).HasMaxLength(254);
            user.HasIndex(u => u.UserName).IsUnique();
            user.HasIndex(u => u.Email).IsUnique();
        });

        modelBuilder.Entity<LedgerEntryRow>(entry =>
        {
            entry.ToTable("ledger_entries");
            entry.Property(e => e.TraderId).HasMaxLength(20);
            entry.Property(e => e.Asset).HasConversion<string>().HasMaxLength(8);
            entry.Property(e => e.Bucket).HasConversion<string>().HasMaxLength(16);
            entry.Property(e => e.Amount).HasPrecision(24, 6);
            entry.Property(e => e.Reason).HasMaxLength(16);
            entry.HasIndex(e => e.TraderId);
        });

        modelBuilder.Entity<OrderRow>(order =>
        {
            order.ToTable("orders");
            order.Property(o => o.Id).ValueGeneratedNever();
            order.Property(o => o.TraderId).HasMaxLength(20);
            order.Property(o => o.Side).HasConversion<string>().HasMaxLength(8);
            order.Property(o => o.Type).HasConversion<string>().HasMaxLength(8);
            order.Property(o => o.Status).HasConversion<string>().HasMaxLength(16);
            order.Property(o => o.Price).HasPrecision(18, 2);
            order.Property(o => o.Quantity).HasPrecision(18, 4);
            order.Property(o => o.Filled).HasPrecision(18, 4);
            order.HasIndex(o => o.TraderId);
            order.HasIndex(o => o.Status);
        });

        modelBuilder.Entity<TradeRow>(trade =>
        {
            trade.ToTable("trades");
            trade.Property(t => t.BuyerId).HasMaxLength(20);
            trade.Property(t => t.SellerId).HasMaxLength(20);
            trade.Property(t => t.Price).HasPrecision(18, 2);
            trade.Property(t => t.Quantity).HasPrecision(18, 4);
            trade.HasIndex(t => t.ExecutedAt);
        });

        foreach (var entity in modelBuilder.Model.GetEntityTypes())
        {
            foreach (var property in entity.GetProperties())
            {
                property.SetColumnName(ToSnakeCase(property.Name));
            }
        }
    }

    private static string ToSnakeCase(string name)
    {
        var result = new StringBuilder();
        for (int i = 0; i < name.Length; i++)
        {
            if (char.IsUpper(name[i]) && i > 0)
            {
                result.Append('_');
            }
            result.Append(char.ToLowerInvariant(name[i]));
        }
        return result.ToString();
    }
}
