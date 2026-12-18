using OrderEvents.Api.Models.Entities;
using Microsoft.EntityFrameworkCore;

namespace OrderEvents.Api.Data;

public class AppDbContext(DbContextOptions<AppDbContext> options) : DbContext(options)
{
    public DbSet<Order> Orders => Set<Order>();

    protected override void OnModelCreating(ModelBuilder builder)
    {
        builder.Entity<Order>(e =>
        {
            e.Property(o => o.CustomerName).HasMaxLength(200);
            e.Property(o => o.TotalAmount).HasColumnType("decimal(18,2)");
            e.Property(o => o.Status).HasConversion<string>().HasMaxLength(20);
            e.Property(o => o.InventoryStatus).HasConversion<string>().HasMaxLength(20);
            e.Property(o => o.NotificationStatus).HasConversion<string>().HasMaxLength(20);
            e.Property(o => o.PaymentStatus).HasConversion<string>().HasMaxLength(20);
            e.Property(o => o.PaymentErrorMessage).HasMaxLength(1000);
        });
    }
}
