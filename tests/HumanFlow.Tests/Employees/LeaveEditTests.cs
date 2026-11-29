using HumanFlow.Domain.Employees;

namespace HumanFlow.Tests.Employees;

public sealed class LeaveEditTests
{
    private static readonly DateOnly Today = new(2026, 11, 28);
    private static readonly DateOnly Hire  = new(2024, 3, 1);
    private static readonly (DateOnly, DateOnly?)[] None = [];
    private static DateOnly D(int m, int d) => new(2026, m, d);

    [Fact]
    public void closed_leave_dates_can_be_corrected()
        => Assert.Null(EmploymentLifecycle.ValidateLeaveEdit(EmployeeStatus.Active, false, D(10, 1), null, D(10, 15), Hire, Today, None));

    [Fact]
    public void open_leave_start_can_be_moved_back()
        => Assert.Null(EmploymentLifecycle.ValidateLeaveEdit(EmployeeStatus.OnLeave, true, D(9, 1), null, null, Hire, Today, None));

    [Fact]
    public void edited_leave_cannot_overlap_others()
    {
        (DateOnly, DateOnly?)[] others = [(D(10, 10), D(10, 20))];
        Assert.NotNull(EmploymentLifecycle.ValidateLeaveEdit(EmployeeStatus.Active, false, D(10, 1), null, D(10, 12), Hire, Today, others));
        Assert.Null(EmploymentLifecycle.ValidateLeaveEdit(EmployeeStatus.Active, false, D(10, 1), null, D(10, 10), Hire, Today, others));
    }

    [Fact]
    public void reopening_requires_active_employee_and_no_other_open_leave()
    {
        Assert.Null(EmploymentLifecycle.ValidateLeaveEdit(EmployeeStatus.Active, false, D(11, 1), null, null, Hire, Today, None));
        (DateOnly, DateOnly?)[] open = [(D(11, 20), null)];
        Assert.NotNull(EmploymentLifecycle.ValidateLeaveEdit(EmployeeStatus.OnLeave, false, D(10, 1), null, null, Hire, Today, open));
    }

    [Fact]
    public void edit_rejects_invalid_dates()
    {
        Assert.NotNull(EmploymentLifecycle.ValidateLeaveEdit(EmployeeStatus.Active, false, Today.AddDays(1), null, null, Hire, Today, None));
        Assert.NotNull(EmploymentLifecycle.ValidateLeaveEdit(EmployeeStatus.Active, false, Hire.AddDays(-1), null, Hire, Hire, Today, None));
        Assert.NotNull(EmploymentLifecycle.ValidateLeaveEdit(EmployeeStatus.Active, false, D(10, 5), null, D(10, 4), Hire, Today, None));
        Assert.NotNull(EmploymentLifecycle.ValidateLeaveEdit(EmployeeStatus.Active, false, D(10, 5), null, Today.AddDays(1), Hire, Today, None));
        Assert.NotNull(EmploymentLifecycle.ValidateLeaveEdit(EmployeeStatus.Active, false, D(10, 5), D(10, 5), D(10, 6), Hire, Today, None));
    }

    [Fact]
    public void terminated_employee_leaves_are_read_only()
        => Assert.NotNull(EmploymentLifecycle.ValidateLeaveEdit(EmployeeStatus.Terminated, false, D(10, 1), null, D(10, 5), Hire, Today, None));
}
