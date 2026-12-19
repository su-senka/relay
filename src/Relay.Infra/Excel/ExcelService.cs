using System.Globalization;
using System.Reflection;
using System.Text;
using ClosedXML.Excel;
using Microsoft.AspNetCore.Mvc;
using Relay.Core.Contracts.Excel;

namespace Relay.Infra.Excel;

public class ExcelService : IExcelService
{
    private const string ExcelContentType = "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet";
    private const string CsvContentType = "text/csv; charset=utf-8";
    private const int MaxColumnWidth = 60;

    public FileStreamResult ExportTable<T>(IEnumerable<T> rows, IReadOnlyList<ExcelColumn<T>> columns, string downloadFileName)
    {
        ArgumentNullException.ThrowIfNull(rows);
        ArgumentNullException.ThrowIfNull(columns);

        using var workbook = new XLWorkbook();
        var sheet = workbook.AddWorksheet("Tasks");

        for (var c = 0; c < columns.Count; c++)
            sheet.Cell(1, c + 1).Value = columns[c].Header;

        var r = 2;
        foreach (var row in rows)
        {
            for (var c = 0; c < columns.Count; c++)
                WriteTypedValue(sheet.Cell(r, c + 1), columns[c].Value(row));
            r++;
        }

        // A table people can work with straight away: header stays visible while scrolling, each
        // column has a filter button, widths follow the content (capped so long names wrap).
        var header = sheet.Range(1, 1, 1, columns.Count);
        header.Style.Font.Bold = true;
        header.Style.Border.BottomBorder = XLBorderStyleValues.Thin;
        sheet.SheetView.FreezeRows(1);
        if (columns.Count > 0)
            sheet.Range(1, 1, Math.Max(r - 1, 1), columns.Count).SetAutoFilter();
        sheet.Columns(1, columns.Count).AdjustToContents();
        foreach (var column in sheet.Columns(1, columns.Count))
        {
            if (column.Width > MaxColumnWidth)
            {
                column.Width = MaxColumnWidth;
                column.Style.Alignment.WrapText = true;
            }
        }

        // On paper: A4 landscape, every column on one page width (as many pages down as it takes),
        // the header row again on each page, and a long row kept whole by wrapping, not cutting.
        sheet.PageSetup.PaperSize = XLPaperSize.A4Paper;
        sheet.PageSetup.PageOrientation = XLPageOrientation.Landscape;
        sheet.PageSetup.FitToPages(1, 0);
        sheet.PageSetup.SetRowsToRepeatAtTop(1, 1);
        sheet.PageSetup.Margins.SetLeft(0.4).SetRight(0.4).SetTop(0.5).SetBottom(0.5);
        sheet.PageSetup.Footer.Center.AddText(XLHFPredefinedText.PageNumber, XLHFOccurrence.AllPages);

        var stream = new MemoryStream();
        workbook.SaveAs(stream);
        stream.Position = 0;
        return new FileStreamResult(stream, ExcelContentType) { FileDownloadName = downloadFileName };
    }

    public FileStreamResult ExportCsv<T>(IEnumerable<T> rows, IReadOnlyList<ExcelColumn<T>> columns, string downloadFileName)
    {
        ArgumentNullException.ThrowIfNull(rows);
        ArgumentNullException.ThrowIfNull(columns);

        // Comma-separated with ISO dates and invariant numbers, so any locale's spreadsheet and any
        // script reads it the same. Excel needs the BOM to read UTF-8, or accents come out broken.
        var csv = new StringBuilder();
        csv.AppendJoin(',', columns.Select(c => CsvField(c.Header))).Append("\r\n");
        foreach (var row in rows)
            csv.AppendJoin(',', columns.Select(c => CsvField(FormatForCsv(c.Value(row))))).Append("\r\n");

        var bytes = new UTF8Encoding(encoderShouldEmitUTF8Identifier: true).GetPreamble()
            .Concat(Encoding.UTF8.GetBytes(csv.ToString()))
            .ToArray();
        return new FileStreamResult(new MemoryStream(bytes), CsvContentType) { FileDownloadName = downloadFileName };
    }

    /// <summary>Text is always written as text: a value starting with "=" must never become a formula.</summary>
    private static void WriteTypedValue(IXLCell cell, object? value)
    {
        switch (value)
        {
            case null:
                cell.Value = string.Empty;
                return;
            case string text:
                cell.SetValue(text);
                return;
            case DateTime date:
                cell.Value = date;
                cell.Style.DateFormat.Format = date.TimeOfDay == TimeSpan.Zero ? "yyyy-mm-dd" : "yyyy-mm-dd hh:mm";
                return;
            case int or long or short:
                cell.Value = Convert.ToInt64(value, CultureInfo.InvariantCulture);
                return;
            case double or decimal or float:
                cell.Value = Convert.ToDouble(value, CultureInfo.InvariantCulture);
                return;
            case bool flag:
                cell.Value = flag;
                return;
            default:
                cell.SetValue(value.ToString() ?? string.Empty);
                return;
        }
    }

    private static string FormatForCsv(object? value) => value switch
    {
        null => string.Empty,
        DateTime date => date.ToString(date.TimeOfDay == TimeSpan.Zero ? "yyyy-MM-dd" : "yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture),
        IFormattable number => number.ToString(null, CultureInfo.InvariantCulture),
        _ => value.ToString() ?? string.Empty,
    };

    /// <summary>
    /// Quotes when needed, and neutralises spreadsheet formula injection: a field starting with
    /// = + - @ (or a tab/CR) gets a leading apostrophe, so Excel shows it as text.
    /// </summary>
    private static string CsvField(string value)
    {
        if (value.Length > 0 && "=+-@\t\r".Contains(value[0]) && !double.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out _))
            value = "'" + value;

        return value.IndexOfAny([',', '"', '\n', '\r']) >= 0
            ? "\"" + value.Replace("\"", "\"\"") + "\""
            : value;
    }

    public FileStreamResult ExportToExcel<T>(IEnumerable<T> data, string downloadFileName = "export.xlsx")
    {
        ArgumentNullException.ThrowIfNull(data);

        if (string.IsNullOrEmpty(downloadFileName))
        {
            downloadFileName = "export.xlsx";
        }

        var file = StreamExcelDocument(data.ToList(), downloadFileName);
        return file;
    }

    private FileStreamResult StreamExcelDocument<T>(IList<T> data, string downloadFileName)
    {
        ArgumentNullException.ThrowIfNull(data);

        if (string.IsNullOrWhiteSpace(downloadFileName))
            throw new ArgumentException("File name cannot be null or whitespace.", nameof(downloadFileName));

        using var workbook = new XLWorkbook();
        var worksheet = workbook.AddWorksheet("Sheet1");

        var properties = typeof(T).GetProperties(BindingFlags.Public | BindingFlags.Instance);
        bool treatAsSingleValue = properties.Length == 0
                                   || typeof(T) == typeof(string)
                                   || typeof(T) == typeof(DateTime)
                                   || typeof(T) == typeof(TimeSpan)
                                   || typeof(T) == typeof(Guid);

        if (treatAsSingleValue)
        {
            worksheet.Cell(1, 1).Value = "Value";
        }
        else
        {
            for (int i = 0; i < properties.Length; i++)
            {
                worksheet.Cell(1, i + 1).Value = properties[i].Name;
            }
        }

        int currentRow = 2;
        foreach (var item in data)
        {
            if (treatAsSingleValue)
            {
                var value = item;
                var cell = worksheet.Cell(currentRow, 1);
                WriteCellValue(cell, value);
            }
            else
            {
                for (int j = 0; j < properties.Length; j++)
                {
                    object? value = properties[j].GetValue(item);
                    var cell = worksheet.Cell(currentRow, j + 1);
                    WriteCellValue(cell, value);
                }
            }
            currentRow++;
        }

        var headerRange = worksheet.Range(1, 1, 1, treatAsSingleValue ? 1 : properties.Length);
        headerRange.Style.Font.Bold = true;
        headerRange.Style.Fill.BackgroundColor = XLColor.FromArgb(0x40, 0x40, 0x40);
        headerRange.Style.Font.FontColor = XLColor.White;
        headerRange.Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Center;
        headerRange.Style.Alignment.Vertical = XLAlignmentVerticalValues.Center;

        worksheet.Columns().Width = 20;

        var memoryStream = new MemoryStream();
        workbook.SaveAs(memoryStream);
        memoryStream.Position = 0;

        var result = new FileStreamResult(memoryStream, ExcelContentType)
        {
            FileDownloadName = downloadFileName
        };

        return result;
    }

    private static void WriteCellValue(IXLCell cell, object? value)
    {
        if (value is null)
        {
            cell.Value = string.Empty;
            return;
        }

        if (value is string str)
        {
            // Never a formula: exported values come from user input (names, descriptions).
            cell.SetValue(str);
            return;
        }

        if (value is DateTime dt)
        {
            cell.Value = dt;
            cell.Style.DateFormat.Format = dt.Date == dt ? "dd/MMM/yyyy" : "dd/MMM/yyyy hh:mm:ss";
            return;
        }

        switch (Type.GetTypeCode(value.GetType()))
        {
            case TypeCode.Byte:
            case TypeCode.SByte:
            case TypeCode.Int16:
            case TypeCode.UInt16:
            case TypeCode.Int32:
            case TypeCode.UInt32:
            case TypeCode.Int64:
            case TypeCode.UInt64:
                cell.Value = Convert.ToInt64(value);
                cell.Style.NumberFormat.Format = "#,##0";
                return;
            case TypeCode.Decimal:
            case TypeCode.Double:
            case TypeCode.Single:
                cell.Value = Convert.ToDouble(value);
                cell.Style.NumberFormat.Format = "#,##0.00";
                return;
        }

        if (value is bool b)
        {
            cell.Value = b;
        }
        else
        {
            cell.Value = value.ToString() ?? string.Empty;
        }
    }
}
