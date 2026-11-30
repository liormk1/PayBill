using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace PayBill.Payments.Api.Migrations;

/// <inheritdoc />
public partial class _20261130160628_CheckoutAndOutcomes : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<Guid>(
            name: "QuoteId",
            table: "payments",
            type: "uuid",
            nullable: true);

        migrationBuilder.CreateTable(
            name: "checkouts",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                OwnerId = table.Column<string>(type: "text", nullable: false),
                BillId = table.Column<string>(type: "text", nullable: false),
                BillAmountMinor = table.Column<long>(type: "bigint", nullable: false),
                BillCurrency = table.Column<string>(type: "text", nullable: false),
                BlockedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                BlockReason = table.Column<string>(type: "text", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_checkouts", x => x.Id);
            });

        migrationBuilder.CreateTable(
            name: "demo_core_settlements",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                BillId = table.Column<string>(type: "text", nullable: false),
                PaidAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_demo_core_settlements", x => x.Id);
            });

        migrationBuilder.CreateTable(
            name: "payment_audit",
            columns: table => new
            {
                Id = table.Column<long>(type: "bigint", nullable: false)
                    .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                CheckoutId = table.Column<Guid>(type: "uuid", nullable: false),
                AttemptId = table.Column<Guid>(type: "uuid", nullable: true),
                Event = table.Column<string>(type: "text", nullable: false),
                Actor = table.Column<string>(type: "text", nullable: false),
                Reason = table.Column<string>(type: "text", nullable: false),
                ProviderEventId = table.Column<string>(type: "text", nullable: true),
                PreviousStatus = table.Column<string>(type: "text", nullable: true),
                CurrentStatus = table.Column<string>(type: "text", nullable: true),
                TraceId = table.Column<string>(type: "text", nullable: true),
                At = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_payment_audit", x => x.Id);
            });

        migrationBuilder.CreateTable(
            name: "quotes",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                CheckoutId = table.Column<Guid>(type: "uuid", nullable: false),
                Currency = table.Column<string>(type: "text", nullable: false),
                AmountMinor = table.Column<long>(type: "bigint", nullable: false),
                BaseRate = table.Column<decimal>(type: "numeric", nullable: false),
                Margin = table.Column<decimal>(type: "numeric", nullable: false),
                Rounding = table.Column<string>(type: "text", nullable: false),
                ExpiresAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_quotes", x => x.Id);
            });

        migrationBuilder.Sql("""
            INSERT INTO checkouts ("Id", "OwnerId", "BillId", "BillAmountMinor", "BillCurrency")
            SELECT "CheckoutId", "OwnerId", "BillId", "AmountMinor", "Currency" FROM payments
            ON CONFLICT DO NOTHING
            """);

        migrationBuilder.CreateIndex(
            name: "IX_payment_audit_CheckoutId",
            table: "payment_audit",
            column: "CheckoutId");

        migrationBuilder.CreateIndex(
            name: "IX_payment_audit_ProviderEventId",
            table: "payment_audit",
            column: "ProviderEventId",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_quotes_CheckoutId",
            table: "quotes",
            column: "CheckoutId");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "checkouts");

        migrationBuilder.DropTable(
            name: "demo_core_settlements");

        migrationBuilder.DropTable(
            name: "payment_audit");

        migrationBuilder.DropTable(
            name: "quotes");

        migrationBuilder.DropColumn(
            name: "QuoteId",
            table: "payments");
    }
}
