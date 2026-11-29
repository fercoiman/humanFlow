using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace HumanFlow.Web.Data.Migrations
{
    /// <inheritdoc />
    public partial class PhaseL_RowLevelSecurity : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // Row-Level Security: segunda barrera de aislamiento por tenant, independiente del código.
            // La app informa el tenant de cada conexión en SESSION_CONTEXT (TenantSessionContextInterceptor).
            // Sin contexto (consultas manuales, otras herramientas) no se ve ni se modifica ninguna fila;
            // para operar a mano: EXEC sp_set_session_context N'HF_Bypass', 1;
            migrationBuilder.Sql("CREATE SCHEMA rls;");
            migrationBuilder.Sql(@"
CREATE FUNCTION rls.fn_TenantAccess(@TenantId uniqueidentifier)
RETURNS TABLE
WITH SCHEMABINDING
AS
RETURN SELECT 1 AS Allowed
WHERE CAST(SESSION_CONTEXT(N'HF_Bypass') AS bit) = 1
   OR @TenantId = CAST(SESSION_CONTEXT(N'HF_TenantId') AS uniqueidentifier);");
            migrationBuilder.Sql(@"
CREATE SECURITY POLICY rls.TenantIsolation
ADD FILTER PREDICATE rls.fn_TenantAccess(TenantId) ON dbo.Employees,
ADD BLOCK PREDICATE rls.fn_TenantAccess(TenantId) ON dbo.Employees AFTER INSERT,
ADD BLOCK PREDICATE rls.fn_TenantAccess(TenantId) ON dbo.Employees AFTER UPDATE,
ADD BLOCK PREDICATE rls.fn_TenantAccess(TenantId) ON dbo.Employees BEFORE UPDATE,
ADD BLOCK PREDICATE rls.fn_TenantAccess(TenantId) ON dbo.Employees BEFORE DELETE,
ADD FILTER PREDICATE rls.fn_TenantAccess(TenantId) ON dbo.EmployeeContacts,
ADD BLOCK PREDICATE rls.fn_TenantAccess(TenantId) ON dbo.EmployeeContacts AFTER INSERT,
ADD BLOCK PREDICATE rls.fn_TenantAccess(TenantId) ON dbo.EmployeeContacts AFTER UPDATE,
ADD BLOCK PREDICATE rls.fn_TenantAccess(TenantId) ON dbo.EmployeeContacts BEFORE UPDATE,
ADD BLOCK PREDICATE rls.fn_TenantAccess(TenantId) ON dbo.EmployeeContacts BEFORE DELETE,
ADD FILTER PREDICATE rls.fn_TenantAccess(TenantId) ON dbo.EmployeeDocuments,
ADD BLOCK PREDICATE rls.fn_TenantAccess(TenantId) ON dbo.EmployeeDocuments AFTER INSERT,
ADD BLOCK PREDICATE rls.fn_TenantAccess(TenantId) ON dbo.EmployeeDocuments AFTER UPDATE,
ADD BLOCK PREDICATE rls.fn_TenantAccess(TenantId) ON dbo.EmployeeDocuments BEFORE UPDATE,
ADD BLOCK PREDICATE rls.fn_TenantAccess(TenantId) ON dbo.EmployeeDocuments BEFORE DELETE,
ADD FILTER PREDICATE rls.fn_TenantAccess(TenantId) ON dbo.EmployeeEvents,
ADD BLOCK PREDICATE rls.fn_TenantAccess(TenantId) ON dbo.EmployeeEvents AFTER INSERT,
ADD BLOCK PREDICATE rls.fn_TenantAccess(TenantId) ON dbo.EmployeeEvents AFTER UPDATE,
ADD BLOCK PREDICATE rls.fn_TenantAccess(TenantId) ON dbo.EmployeeEvents BEFORE UPDATE,
ADD BLOCK PREDICATE rls.fn_TenantAccess(TenantId) ON dbo.EmployeeEvents BEFORE DELETE,
ADD FILTER PREDICATE rls.fn_TenantAccess(TenantId) ON dbo.EmployeeLeaves,
ADD BLOCK PREDICATE rls.fn_TenantAccess(TenantId) ON dbo.EmployeeLeaves AFTER INSERT,
ADD BLOCK PREDICATE rls.fn_TenantAccess(TenantId) ON dbo.EmployeeLeaves AFTER UPDATE,
ADD BLOCK PREDICATE rls.fn_TenantAccess(TenantId) ON dbo.EmployeeLeaves BEFORE UPDATE,
ADD BLOCK PREDICATE rls.fn_TenantAccess(TenantId) ON dbo.EmployeeLeaves BEFORE DELETE,
ADD FILTER PREDICATE rls.fn_TenantAccess(TenantId) ON dbo.PerformanceReviews,
ADD BLOCK PREDICATE rls.fn_TenantAccess(TenantId) ON dbo.PerformanceReviews AFTER INSERT,
ADD BLOCK PREDICATE rls.fn_TenantAccess(TenantId) ON dbo.PerformanceReviews AFTER UPDATE,
ADD BLOCK PREDICATE rls.fn_TenantAccess(TenantId) ON dbo.PerformanceReviews BEFORE UPDATE,
ADD BLOCK PREDICATE rls.fn_TenantAccess(TenantId) ON dbo.PerformanceReviews BEFORE DELETE,
ADD FILTER PREDICATE rls.fn_TenantAccess(TenantId) ON dbo.PositionHistories,
ADD BLOCK PREDICATE rls.fn_TenantAccess(TenantId) ON dbo.PositionHistories AFTER INSERT,
ADD BLOCK PREDICATE rls.fn_TenantAccess(TenantId) ON dbo.PositionHistories AFTER UPDATE,
ADD BLOCK PREDICATE rls.fn_TenantAccess(TenantId) ON dbo.PositionHistories BEFORE UPDATE,
ADD BLOCK PREDICATE rls.fn_TenantAccess(TenantId) ON dbo.PositionHistories BEFORE DELETE,
ADD FILTER PREDICATE rls.fn_TenantAccess(TenantId) ON dbo.SalaryHistories,
ADD BLOCK PREDICATE rls.fn_TenantAccess(TenantId) ON dbo.SalaryHistories AFTER INSERT,
ADD BLOCK PREDICATE rls.fn_TenantAccess(TenantId) ON dbo.SalaryHistories AFTER UPDATE,
ADD BLOCK PREDICATE rls.fn_TenantAccess(TenantId) ON dbo.SalaryHistories BEFORE UPDATE,
ADD BLOCK PREDICATE rls.fn_TenantAccess(TenantId) ON dbo.SalaryHistories BEFORE DELETE,
ADD FILTER PREDICATE rls.fn_TenantAccess(TenantId) ON dbo.TerminationRecords,
ADD BLOCK PREDICATE rls.fn_TenantAccess(TenantId) ON dbo.TerminationRecords AFTER INSERT,
ADD BLOCK PREDICATE rls.fn_TenantAccess(TenantId) ON dbo.TerminationRecords AFTER UPDATE,
ADD BLOCK PREDICATE rls.fn_TenantAccess(TenantId) ON dbo.TerminationRecords BEFORE UPDATE,
ADD BLOCK PREDICATE rls.fn_TenantAccess(TenantId) ON dbo.TerminationRecords BEFORE DELETE,
ADD FILTER PREDICATE rls.fn_TenantAccess(TenantId) ON dbo.Contacts,
ADD BLOCK PREDICATE rls.fn_TenantAccess(TenantId) ON dbo.Contacts AFTER INSERT,
ADD BLOCK PREDICATE rls.fn_TenantAccess(TenantId) ON dbo.Contacts AFTER UPDATE,
ADD BLOCK PREDICATE rls.fn_TenantAccess(TenantId) ON dbo.Contacts BEFORE UPDATE,
ADD BLOCK PREDICATE rls.fn_TenantAccess(TenantId) ON dbo.Contacts BEFORE DELETE,
ADD FILTER PREDICATE rls.fn_TenantAccess(TenantId) ON dbo.Countries,
ADD BLOCK PREDICATE rls.fn_TenantAccess(TenantId) ON dbo.Countries AFTER INSERT,
ADD BLOCK PREDICATE rls.fn_TenantAccess(TenantId) ON dbo.Countries AFTER UPDATE,
ADD BLOCK PREDICATE rls.fn_TenantAccess(TenantId) ON dbo.Countries BEFORE UPDATE,
ADD BLOCK PREDICATE rls.fn_TenantAccess(TenantId) ON dbo.Countries BEFORE DELETE,
ADD FILTER PREDICATE rls.fn_TenantAccess(TenantId) ON dbo.Cities,
ADD BLOCK PREDICATE rls.fn_TenantAccess(TenantId) ON dbo.Cities AFTER INSERT,
ADD BLOCK PREDICATE rls.fn_TenantAccess(TenantId) ON dbo.Cities AFTER UPDATE,
ADD BLOCK PREDICATE rls.fn_TenantAccess(TenantId) ON dbo.Cities BEFORE UPDATE,
ADD BLOCK PREDICATE rls.fn_TenantAccess(TenantId) ON dbo.Cities BEFORE DELETE,
ADD FILTER PREDICATE rls.fn_TenantAccess(TenantId) ON dbo.Localities,
ADD BLOCK PREDICATE rls.fn_TenantAccess(TenantId) ON dbo.Localities AFTER INSERT,
ADD BLOCK PREDICATE rls.fn_TenantAccess(TenantId) ON dbo.Localities AFTER UPDATE,
ADD BLOCK PREDICATE rls.fn_TenantAccess(TenantId) ON dbo.Localities BEFORE UPDATE,
ADD BLOCK PREDICATE rls.fn_TenantAccess(TenantId) ON dbo.Localities BEFORE DELETE,
ADD FILTER PREDICATE rls.fn_TenantAccess(TenantId) ON dbo.JobPositions,
ADD BLOCK PREDICATE rls.fn_TenantAccess(TenantId) ON dbo.JobPositions AFTER INSERT,
ADD BLOCK PREDICATE rls.fn_TenantAccess(TenantId) ON dbo.JobPositions AFTER UPDATE,
ADD BLOCK PREDICATE rls.fn_TenantAccess(TenantId) ON dbo.JobPositions BEFORE UPDATE,
ADD BLOCK PREDICATE rls.fn_TenantAccess(TenantId) ON dbo.JobPositions BEFORE DELETE,
ADD FILTER PREDICATE rls.fn_TenantAccess(TenantId) ON dbo.OrganizationUnits,
ADD BLOCK PREDICATE rls.fn_TenantAccess(TenantId) ON dbo.OrganizationUnits AFTER INSERT,
ADD BLOCK PREDICATE rls.fn_TenantAccess(TenantId) ON dbo.OrganizationUnits AFTER UPDATE,
ADD BLOCK PREDICATE rls.fn_TenantAccess(TenantId) ON dbo.OrganizationUnits BEFORE UPDATE,
ADD BLOCK PREDICATE rls.fn_TenantAccess(TenantId) ON dbo.OrganizationUnits BEFORE DELETE,
ADD FILTER PREDICATE rls.fn_TenantAccess(TenantId) ON dbo.Candidates,
ADD BLOCK PREDICATE rls.fn_TenantAccess(TenantId) ON dbo.Candidates AFTER INSERT,
ADD BLOCK PREDICATE rls.fn_TenantAccess(TenantId) ON dbo.Candidates AFTER UPDATE,
ADD BLOCK PREDICATE rls.fn_TenantAccess(TenantId) ON dbo.Candidates BEFORE UPDATE,
ADD BLOCK PREDICATE rls.fn_TenantAccess(TenantId) ON dbo.Candidates BEFORE DELETE,
ADD FILTER PREDICATE rls.fn_TenantAccess(TenantId) ON dbo.Interviews,
ADD BLOCK PREDICATE rls.fn_TenantAccess(TenantId) ON dbo.Interviews AFTER INSERT,
ADD BLOCK PREDICATE rls.fn_TenantAccess(TenantId) ON dbo.Interviews AFTER UPDATE,
ADD BLOCK PREDICATE rls.fn_TenantAccess(TenantId) ON dbo.Interviews BEFORE UPDATE,
ADD BLOCK PREDICATE rls.fn_TenantAccess(TenantId) ON dbo.Interviews BEFORE DELETE,
ADD FILTER PREDICATE rls.fn_TenantAccess(TenantId) ON dbo.JobApplications,
ADD BLOCK PREDICATE rls.fn_TenantAccess(TenantId) ON dbo.JobApplications AFTER INSERT,
ADD BLOCK PREDICATE rls.fn_TenantAccess(TenantId) ON dbo.JobApplications AFTER UPDATE,
ADD BLOCK PREDICATE rls.fn_TenantAccess(TenantId) ON dbo.JobApplications BEFORE UPDATE,
ADD BLOCK PREDICATE rls.fn_TenantAccess(TenantId) ON dbo.JobApplications BEFORE DELETE,
ADD FILTER PREDICATE rls.fn_TenantAccess(TenantId) ON dbo.JobRequisitions,
ADD BLOCK PREDICATE rls.fn_TenantAccess(TenantId) ON dbo.JobRequisitions AFTER INSERT,
ADD BLOCK PREDICATE rls.fn_TenantAccess(TenantId) ON dbo.JobRequisitions AFTER UPDATE,
ADD BLOCK PREDICATE rls.fn_TenantAccess(TenantId) ON dbo.JobRequisitions BEFORE UPDATE,
ADD BLOCK PREDICATE rls.fn_TenantAccess(TenantId) ON dbo.JobRequisitions BEFORE DELETE,
ADD FILTER PREDICATE rls.fn_TenantAccess(TenantId) ON dbo.HumanFlowRoles,
ADD BLOCK PREDICATE rls.fn_TenantAccess(TenantId) ON dbo.HumanFlowRoles AFTER INSERT,
ADD BLOCK PREDICATE rls.fn_TenantAccess(TenantId) ON dbo.HumanFlowRoles AFTER UPDATE,
ADD BLOCK PREDICATE rls.fn_TenantAccess(TenantId) ON dbo.HumanFlowRoles BEFORE UPDATE,
ADD BLOCK PREDICATE rls.fn_TenantAccess(TenantId) ON dbo.HumanFlowRoles BEFORE DELETE
WITH (STATE = ON);");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("DROP SECURITY POLICY IF EXISTS rls.TenantIsolation;");
            migrationBuilder.Sql("DROP FUNCTION IF EXISTS rls.fn_TenantAccess;");
            migrationBuilder.Sql("DROP SCHEMA IF EXISTS rls;");
        }
    }
}
