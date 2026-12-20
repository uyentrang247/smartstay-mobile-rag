using Microsoft.Data.Sqlite;
using RentalManagement.MobileApi.Common;

namespace RentalManagement.MobileApi.Services;

/// <summary>
/// Kiểm tra hợp đồng ACTIVE của khách thuê trực tiếp trên SQLite để độc lập với thứ tự dựng EF Core DbContext.
/// Có thể thay thế bằng implementation dùng AppDbContext qua DI khi cần.
/// </summary>
public class SqliteActiveContractChecker(
    IConfiguration configuration,
    ILogger<SqliteActiveContractChecker> logger) : IActiveContractChecker
{
    private readonly string _connectionString =
        configuration.GetConnectionString("DefaultConnection") ?? "Data Source=rental_mobile.db";

    public async Task<bool> HasActiveContractAsync(long tenantUserId, CancellationToken cancellationToken = default)
    {
        if (tenantUserId <= 0)
            return false;

        try
        {
            await using var connection = new SqliteConnection(_connectionString);
            await connection.OpenAsync(cancellationToken);

            await using var checkTableCmd = connection.CreateCommand();
            checkTableCmd.CommandText = """
                SELECT 1
                FROM sqlite_master
                WHERE type = 'table' AND name = 'TenancyContracts'
                LIMIT 1;
                """;
            var tableExists = await checkTableCmd.ExecuteScalarAsync(cancellationToken) is not null;
            if (!tableExists)
                return false;

            await using var cmd = connection.CreateCommand();
            cmd.CommandText = """
                SELECT 1
                FROM TenancyContracts
                WHERE TenantId = $tenantId
                  AND Status = $status
                  AND IsDeleted = 0
                LIMIT 1;
                """;
            cmd.Parameters.AddWithValue("$tenantId", tenantUserId);
            cmd.Parameters.AddWithValue("$status", ContractStatuses.Active);

            return await cmd.ExecuteScalarAsync(cancellationToken) is not null;
        }
        catch (SqliteException ex)
        {
            logger.LogError(ex, "Failed to verify active contract for TenantId={TenantId}", tenantUserId);
            return false;
        }
    }
}
