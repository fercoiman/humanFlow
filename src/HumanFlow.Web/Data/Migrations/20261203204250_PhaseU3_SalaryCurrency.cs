using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace HumanFlow.Web.Data.Migrations
{
    /// <summary>
    /// Sueldos en ARS, USD o UYU. Los sueldos existentes conservan su moneda (IsUSD → USD, resto ARS) y su
    /// monto en pesos argentinos pasa a ser el monto en moneda local (todos eran de Argentina).
    /// </summary>
    public partial class PhaseU3_SalaryCurrency : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // 1 = ARS (Domain.Employees.Currency)
            migrationBuilder.AddColumn<int>(
                name: "Currency",
                table: "SalaryHistories",
                type: "int",
                nullable: false,
                defaultValue: 1);

            migrationBuilder.AddColumn<int>(
                name: "LocalCurrency",
                table: "SalaryHistories",
                type: "int",
                nullable: false,
                defaultValue: 1);

            // RLS apagada para que la CLI (sin tenant en la sesión) vea todas las filas; vuelve a prenderse
            // dentro de la misma transacción.
            migrationBuilder.Sql(@"
ALTER SECURITY POLICY rls.TenantIsolation WITH (STATE = OFF);
UPDATE dbo.SalaryHistories SET Currency = 2 WHERE IsUSD = 1;
ALTER SECURITY POLICY rls.TenantIsolation WITH (STATE = ON);");

            migrationBuilder.RenameColumn(
                name: "GrossAmountARS",
                table: "SalaryHistories",
                newName: "GrossAmountLocal");

            migrationBuilder.DropColumn(
                name: "IsUSD",
                table: "SalaryHistories");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            // Volver atrás convertiría sueldos en UYU en "pesos argentinos" sin aviso: se rechaza si hay alguno.
            migrationBuilder.Sql(@"
ALTER SECURITY POLICY rls.TenantIsolation WITH (STATE = OFF);
IF EXISTS (SELECT 1 FROM dbo.SalaryHistories WHERE LocalCurrency <> 1)
    THROW 51001, N'No se puede volver atrás: hay sueldos con moneda local distinta de ARS.', 1;
ALTER SECURITY POLICY rls.TenantIsolation WITH (STATE = ON);");

            migrationBuilder.AddColumn<bool>(
                name: "IsUSD",
                table: "SalaryHistories",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.Sql(@"
ALTER SECURITY POLICY rls.TenantIsolation WITH (STATE = OFF);
UPDATE dbo.SalaryHistories SET IsUSD = 1 WHERE Currency = 2;
ALTER SECURITY POLICY rls.TenantIsolation WITH (STATE = ON);");

            migrationBuilder.RenameColumn(
                name: "GrossAmountLocal",
                table: "SalaryHistories",
                newName: "GrossAmountARS");

            migrationBuilder.DropColumn(
                name: "Currency",
                table: "SalaryHistories");

            migrationBuilder.DropColumn(
                name: "LocalCurrency",
                table: "SalaryHistories");
        }
    }
}
