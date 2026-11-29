using HumanFlow.Domain.Employees;
using Microsoft.EntityFrameworkCore;

namespace HumanFlow.Web.Data;

/// <summary>
/// Pone "De licencia" a los empleados activos cuya licencia programada ya empezó.
/// Lo ejecutan el servicio en segundo plano (todos los tenants) y el legajo al abrirse (un empleado).
/// </summary>
public static class LeaveScheduler
{
    public static async Task<int> ApplyDueAsync(ApplicationDbContext db, Guid? employeeId = null, CancellationToken ct = default)
    {
        var today = DateOnly.FromDateTime(DateTime.Today);
        var dueEmployeeIds = await db.EmployeeLeaves
            .Where(l => !l.IsDeleted && l.ReturnDate == null && l.StartDate <= today
                        && (employeeId == null || l.EmployeeId == employeeId))
            .Select(l => l.EmployeeId)
            .Distinct()
            .ToListAsync(ct);
        if (dueEmployeeIds.Count == 0) return 0;

        var employees = await db.Employees
            .Where(e => dueEmployeeIds.Contains(e.Id) && e.Status == EmployeeStatus.Active && !e.IsDeleted)
            .ToListAsync(ct);
        foreach (var e in employees)
        {
            e.Status    = EmployeeStatus.OnLeave;
            e.UpdatedAt = DateTimeOffset.UtcNow;
        }
        if (employees.Count > 0) await db.SaveChangesAsync(ct);
        return employees.Count;
    }
}

/// <summary>Activa las licencias programadas al llegar su fecha (cada 15 minutos y al arrancar).</summary>
public sealed class LeaveActivationService(IServiceScopeFactory scopeFactory, ILogger<LeaveActivationService> logger)
    : BackgroundService
{
    private static readonly TimeSpan Interval = TimeSpan.FromMinutes(15);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(Interval);
        do
        {
            try
            {
                await using var scope = scopeFactory.CreateAsyncScope();
                var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
                db.DisableTenantFilter(); // proceso de sistema: recorre todos los tenants
                var count = await LeaveScheduler.ApplyDueAsync(db, ct: stoppingToken);
                if (count > 0)
                    logger.LogInformation("HumanFlow: {Count} licencia(s) programada(s) comenzaron hoy.", count);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                logger.LogError(ex, "HumanFlow: error al activar licencias programadas.");
            }
        }
        while (await timer.WaitForNextTickAsync(stoppingToken));
    }
}
