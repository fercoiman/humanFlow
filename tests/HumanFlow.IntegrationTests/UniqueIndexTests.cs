using HumanFlow.Domain.Labor;
using Microsoft.EntityFrameworkCore;

namespace HumanFlow.IntegrationTests;

/// <summary>Índices únicos (y filtrados) que solo SQL Server hace cumplir; la base en memoria los ignora.</summary>
[Collection(SqlServerCollection.Name)]
public sealed class UniqueIndexTests(SqlServerFixture sql)
{
    [Fact]
    public async Task employee_number_is_unique_within_a_tenant()
    {
        var number = $"IT-{Guid.NewGuid():N}";
        await using (var db = sql.NewContext(sql.TenantA))
        {
            db.Employees.Add(SqlServerFixture.NewEmployee(sql.TenantA, "Unico", number));
            await db.SaveChangesAsync();
        }

        await using var again = sql.NewContext(sql.TenantA);
        again.Employees.Add(SqlServerFixture.NewEmployee(sql.TenantA, "Unico", number));
        await Assert.ThrowsAsync<DbUpdateException>(() => again.SaveChangesAsync());
    }

    [Fact]
    public async Task the_same_employee_number_can_exist_in_another_tenant()
    {
        var number = $"IT-{Guid.NewGuid():N}";
        await using (var db = sql.NewContext(sql.TenantA))
        {
            db.Employees.Add(SqlServerFixture.NewEmployee(sql.TenantA, "Unico", number));
            await db.SaveChangesAsync();
        }

        await using var other = sql.NewContext(sql.TenantB);
        other.Employees.Add(SqlServerFixture.NewEmployee(sql.TenantB, "Unico", number));
        await other.SaveChangesAsync();
    }

    private Holiday NewHoliday(Guid tenant, DateOnly date) =>
        new() { TenantId = tenant, CountryCode = "AR", Date = date, Name = "Día de prueba", Kind = HolidayKind.Company };

    /// <summary>Fecha distinta por test (años lejanos) para no chocar con otros tests en la base compartida.</summary>
    private static DateOnly UniqueDate() => new DateOnly(2100, 1, 1).AddDays(Random.Shared.Next(0, 300_000));

    [Fact]
    public async Task a_holiday_date_cannot_be_loaded_twice_for_the_same_country()
    {
        var date = UniqueDate();
        await using (var db = sql.NewContext(sql.TenantA))
        {
            db.Holidays.Add(NewHoliday(sql.TenantA, date));
            await db.SaveChangesAsync();
        }

        await using var again = sql.NewContext(sql.TenantA);
        again.Holidays.Add(NewHoliday(sql.TenantA, date));
        await Assert.ThrowsAsync<DbUpdateException>(() => again.SaveChangesAsync());
    }

    [Fact]
    public async Task a_deleted_holiday_can_be_loaded_again()
    {
        // El índice es filtrado ([IsDeleted] = 0): borrar (soft delete) libera la fecha.
        var date = UniqueDate();
        await using (var db = sql.NewContext(sql.TenantA))
        {
            var holiday = NewHoliday(sql.TenantA, date);
            db.Holidays.Add(holiday);
            await db.SaveChangesAsync();
            holiday.IsDeleted = true;
            await db.SaveChangesAsync();
        }

        await using var again = sql.NewContext(sql.TenantA);
        again.Holidays.Add(NewHoliday(sql.TenantA, date));
        await again.SaveChangesAsync();

        Assert.Equal(1, await again.Holidays.CountAsync(h => h.Date == date && !h.IsDeleted));
    }

    [Fact]
    public async Task an_employee_can_be_terminated_again_after_rehire()
    {
        // Reingreso = mismo legajo: la segunda baja no puede chocar con la primera
        var employee = SqlServerFixture.NewEmployee(sql.TenantA, SqlServerFixture.NewMarker());
        await using var db = sql.NewContext(sql.TenantA);
        db.Employees.Add(employee);
        db.TerminationRecords.Add(new HumanFlow.Domain.Employees.TerminationRecord
        {
            TenantId = sql.TenantA, EmployeeId = employee.Id, ExitDate = new DateOnly(2025, 3, 31),
            ExitType = HumanFlow.Domain.Employees.ExitType.Voluntary
        });
        await db.SaveChangesAsync();

        db.TerminationRecords.Add(new HumanFlow.Domain.Employees.TerminationRecord
        {
            TenantId = sql.TenantA, EmployeeId = employee.Id, ExitDate = new DateOnly(2026, 6, 30),
            ExitType = HumanFlow.Domain.Employees.ExitType.Involuntary
        });
        await db.SaveChangesAsync();

        Assert.Equal(2, await db.TerminationRecords.CountAsync(t => t.EmployeeId == employee.Id));
    }
}
