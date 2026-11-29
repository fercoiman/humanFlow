using HumanFlow.Domain.Employees;

namespace HumanFlow.Tests.Employees;

public sealed class RehirePolicyTests
{
    private static readonly DateOnly OriginalHire = new(2018, 3, 1);
    private static readonly DateOnly LastExit     = new(2023, 6, 30);
    private static readonly DateOnly Rehire       = new(2025, 2, 1);

    [Fact]
    public void keep_original_preserves_current_seniority_date()
    {
        var date = RehirePolicy.ResolveSeniorityDate(OriginalHire, Rehire, SeniorityOnRehire.KeepOriginal, null);
        Assert.Equal(OriginalHire, date);
    }

    [Fact]
    public void keep_original_without_previous_date_falls_back_to_rehire_date()
    {
        var date = RehirePolicy.ResolveSeniorityDate(null, Rehire, SeniorityOnRehire.KeepOriginal, null);
        Assert.Equal(Rehire, date);
    }

    [Fact]
    public void restart_uses_rehire_date()
    {
        var date = RehirePolicy.ResolveSeniorityDate(OriginalHire, Rehire, SeniorityOnRehire.Restart, null);
        Assert.Equal(Rehire, date);
    }

    [Fact]
    public void custom_uses_given_date()
    {
        var custom = new DateOnly(2020, 1, 1);
        var date = RehirePolicy.ResolveSeniorityDate(OriginalHire, Rehire, SeniorityOnRehire.Custom, custom);
        Assert.Equal(custom, date);
    }

    [Fact]
    public void valid_rehire_has_no_error()
    {
        Assert.Null(RehirePolicy.Validate(Rehire, LastExit, SeniorityOnRehire.KeepOriginal, null));
    }

    [Fact]
    public void rehire_must_be_after_last_exit()
    {
        Assert.NotNull(RehirePolicy.Validate(LastExit, LastExit, SeniorityOnRehire.Restart, null));
        Assert.NotNull(RehirePolicy.Validate(new DateOnly(2023, 1, 1), LastExit, SeniorityOnRehire.Restart, null));
    }

    [Fact]
    public void custom_requires_date_not_after_rehire()
    {
        Assert.NotNull(RehirePolicy.Validate(Rehire, LastExit, SeniorityOnRehire.Custom, null));
        Assert.NotNull(RehirePolicy.Validate(Rehire, LastExit, SeniorityOnRehire.Custom, Rehire.AddDays(1)));
        Assert.Null(RehirePolicy.Validate(Rehire, LastExit, SeniorityOnRehire.Custom, Rehire));
    }
}
