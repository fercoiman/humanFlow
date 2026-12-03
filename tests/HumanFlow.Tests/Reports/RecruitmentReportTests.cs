using HumanFlow.Domain.Employees;
using HumanFlow.Domain.Organization;
using HumanFlow.Domain.Recruitment;
using HumanFlow.Domain.Tenancy;
using HumanFlow.Web.Data;
using HumanFlow.Web.Data.Reports;
using Microsoft.EntityFrameworkCore;

namespace HumanFlow.Tests.Reports;

/// <summary>Búsquedas, tiempo de contratación, embudo y fuentes; calificaciones y cumplimiento de evaluaciones.</summary>
public sealed class RecruitmentReportTests
{
    private static DateOnly D(int y, int m, int d) => new(y, m, d);

    private sealed class Ctx
    {
        public required ApplicationDbContext Db { get; init; }
        public required Guid Tenant { get; init; }
        public required OrganizationUnit Sales { get; init; }
        private int _n;

        public Employee Hire(DateOnly hire, EmployeeStatus status = EmployeeStatus.Active)
        {
            var e = new Employee
            {
                TenantId = Tenant, EmployeeNumber = $"EMP-{++_n:000}", FirstName = "Nombre", LastName = $"Apellido{_n}",
                HireDate = hire, Status = status, OrganizationUnitId = Sales.Id
            };
            Db.Employees.Add(e);
            return e;
        }

        public JobRequisition Requisition(DateOnly? open, DateOnly? target = null, DateOnly? closed = null, int vacancies = 1)
        {
            var r = new JobRequisition
            {
                TenantId = Tenant, RequisitionNumber = $"REQ-{++_n:000}", Title = "Analista", OrganizationUnitId = Sales.Id,
                OpenDate = open, TargetFillDate = target, ClosedDate = closed, VacanciesCount = vacancies, Status = RequisitionStatus.Open
            };
            Db.JobRequisitions.Add(r);
            return r;
        }

        public JobApplication Apply(JobRequisition r, DateOnly date, JobApplicationStatus status, CandidateSource source = CandidateSource.LinkedIn,
            Guid? hired = null, string? reason = null)
        {
            var candidate = new Candidate { TenantId = Tenant, FirstName = "Cand", LastName = $"{++_n}", Source = source };
            Db.Candidates.Add(candidate);
            var a = new JobApplication
            {
                TenantId = Tenant, CandidateId = candidate.Id, JobRequisitionId = r.Id, ApplicationDate = date, Status = status,
                HiredEmployeeId = hired, RejectionReason = reason
            };
            Db.JobApplications.Add(a);
            return a;
        }

        public void Review(Employee e, int year, ReviewRating rating, ReviewStatus status = ReviewStatus.Completed)
            => Db.PerformanceReviews.Add(new PerformanceReview
            {
                TenantId = Tenant, EmployeeId = e.Id, PeriodType = ReviewPeriodType.Annual, PeriodYear = year, PeriodNumber = 1,
                ReviewDate = new DateOnly(year, 12, 1), OverallRating = rating, Status = status
            });

        public async Task<RecruitmentReport> Load()
        {
            await Db.SaveChangesAsync();
            return await RecruitmentReport.LoadAsync(Db, Tenant);
        }
    }

    private static async Task<Ctx> Setup()
    {
        var db = new ApplicationDbContext(new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString()).Options);
        db.DisableTenantFilter();
        var tenant = new Tenant { Name = "T", Slug = "t", CountryCode = "AR" };
        var sales = new OrganizationUnit { TenantId = tenant.Id, Name = "Ventas" };
        db.AddRange(tenant, sales);
        await db.SaveChangesAsync();
        return new Ctx { Db = db, Tenant = tenant.Id, Sales = sales };
    }

    [Fact]
    public async Task requisitions_overlapping_the_period_with_days_and_overdue()
    {
        var c = await Setup();
        c.Requisition(D(2026, 1, 5), target: D(2026, 2, 1));                    // abierta, vencida
        c.Requisition(D(2026, 1, 10), closed: D(2026, 1, 30));                  // cerrada dentro
        c.Requisition(D(2025, 1, 1), closed: D(2025, 6, 30));                   // fuera del período
        c.Requisition(null);                                                    // sin apertura (borrador)
        var report = await c.Load();

        var rows = report.Requisitions(D(2026, 1, 1), D(2026, 3, 31));
        Assert.Equal(2, rows.Count);
        var open = rows.Single(r => r.ClosedDate is null);
        Assert.Equal(85, open.DaysOpen);   // 05/01 → 31/03
        Assert.True(open.Overdue);
        Assert.Equal(20, rows.Single(r => r.ClosedDate is not null).DaysOpen);
    }

    [Fact]
    public async Task time_to_hire_uses_hire_after_opening()
    {
        var c = await Setup();
        var back = c.Hire(D(2020, 1, 10));
        c.Db.TerminationRecords.Add(new TerminationRecord { TenantId = c.Tenant, EmployeeId = back.Id, ExitDate = D(2024, 5, 31), ExitType = ExitType.Voluntary });
        c.Db.EmployeeEvents.Add(new EmployeeEvent
        {
            TenantId = c.Tenant, EmployeeId = back.Id, EventType = EmployeeEventTypes.Rehired, Title = "Reingreso",
            OccurredAt = new DateTimeOffset(2026, 3, 1, 12, 0, 0, TimeSpan.Zero)
        });
        var req = c.Requisition(D(2026, 1, 15));
        c.Apply(req, D(2026, 1, 20), JobApplicationStatus.Hired, hired: back.Id);
        var noOpen = c.Requisition(null);
        c.Apply(noOpen, D(2026, 1, 20), JobApplicationStatus.Hired, hired: c.Hire(D(2026, 2, 1)).Id);
        var report = await c.Load();

        var row = Assert.Single(report.TimeToHire(D(2026, 1, 1), D(2026, 12, 31)));
        Assert.Equal(D(2026, 3, 1), row.HireDate);
        Assert.Equal(45, row.Days);
    }

    [Fact]
    public async Task funnel_and_sources_with_rates()
    {
        var c = await Setup();
        var req = c.Requisition(D(2026, 1, 1));
        c.Apply(req, D(2026, 2, 1), JobApplicationStatus.Hired, CandidateSource.InternalReferral, c.Hire(D(2026, 3, 1)).Id);
        c.Apply(req, D(2026, 2, 2), JobApplicationStatus.Rejected, CandidateSource.LinkedIn);
        c.Apply(req, D(2026, 2, 3), JobApplicationStatus.Interview, CandidateSource.LinkedIn);
        c.Apply(req, D(2026, 2, 4), JobApplicationStatus.Rejected, CandidateSource.LinkedIn);
        var report = await c.Load();

        var funnel = report.Funnel(D(2026, 2, 1), D(2026, 2, 28));
        Assert.Equal(new CountRow("Contratado", 1, 25.0m), funnel.Single(f => f.Label == "Contratado"));
        Assert.Equal(new CountRow("Rechazado", 2, 50.0m), funnel.Single(f => f.Label == "Rechazado"));
        var sources = report.Sources(D(2026, 2, 1), D(2026, 2, 28));
        Assert.Equal(new SourceRow("Referido interno", 1, 1, 100.0m), sources.Single(s => s.Source == "Referido interno"));
        Assert.Equal(new SourceRow("LinkedIn", 3, 0, 0m), sources.Single(s => s.Source == "LinkedIn"));
    }

    [Fact]
    public async Task empty_period_has_zero_percentages()
    {
        var c = await Setup();
        var report = await c.Load();

        Assert.All(report.Funnel(D(2026, 1, 1), D(2026, 1, 31)), f => Assert.Equal(0m, f.Percent));
        Assert.Empty(report.Sources(D(2026, 1, 1), D(2026, 1, 31)));
        Assert.Empty(report.Ratings(2026).Where(r => r.Count > 0));
    }

    [Fact]
    public async Task rejections_grouped_by_reason()
    {
        var c = await Setup();
        var req = c.Requisition(D(2026, 1, 1));
        c.Apply(req, D(2026, 2, 1), JobApplicationStatus.Rejected, reason: "Perfil sénior");
        c.Apply(req, D(2026, 2, 2), JobApplicationStatus.Rejected, reason: " perfil sénior ");
        c.Apply(req, D(2026, 2, 3), JobApplicationStatus.Rejected);
        var report = await c.Load();

        var rows = report.Rejections(D(2026, 2, 1), D(2026, 2, 28));
        Assert.Equal(2, rows.Single(r => r.Label == "Perfil sénior").Count);
        Assert.Equal(1, rows.Single(r => r.Label == "Sin motivo").Count);
    }

    [Fact]
    public async Task ratings_exclude_drafts_and_average_by_unit()
    {
        var c = await Setup();
        var a = c.Hire(D(2024, 1, 1));
        var b = c.Hire(D(2024, 1, 1));
        c.Review(a, 2025, ReviewRating.ExceedsExpectations);
        c.Review(b, 2025, ReviewRating.MeetsExpectations, ReviewStatus.Acknowledged);
        c.Review(c.Hire(D(2024, 1, 1)), 2025, ReviewRating.Outstanding, ReviewStatus.Draft);
        var report = await c.Load();

        var ratings = report.Ratings(2025);
        Assert.Equal(5, ratings.Count);
        Assert.Equal(1, ratings.Single(r => r.Label == "Supera").Count);
        Assert.Equal(0, ratings.Single(r => r.Label == "Sobresaliente").Count);
        Assert.Equal([new UnitRatingRow("Ventas", 2, 3.5m)], report.RatingsByUnit(2025));
        Assert.Equal(1, report.ReviewStatuses(2025).Single(s => s.Label == "Borrador").Count);
    }

    [Fact]
    public async Task ratings_by_unit_use_the_unit_at_year_end()
    {
        var c = await Setup();
        var finance = new OrganizationUnit { TenantId = c.Tenant, Name = "Finanzas" };
        c.Db.OrganizationUnits.Add(finance);
        var moved = c.Hire(D(2024, 1, 1));
        moved.OrganizationUnitId = finance.Id; // hoy está en Finanzas
        c.Db.PositionHistories.AddRange(
            new PositionHistory { TenantId = c.Tenant, EmployeeId = moved.Id, OrganizationUnitId = c.Sales.Id, StartDate = D(2024, 1, 1), EndDate = D(2026, 2, 28) },
            new PositionHistory { TenantId = c.Tenant, EmployeeId = moved.Id, OrganizationUnitId = finance.Id, StartDate = D(2026, 3, 1) });
        c.Review(moved, 2025, ReviewRating.ExceedsExpectations);
        var report = await c.Load();

        Assert.Equal([new UnitRatingRow("Ventas", 1, 4m)], report.RatingsByUnit(2025));
    }

    [Fact]
    public async Task time_to_hire_never_negative_and_ignores_drafts()
    {
        var c = await Setup();
        // Empleado que ya trabajaba, vinculado después a una búsqueda abierta más tarde
        var existing = c.Hire(D(2026, 2, 10));
        c.Apply(c.Requisition(D(2026, 3, 1)), D(2026, 3, 2), JobApplicationStatus.Hired, hired: existing.Id);
        // Contratado desde reclutamiento que sigue en borrador
        var draft = c.Hire(D(2026, 4, 1), EmployeeStatus.Draft);
        c.Apply(c.Requisition(D(2026, 3, 1)), D(2026, 3, 2), JobApplicationStatus.Hired, hired: draft.Id);
        var report = await c.Load();

        Assert.Empty(report.TimeToHire(D(2026, 1, 1), D(2026, 12, 31)));
    }

    [Fact]
    public async Task missing_reviews_only_for_employees_active_at_year_end()
    {
        var c = await Setup();
        var reviewed = c.Hire(D(2024, 1, 1));
        c.Review(reviewed, 2025, ReviewRating.MeetsExpectations);
        var missing = c.Hire(D(2024, 1, 1));
        var gone = c.Hire(D(2024, 1, 1), EmployeeStatus.Terminated);
        c.Db.TerminationRecords.Add(new TerminationRecord { TenantId = c.Tenant, EmployeeId = gone.Id, ExitDate = D(2025, 6, 30), ExitType = ExitType.Voluntary });
        var report = await c.Load();

        Assert.Equal(missing.EmployeeNumber, Assert.Single(report.MissingReviews(2025)).EmployeeNumber);
    }
}
