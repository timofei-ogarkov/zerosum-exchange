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
