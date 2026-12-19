using System.Reflection;
using ClosedXML.Excel;
using Microsoft.AspNetCore.Mvc;
using Relay.Core.Contracts.Excel;

namespace Relay.Infra.Excel;

public class ExcelService : IExcelService
{
    private const string ExcelContentType = "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet";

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
            if (str.Length > 0 && str[0] == '=')
            {
                cell.FormulaA1 = str.Substring(1);
            }
            else
            {
                cell.Value = str;
            }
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
