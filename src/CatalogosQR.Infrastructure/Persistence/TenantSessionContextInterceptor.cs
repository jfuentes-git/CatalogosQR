using System.Data;
using System.Data.Common;
using CatalogosQR.Infrastructure.Tenancy;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore.Diagnostics;

namespace CatalogosQR.Infrastructure.Persistence;

/// <summary>
/// Establece SESSION_CONTEXT(N'TenantId') y SESSION_CONTEXT(N'BypassRls') en cada apertura
/// de conexión SQL Server para hacer cumplir Row-Level Security (RLS) a nivel de motor de BD
/// y evitar fugas entre conexiones reutilizadas del pool.
/// </summary>
public sealed class TenantSessionContextInterceptor(ITenantContext tenantContext) : DbConnectionInterceptor
{
    private const string SetSessionContextSql = """
        EXEC sys.sp_set_session_context @key = N'TenantId', @value = @tenantId, @read_only = 0;
        EXEC sys.sp_set_session_context @key = N'BypassRls', @value = @bypassRls, @read_only = 0;
        """;

    public override void ConnectionOpened(DbConnection connection, ConnectionEndEventData eventData)
    {
        if (connection is not SqlConnection sqlConnection) return;
        using var cmd = BuildCommand(sqlConnection);
        cmd.ExecuteNonQuery();
    }

    public override async Task ConnectionOpenedAsync(
        DbConnection connection,
        ConnectionEndEventData eventData,
        CancellationToken cancellationToken = default)
    {
        if (connection is not SqlConnection sqlConnection) return;
        await using var cmd = BuildCommand(sqlConnection);
        await cmd.ExecuteNonQueryAsync(cancellationToken);
    }

    private SqlCommand BuildCommand(SqlConnection connection)
    {
        var cmd = connection.CreateCommand();
        cmd.CommandText = SetSessionContextSql;
        cmd.CommandType = CommandType.Text;

        var tenantParam = cmd.Parameters.Add("@tenantId", SqlDbType.UniqueIdentifier);
        tenantParam.Value = tenantContext.TenantId.HasValue
            ? tenantContext.TenantId.Value
            : DBNull.Value;

        var bypassParam = cmd.Parameters.Add("@bypassRls", SqlDbType.Bit);
        bypassParam.Value = tenantContext.BypassRls;

        return cmd;
    }
}
