using ClosedXML.Excel;

namespace HumanFlow.Web.Data.Reports;

/// <summary>Planilla de un informe: título (fecha de corte y filtros), encabezados y filas, en el orden de la pantalla.</summary>
public static class ReportExport
{
    public static byte[] ToXlsx(string sheet, string title, IReadOnlyList<string> headers, IEnumerable<IReadOnlyList<object?>> rows)
    {
        using var book = new XLWorkbook();
        var ws = book.Worksheets.Add(sheet);
        ws.Cell(1, 1).Value = title;
        ws.Cell(1, 1).Style.Font.Bold = true;
        ws.Cell(1, 1).Style.Font.FontSize = 13;

        for (var c = 0; c < headers.Count; c++)
        {
            ws.Cell(3, c + 1).Value = headers[c];
            ws.Cell(3, c + 1).Style.Font.Bold = true;
        }

        var r = 4;
        foreach (var row in rows)
        {
            for (var c = 0; c < row.Count; c++)
            {
                var cell = ws.Cell(r, c + 1);
                switch (row[c])
                {
                    case null: break;
                    case DateOnly d:
                        cell.Value = d.ToDateTime(TimeOnly.MinValue);
                        cell.Style.DateFormat.Format = "dd/MM/yyyy";
                        break;
                    case int i: cell.Value = i; break;
                    case decimal m: cell.Value = m; break;
                    case double x: cell.Value = x; break;
                    case bool b: cell.Value = b ? "Sí" : "No"; break;
                    case var other: cell.Value = other.ToString(); break;
                }
            }
            r++;
        }

        ws.Columns(1, Math.Max(headers.Count, 1)).AdjustToContents();
        using var stream = new MemoryStream();
        book.SaveAs(stream);
        return stream.ToArray();
    }
}
