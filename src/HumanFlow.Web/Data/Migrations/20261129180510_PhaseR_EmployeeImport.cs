using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace HumanFlow.Web.Data.Migrations
{
    /// <inheritdoc />
    public partial class PhaseR_EmployeeImport : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "EmployeeImportBatches",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    FileName = table.Column<string>(type: "nvarchar(260)", maxLength: 260, nullable: false),
                    ImportedBy = table.Column<string>(type: "nvarchar(256)", maxLength: 256, nullable: true),
                    TotalRows = table.Column<int>(type: "int", nullable: false),
                    Created = table.Column<int>(type: "int", nullable: false),
                    Updated = table.Column<int>(type: "int", nullable: false),
                    Skipped = table.Column<int>(type: "int", nullable: false),
                    JobPositionsCreated = table.Column<int>(type: "int", nullable: false),
                    OrganizationUnitsCreated = table.Column<int>(type: "int", nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    CreatedByUserId = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    UpdatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    UpdatedByUserId = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    IsDeleted = table.Column<bool>(type: "bit", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_EmployeeImportBatches", x => x.Id);
                });

            migrationBuilder.CreateIndex(
                name: "IX_EmployeeImportBatches_TenantId_CreatedAt",
                table: "EmployeeImportBatches",
                columns: new[] { "TenantId", "CreatedAt" });

            // Aislamiento por tenant en la base (ver PhaseL_RowLevelSecurity)
            migrationBuilder.Sql(@"
ALTER SECURITY POLICY rls.TenantIsolation
ADD FILTER PREDICATE rls.fn_TenantAccess(TenantId) ON dbo.EmployeeImportBatches,
ADD BLOCK PREDICATE rls.fn_TenantAccess(TenantId) ON dbo.EmployeeImportBatches AFTER INSERT,
ADD BLOCK PREDICATE rls.fn_TenantAccess(TenantId) ON dbo.EmployeeImportBatches AFTER UPDATE,
ADD BLOCK PREDICATE rls.fn_TenantAccess(TenantId) ON dbo.EmployeeImportBatches BEFORE UPDATE,
ADD BLOCK PREDICATE rls.fn_TenantAccess(TenantId) ON dbo.EmployeeImportBatches BEFORE DELETE;");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql(@"
ALTER SECURITY POLICY rls.TenantIsolation
DROP FILTER PREDICATE ON dbo.EmployeeImportBatches,
DROP BLOCK PREDICATE ON dbo.EmployeeImportBatches AFTER INSERT,
DROP BLOCK PREDICATE ON dbo.EmployeeImportBatches AFTER UPDATE,
DROP BLOCK PREDICATE ON dbo.EmployeeImportBatches BEFORE UPDATE,
DROP BLOCK PREDICATE ON dbo.EmployeeImportBatches BEFORE DELETE;");

            migrationBuilder.DropTable(
                name: "EmployeeImportBatches");
        }
    }
}
