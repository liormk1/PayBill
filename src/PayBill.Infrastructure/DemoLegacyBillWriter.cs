using Microsoft.Extensions.Logging;
using Microsoft.EntityFrameworkCore;
using PayBill.Application;

namespace PayBill.Infrastructure;

public sealed class DemoLegacyBillWriter(PaymentDbContext db, ILogger<DemoLegacyBillWriter> logger) : ILegacyBillWriter
{
    public async Task MarkPaidAsync(string billId, Guid operationId, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        await db.Database.ExecuteSqlAsync($"""
            INSERT INTO demo_core_settlements ("Id", "BillId", "PaidAt")
            VALUES ({operationId}, {billId}, {DateTimeOffset.UtcNow}) ON CONFLICT DO NOTHING
            """, cancellationToken);
        logger.LogInformation("Demo core write committed for {BillId} operation {OperationId}", billId, operationId);
        if (billId == "BILL-901" || billId.StartsWith("BILL-SLOW-", StringComparison.Ordinal))
            throw new TimeoutException("The demo core committed the write but its acknowledgement timed out.");

    }
}
