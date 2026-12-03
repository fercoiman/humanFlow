using AngleSharp.Dom;
using HumanFlow.Domain.Employees;
using HumanFlow.Domain.Recruitment;
using HumanFlow.Domain.Security;
using HumanFlow.Web.Components.Pages.Recruitment.Tabs;

namespace HumanFlow.ComponentTests;

/// <summary>
/// Pipeline de una requisición: al contratar, el candidato se vincula a un legajo existente
/// (sugerido por email). "Crear legajo" usa SQL propio de SQL Server para numerar y no se prueba acá.
/// </summary>
public sealed class RequisitionPipelineTabTests : ComponentTestBase
{
    private int _changes;

    private sealed record Scenario(JobRequisition Requisition, JobApplication Application, Candidate Candidate, Employee Employee);

    /// <summary>Candidata contratada sin legajo y un legajo existente con el mismo email (en otra capitalización).</summary>
    private Scenario Seed()
    {
        var requisition = new JobRequisition { TenantId = TenantId, RequisitionNumber = "REQ-001", Title = "Analista contable" };
        var candidate = new Candidate { TenantId = TenantId, FirstName = "Lucía", LastName = "Fernández", Email = "Lucia.Fernandez@mail.com" };
        var application = new JobApplication
        {
            TenantId = TenantId, CandidateId = candidate.Id, JobRequisitionId = requisition.Id,
            ApplicationDate = DateOnly.FromDateTime(DateTime.Today), Status = JobApplicationStatus.Hired
        };
        var employee = new Employee
        {
            TenantId = TenantId, EmployeeNumber = "EMP-0007", FirstName = "Lucía", LastName = "Fernández",
            Email = "lucia.fernandez@mail.com", Status = EmployeeStatus.Draft
        };
        using var db = NewDb();
        db.JobRequisitions.Add(requisition);
        db.Candidates.Add(candidate);
        db.JobApplications.Add(application);
        db.Employees.Add(employee);
        db.SaveChanges();
        return new Scenario(requisition, application, candidate, employee);
    }

    private IRenderedComponent<RequisitionPipelineTab> RenderTab(Scenario s)
    {
        var access = Access();
        return Render<RequisitionPipelineTab>(p => p
            .Add(x => x.Requisition, s.Requisition)
            .Add(x => x.Applications, [s.Application])
            .Add(x => x.CandidateMap, new Dictionary<Guid, Candidate> { [s.Candidate.Id] = s.Candidate })
            .Add(x => x.InterviewMap, new Dictionary<Guid, List<Interview>>())
            .Add(x => x.Employees, [s.Employee])
            .Add(x => x.Access, access)
            .Add(x => x.OnChanged, () => _changes++));
    }

    private static IElement Button(IRenderedComponent<RequisitionPipelineTab> cut, string text)
        => cut.FindAll("button").First(b => b.TextContent.Trim() == text);

    [Fact]
    public void hired_candidate_suggests_the_employee_with_the_same_email()
    {
        SignInWith("AR", Permissions.RecruitmentRead, Permissions.RecruitmentManage, Permissions.EmployeesManage);
        var cut = RenderTab(Seed());

        Button(cut, "Ver").Click();

        Assert.Contains("Ya existe el legajo Lucía Fernández (EMP-0007) con el mismo email", cut.Find(".hf-termination-warning").TextContent);
        Assert.Contains(cut.FindAll("button"), b => b.TextContent.Trim() == "Crear legajo desde el candidato");
    }

    [Fact]
    public void linking_ties_the_application_to_the_employee_and_records_it_in_the_employee_history()
    {
        SignInWith("AR", Permissions.RecruitmentRead, Permissions.RecruitmentManage, Permissions.EmployeesManage);
        var s = Seed();
        var cut = RenderTab(s);

        Button(cut, "Ver").Click();
        Button(cut, "Vincular").Click();

        cut.WaitForAssertion(() => Assert.Equal(1, _changes));
        using var db = NewDb();
        Assert.Equal(s.Employee.Id, db.JobApplications.Single().HiredEmployeeId);
        var linked = Assert.Single(db.EmployeeEvents, e => e.EventType == EmployeeEventTypes.ApplicationLinked);
        Assert.Equal(s.Employee.Id, linked.EmployeeId);
        Assert.Equal(ApplicationLinkText.LinkedTitle, linked.Title);
        Assert.Contains("REQ-001", linked.Description);
    }

    [Fact]
    public void without_permission_on_employees_the_hiring_options_are_hidden()
    {
        SignInWith("AR", Permissions.RecruitmentRead, Permissions.RecruitmentManage);
        var cut = RenderTab(Seed());

        Button(cut, "Ver").Click();

        Assert.DoesNotContain(cut.FindAll("button"), b => b.TextContent.Trim() is "Crear legajo desde el candidato" or "Vincular");
    }
}
