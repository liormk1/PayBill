using Npgsql;

namespace PayBill.Infrastructure;

public static class DemoDatabaseRoles
{
    public static async Task ConfigureReaderAsync(NpgsqlDataSource source, string password)
    {
        await using var connection = await source.OpenConnectionAsync();
        await using var transaction = await connection.BeginTransactionAsync();
        await using var settings = new NpgsqlCommand(
            "SELECT pg_advisory_xact_lock(831701), set_config('paybill.reader_password', $1, true)", connection, transaction);
        settings.Parameters.AddWithValue(password);
        await settings.ExecuteNonQueryAsync();
        await using var grant = new NpgsqlCommand("""
            DO $role$
            BEGIN
                IF NOT EXISTS (SELECT 1 FROM pg_roles WHERE rolname = 'paybill_operations') THEN
                    CREATE ROLE paybill_operations LOGIN;
                END IF;
                EXECUTE format('ALTER ROLE paybill_operations PASSWORD %L', current_setting('paybill.reader_password'));
            END
            $role$;
            GRANT USAGE ON SCHEMA public TO paybill_operations;
            GRANT SELECT ON payments, checkouts, payment_audit TO paybill_operations;
            """, connection, transaction);
        await grant.ExecuteNonQueryAsync();
        await transaction.CommitAsync();
    }
}
