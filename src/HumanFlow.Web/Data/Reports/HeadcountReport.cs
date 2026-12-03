using HumanFlow.Domain.Employees;
using HumanFlow.Domain.Organization;
using HumanFlow.Domain.Reports;
using HumanFlow.Web.Components.Pages.Employees;
using Microsoft.EntityFrameworkCore;

namespace HumanFlow.Web.Data.Reports;

public sealed record HeadcountFilter(Guid? WorkLocationId, Guid? OrganizationUnitId, Guid? JobPositionId)
{
    public static HeadcountFilter None { get; } = new(null, null, null);
}

public sealed record ActiveRow(Guid EmployeeId, string EmployeeNumber, string Name, string Position, string Unit, string Workplace,
    DateOnly HireDate, string Seniority, bool OnLeave);

public sealed record ExitRow(Guid EmployeeId, string EmployeeNumber, string Name, string Position, string Unit, string Workplace,
    DateOnly ExitDate, string ExitType, string SeniorityAtExit, ExitCategory Category);

public sealed record GroupRow(string Label, int Count, decimal Percent);

public sealed record MonthRow(DateOnly Month, int HeadcountAtEnd, int Exits, decimal TurnoverRate, int VoluntaryExits, int InvoluntaryExits);

/// <summary>
/// Informes de dotación de un tenant, calculados sobre una foto de sus datos (una consulta por tabla al cargar).
/// Todo se resuelve a una fecha: quién estaba empleado, en qué puesto, área y sede, según el historial.
/// </summary>
public sealed class HeadcountReport
{
    private const string Unassigned = "Sin asignar";
    private const string Remote = "Remoto";

    private sealed record Person(
        Employee Employee,
        IReadOnlyList<EmploymentPeriod> Periods,
        IReadOnlyList<PositionHistory> Positions,
        IReadOnlyList<EmployeeWorkplace> Workplaces,
        IReadOnlyList<EmployeeLeave> Leaves);

    private sealed record Place(string Position, string Unit, Guid? PositionId, Guid? UnitId, EmployeeWorkplace? Workplace);

    private readonly List<Person> _people;
    private readonly List<(Person Person, TerminationRecord Exit)> _exits;
    private readonly Dictionary<Guid, string> _positions;
    private readonly Dictionary<Guid, string> _units;
    private readonly Dictionary<Guid, WorkLocation> _locations;

    private HeadcountReport(List<Person> people, List<(Person, TerminationRecord)> exits,
        Dictionary<Guid, string> positions, Dictionary<Guid, string> units, Dictionary<Guid, WorkLocation> locations)
    {
        _people = people;
        _exits = exits;
        _positions = positions;
        _units = units;
        _locations = locations;
    }

    public static async Task<HeadcountReport> LoadAsync(ApplicationDbContext db, Guid tenantId)
    {
        var employees = await db.Employees
            .Where(e => e.TenantId == tenantId && !e.IsDeleted && e.Status != EmployeeStatus.Draft).ToListAsync();
        var terminations = await db.TerminationRecords.Where(t => t.TenantId == tenantId && !t.IsDeleted).ToListAsync();
        var rehires = await db.EmployeeEvents
            .Where(e => e.TenantId == tenantId && !e.IsDeleted && e.EventType == EmployeeEventTypes.Rehired)
            .Select(e => new { e.EmployeeId, e.OccurredAt }).ToListAsync();
        var positions = await db.PositionHistories.Where(p => p.TenantId == tenantId && !p.IsDeleted).ToListAsync();
        var workplaces = await db.EmployeeWorkplaces.Where(w => w.TenantId == tenantId && !w.IsDeleted).ToListAsync();
        var leaves = await db.EmployeeLeaves.Where(l => l.TenantId == tenantId && !l.IsDeleted).ToListAsync();

        var exitsBy = terminations.ToLookup(t => t.EmployeeId);
        // Reingreso: OccurredAt es el mediodía UTC de la fecha
        var rehiresBy = rehires.ToLookup(r => r.EmployeeId, r => DateOnly.FromDateTime(r.OccurredAt.UtcDateTime));
        var positionsBy = positions.ToLookup(p => p.EmployeeId);
        var workplacesBy = workplaces.ToLookup(w => w.EmployeeId);
        var leavesBy = leaves.ToLookup(l => l.EmployeeId);

        var people = employees.Select(e => new Person(
                e,
                EmploymentPeriods.Build(e.HireDate, rehiresBy[e.Id], ExitDates(e, exitsBy[e.Id])),
                positionsBy[e.Id].ToList(),
                workplacesBy[e.Id].ToList(),
                leavesBy[e.Id].ToList()))
            .ToList();
        var byId = people.ToDictionary(p => p.Employee.Id);
        var exits = terminations.Where(t => byId.ContainsKey(t.EmployeeId)).Select(t => (byId[t.EmployeeId], t)).ToList();

        return new HeadcountReport(
            people, exits,
            await db.JobPositions.Where(p => p.TenantId == tenantId).ToDictionaryAsync(p => p.Id, p => p.Title),
            await db.OrganizationUnits.Where(u => u.TenantId == tenantId).ToDictionaryAsync(u => u.Id, u => u.Name),
            await db.WorkLocations.Where(l => l.TenantId == tenantId).ToDictionaryAsync(l => l.Id));
    }

    // ── Opciones de filtro ─────────────────────────────────────────────

    public IReadOnlyList<(Guid Id, string Name)> UnitOptions => _units.Select(u => (u.Key, u.Value)).OrderBy(u => u.Value).ToList();

    public IReadOnlyList<(Guid Id, string Name)> PositionOptions => _positions.Select(p => (p.Key, p.Value)).OrderBy(p => p.Value).ToList();

    public IReadOnlyList<(Guid Id, string Name)> WorkplaceOptions
        => _locations.Values.Where(l => !l.IsDeleted).Select(l => (l.Id, l.Name)).OrderBy(l => l.Name).ToList();

    // ── Informes ───────────────────────────────────────────────────────

    /// <summary>Ingresos del período: altas y reingresos (inicios de un período de empleo).</summary>
    public int HiresBetween(DateOnly from, DateOnly to)
        => _people.Sum(p => p.Periods.Count(x => x.Start >= from && x.Start <= to));

    public IReadOnlyList<ActiveRow> Active(DateOnly at, HeadcountFilter filter)
        => ActiveOn(at)
            .Select(p => (Person: p, Place: PlaceAt(p, at)))
            .Where(x => Matches(x.Place, filter))
            .OrderBy(x => x.Person.Employee.EmployeeNumber)
            .Select(x => new ActiveRow(
                x.Person.Employee.Id, x.Person.Employee.EmployeeNumber, NameOf(x.Person.Employee),
                x.Place.Position, x.Place.Unit, WorkplaceText(x.Place.Workplace),
                x.Person.Periods[0].Start,
                HeadcountMath.SeniorityBand(SinceOf(x.Person, at), at),
                x.Person.Leaves.Any(l => l.StartDate <= at && at < (l.ReturnDate ?? l.ExpectedReturnDate ?? DateOnly.MaxValue))))
            .ToList();

    public IReadOnlyList<ExitRow> Exits(DateOnly from, DateOnly to)
        => _exits.Where(x => x.Exit.ExitDate >= from && x.Exit.ExitDate <= to)
            .OrderBy(x => x.Exit.ExitDate).ThenBy(x => x.Person.Employee.EmployeeNumber)
            .Select(x =>
            {
                var place = PlaceAt(x.Person, x.Exit.ExitDate);
                return new ExitRow(
                    x.Person.Employee.Id, x.Person.Employee.EmployeeNumber, NameOf(x.Person.Employee),
                    place.Position, place.Unit, WorkplaceText(place.Workplace), x.Exit.ExitDate,
                    EmployeeLabels.ExitTypeName(x.Exit.ExitType),
                    HeadcountMath.SeniorityBand(SinceOf(x.Person, x.Exit.ExitDate), x.Exit.ExitDate),
                    HeadcountMath.Categorize(x.Exit.ExitType));
            })
            .ToList();

    /// <summary>Períodos de empleo de un legajo (vacío si no cuenta: borrador, borrado o de otro tenant).</summary>
    internal IReadOnlyList<EmploymentPeriod> PeriodsOf(Guid employeeId)
        => _people.FirstOrDefault(p => p.Employee.Id == employeeId)?.Periods ?? [];

    /// <summary>Área del legajo en una fecha (según el historial de puestos).</summary>
    internal string UnitAt(Guid employeeId, DateOnly at)
        => _people.FirstOrDefault(p => p.Employee.Id == employeeId) is { } person ? PlaceAt(person, at).Unit : Unassigned;

    public IReadOnlyList<GroupRow> ByUnit(DateOnly at)
        => Group(ActiveOn(at).Select(p => PlaceAt(p, at).Unit));

    public IReadOnlyList<GroupRow> ByWorkplace(DateOnly at)
        => Group(ActiveOn(at).Select(p => WorkplaceGroup(PlaceAt(p, at).Workplace)));

    public IReadOnlyList<GroupRow> BySeniority(DateOnly at)
    {
        var active = ActiveOn(at).ToList();
        var counts = active.GroupBy(p => HeadcountMath.SeniorityBand(SinceOf(p, at), at)).ToDictionary(g => g.Key, g => g.Count());
        return HeadcountMath.SeniorityBands
            .Select(b => new GroupRow(b, counts.GetValueOrDefault(b), Percent(counts.GetValueOrDefault(b), active.Count)))
            .ToList();
    }

    /// <summary>Últimos <paramref name="months"/> meses hasta el de <paramref name="lastMonth"/>, del más viejo al más nuevo.</summary>
    public IReadOnlyList<MonthRow> Monthly(DateOnly lastMonth, int months = 12)
    {
        var last = FirstOfMonth(lastMonth);
        return Enumerable.Range(0, months).Select(i => last.AddMonths(i - months + 1)).Select(month =>
        {
            var end = month.AddMonths(1).AddDays(-1);
            var exits = ExitsBetween(month, end).ToList();
            var atStart = CountActive(month);
            var atEnd = CountActive(end);
            return new MonthRow(month, atEnd, exits.Count,
                HeadcountMath.TurnoverRate(exits.Count, (atStart + atEnd) / 2.0),
                exits.Count(t => HeadcountMath.Categorize(t.ExitType) == ExitCategory.Voluntary),
                exits.Count(t => HeadcountMath.Categorize(t.ExitType) == ExitCategory.Involuntary));
        }).ToList();
    }

    /// <summary>Bajas de los 12 meses hasta <paramref name="lastMonth"/> sobre el promedio de los 13 cierres de mes.</summary>
    public decimal AnnualTurnover(DateOnly lastMonth)
    {
        var last = FirstOfMonth(lastMonth);
        var from = last.AddMonths(-11);
        var to = last.AddMonths(1).AddDays(-1);
        var average = Enumerable.Range(0, 13).Select(i => CountActive(last.AddMonths(i - 11).AddDays(-1))).Average();
        return HeadcountMath.TurnoverRate(ExitsBetween(from, to).Count(), average);
    }

    // ── Apoyo ──────────────────────────────────────────────────────────

    private IEnumerable<Person> ActiveOn(DateOnly at) => _people.Where(p => EmploymentPeriods.IsActiveOn(p.Periods, at));

    private int CountActive(DateOnly at) => ActiveOn(at).Count();

    private IEnumerable<TerminationRecord> ExitsBetween(DateOnly from, DateOnly to)
        => _exits.Where(x => x.Exit.ExitDate >= from && x.Exit.ExitDate <= to).Select(x => x.Exit);

    /// <summary>Puesto, área y sede vigentes en la fecha; sin historial, los valores actuales del legajo.</summary>
    private Place PlaceAt(Person p, DateOnly at)
    {
        var history = p.Positions.Where(h => h.StartDate <= at && (h.EndDate is null || at <= h.EndDate)).MaxBy(h => h.StartDate);
        var positionId = history is not null ? history.JobPositionId : p.Employee.JobPositionId;
        var unitId = history is not null ? history.OrganizationUnitId : p.Employee.OrganizationUnitId;
        var workplace = p.Workplaces.Where(w => w.StartDate <= at && (w.EndDate is null || at <= w.EndDate)).MaxBy(w => w.StartDate);
        return new Place(
            positionId is Guid pid && _positions.TryGetValue(pid, out var position) ? position : Unassigned,
            unitId is Guid uid && _units.TryGetValue(uid, out var unit) ? unit : Unassigned,
            positionId, unitId, workplace);
    }

    private static bool Matches(Place place, HeadcountFilter f)
        => (f.WorkLocationId is null || (place.Workplace is { Mode: WorkMode.OnSite } w && w.WorkLocationId == f.WorkLocationId))
           && (f.OrganizationUnitId is null || place.UnitId == f.OrganizationUnitId)
           && (f.JobPositionId is null || place.PositionId == f.JobPositionId);

    private string WorkplaceText(EmployeeWorkplace? wp) => wp is null ? Unassigned : WorkplaceService.Describe(wp, _locations);

    private string WorkplaceGroup(EmployeeWorkplace? wp) => wp switch
    {
        null => Unassigned,
        { Mode: WorkMode.Remote } => Remote,
        { WorkLocationId: Guid id } when _locations.TryGetValue(id, out var l) => l.Name,
        _ => Unassigned
    };

    private static IReadOnlyList<GroupRow> Group(IEnumerable<string> labels)
    {
        var list = labels.ToList();
        return list.GroupBy(l => l)
            .Select(g => new GroupRow(g.Key, g.Count(), Percent(g.Count(), list.Count)))
            .OrderByDescending(g => g.Count).ThenBy(g => g.Label)
            .ToList();
    }

    private static decimal Percent(int count, int total) => total == 0 ? 0m : Math.Round(count * 100m / total, 1);

    /// <summary>Fecha desde la que se cuenta la antigüedad; legajos viejos sin ingreso usan la fecha de referencia.</summary>
    private static DateOnly SinceOf(Person p, DateOnly fallback)
        => p.Employee.SeniorityDate ?? (p.Periods.Count > 0 ? p.Periods[0].Start : fallback);

    /// <summary>Bajas registradas; un legajo de baja sin registro (dato viejo) usa su fecha de egreso.</summary>
    internal static IEnumerable<DateOnly> ExitDates(Employee e, IEnumerable<TerminationRecord> records)
    {
        var dates = records.Select(t => t.ExitDate).ToList();
        if (dates.Count == 0 && e.Status is EmployeeStatus.Terminated or EmployeeStatus.Archived && e.TerminationDate is DateOnly end)
            dates.Add(end);
        return dates;
    }

    private static string NameOf(Employee e) => $"{e.FirstName} {e.LastName}";

    private static DateOnly FirstOfMonth(DateOnly d) => new(d.Year, d.Month, 1);
}
