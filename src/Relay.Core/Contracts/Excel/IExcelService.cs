using Microsoft.AspNetCore.Mvc;

namespace Relay.Core.Contracts.Excel;

public interface IExcelService
{
    FileStreamResult ExportToExcel<T>(IEnumerable<T> data, string worksheetName = "Sheet1");
}
