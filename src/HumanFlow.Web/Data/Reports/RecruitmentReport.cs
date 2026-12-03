using HumanFlow.Domain.Employees;
using HumanFlow.Domain.Recruitment;
using HumanFlow.Web.Components.Pages.Employees;
using HumanFlow.Web.Components.Shared;
using Microsoft.EntityFrameworkCore;

namespace HumanFlow.Web.Data.Reports;

public sealed record RequisitionRow(string Number, string Title, string Position, string Unit, string Status,
    DateOnly? OpenDate, DateOnly? TargetDate, DateOnly? ClosedDate, int Vacancies, int Hired, int? DaysOpen, bool Overdue);

public sealed record TimeToHireRow(string RequisitionNumber, string Title, string Position, string Unit,
    string EmployeeNumber, string Name, DateOnly OpenDate, DateOnly HireDate, int Days);

public sealed record CountRow(string Label, int Count, decimal Percent);

public sealed record SourceRow(string Source, int Applications, int Hired, decimal HireRate);

public sealed record UnitRatingRow(string Unit, int Reviews, decimal Average);

public sealed record MissingReviewRow(string EmployeeNumber, string Name, string Unit, string Position);

/// <summary>Informes de reclutamiento y de desempeño sobre una foto del tenant.</summary>
public sealed class RecruitmentReport
{
    private const string Unassigned = "Sin asignar";

    private readonly HeadcountReport _headcount;
    private readonly List<JobRequisition> _requisitions;
    private readonly List<(JobApplication Application, CandidateSource Source)> _applications;
    private readonly List<PerformanceReview> _reviews;
    private readonly Dictionary<Guid, Employee> _employees;
    private readonly Dictionary<Guid, string> _positions;
    private readonly Dictionary<Guid, string> _units;

    private RecruitmentReport(HeadcountReport headcount, List<JobRequisition> requisitions,
        List<(JobApplication, CandidateSource)> applications, List<PerformanceReview> reviews,
        Dictionary<Guid, Employee> employees, Dictionary<Guid, string> positions, Dictionary<Guid, string> units)
    {
        _headcount = headcount;
        _requisitions = requisitions;
        _applications = applications;
        _reviews = reviews;
        _employees = employees;
        _positions = positions;
        _units = units;
    }

    /// <param name="headcount">Foto de dotación ya cargada por la página (evita cargarla de nuevo).</param>
    public static async Task<RecruitmentReport> LoadAsync(ApplicationDbContext db, Guid tenantId, HeadcountReport? headcount = null)
    {
        headcount ??= await HeadcountReport.LoadAsync(db, tenantId);
        var requisitions = await db.JobRequisitions.AsNoTracking().Where(r => r.TenantId == tenantId && !r.IsDeleted).ToListAsync();
        var sources = await db.Candidates.AsNoTracking().Where(c => c.TenantId == tenantId && !c.IsDeleted)
            .ToDictionaryAsync(c => c.Id, c => c.Source);
        var applications = (await db.JobApplications.AsNoTracking().Where(a => a.TenantId == tenantId && !a.IsDeleted).ToListAsync())
            .Select(a => (a, sources.GetValueOrDefault(a.CandidateId, CandidateSource.Other))).ToList();
        var reviews = await db.PerformanceReviews.AsNoTracking().Where(r => r.TenantId == tenantId && !r.IsDeleted).ToListAsync();
        var employees = await db.Employees.AsNoTracking().Where(e => e.TenantId == tenantId && !e.IsDeleted).ToDictionaryAsync(e => e.Id);
        var positions = await db.JobPositions.AsNoTracking().Where(p => p.TenantId == tenantId).ToDictionaryAsync(p => p.Id, p => p.Title);
        var units = await db.OrganizationUnits.AsNoTracking().Where(u => u.TenantId == tenantId).ToDictionaryAsync(u => u.Id, u => u.Name);
        return new RecruitmentReport(headcount, requisitions, applications, reviews, employees, positions, units);
    }

    // ── Búsquedas ──────────────────────────────────────────────────────

    /// <summary>Búsquedas abiertas en algún momento del período; los días abiertos llegan hasta el cierre o el fin del período.</summary>
    public IReadOnlyList<RequisitionRow> Requisitions(DateOnly from, DateOnly to)
        => _requisitions
            .Where(r => r.OpenDate is DateOnly open && open <= to && (r.ClosedDate is null || r.ClosedDate >= from))
            .OrderBy(r => r.OpenDate).ThenBy(r => r.RequisitionNumber)
            .Select(r =>
            {
                var end = r.ClosedDate is DateOnly closed && closed < to ? closed : to;
                var hired = HiredCount(r.Id);
                return new RequisitionRow(r.RequisitionNumber, r.Title, Name(_positions, r.JobPositionId), Name(_units, r.OrganizationUnitId),
                    RecruitmentLabels.RequisitionStatus(r.Status), r.OpenDate, r.TargetFillDate, r.ClosedDate, r.VacanciesCount, hired,
                    end.DayNumber - r.OpenDate!.Value.DayNumber,
                    r.TargetFillDate is DateOnly target && target < end && hired < r.VacanciesCount);
            })
            .ToList();

    /// <summary>Contratados con ingreso en el período: días desde la apertura de la búsqueda hasta el ingreso.</summary>
    public IReadOnlyList<TimeToHireRow> TimeToHire(DateOnly from, DateOnly to)
    {
        var requisitions = _requisitions.Where(r => r.OpenDate is not null).ToDictionary(r => r.Id);
        var rows = new List<TimeToHireRow>();
        foreach (var (a, _) in _applications.Where(x => x.Application.Status == JobApplicationStatus.Hired))
        {
            if (a.HiredEmployeeId is not Guid employeeId || !_employees.TryGetValue(employeeId, out var e)) continue;
            if (!requisitions.TryGetValue(a.JobRequisitionId, out var r)) continue;
            var open = r.OpenDate!.Value;
            // El ingreso que corresponde a esta búsqueda: el primero desde su apertura (contempla reingresos).
            // Sin ingreso posterior (empleado vinculado que ya trabajaba, o borrador sin períodos) no hay tiempo que medir.
            var hire = _headcount.PeriodsOf(employeeId).Select(p => (DateOnly?)p.Start).FirstOrDefault(s => s >= open);
            if (hire is not DateOnly h || h < from || h > to) continue;
            rows.Add(new TimeToHireRow(r.RequisitionNumber, r.Title, Name(_positions, r.JobPositionId), Name(_units, r.OrganizationUnitId),
                e.EmployeeNumber, $"{e.FirstName} {e.LastName}", open, h, h.DayNumber - open.DayNumber));
        }
        return rows.OrderBy(r => r.HireDate).ThenBy(r => r.EmployeeNumber).ToList();
    }

    // ── Postulaciones ──────────────────────────────────────────────────

    /// <summary>Postulaciones del período por etapa actual, en el orden del proceso (incluidas las etapas sin casos).</summary>
    public IReadOnlyList<CountRow> Funnel(DateOnly from, DateOnly to)
    {
        var apps = InPeriod(from, to).ToList();
        return Enum.GetValues<JobApplicationStatus>()
            .Select(s => (Label: RecruitmentLabels.ApplicationStatus(s), Count: apps.Count(a => a.Application.Status == s)))
            .Select(x => new CountRow(x.Label, x.Count, Percent(x.Count, apps.Count)))
            .ToList();
    }

    public IReadOnlyList<SourceRow> Sources(DateOnly from, DateOnly to)
        => InPeriod(from, to)
            .GroupBy(a => a.Source)
            .Select(g => new SourceRow(RecruitmentLabels.CandidateSource(g.Key), g.Count(),
                g.Count(a => a.Application.Status == JobApplicationStatus.Hired),
                Percent(g.Count(a => a.Application.Status == JobApplicationStatus.Hired), g.Count())))
            .OrderByDescending(s => s.Hired).ThenByDescending(s => s.Applications)
            .ToList();

    /// <summary>Rechazos del período por motivo (texto libre agrupado sin distinguir mayúsculas ni espacios).</summary>
    public IReadOnlyList<CountRow> Rejections(DateOnly from, DateOnly to)
    {
        var rejected = InPeriod(from, to).Where(a => a.Application.Status == JobApplicationStatus.Rejected)
            .OrderBy(a => a.Application.ApplicationDate).ToList();
        return rejected
            .GroupBy(a => (a.Application.RejectionReason ?? "").Trim().ToLowerInvariant())
            .Select(g => new CountRow(g.Key.Length == 0 ? "Sin motivo" : g.First().Application.RejectionReason!.Trim(), g.Count(),
                Percent(g.Count(), rejected.Count)))
            .OrderByDescending(r => r.Count).ThenBy(r => r.Label)
            .ToList();
    }

    // ── Desempeño ──────────────────────────────────────────────────────

    /// <summary>Distribución de calificaciones del año (sin borradores), de la más baja a la más alta.</summary>
    public IReadOnlyList<CountRow> Ratings(int year)
    {
        var reviews = Final(year).ToList();
        return Enum.GetValues<ReviewRating>()
            .Select(r => (Label: EmployeeLabels.Rating(r), Count: reviews.Count(x => x.OverallRating == r)))
            .Select(x => new CountRow(x.Label, x.Count, Percent(x.Count, reviews.Count)))
            .ToList();
    }

    /// <summary>Promedio de calificación (1 a 5) por área del empleado.</summary>
    public IReadOnlyList<UnitRatingRow> RatingsByUnit(int year)
        => Final(year)
            .GroupBy(r => _headcount.UnitAt(r.EmployeeId, YearEnd(year)))
            .Select(g => new UnitRatingRow(g.Key, g.Count(), Math.Round((decimal)g.Average(r => (int)r.OverallRating), 2)))
            .OrderByDescending(r => r.Average).ThenBy(r => r.Unit)
            .ToList();

    public IReadOnlyList<CountRow> ReviewStatuses(int year)
    {
        var reviews = _reviews.Where(r => r.PeriodYear == year).ToList();
        return Enum.GetValues<ReviewStatus>()
            .Select(s => (Label: EmployeeLabels.ReviewStatusName(s), Count: reviews.Count(r => r.Status == s)))
            .Select(x => new CountRow(x.Label, x.Count, Percent(x.Count, reviews.Count)))
            .ToList();
    }

    /// <summary>Activos al cierre del año (o hoy, si es el año en curso) sin ninguna evaluación de ese año.</summary>
    public IReadOnlyList<MissingReviewRow> MissingReviews(int year)
    {
        var reviewed = _reviews.Where(r => r.PeriodYear == year).Select(r => r.EmployeeId).ToHashSet();
        return _headcount.Active(YearEnd(year), HeadcountFilter.None)
            .Where(a => !reviewed.Contains(a.EmployeeId))
            .Select(a => new MissingReviewRow(a.EmployeeNumber, a.Name, a.Unit, a.Position))
            .ToList();
    }

    // ── Apoyo ──────────────────────────────────────────────────────────

    private IEnumerable<(JobApplication Application, CandidateSource Source)> InPeriod(DateOnly from, DateOnly to)
        => _applications.Where(a => a.Application.ApplicationDate >= from && a.Application.ApplicationDate <= to);

    /// <summary>Cierre del año, o hoy si es el año en curso.</summary>
    private static DateOnly YearEnd(int year)
    {
        var dec31 = new DateOnly(year, 12, 31);
        var today = DateOnly.FromDateTime(DateTime.Today);
        return dec31 < today ? dec31 : today;
    }

    private IEnumerable<PerformanceReview> Final(int year) => _reviews.Where(r => r.PeriodYear == year && r.Status != ReviewStatus.Draft);

    private int HiredCount(Guid requisitionId)
        => _applications.Count(a => a.Application.JobRequisitionId == requisitionId && a.Application.Status == JobApplicationStatus.Hired);

    private static string Name(Dictionary<Guid, string> names, Guid? id) => id is Guid g && names.TryGetValue(g, out var n) ? n : Unassigned;

    private static decimal Percent(int count, int total) => total == 0 ? 0m : Math.Round(count * 100m / total, 1);
}
