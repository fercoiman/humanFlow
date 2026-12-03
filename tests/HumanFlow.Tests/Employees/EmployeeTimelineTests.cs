using HumanFlow.Domain.Employees;

namespace HumanFlow.Tests.Employees;

public sealed class EmployeeTimelineTests
{
    private static TimelineEntry E(int y, int m, int d, TimelineKind kind, string title = "x")
        => new(new DateOnly(y, m, d), kind, title, null);

    [Fact]
    public void entries_are_sorted_chronologically()
    {
        var result = EmployeeTimeline.Build(
            [E(2024, 5, 1, TimelineKind.Review), E(2023, 1, 10, TimelineKind.Application), E(2023, 3, 1, TimelineKind.Hire)],
            []);
        Assert.Equal([TimelineKind.Application, TimelineKind.Hire, TimelineKind.Review], result.Select(r => r.Kind));
    }

    [Fact]
    public void on_same_date_hire_comes_before_position_and_termination_last()
    {
        var result = EmployeeTimeline.Build(
            [E(2023, 3, 1, TimelineKind.Termination), E(2023, 3, 1, TimelineKind.Position), E(2023, 3, 1, TimelineKind.Hire)],
            []);
        Assert.Equal([TimelineKind.Hire, TimelineKind.Position, TimelineKind.Termination], result.Select(r => r.Kind));
    }

    [Fact]
    public void first_salary_is_marked_as_initial_without_amounts()
    {
        var result = EmployeeTimeline.Build([], [new SalaryPoint(new DateOnly(2023, 3, 1), "Ingreso", 500_000m, 1_000m)]);
        var entry = Assert.Single(result);
        Assert.Equal(TimelineKind.Salary, entry.Kind);
        Assert.Contains("Ingreso", entry.Title);
        Assert.Equal("Salario inicial", entry.Detail);
        Assert.DoesNotContain("500", entry.Title + entry.Detail);
    }

    [Fact]
    public void later_salary_shows_ars_and_usd_variation_against_previous()
    {
        var result = EmployeeTimeline.Build([],
        [
            new SalaryPoint(new DateOnly(2024, 1, 1), "Ajuste", 1_500_000m, 1_200m),
            new SalaryPoint(new DateOnly(2023, 3, 1), "Ingreso", 1_000_000m, 1_000m),
        ]);
        var second = result.Last();
        Assert.Equal("ARS +50,0 % · USD +20,0 % respecto del ajuste anterior (01/03/2023)", second.Detail);
    }

    [Fact]
    public void usd_drop_is_shown_as_negative_even_if_ars_grows()
    {
        var result = EmployeeTimeline.Build([],
        [
            new SalaryPoint(new DateOnly(2023, 3, 1), "Ingreso", 1_000_000m, 1_000m),
            new SalaryPoint(new DateOnly(2024, 1, 1), "Ajuste", 1_100_000m, 800m),
        ]);
        Assert.Equal("ARS +10,0 % · USD -20,0 % respecto del ajuste anterior (01/03/2023)", result.Last().Detail);
    }

    [Fact]
    public void uruguayan_salary_variation_is_labelled_uyu()
    {
        var result = EmployeeTimeline.Build([],
        [
            new SalaryPoint(new DateOnly(2023, 3, 1), "Ingreso", 80_000m, 2_000m, Currency.UYU),
            new SalaryPoint(new DateOnly(2024, 1, 1), "Ajuste", 88_000m, 2_100m, Currency.UYU),
        ]);
        Assert.Equal("UYU +10,0 % · USD +5,0 % respecto del ajuste anterior (01/03/2023)", result.Last().Detail);
    }

    [Fact]
    public void local_variation_is_omitted_when_the_local_currency_changes()
    {
        var result = EmployeeTimeline.Build([],
        [
            new SalaryPoint(new DateOnly(2023, 3, 1), "Ingreso", 1_500_000m, 1_500m, Currency.ARS),
            new SalaryPoint(new DateOnly(2024, 1, 1), "Traslado", 80_000m, 2_000m, Currency.UYU),
        ]);
        Assert.Equal("USD +33,3 % respecto del ajuste anterior (01/03/2023)", result.Last().Detail);
    }

    [Fact]
    public void missing_usd_values_omit_usd_variation()
    {
        var result = EmployeeTimeline.Build([],
        [
            new SalaryPoint(new DateOnly(2023, 3, 1), "Ingreso", 1_000_000m, 0m),
            new SalaryPoint(new DateOnly(2024, 1, 1), "Ajuste", 1_250_000m, 0m),
        ]);
        Assert.Equal("ARS +25,0 % respecto del ajuste anterior (01/03/2023)", result.Last().Detail);
    }
}
