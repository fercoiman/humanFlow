using HumanFlow.Domain.Employees;
using HumanFlow.Web.Components.Pages.Employees;
using Microsoft.EntityFrameworkCore;

namespace HumanFlow.Web.Data.Reports;

/// <summary>Sueldo vigente de un activo. Monto y moneda null = sin sueldo cargado.</summary>
public sealed record PayrollRow(Guid EmployeeId, string EmployeeNumber, string Name, string Position, string Unit, string Workplace,
    DateOnly? EffectiveDate, Currency? LocalCurrency, decimal? Local, decimal? Usd);

/// <summary>Subtotal de una moneda local (nunca se suman pesos argentinos con uruguayos).</summary>
public sealed record CurrencyTotal(Currency Currency, int Employees, decimal Local, decimal Usd);

public sealed record PayrollMonth(DateOnly Month, int Employees, decimal Usd, IReadOnlyList<CurrencyTotal> ByCurrency);

public sealed record RaiseRow(Guid EmployeeId, string EmployeeNumber, string Name, DateOnly EffectiveDate, string Reason,
    Currency LocalCurrency, Currency PreviousLocalCurrency, decimal PreviousLocal, decimal NewLocal, decimal? LocalPercent,
    decimal PreviousUsd, decimal NewUsd, decimal UsdPercent);

public sealed record PositionPayRow(string Position, Currency LocalCurrency, int Employees,
    decimal MinLocal, decimal AvgLocal, decimal MaxLocal, decimal MinUsd, decimal AvgUsd, decimal MaxUsd);

/// <summary>
/// Informes de sueldos sobre una foto del tenant. Quién estaba activo y en qué puesto, área y sede sale de
/// <see cref="HeadcountReport"/>; acá solo se suma el sueldo vigente de cada uno (moneda local y USD guardados al cargarlo).
/// </summary>
public sealed class CompensationReport
{
    private readonly HeadcountReport _headcount;
    private readonly ILookup<Guid, SalaryHistory> _salaries; // por legajo, ordenados por vigencia
    private readonly Dictionary<Guid, (string Number, string Name)> _employees;

    private CompensationReport(HeadcountReport headcount, ILookup<Guid, SalaryHistory> salaries, Dictionary<Guid, (string, string)> employees)
    {
        _headcount = headcount;
        _salaries = salaries;
        _employees = employees;
    }

    /// <param name="headcount">Foto de dotación ya cargada por la página (evita cargarla de nuevo).</param>
    public static async Task<CompensationReport> LoadAsync(ApplicationDbContext db, Guid tenantId, HeadcountReport? headcount = null)
    {
        headcount ??= await HeadcountReport.LoadAsync(db, tenantId);
        var salaries = (await db.SalaryHistories.Where(s => s.TenantId == tenantId && !s.IsDeleted).ToListAsync())
            .OrderBy(s => s.EffectiveDate).ThenBy(s => s.CreatedAt)
            .ToLookup(s => s.EmployeeId);
        var employees = await db.Employees.Where(e => e.TenantId == tenantId && !e.IsDeleted)
            .ToDictionaryAsync(e => e.Id, e => (e.EmployeeNumber, $"{e.FirstName} {e.LastName}"));
        return new CompensationReport(headcount, salaries, employees);
    }

    // ── Nómina ─────────────────────────────────────────────────────────

    public IReadOnlyList<PayrollRow> Payroll(DateOnly at)
        => _headcount.Active(at, HeadcountFilter.None).Select(a =>
        {
            var s = InForce(a.EmployeeId, at);
            return new PayrollRow(a.EmployeeId, a.EmployeeNumber, a.Name, a.Position, a.Unit, a.Workplace,
                s?.EffectiveDate, s?.LocalCurrency, s?.GrossAmountLocal, s?.GrossAmountUSD);
        }).ToList();

    public IReadOnlyList<CurrencyTotal> Totals(DateOnly at) => Totals(Payroll(at));

    // ── Masa salarial ──────────────────────────────────────────────────

    /// <summary>Sueldos vigentes al último día de cada mes; del mes más viejo al más nuevo.</summary>
    public IReadOnlyList<PayrollMonth> Monthly(DateOnly lastMonth, int months = 12)
    {
        var last = new DateOnly(lastMonth.Year, lastMonth.Month, 1);
        return Enumerable.Range(0, months).Select(i => last.AddMonths(i - months + 1)).Select(month =>
        {
            var totals = Totals(Payroll(month.AddMonths(1).AddDays(-1)));
            return new PayrollMonth(month, totals.Sum(t => t.Employees), totals.Sum(t => t.Usd), totals);
        }).ToList();
    }

    // ── Aumentos ───────────────────────────────────────────────────────

    /// <summary>Cambios de sueldo con vigencia en el período, sin el de ingreso, contra el sueldo anterior del legajo.</summary>
    public IReadOnlyList<RaiseRow> Raises(DateOnly from, DateOnly to)
    {
        var rows = new List<RaiseRow>();
        foreach (var group in _salaries)
        {
            if (!_employees.TryGetValue(group.Key, out var employee)) continue;
            SalaryHistory? previous = null;
            foreach (var s in group)
            {
                if (previous is not null && s.ChangeReason != SalaryChangeReason.Ingreso && s.EffectiveDate >= from && s.EffectiveDate <= to)
                    rows.Add(new RaiseRow(group.Key, employee.Number, employee.Name, s.EffectiveDate, EmployeeLabels.SalaryReason(s.ChangeReason),
                        s.LocalCurrency, previous.LocalCurrency, previous.GrossAmountLocal, s.GrossAmountLocal,
                        previous.LocalCurrency == s.LocalCurrency ? Percent(previous.GrossAmountLocal, s.GrossAmountLocal) : null,
                        previous.GrossAmountUSD, s.GrossAmountUSD, Percent(previous.GrossAmountUSD, s.GrossAmountUSD) ?? 0m));
                previous = s;
            }
        }
        return rows.OrderBy(r => r.EffectiveDate).ThenBy(r => r.EmployeeNumber).ToList();
    }

    // ── Sueldos por puesto ─────────────────────────────────────────────

    /// <summary>Por puesto a la fecha y moneda local (no se promedian monedas distintas).</summary>
    public IReadOnlyList<PositionPayRow> ByPosition(DateOnly at)
        => Payroll(at).Where(r => r.LocalCurrency is not null)
            .GroupBy(r => (r.Position, Currency: r.LocalCurrency!.Value))
            .Select(g => new PositionPayRow(g.Key.Position, g.Key.Currency, g.Count(),
                g.Min(r => r.Local!.Value), Math.Round(g.Average(r => r.Local!.Value), 2), g.Max(r => r.Local!.Value),
                g.Min(r => r.Usd!.Value), Math.Round(g.Average(r => r.Usd!.Value), 2), g.Max(r => r.Usd!.Value)))
            .OrderBy(r => r.Position).ThenBy(r => r.LocalCurrency)
            .ToList();

    // ── Apoyo ──────────────────────────────────────────────────────────

    private SalaryHistory? InForce(Guid employeeId, DateOnly at) => _salaries[employeeId].LastOrDefault(s => s.EffectiveDate <= at);

    private static IReadOnlyList<CurrencyTotal> Totals(IEnumerable<PayrollRow> rows)
        => rows.Where(r => r.LocalCurrency is not null)
            .GroupBy(r => r.LocalCurrency!.Value)
            .Select(g => new CurrencyTotal(g.Key, g.Count(), g.Sum(r => r.Local!.Value), g.Sum(r => r.Usd!.Value)))
            .OrderBy(t => t.Currency)
            .ToList();

    private static decimal? Percent(decimal previous, decimal current)
        => previous == 0 ? null : Math.Round((current / previous - 1) * 100, 1);
}
