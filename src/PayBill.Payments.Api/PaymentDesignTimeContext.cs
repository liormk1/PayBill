using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;
using PayBill.Infrastructure;

namespace PayBill.Payments.Api;

public sealed class PaymentDesignTimeContext : IDesignTimeDbContextFactory<PaymentDbContext>
{
    public PaymentDbContext CreateDbContext(string[] args)
    {
        var connection = Environment.GetEnvironmentVariable("ConnectionStrings__PayBill")
            ?? "Host=127.0.0.1;Database=paybill";
        var options = new DbContextOptionsBuilder<PaymentDbContext>()
            .UseNpgsql(connection, postgres => postgres.MigrationsAssembly(typeof(PaymentDesignTimeContext).Assembly.GetName().Name))
            .Options;
        return new PaymentDbContext(options);
    }
}
