using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace HumanFlow.Web.Data.Migrations
{
    /// <inheritdoc />
    public partial class PhaseQ_LaborConvention : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "TenantLaborSettings",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ConventionName = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: true),
                    ProbationMonths = table.Column<int>(type: "int", nullable: false),
                    BirthDays = table.Column<int>(type: "int", nullable: true),
                    MarriageDays = table.Column<int>(type: "int", nullable: true),
                    BereavementCloseDays = table.Column<int>(type: "int", nullable: true),
                    BereavementSiblingDays = table.Column<int>(type: "int", nullable: true),
                    StudyDaysPerExam = table.Column<int>(type: "int", nullable: true),
                    StudyDaysPerYear = table.Column<int>(type: "int", nullable: true),
                    ExtraVacationDays = table.Column<int>(type: "int", nullable: false),
                    SeveranceCap = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: true),
                    CreatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    CreatedByUserId = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    UpdatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    UpdatedByUserId = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    IsDeleted = table.Column<bool>(type: "bit", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_TenantLaborSettings", x => x.Id);
                });

            migrationBuilder.CreateIndex(
                name: "IX_TenantLaborSettings_TenantId",
                table: "TenantLaborSettings",
                column: "TenantId",
                unique: true);

            // Aislamiento por tenant en la base (ver PhaseL_RowLevelSecurity)
            migrationBuilder.Sql(@"
ALTER SECURITY POLICY rls.TenantIsolation
ADD FILTER PREDICATE rls.fn_TenantAccess(TenantId) ON dbo.TenantLaborSettings,
ADD BLOCK PREDICATE rls.fn_TenantAccess(TenantId) ON dbo.TenantLaborSettings AFTER INSERT,
ADD BLOCK PREDICATE rls.fn_TenantAccess(TenantId) ON dbo.TenantLaborSettings AFTER UPDATE,
ADD BLOCK PREDICATE rls.fn_TenantAccess(TenantId) ON dbo.TenantLaborSettings BEFORE UPDATE,
ADD BLOCK PREDICATE rls.fn_TenantAccess(TenantId) ON dbo.TenantLaborSettings BEFORE DELETE;");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql(@"
ALTER SECURITY POLICY rls.TenantIsolation
DROP FILTER PREDICATE ON dbo.TenantLaborSettings,
DROP BLOCK PREDICATE ON dbo.TenantLaborSettings AFTER INSERT,
DROP BLOCK PREDICATE ON dbo.TenantLaborSettings AFTER UPDATE,
DROP BLOCK PREDICATE ON dbo.TenantLaborSettings BEFORE UPDATE,
DROP BLOCK PREDICATE ON dbo.TenantLaborSettings BEFORE DELETE;");

            migrationBuilder.DropTable(
                name: "TenantLaborSettings");
        }
    }
}
