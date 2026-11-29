using HumanFlow.Domain.Employees;

namespace HumanFlow.Tests.Employees;

public sealed class EmploymentLifecycleTests
{
    private static readonly DateOnly Today = new(2026, 11, 28);
    private static readonly DateOnly Hire  = new(2024, 3, 1);
    private static readonly (DateOnly, DateOnly?)[] None = [];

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
    public void leave_requires_active_employee(EmployeeStatus status)
        => Assert.NotNull(EmploymentLifecycle.ValidateLeaveStart(status, Today, null, Hire, Today, None));

    [Fact]
    public void leave_cannot_start_in_the_future()
        => Assert.NotNull(EmploymentLifecycle.ValidateLeaveStart(EmployeeStatus.Active, Today.AddDays(1), null, Hire, Today, None));

    [Fact]
    public void leave_cannot_start_before_employment()
        => Assert.NotNull(EmploymentLifecycle.ValidateLeaveStart(EmployeeStatus.Active, Hire.AddDays(-1), null, Hire, Today, None));

    [Fact]
    public void expected_return_must_be_after_start()
        => Assert.NotNull(EmploymentLifecycle.ValidateLeaveStart(EmployeeStatus.Active, Today, Today, Hire, Today, None));

    [Fact]
    public void leave_cannot_overlap_previous_leave()
    {
        (DateOnly, DateOnly?)[] previous = [(new DateOnly(2026, 11, 1), new DateOnly(2026, 11, 20))];
        Assert.NotNull(EmploymentLifecycle.ValidateLeaveStart(EmployeeStatus.Active, new DateOnly(2026, 11, 19), null, Hire, Today, previous));
        Assert.Null(EmploymentLifecycle.ValidateLeaveStart(EmployeeStatus.Active, new DateOnly(2026, 11, 20), null, Hire, Today, previous));
    }

    [Fact]
    public void return_must_be_after_start_and_not_future()
    {
        var start = new DateOnly(2026, 11, 10);
        Assert.Null(EmploymentLifecycle.ValidateLeaveReturn(EmployeeStatus.OnLeave, start, Today, Today));
        Assert.Null(EmploymentLifecycle.ValidateLeaveReturn(EmployeeStatus.OnLeave, start, start, Today));
        Assert.NotNull(EmploymentLifecycle.ValidateLeaveReturn(EmployeeStatus.OnLeave, start, start.AddDays(-1), Today));
        Assert.NotNull(EmploymentLifecycle.ValidateLeaveReturn(EmployeeStatus.OnLeave, start, Today.AddDays(1), Today));
        Assert.NotNull(EmploymentLifecycle.ValidateLeaveReturn(EmployeeStatus.Active, start, Today, Today));
    }
}
