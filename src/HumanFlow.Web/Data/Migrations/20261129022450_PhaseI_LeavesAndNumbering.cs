using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace HumanFlow.Web.Data.Migrations
{
    /// <inheritdoc />
    public partial class PhaseI_LeavesAndNumbering : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "EmployeeLeaves",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    EmployeeId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Type = table.Column<int>(type: "int", nullable: false),
                    StartDate = table.Column<DateOnly>(type: "date", nullable: false),
                    ExpectedReturnDate = table.Column<DateOnly>(type: "date", nullable: true),
                    ReturnDate = table.Column<DateOnly>(type: "date", nullable: true),
                    Notes = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true),
                    CreatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    CreatedByUserId = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    UpdatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    UpdatedByUserId = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    IsDeleted = table.Column<bool>(type: "bit", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_EmployeeLeaves", x => x.Id);
                    table.ForeignKey(
                        name: "FK_EmployeeLeaves_Employees_EmployeeId",
                        column: x => x.EmployeeId,
                        principalTable: "Employees",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "EmployeeNumberSequences",
                columns: table => new
                {
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    LastNumber = table.Column<int>(type: "int", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_EmployeeNumberSequences", x => x.TenantId);
                    table.ForeignKey(
                        name: "FK_EmployeeNumberSequences_Tenants_TenantId",
                        column: x => x.TenantId,
                        principalTable: "Tenants",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_EmployeeLeaves_EmployeeId",
                table: "EmployeeLeaves",
                column: "EmployeeId");

            migrationBuilder.CreateIndex(
                name: "IX_EmployeeLeaves_TenantId_EmployeeId_StartDate",
                table: "EmployeeLeaves",
                columns: new[] { "TenantId", "EmployeeId", "StartDate" });

            // Contador de legajos: arranca en el número más alto existente de cada tenant
            migrationBuilder.Sql(@"
INSERT INTO EmployeeNumberSequences (TenantId, LastNumber)
SELECT t.Id, ISNULL(MAX(TRY_CAST(SUBSTRING(e.EmployeeNumber, 5, 50) AS int)), 0)
FROM Tenants t
LEFT JOIN Employees e ON e.TenantId = t.Id AND e.EmployeeNumber LIKE 'EMP-%'
GROUP BY t.Id;");

            // Empleados ya marcados en licencia sin registro: abrir una licencia para poder reincorporarlos
            migrationBuilder.Sql(@"
INSERT INTO EmployeeLeaves (Id, TenantId, EmployeeId, Type, StartDate, Notes, CreatedAt, IsDeleted)
SELECT NEWID(), e.TenantId, e.Id, 9, CAST(COALESCE(e.UpdatedAt, e.CreatedAt) AS date),
       N'Licencia registrada antes del módulo de licencias; fecha de inicio aproximada.', SYSDATETIMEOFFSET(), 0
FROM Employees e
WHERE e.Status = 3 AND e.IsDeleted = 0
  AND NOT EXISTS (SELECT 1 FROM EmployeeLeaves l WHERE l.EmployeeId = e.Id AND l.ReturnDate IS NULL);");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "EmployeeLeaves");

            migrationBuilder.DropTable(
                name: "EmployeeNumberSequences");
        }
    }
}
