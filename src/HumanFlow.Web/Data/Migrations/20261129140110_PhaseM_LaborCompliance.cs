using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace HumanFlow.Web.Data.Migrations
{
    /// <inheritdoc />
    public partial class PhaseM_LaborCompliance : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "CountryCode",
                table: "Tenants",
                type: "nvarchar(2)",
                maxLength: 2,
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "HasFamilyDependents",
                table: "Employees",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<string>(
                name: "ComplianceNote",
                table: "EmployeeLeaves",
                type: "nvarchar(2000)",
                maxLength: 2000,
                nullable: true);

            migrationBuilder.AddColumn<DateOnly>(
                name: "ExpectedBirthDate",
                table: "EmployeeLeaves",
                type: "date",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "Relation",
                table: "EmployeeLeaves",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "VacationYear",
                table: "EmployeeLeaves",
                type: "int",
                nullable: true);

            // Los tenants existentes operan en Argentina: quedan sujetos a la LCT
            migrationBuilder.Sql("UPDATE Tenants SET CountryCode = 'AR' WHERE CountryCode IS NULL;");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "CountryCode",
                table: "Tenants");

            migrationBuilder.DropColumn(
                name: "HasFamilyDependents",
                table: "Employees");

            migrationBuilder.DropColumn(
                name: "ComplianceNote",
                table: "EmployeeLeaves");

            migrationBuilder.DropColumn(
                name: "ExpectedBirthDate",
                table: "EmployeeLeaves");

            migrationBuilder.DropColumn(
                name: "Relation",
                table: "EmployeeLeaves");

            migrationBuilder.DropColumn(
                name: "VacationYear",
                table: "EmployeeLeaves");
        }
    }
}
