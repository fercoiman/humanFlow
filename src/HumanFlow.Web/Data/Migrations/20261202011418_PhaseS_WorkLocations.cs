using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace HumanFlow.Web.Data.Migrations
{
    /// <inheritdoc />
    public partial class PhaseS_WorkLocations : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_Holidays_TenantId_Date",
                table: "Holidays");

            migrationBuilder.AddColumn<string>(
                name: "CountryCode",
                table: "Holidays",
                type: "nvarchar(2)",
                maxLength: 2,
                nullable: false,
                defaultValue: "AR");

            migrationBuilder.AddColumn<string>(
                name: "StateName",
                table: "Holidays",
                type: "nvarchar(100)",
                maxLength: 100,
                nullable: true);

            // Los feriados existentes toman el país de su tenant. RLS ocultaría las filas si la sesión no trae
            // bypass (p. ej. dotnet ef database update): la política se apaga solo durante el UPDATE, dentro de
            // la transacción de la migración (si algo falla, vuelve a quedar encendida).
            migrationBuilder.Sql(@"
ALTER SECURITY POLICY rls.TenantIsolation WITH (STATE = OFF);
UPDATE h SET CountryCode = ISNULL(NULLIF(t.CountryCode, ''), 'AR')
FROM dbo.Holidays h JOIN dbo.Tenants t ON t.Id = h.TenantId;
ALTER SECURITY POLICY rls.TenantIsolation WITH (STATE = ON);");

            migrationBuilder.CreateTable(
                name: "WorkLocations",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Name = table.Column<string>(type: "nvarchar(150)", maxLength: 150, nullable: false),
                    Code = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: true),
                    CountryCode = table.Column<string>(type: "nvarchar(2)", maxLength: 2, nullable: false),
                    StateName = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    CityId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    AddressStreet = table.Column<string>(type: "nvarchar(250)", maxLength: 250, nullable: true),
                    IsActive = table.Column<bool>(type: "bit", nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    CreatedByUserId = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    UpdatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    UpdatedByUserId = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    IsDeleted = table.Column<bool>(type: "bit", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_WorkLocations", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "EmployeeWorkplaces",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    EmployeeId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    StartDate = table.Column<DateOnly>(type: "date", nullable: false),
                    EndDate = table.Column<DateOnly>(type: "date", nullable: true),
                    Mode = table.Column<int>(type: "int", nullable: false),
                    WorkLocationId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    CountryCode = table.Column<string>(type: "nvarchar(2)", maxLength: 2, nullable: true),
                    StateName = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    CityId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    HolidaySource = table.Column<int>(type: "int", nullable: false),
                    HolidayLocationId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    Notes = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true),
                    OverrideReason = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true),
                    CreatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    CreatedByUserId = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    UpdatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    UpdatedByUserId = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    IsDeleted = table.Column<bool>(type: "bit", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_EmployeeWorkplaces", x => x.Id);
                    table.ForeignKey(
                        name: "FK_EmployeeWorkplaces_Employees_EmployeeId",
                        column: x => x.EmployeeId,
                        principalTable: "Employees",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_EmployeeWorkplaces_WorkLocations_HolidayLocationId",
                        column: x => x.HolidayLocationId,
                        principalTable: "WorkLocations",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_EmployeeWorkplaces_WorkLocations_WorkLocationId",
                        column: x => x.WorkLocationId,
                        principalTable: "WorkLocations",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_Holidays_TenantId_CountryCode_StateName_Date",
                table: "Holidays",
                columns: new[] { "TenantId", "CountryCode", "StateName", "Date" },
                unique: true,
                filter: "[IsDeleted] = 0");

            migrationBuilder.CreateIndex(
                name: "IX_EmployeeWorkplaces_EmployeeId",
                table: "EmployeeWorkplaces",
                column: "EmployeeId");

            migrationBuilder.CreateIndex(
                name: "IX_EmployeeWorkplaces_HolidayLocationId",
                table: "EmployeeWorkplaces",
                column: "HolidayLocationId");

            migrationBuilder.CreateIndex(
                name: "IX_EmployeeWorkplaces_TenantId_EmployeeId_StartDate",
                table: "EmployeeWorkplaces",
                columns: new[] { "TenantId", "EmployeeId", "StartDate" });

            migrationBuilder.CreateIndex(
                name: "IX_EmployeeWorkplaces_WorkLocationId",
                table: "EmployeeWorkplaces",
                column: "WorkLocationId");

            migrationBuilder.CreateIndex(
                name: "IX_WorkLocations_TenantId_Name",
                table: "WorkLocations",
                columns: new[] { "TenantId", "Name" },
                unique: true,
                filter: "[IsDeleted] = 0");

            // Aislamiento por tenant en la base (ver PhaseL_RowLevelSecurity)
            migrationBuilder.Sql(@"
ALTER SECURITY POLICY rls.TenantIsolation
ADD FILTER PREDICATE rls.fn_TenantAccess(TenantId) ON dbo.WorkLocations,
ADD BLOCK PREDICATE rls.fn_TenantAccess(TenantId) ON dbo.WorkLocations AFTER INSERT,
ADD BLOCK PREDICATE rls.fn_TenantAccess(TenantId) ON dbo.WorkLocations AFTER UPDATE,
ADD BLOCK PREDICATE rls.fn_TenantAccess(TenantId) ON dbo.WorkLocations BEFORE UPDATE,
ADD BLOCK PREDICATE rls.fn_TenantAccess(TenantId) ON dbo.WorkLocations BEFORE DELETE;");
            migrationBuilder.Sql(@"
ALTER SECURITY POLICY rls.TenantIsolation
ADD FILTER PREDICATE rls.fn_TenantAccess(TenantId) ON dbo.EmployeeWorkplaces,
ADD BLOCK PREDICATE rls.fn_TenantAccess(TenantId) ON dbo.EmployeeWorkplaces AFTER INSERT,
ADD BLOCK PREDICATE rls.fn_TenantAccess(TenantId) ON dbo.EmployeeWorkplaces AFTER UPDATE,
ADD BLOCK PREDICATE rls.fn_TenantAccess(TenantId) ON dbo.EmployeeWorkplaces BEFORE UPDATE,
ADD BLOCK PREDICATE rls.fn_TenantAccess(TenantId) ON dbo.EmployeeWorkplaces BEFORE DELETE;");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql(@"
ALTER SECURITY POLICY rls.TenantIsolation
DROP FILTER PREDICATE ON dbo.EmployeeWorkplaces,
DROP BLOCK PREDICATE ON dbo.EmployeeWorkplaces AFTER INSERT,
DROP BLOCK PREDICATE ON dbo.EmployeeWorkplaces AFTER UPDATE,
DROP BLOCK PREDICATE ON dbo.EmployeeWorkplaces BEFORE UPDATE,
DROP BLOCK PREDICATE ON dbo.EmployeeWorkplaces BEFORE DELETE;");
            migrationBuilder.Sql(@"
ALTER SECURITY POLICY rls.TenantIsolation
DROP FILTER PREDICATE ON dbo.WorkLocations,
DROP BLOCK PREDICATE ON dbo.WorkLocations AFTER INSERT,
DROP BLOCK PREDICATE ON dbo.WorkLocations AFTER UPDATE,
DROP BLOCK PREDICATE ON dbo.WorkLocations BEFORE UPDATE,
DROP BLOCK PREDICATE ON dbo.WorkLocations BEFORE DELETE;");

            migrationBuilder.DropTable(
                name: "EmployeeWorkplaces");

            migrationBuilder.DropTable(
                name: "WorkLocations");

            migrationBuilder.DropIndex(
                name: "IX_Holidays_TenantId_CountryCode_StateName_Date",
                table: "Holidays");

            migrationBuilder.DropColumn(
                name: "CountryCode",
                table: "Holidays");

            migrationBuilder.DropColumn(
                name: "StateName",
                table: "Holidays");

            migrationBuilder.CreateIndex(
                name: "IX_Holidays_TenantId_Date",
                table: "Holidays",
                columns: new[] { "TenantId", "Date" },
                unique: true,
                filter: "[IsDeleted] = 0");
        }
    }
}
