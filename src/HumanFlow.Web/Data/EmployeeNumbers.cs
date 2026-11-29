using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

namespace HumanFlow.Web.Data;

public static class EmployeeNumbers
{
    /// <summary>
    /// Reserva el próximo número de legajo del tenant (EMP-0001, EMP-0002, …) incrementando
    /// el contador de forma atómica en la base. El contador nunca retrocede y los legajos no se
    /// borran físicamente, así que un número jamás se repite. Si el alta posterior falla queda
    /// un hueco en la numeración, nunca un duplicado.
    /// </summary>
    public static async Task<string> NextAsync(ApplicationDbContext db, Guid tenantId)
    {
        const string sql = """
            SET NOCOUNT ON;
            IF NOT EXISTS (SELECT 1 FROM EmployeeNumberSequences WITH (UPDLOCK, HOLDLOCK) WHERE TenantId = @tenantId)
                INSERT INTO EmployeeNumberSequences (TenantId, LastNumber)
                SELECT @tenantId, ISNULL(MAX(TRY_CAST(SUBSTRING(EmployeeNumber, 5, 50) AS int)), 0)
                FROM Employees WHERE TenantId = @tenantId AND EmployeeNumber LIKE 'EMP-%';
            UPDATE EmployeeNumberSequences
            SET LastNumber = LastNumber + 1
            OUTPUT inserted.LastNumber AS [Value]
            WHERE TenantId = @tenantId;
            """;
        var next = (await db.Database
            .SqlQueryRaw<int>(sql, new SqlParameter("@tenantId", tenantId))
            .ToListAsync()).Single();
        return $"EMP-{next:D4}";
    }
}
