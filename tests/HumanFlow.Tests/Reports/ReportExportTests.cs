using ClosedXML.Excel;
using HumanFlow.Web.Data.Reports;

namespace HumanFlow.Tests.Reports;

public sealed class ReportExportTests
{
    [Fact]
    public void xlsx_has_title_headers_and_rows()
    {
        var bytes = ReportExport.ToXlsx("Activos", "Activos al 03/12/2026",
            ["Legajo", "Nombre", "Ingreso", "Antigüedad"],
            [
                ["EMP-001", "Ana Paz", new DateOnly(2024, 1, 15), "1 a 3 años"],
                ["EMP-002", "Luis Gil", new DateOnly(2010, 6, 1), "Más de 10 años"]
            ]);

        using var book = new XLWorkbook(new MemoryStream(bytes));
        var sheet = book.Worksheet("Activos");
        Assert.Equal("Activos al 03/12/2026", sheet.Cell(1, 1).GetString());
        Assert.Equal(["Legajo", "Nombre", "Ingreso", "Antigüedad"], Enumerable.Range(1, 4).Select(c => sheet.Cell(3, c).GetString()));
        Assert.True(sheet.Cell(3, 1).Style.Font.Bold);
        Assert.Equal("EMP-002", sheet.Cell(5, 1).GetString());
        Assert.Equal(new DateTime(2024, 1, 15), sheet.Cell(4, 3).GetDateTime());
        Assert.Equal(5, sheet.LastRowUsed()!.RowNumber());
    }
}
