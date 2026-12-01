using System.Globalization;
using System.Text;
using ClosedXML.Excel;
using HumanFlow.Domain.Employees.Import;

namespace HumanFlow.Web.Data.Import;

/// <summary>Encabezados y filas de una planilla, como texto.</summary>
public sealed record SpreadsheetData(IReadOnlyList<string?> Headers, IReadOnlyList<ImportSourceRow> Rows);

/// <summary>Lee planillas .xlsx (primera hoja) y .csv (separador , o ;, UTF-8 o Windows-1252).</summary>
public static class SpreadsheetReader
{
    public const long MaxFileBytes = 5 * 1024 * 1024;

    public static bool IsSupported(string fileName)
        => Path.GetExtension(fileName).ToLowerInvariant() is ".xlsx" or ".csv";

    public static SpreadsheetData Read(Stream content, string fileName)
        => Path.GetExtension(fileName).ToLowerInvariant() switch
        {
            ".xlsx" => ReadXlsx(content),
            ".csv"  => ReadCsv(content),
            _       => throw new InvalidDataException("Formato no admitido: use .xlsx o .csv.")
        };

    private static SpreadsheetData ReadXlsx(Stream content)
    {
        using var workbook = new XLWorkbook(content);
        var sheet = workbook.Worksheets.First();
        var used = sheet.RangeUsed();
        if (used is null) return new SpreadsheetData([], []);
        var firstRow = used.FirstRow().RowNumber();
        var lastRow = used.LastRow().RowNumber();
        var lastCol = used.LastColumn().ColumnNumber();

        var headers = Enumerable.Range(1, lastCol).Select(c => CellText(sheet.Cell(firstRow, c))).ToList();
        var rows = new List<ImportSourceRow>();
        for (var r = firstRow + 1; r <= lastRow; r++)
            rows.Add(new ImportSourceRow(r, Enumerable.Range(1, lastCol).Select(c => CellText(sheet.Cell(r, c))).ToList()));
        return new SpreadsheetData(headers, rows);
    }

    private static string? CellText(IXLCell cell)
    {
        if (cell.IsEmpty()) return null;
        return cell.DataType switch
        {
            XLDataType.DateTime => cell.GetDateTime().ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
            // Números como DNI o CUIL: sin separador de miles ni notación científica
            XLDataType.Number   => cell.GetDouble().ToString("0.##########", CultureInfo.InvariantCulture),
            XLDataType.Boolean  => cell.GetBoolean() ? "Sí" : "No",
            _                   => cell.GetFormattedString()
        };
    }

    private static SpreadsheetData ReadCsv(Stream content)
    {
        using var buffer = new MemoryStream();
        content.CopyTo(buffer);
        var bytes = buffer.ToArray();
        string text;
        try { text = new UTF8Encoding(false, throwOnInvalidBytes: true).GetString(bytes); }
        catch (DecoderFallbackException) { text = Encoding.Latin1.GetString(bytes); } // Excel "CSV" en Windows
        text = text.TrimStart('﻿');

        var firstLine = text.Split('\n', 2)[0];
        var separator = firstLine.Count(c => c == ';') > firstLine.Count(c => c == ',') ? ';' : ',';
        var records = ParseCsv(text, separator);
        if (records.Count == 0) return new SpreadsheetData([], []);
        var rows = records.Skip(1).Select((cells, i) => new ImportSourceRow(i + 2, cells)).ToList();
        return new SpreadsheetData(records[0], rows);
    }

    /// <summary>CSV con comillas dobles (RFC 4180): admite separadores y saltos de línea dentro de comillas.</summary>
    public static List<IReadOnlyList<string?>> ParseCsv(string text, char separator)
    {
        var records = new List<IReadOnlyList<string?>>();
        var fields = new List<string?>();
        var field = new StringBuilder();
        var quoted = false;
        for (var i = 0; i < text.Length; i++)
        {
            var c = text[i];
            if (quoted)
            {
                if (c == '"' && i + 1 < text.Length && text[i + 1] == '"') { field.Append('"'); i++; }
                else if (c == '"') quoted = false;
                else field.Append(c);
            }
            else if (c == '"') quoted = true;
            else if (c == separator) { fields.Add(field.ToString()); field.Clear(); }
            else if (c == '\n' || c == '\r')
            {
                if (c == '\r' && i + 1 < text.Length && text[i + 1] == '\n') i++;
                fields.Add(field.ToString()); field.Clear();
                records.Add(fields); fields = [];
            }
            else field.Append(c);
        }
        if (field.Length > 0 || fields.Count > 0) { fields.Add(field.ToString()); records.Add(fields); }
        return records;
    }

    /// <summary>Plantilla .xlsx con los encabezados, una fila de ejemplo y una hoja de instrucciones.</summary>
    public static byte[] BuildTemplate()
    {
        using var workbook = new XLWorkbook();
        var sheet = workbook.Worksheets.Add("Empleados");
        var fields = EmployeeImport.Fields;
        string[] example = ["", "Pérez", "Ana", "ana.perez@empresa.com", "ana@gmail.com", "+54 11 5555-0000", "30123456",
                            "27-30123456-8", "15/03/1985", "01/02/2024", "Activo", "Analista de RRHH", "Recursos Humanos",
                            "Argentina", "Av. Siempreviva 742", "No"];
        // Texto en todas las celdas de datos: evita que Excel altere DNI, CUIL o fechas
        sheet.Range(2, 1, EmployeeImport.MaxRows + 1, fields.Count).Style.NumberFormat.Format = "@";
        for (var i = 0; i < fields.Count; i++)
        {
            var header = sheet.Cell(1, i + 1);
            header.Value = fields[i].Header + (fields[i].Required ? " *" : "");
            header.Style.Font.Bold = true;
            header.Style.Fill.BackgroundColor = XLColor.FromHtml("#EEF2FF");
            sheet.Cell(2, i + 1).SetValue(example[i]);
        }
        sheet.Columns(1, fields.Count).AdjustToContents();
        sheet.SheetView.FreezeRows(1);

        var help = workbook.Worksheets.Add("Instrucciones");
        help.Cell(1, 1).Value = "Columna";
        help.Cell(1, 2).Value = "Obligatoria";
        help.Cell(1, 3).Value = "Formato / observaciones";
        help.Row(1).Style.Font.Bold = true;
        for (var i = 0; i < fields.Count; i++)
        {
            help.Cell(i + 2, 1).Value = fields[i].Header;
            help.Cell(i + 2, 2).Value = fields[i].Required ? "Sí (en altas)" : "No";
            help.Cell(i + 2, 3).Value = fields[i].Help;
        }
        help.Cell(fields.Count + 3, 1).Value = "Borre la fila de ejemplo antes de importar. Máximo " + EmployeeImport.MaxRows + " filas por archivo.";
        help.Columns(1, 3).AdjustToContents();

        using var output = new MemoryStream();
        workbook.SaveAs(output);
        return output.ToArray();
    }
}
