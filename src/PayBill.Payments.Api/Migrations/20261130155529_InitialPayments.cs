using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace PayBill.Payments.Api.Migrations;

/// <inheritdoc />
public partial class _20261130155529_InitialPayments : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "payments",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                AttemptId = table.Column<Guid>(type: "uuid", nullable: false),
                CheckoutId = table.Column<Guid>(type: "uuid", nullable: false),
                OwnerId = table.Column<string>(type: "character varying(255)", maxLength: 255, nullable: false),
                BillId = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                IdempotencyKey = table.Column<string>(type: "character varying(128)", maxLength: 128, nullable: false),
                AmountMinor = table.Column<long>(type: "bigint", nullable: false),
                Currency = table.Column<string>(type: "character varying(3)", maxLength: 3, nullable: false),
                InstrumentId = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                Method = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                ProviderReference = table.Column<string>(type: "character varying(128)", maxLength: 128, nullable: true),
                Status = table.Column<string>(type: "character varying(24)", maxLength: 24, nullable: false),
                CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_payments", x => x.Id);
            });

        migrationBuilder.CreateIndex(
            name: "IX_payments_AttemptId",
            table: "payments",
            column: "AttemptId",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_payments_BillId",
            table: "payments",
            column: "BillId",
            unique: true,
            filter: "\"Status\" <> 'Declined'");

        migrationBuilder.CreateIndex(
            name: "IX_payments_OwnerId_IdempotencyKey",
            table: "payments",
            columns: new[] { "OwnerId", "IdempotencyKey" },
            unique: true);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "payments");
    }
}
