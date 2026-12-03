using HumanFlow.Domain.Reports;

namespace HumanFlow.Tests.Reports;

/// <summary>Quién estaba empleado en una fecha, con bajas y reingresos en el mismo legajo.</summary>
public sealed class EmploymentPeriodsTests
{
    private static DateOnly D(int y, int m, int d) => new(y, m, d);

    [Fact]
    public void single_hire_is_open()
    {
        var periods = EmploymentPeriods.Build(D(2024, 1, 15), [], []);

        Assert.Equal([new EmploymentPeriod(D(2024, 1, 15), null)], periods);
        Assert.False(EmploymentPeriods.IsActiveOn(periods, D(2024, 1, 14)));
        Assert.True(EmploymentPeriods.IsActiveOn(periods, D(2024, 1, 15)));
    }

    [Fact]
    public void exit_closes_the_period_and_is_inclusive()
    {
        var periods = EmploymentPeriods.Build(D(2024, 1, 15), [], [D(2026, 3, 31)]);

        Assert.True(EmploymentPeriods.IsActiveOn(periods, D(2026, 3, 31)));
        Assert.False(EmploymentPeriods.IsActiveOn(periods, D(2026, 4, 1)));
    }

    [Fact]
    public void rehire_opens_a_new_period()
    {
        var periods = EmploymentPeriods.Build(D(2020, 1, 10), [D(2025, 2, 1)], [D(2024, 5, 31)]);

        Assert.True(EmploymentPeriods.IsActiveOn(periods, D(2023, 1, 1)));
        Assert.False(EmploymentPeriods.IsActiveOn(periods, D(2024, 12, 1)));
        Assert.True(EmploymentPeriods.IsActiveOn(periods, D(2026, 1, 1)));
    }

    [Fact]
    public void rehire_and_new_exit()
    {
        var periods = EmploymentPeriods.Build(D(2020, 1, 10), [D(2025, 2, 1)], [D(2026, 6, 30), D(2024, 5, 31)]);

        Assert.Equal([new EmploymentPeriod(D(2020, 1, 10), D(2024, 5, 31)), new EmploymentPeriod(D(2025, 2, 1), D(2026, 6, 30))], periods);
    }

    [Fact]
    public void rehire_without_a_recorded_exit_closes_the_previous_period_the_day_before()
    {
        // Datos anteriores a las bajas múltiples: la primera baja se perdió
        var periods = EmploymentPeriods.Build(D(2020, 1, 10), [D(2025, 2, 1)], []);

        Assert.Equal([new EmploymentPeriod(D(2020, 1, 10), D(2025, 1, 31)), new EmploymentPeriod(D(2025, 2, 1), null)], periods);
    }

    [Fact]
    public void no_hire_date_means_no_periods()
    {
        var periods = EmploymentPeriods.Build(null, [], []);

        Assert.Empty(periods);
        Assert.False(EmploymentPeriods.IsActiveOn(periods, D(2026, 1, 1)));
    }
}
