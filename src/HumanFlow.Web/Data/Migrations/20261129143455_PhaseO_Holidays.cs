using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace HumanFlow.Web.Data.Migrations
{
    /// <inheritdoc />
    public partial class PhaseO_Holidays : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "Holidays",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Date = table.Column<DateOnly>(type: "date", nullable: false),
                    Name = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    Kind = table.Column<int>(type: "int", nullable: false),
                    IsDayOff = table.Column<bool>(type: "bit", nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    CreatedByUserId = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    UpdatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    UpdatedByUserId = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    IsDeleted = table.Column<bool>(type: "bit", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Holidays", x => x.Id);
                });

            migrationBuilder.CreateIndex(
                name: "IX_Holidays_TenantId_Date",
                table: "Holidays",
                columns: new[] { "TenantId", "Date" },
                unique: true,
                filter: "[IsDeleted] = 0");

            // Aislamiento por tenant en la base (ver PhaseL_RowLevelSecurity)
            migrationBuilder.Sql(@"
ALTER SECURITY POLICY rls.TenantIsolation
ADD FILTER PREDICATE rls.fn_TenantAccess(TenantId) ON dbo.Holidays,
ADD BLOCK PREDICATE rls.fn_TenantAccess(TenantId) ON dbo.Holidays AFTER INSERT,
ADD BLOCK PREDICATE rls.fn_TenantAccess(TenantId) ON dbo.Holidays AFTER UPDATE,
ADD BLOCK PREDICATE rls.fn_TenantAccess(TenantId) ON dbo.Holidays BEFORE UPDATE,
ADD BLOCK PREDICATE rls.fn_TenantAccess(TenantId) ON dbo.Holidays BEFORE DELETE;");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql(@"
ALTER SECURITY POLICY rls.TenantIsolation
DROP FILTER PREDICATE ON dbo.Holidays,
DROP BLOCK PREDICATE ON dbo.Holidays AFTER INSERT,
DROP BLOCK PREDICATE ON dbo.Holidays AFTER UPDATE,
DROP BLOCK PREDICATE ON dbo.Holidays BEFORE UPDATE,
DROP BLOCK PREDICATE ON dbo.Holidays BEFORE DELETE;");

            migrationBuilder.DropTable(
                name: "Holidays");
        }
    }
}
