using Microsoft.EntityFrameworkCore;
using PayBill.Domain;

namespace PayBill.Infrastructure;

public sealed class PaymentDbContext(DbContextOptions<PaymentDbContext> options) : DbContext(options)
{
    public DbSet<Payment> Payments => Set<Payment>();
    public DbSet<Checkout> Checkouts => Set<Checkout>();
    public DbSet<PaymentQuote> Quotes => Set<PaymentQuote>();
    public DbSet<PaymentAudit> Audit => Set<PaymentAudit>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        var payments = modelBuilder.Entity<Payment>();
        payments.ToTable("payments");
        payments.HasKey(payment => payment.Id);
        payments.HasIndex(payment => payment.AttemptId).IsUnique();
        payments.HasIndex(payment => new { payment.OwnerId, payment.IdempotencyKey }).IsUnique();
        payments.HasIndex(payment => payment.BillId).IsUnique().HasFilter(
            $"\"Status\" <> '{nameof(PaymentStatus.Declined)}'");
        payments.Property(payment => payment.OwnerId).HasMaxLength(255);
        payments.Property(payment => payment.BillId).HasMaxLength(64);
        payments.Property(payment => payment.IdempotencyKey).HasMaxLength(128);
        payments.Property(payment => payment.Currency).HasMaxLength(3);
        payments.Property(payment => payment.InstrumentId).HasMaxLength(64);
        payments.Property(payment => payment.Method).HasMaxLength(32);
        payments.Property(payment => payment.ProviderReference).HasMaxLength(128);
        payments.Property(payment => payment.Status).HasConversion<string>().HasMaxLength(24);
        modelBuilder.Entity<Checkout>().ToTable("checkouts");
        modelBuilder.Entity<PaymentQuote>().ToTable("quotes").HasIndex(quote => quote.CheckoutId);
        var audit = modelBuilder.Entity<PaymentAudit>();
        audit.ToTable("payment_audit");
        audit.HasIndex(item => item.CheckoutId);
        audit.HasIndex(item => item.ProviderEventId).IsUnique();
        modelBuilder.Entity<DemoCoreSettlement>().ToTable("demo_core_settlements");
    }
}

public sealed class DemoCoreSettlement
{
    public Guid Id { get; init; }
    public required string BillId { get; init; }
    public DateTimeOffset PaidAt { get; init; }
}
