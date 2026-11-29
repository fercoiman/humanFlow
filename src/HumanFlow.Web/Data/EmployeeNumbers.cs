using Microsoft.EntityFrameworkCore;

namespace HumanFlow.Web.Data;

public static class EmployeeNumbers
{
    /// <summary>Próximo número de legajo del tenant (EMP-0001, EMP-0002, …).</summary>
    public static async Task<string> NextAsync(ApplicationDbContext db, Guid tenantId)
    {
        var count = await db.Employees.CountAsync(e => e.TenantId == tenantId);
        return $"EMP-{count + 1:D4}";
    }
}
