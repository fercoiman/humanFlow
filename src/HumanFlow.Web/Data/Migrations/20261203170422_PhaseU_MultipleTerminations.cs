using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace HumanFlow.Web.Data.Migrations
{
    /// <inheritdoc />
    public partial class PhaseU_MultipleTerminations : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_TerminationRecords_EmployeeId",
                table: "TerminationRecords");

            migrationBuilder.CreateIndex(
                name: "IX_TerminationRecords_TenantId_EmployeeId",
                table: "TerminationRecords",
                columns: new[] { "TenantId", "EmployeeId" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_TerminationRecords_TenantId_EmployeeId",
                table: "TerminationRecords");

            migrationBuilder.CreateIndex(
                name: "IX_TerminationRecords_EmployeeId",
                table: "TerminationRecords",
                column: "EmployeeId",
                unique: true);
        }
    }
}
