using System.Data.Common;
using Microsoft.EntityFrameworkCore.Diagnostics;

namespace HumanFlow.Web.Data;

/// <summary>
/// En cada conexión que abre EF informa a SQL Server el tenant actual (SESSION_CONTEXT, solo lectura),
/// que usa la política de Row-Level Security <c>rls.TenantIsolation</c>. Sin tenant asignado la conexión
/// no ve filas de ningún tenant; solo los procesos de sistema habilitan el salteo explícitamente.
/// </summary>
public sealed class TenantSessionContextInterceptor : DbConnectionInterceptor
{
    private const string Sql =
        "EXEC sp_set_session_context @key = N'HF_TenantId', @value = @tenantId, @read_only = 1; " +
        "EXEC sp_set_session_context @key = N'HF_Bypass', @value = @bypass, @read_only = 1;";

    public override void ConnectionOpened(DbConnection connection, ConnectionEndEventData eventData)
    {
        using var command = BuildCommand(connection, eventData);
        command?.ExecuteNonQuery();
    }

    public override async Task ConnectionOpenedAsync(DbConnection connection, ConnectionEndEventData eventData,
                                                     CancellationToken cancellationToken = default)
    {
        await using var command = BuildCommand(connection, eventData);
        if (command is not null) await command.ExecuteNonQueryAsync(cancellationToken);
    }

    private static DbCommand? BuildCommand(DbConnection connection, ConnectionEndEventData eventData)
    {
        if (eventData.Context is not ApplicationDbContext db) return null;
        var command = connection.CreateCommand();
        command.CommandText = Sql;
        AddParameter(command, "@tenantId", db.TenantFilterId);
        AddParameter(command, "@bypass", db.TenantFilterDisabled);
        return command;
    }

    private static void AddParameter(DbCommand command, string name, object value)
    {
        var p = command.CreateParameter();
        p.ParameterName = name;
        p.Value = value;
        command.Parameters.Add(p);
    }
}
