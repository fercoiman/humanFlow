using System.Globalization;
using HumanFlow.Web.Data.Reports;
using Microsoft.AspNetCore.Components;

namespace HumanFlow.Web.Components.Pages.Reports.Tabs;

/// <summary>
/// Pestaña de informes: recibe la foto ya cargada por la página (no consulta la base) y una función
/// para descargar la planilla. Todo lo que muestra se calcula en memoria.
/// </summary>
public abstract class ReportTabBase : ComponentBase
{
    [Parameter, EditorRequired] public HeadcountReport Report { get; set; } = default!;

    /// <summary>Licencias y vacaciones (solo las pestañas que las usan).</summary>
    [Parameter] public LeaveReport Leaves { get; set; } = default!;

    /// <summary>Sueldos (solo con "Ver compensaciones").</summary>
    [Parameter] public CompensationReport Compensation { get; set; } = default!;

    /// <summary>Reclutamiento y desempeño.</summary>
    [Parameter] public RecruitmentReport Recruitment { get; set; } = default!;

    protected static string Money(decimal value, HumanFlow.Domain.Employees.Currency currency)
        => $"{HumanFlow.Domain.Employees.Currencies.Symbol(currency)} {value.ToString("N0", Es)}";

    protected static string Usd(decimal value) => $"USD {value.ToString("N0", Es)}";

    /// <summary>Descarga un archivo (nombre, contenido); la página verifica el permiso antes.</summary>
    [Parameter, EditorRequired] public Func<string, byte[], Task> Download { get; set; } = default!;

    protected static readonly CultureInfo Es = CultureInfo.GetCultureInfo("es-AR");

    protected static DateOnly Today => DateOnly.FromDateTime(DateTime.Today);

    protected static DateOnly FirstOfMonth(DateOnly d) => new(d.Year, d.Month, 1);

    protected static string F(DateOnly d) => d.ToString("dd/MM/yyyy", CultureInfo.InvariantCulture);

    protected static string MonthLabel(DateOnly month) => month.ToString("MMM yy", Es);

    protected static string Pct(decimal value) => value.ToString("0.0", Es) + " %";

    protected static Guid? ParseId(string value) => Guid.TryParse(value, out var id) ? id : null;
}
