using HumanFlow.Domain.Employees;
using HumanFlow.Domain.Labor;
using HumanFlow.Domain.Organization;
using HumanFlow.Domain.Reports;
using HumanFlow.Web.Components.Pages.Employees;
using Microsoft.EntityFrameworkCore;

namespace HumanFlow.Web.Data.Reports;

public sealed record AbsenceRow(Guid EmployeeId, string EmployeeNumber, string Name, string Unit, string Workplace,
    LeaveType Type, string TypeLabel, DateOnly Start, DateOnly? Return, int WorkingDaysInPeriod);

/// <summary>Saldo de vacaciones según la ley del país del empleado (AR: días corridos; UY: sin domingos ni feriados). <c>Entitled</c>/<c>Pending</c> null = sin regla legal cargada para su país.</summary>
public sealed record VacationBalanceRow(Guid EmployeeId, string EmployeeNumber, string Name, string Unit, string Workplace,
    string Seniority, int? Entitled, int Taken, int? Pending);

public sealed record AbsenteeismMonth(DateOnly Month, int LostDays, int SicknessDays, int PossibleDays, decimal Rate);

public sealed record LostDaysRow(string Label, int Days);

/// <summary>
/// Informes de licencias y vacaciones de un tenant sobre una foto de sus datos. Los días hábiles salen del
/// calendario de cada empleado (feriados de su lugar de trabajo en cada fecha), como en el legajo.
/// </summary>
public sealed class LeaveReport
{
    private const string Unassigned = "Sin asignar";

    private sealed record Person(Employee Employee, IReadOnlyList<EmploymentPeriod> Periods, IReadOnlyList<EmployeeLeave> Leaves,
        EmployeeCalendar Calendar, string Unit);

    private readonly List<Person> _people;
    private readonly ConventionTerms _terms;

    private LeaveReport(List<Person> people, ConventionTerms terms)
    {
        _people = people;
        _terms = terms;
    }

    public static async Task<LeaveReport> LoadAsync(ApplicationDbContext db, Guid tenantId)
    {
        var tenantCountry = await db.Tenants.Where(t => t.Id == tenantId).Select(t => t.CountryCode).FirstOrDefaultAsync();
        var employees = await db.Employees
            .Where(e => e.TenantId == tenantId && !e.IsDeleted && e.Status != EmployeeStatus.Draft).ToListAsync();
        var terminations = (await db.TerminationRecords.Where(t => t.TenantId == tenantId && !t.IsDeleted).ToListAsync())
            .ToLookup(t => t.EmployeeId);
        var rehires = (await db.EmployeeEvents
                .Where(e => e.TenantId == tenantId && !e.IsDeleted && e.EventType == EmployeeEventTypes.Rehired)
                .Select(e => new { e.EmployeeId, e.OccurredAt }).ToListAsync())
            .ToLookup(r => r.EmployeeId, r => DateOnly.FromDateTime(r.OccurredAt.UtcDateTime));
        var leaves = (await db.EmployeeLeaves.Where(l => l.TenantId == tenantId && !l.IsDeleted).ToListAsync()).ToLookup(l => l.EmployeeId);
        var workplaces = (await db.EmployeeWorkplaces.Where(w => w.TenantId == tenantId && !w.IsDeleted).OrderBy(w => w.StartDate).ToListAsync())
            .ToLookup(w => w.EmployeeId);
        var locations = await db.WorkLocations.Where(l => l.TenantId == tenantId).ToDictionaryAsync(l => l.Id);
        var holidays = await db.Holidays
            .Where(h => h.TenantId == tenantId && !h.IsDeleted && h.IsDayOff)
            .Select(h => new HolidayEntry(h.Date, h.CountryCode, h.StateName, h.IsDayOff)).ToListAsync();
        var units = await db.OrganizationUnits.Where(u => u.TenantId == tenantId).ToDictionaryAsync(u => u.Id, u => u.Name);
        var terms = (await db.TenantLaborSettings.FirstOrDefaultAsync(s => s.TenantId == tenantId && !s.IsDeleted))?.ToTerms()
                    ?? ConventionTerms.Law;

        var people = employees.Select(e => new Person(
                e,
                EmploymentPeriods.Build(e.HireDate, rehires[e.Id], HeadcountReport.ExitDates(e, terminations[e.Id])),
                leaves[e.Id].ToList(),
                new EmployeeCalendar(workplaces[e.Id].ToList(), locations, holidays, tenantCountry),
                e.OrganizationUnitId is Guid u && units.TryGetValue(u, out var name) ? name : Unassigned))
            .ToList();
        return new LeaveReport(people, terms);
    }

    // ── Ausentes ───────────────────────────────────────────────────────

    /// <summary>Licencias que se superponen con el período, con sus días hábiles dentro de él.</summary>
    public IReadOnlyList<AbsenceRow> Absences(DateOnly from, DateOnly to, LeaveType? type)
        => _people
            .SelectMany(p => p.Leaves
                .Where(l => (type is null || l.Type == type) && l.StartDate <= to && EndOf(l, to) > from)
                .Select(l => (Person: p, Leave: l)))
            .OrderBy(x => x.Leave.StartDate).ThenBy(x => x.Person.Employee.EmployeeNumber)
            .Select(x => new AbsenceRow(
                x.Person.Employee.Id, x.Person.Employee.EmployeeNumber, $"{x.Person.Employee.FirstName} {x.Person.Employee.LastName}",
                x.Person.Unit, WorkplaceText(x.Person, x.Leave.StartDate), x.Leave.Type, LeaveText.TypeName(x.Leave.Type),
                x.Leave.StartDate, x.Leave.ReturnDate ?? x.Leave.ExpectedReturnDate, WorkingDays(x.Person, x.Leave, from, to)))
            .ToList();

    // ── Saldo de vacaciones ────────────────────────────────────────────

    public IReadOnlyList<VacationBalanceRow> VacationBalances(int year)
    {
        var jan1 = new DateOnly(year, 1, 1);
        var dec31 = new DateOnly(year, 12, 31);
        var rows = new List<VacationBalanceRow>();
        foreach (var p in _people.OrderBy(p => p.Employee.EmployeeNumber))
        {
            var period = p.Periods.LastOrDefault(x => x.Start <= dec31 && (x.End is null || x.End >= jan1));
            if (period is null) continue;

            var lawDate = period.End is DateOnly end && end < dec31 ? end : dec31;
            // Ley de licencias del país que rige al empleado (AR: LCT; UY: Ley 12.590); sin ley cargada, solo lo tomado
            var law = LeaveLaws.For(p.Calendar.LawCountryAt(lawDate));
            var records = p.Leaves.Select(l => new LeaveRecord(l.Type, l.StartDate, l.ReturnDate ?? l.ExpectedReturnDate, l.VacationYear)).ToList();
            var nonWorking = p.Calendar.NonWorkingDays(jan1, dec31.AddYears(1)); // en Uruguay se goza al año siguiente
            var taken = law?.VacationDaysTaken(records, year, nonWorking) ?? ArgentinaLct.VacationDaysTaken(records, year);
            int? entitled = law?.VacationEntitlement(p.Employee.SeniorityDate ?? period.Start, period.Start, year,
                p.Calendar.NonWorkingDays(jan1, dec31), _terms.ExtraVacationDays);
            rows.Add(new VacationBalanceRow(
                p.Employee.Id, p.Employee.EmployeeNumber, $"{p.Employee.FirstName} {p.Employee.LastName}", p.Unit,
                WorkplaceText(p, lawDate),
                HeadcountMath.SeniorityBand(p.Employee.SeniorityDate ?? p.Periods[0].Start, dec31),
                entitled, taken, entitled - taken));
        }
        return rows;
    }

    // ── Ausentismo ─────────────────────────────────────────────────────

    /// <summary>Últimos <paramref name="months"/> meses hasta el de <paramref name="lastMonth"/>. Sin vacaciones.</summary>
    public IReadOnlyList<AbsenteeismMonth> Absenteeism(DateOnly lastMonth, int months = 12)
    {
        var last = new DateOnly(lastMonth.Year, lastMonth.Month, 1);
        return Enumerable.Range(0, months).Select(i => last.AddMonths(i - months + 1)).Select(month =>
        {
            var end = month.AddMonths(1).AddDays(-1);
            var absences = Absences(month, end, null).Where(a => a.Type != LeaveType.Vacation).ToList();
            var lost = absences.Sum(a => a.WorkingDaysInPeriod);
            var possible = _people.Sum(p => PossibleDays(p, month, end));
            return new AbsenteeismMonth(month, lost,
                absences.Where(a => a.Type == LeaveType.Sickness).Sum(a => a.WorkingDaysInPeriod),
                possible, possible == 0 ? 0m : Math.Round(lost * 100m / possible, 1));
        }).ToList();
    }

    public IReadOnlyList<LostDaysRow> LostDaysByType(DateOnly from, DateOnly to) => Lost(from, to, a => a.TypeLabel);

    public IReadOnlyList<LostDaysRow> LostDaysByUnit(DateOnly from, DateOnly to) => Lost(from, to, a => a.Unit);

    public IReadOnlyList<LostDaysRow> LostDaysByWorkplace(DateOnly from, DateOnly to)
        => Lost(from, to, a => a.Workplace.StartsWith("Remoto", StringComparison.Ordinal) ? "Remoto" : a.Workplace);

    // ── Apoyo ──────────────────────────────────────────────────────────

    private IReadOnlyList<LostDaysRow> Lost(DateOnly from, DateOnly to, Func<AbsenceRow, string> key)
        => Absences(from, to, null).Where(a => a.Type != LeaveType.Vacation && a.WorkingDaysInPeriod > 0)
            .GroupBy(key).Select(g => new LostDaysRow(g.Key, g.Sum(a => a.WorkingDaysInPeriod)))
            .OrderByDescending(r => r.Days).ThenBy(r => r.Label).ToList();

    /// <summary>Fin (exclusivo) de la licencia: regreso, regreso previsto o el día siguiente al corte.</summary>
    private static DateOnly EndOf(EmployeeLeave l, DateOnly cutoff) => l.ReturnDate ?? l.ExpectedReturnDate ?? cutoff.AddDays(1);

    private static int WorkingDays(Person p, EmployeeLeave l, DateOnly from, DateOnly to)
    {
        var start = l.StartDate > from ? l.StartDate : from;
        var end = EndOf(l, to);
        var endExclusive = end < to.AddDays(1) ? end : to.AddDays(1);
        return endExclusive <= start ? 0
            : ArgentinaLct.CountWorkingDays(start, endExclusive, p.Calendar.NonWorkingDays(start, endExclusive.AddDays(-1)));
    }

    /// <summary>Días hábiles del mes en que el empleado estuvo empleado.</summary>
    private static int PossibleDays(Person p, DateOnly month, DateOnly end)
        => p.Periods.Where(x => x.Start <= end && (x.End is null || x.End >= month)).Sum(x =>
        {
            var start = x.Start > month ? x.Start : month;
            var stop = x.End is DateOnly e && e < end ? e : end;
            return ArgentinaLct.CountWorkingDays(start, stop.AddDays(1), p.Calendar.NonWorkingDays(start, stop));
        });

    private static string WorkplaceText(Person p, DateOnly at)
        => p.Calendar.Current(at) is { } wp ? WorkplaceService.Describe(wp, p.Calendar.Locations) : Unassigned;
}
