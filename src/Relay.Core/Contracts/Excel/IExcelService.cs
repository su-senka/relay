using Microsoft.AspNetCore.Mvc;

namespace Relay.Core.Contracts.Excel;

public interface IExcelService
{
    FileStreamResult ExportToExcel<T>(IEnumerable<T> data, string worksheetName = "Sheet1");

    /// <summary>An .xlsx with named columns: frozen header row, filter buttons, typed dates and numbers.</summary>
    FileStreamResult ExportTable<T>(IEnumerable<T> rows, IReadOnlyList<ExcelColumn<T>> columns, string downloadFileName);

    /// <summary>The same table as CSV: UTF-8 with BOM, comma-separated, ISO dates, invariant numbers.</summary>
    FileStreamResult ExportCsv<T>(IEnumerable<T> rows, IReadOnlyList<ExcelColumn<T>> columns, string downloadFileName);
}
