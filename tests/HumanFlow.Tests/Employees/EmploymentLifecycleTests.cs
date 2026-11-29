using HumanFlow.Domain.Employees;

namespace HumanFlow.Tests.Employees;

public sealed class EmploymentLifecycleTests
{
    private static readonly DateOnly Today = new(2026, 11, 28);
    private static readonly DateOnly Hire  = new(2024, 3, 1);
    private static readonly LeaveSpan[] None = [];
    private static DateOnly D(int m, int d) => new(2026, m, d);

    [Fact]
    public void draft_with_hire_date_can_be_activated()
        => Assert.Null(EmploymentLifecycle.ValidateActivation(EmployeeStatus.Draft, Hire));

    [Fact]
    public void activation_requires_hire_date()
        => Assert.NotNull(EmploymentLifecycle.ValidateActivation(EmployeeStatus.Draft, null));

    [Theory]
    [InlineData(EmployeeStatus.Active)]
    [InlineData(EmployeeStatus.OnLeave)]
    [InlineData(EmployeeStatus.Terminated)]
    public void only_draft_can_be_activated(EmployeeStatus status)
        => Assert.NotNull(EmploymentLifecycle.ValidateActivation(status, Hire));

    [Fact]
    public void active_employee_can_start_leave()
        => Assert.Null(EmploymentLifecycle.ValidateLeaveStart(EmployeeStatus.Active, Today, Today.AddDays(14), Hire, Today, None));

    [Theory]
    [InlineData(EmployeeStatus.Draft)]
    [InlineData(EmployeeStatus.OnLeave)]
    [InlineData(EmployeeStatus.Terminated)]
    public void current_leave_requires_active_employee(EmployeeStatus status)
        => Assert.NotNull(EmploymentLifecycle.ValidateLeaveStart(status, Today, null, Hire, Today, None));

    [Fact]
    public void leave_cannot_start_before_employment()
        => Assert.NotNull(EmploymentLifecycle.ValidateLeaveStart(EmployeeStatus.Active, Hire.AddDays(-1), null, Hire, Today, None));

    [Fact]
    public void expected_return_must_be_after_start()
        => Assert.NotNull(EmploymentLifecycle.ValidateLeaveStart(EmployeeStatus.Active, Today, Today, Hire, Today, None));

    [Fact]
    public void leave_cannot_overlap_previous_leave()
    {
        LeaveSpan[] previous = [new(D(11, 1), null, D(11, 20))];
        Assert.NotNull(EmploymentLifecycle.ValidateLeaveStart(EmployeeStatus.Active, D(11, 19), null, Hire, Today, previous));
        Assert.Null(EmploymentLifecycle.ValidateLeaveStart(EmployeeStatus.Active, D(11, 20), null, Hire, Today, previous));
    }

    // ── Licencias programadas ───────────────────────────────────────

    [Fact]
    public void future_leave_can_be_scheduled_with_expected_return()
        => Assert.Null(EmploymentLifecycle.ValidateLeaveStart(EmployeeStatus.Active, D(12, 15), D(12, 30), Hire, Today, None));

    [Fact]
    public void scheduled_leave_requires_expected_return()
        => Assert.NotNull(EmploymentLifecycle.ValidateLeaveStart(EmployeeStatus.Active, D(12, 15), null, Hire, Today, None));

    [Fact]
    public void scheduled_leave_can_be_added_while_on_leave_after_expected_return()
    {
        LeaveSpan[] current = [new(D(11, 20), D(12, 5), null)];
        Assert.Null(EmploymentLifecycle.ValidateLeaveStart(EmployeeStatus.OnLeave, D(12, 15), D(12, 30), Hire, Today, current));
        Assert.NotNull(EmploymentLifecycle.ValidateLeaveStart(EmployeeStatus.OnLeave, D(12, 1), D(12, 10), Hire, Today, current));
    }

    [Fact]
    public void scheduled_leaves_cannot_overlap_each_other()
    {
        LeaveSpan[] scheduled = [new(D(12, 15), D(12, 30), null)];
        Assert.NotNull(EmploymentLifecycle.ValidateLeaveStart(EmployeeStatus.Active, D(12, 20), D(12, 22), Hire, Today, scheduled));
        Assert.Null(EmploymentLifecycle.ValidateLeaveStart(EmployeeStatus.Active, D(12, 30), D(12, 31), Hire, Today, scheduled));
    }

    [Fact]
    public void open_current_leave_cannot_be_started_before_a_scheduled_one()
    {
        LeaveSpan[] scheduled = [new(D(12, 15), D(12, 30), null)];
        Assert.NotNull(EmploymentLifecycle.ValidateLeaveStart(EmployeeStatus.Active, Today, null, Hire, Today, scheduled));
        Assert.Null(EmploymentLifecycle.ValidateLeaveStart(EmployeeStatus.Active, Today, D(12, 10), Hire, Today, scheduled));
    }

    [Theory]
    [InlineData(12, 15, null, LeaveState.Scheduled)]
    [InlineData(11, 28, null, LeaveState.InProgress)]
    [InlineData(11, 1, 11, LeaveState.Finished)]
    public void state_depends_on_dates(int month, int day, int? returnMonth, LeaveState expected)
    {
        DateOnly? ret = returnMonth is int m ? new DateOnly(2026, m, 10) : null;
        Assert.Equal(expected, EmploymentLifecycle.StateOf(new DateOnly(2026, month, day), ret, Today));
    }

    [Fact]
    public void scheduled_leave_becomes_due_on_its_start_date()
    {
        Assert.False(EmploymentLifecycle.IsDue(Today.AddDays(1), null, Today));
        Assert.True(EmploymentLifecycle.IsDue(Today, null, Today));
        Assert.False(EmploymentLifecycle.IsDue(Today.AddDays(-3), Today, Today));
    }

    [Fact]
    public void return_must_be_after_start_not_future_and_not_after_next_scheduled()
    {
        var start = D(11, 10);
        Assert.Null(EmploymentLifecycle.ValidateLeaveReturn(EmployeeStatus.OnLeave, start, Today, Today));
        Assert.Null(EmploymentLifecycle.ValidateLeaveReturn(EmployeeStatus.OnLeave, start, start, Today));
        Assert.NotNull(EmploymentLifecycle.ValidateLeaveReturn(EmployeeStatus.OnLeave, start, start.AddDays(-1), Today));
        Assert.NotNull(EmploymentLifecycle.ValidateLeaveReturn(EmployeeStatus.OnLeave, start, Today.AddDays(1), Today));
        Assert.NotNull(EmploymentLifecycle.ValidateLeaveReturn(EmployeeStatus.Active, start, Today, Today));
        Assert.NotNull(EmploymentLifecycle.ValidateLeaveReturn(EmployeeStatus.OnLeave, start, Today, Today, nextScheduledStart: D(11, 20)));
    }
}
