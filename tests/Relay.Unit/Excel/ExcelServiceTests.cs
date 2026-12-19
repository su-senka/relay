using System.Text;
using ClosedXML.Excel;
using Shouldly;
using Relay.Core.Contracts.Excel;
using Relay.Infra.Excel;

namespace Relay.Unit.Excel;

public sealed class ExcelServiceTests
{
    private sealed record Row(string Name, DateTime Deadline, int Percent);

    private static readonly IReadOnlyList<ExcelColumn<Row>> Columns =
    [
        new("Name", r => r.Name),
        new("Deadline", r => r.Deadline),
        new("Progress %", r => r.Percent),
    ];

    private static readonly Row[] Rows =
    [
        new("=HYPERLINK(\"http://evil\")", new DateTime(2026, 3, 5), 60),
        new("Budget, Q3", new DateTime(2026, 11, 12), -5),
        new("Review", new DateTime(2026, 11, 12, 14, 30, 0), 100),
    ];

    [Fact]
    public void Csv_opens_in_Excel_and_never_carries_a_formula()
    {
        var result = new ExcelService().ExportCsv(Rows, Columns, "tasks.csv");

        var bytes = ((MemoryStream)result.FileStream).ToArray();
        bytes.Take(3).ShouldBe(new byte[] { 0xEF, 0xBB, 0xBF });

        var lines = Encoding.UTF8.GetString(bytes[3..]).Split("\r\n", StringSplitOptions.RemoveEmptyEntries);
        lines[0].ShouldBe("Name,Deadline,Progress %");
        lines[1].ShouldBe("\"'=HYPERLINK(\"\"http://evil\"\")\",2026-03-05,60");
        lines[2].ShouldBe("\"Budget, Q3\",2026-11-12,-5");
        lines[3].ShouldBe("Review,2026-11-12 14:30,100");
        result.FileDownloadName.ShouldBe("tasks.csv");
    }

    [Fact]
    public void Xlsx_prints_landscape_one_page_wide_with_the_header_on_every_page()
    {
        var result = new ExcelService().ExportTable(Rows, Columns, "tasks.xlsx");

        using var workbook = new XLWorkbook(result.FileStream);
        var setup = workbook.Worksheet(1).PageSetup;

        setup.PaperSize.ShouldBe(XLPaperSize.A4Paper);
        setup.PageOrientation.ShouldBe(XLPageOrientation.Landscape);
        (setup.PagesWide, setup.PagesTall).ShouldBe((1, 0));
        (setup.FirstRowToRepeatAtTop, setup.LastRowToRepeatAtTop).ShouldBe((1, 1));
    }

    [Fact]
    public void Xlsx_writes_text_as_text_and_dates_as_dates()
    {
        var result = new ExcelService().ExportTable(Rows, Columns, "tasks.xlsx");

        using var workbook = new XLWorkbook(result.FileStream);
        var sheet = workbook.Worksheet(1);

        sheet.Cell(1, 1).GetString().ShouldBe("Name");
        sheet.Cell(2, 1).HasFormula.ShouldBeFalse();
        sheet.Cell(2, 1).GetString().ShouldBe("=HYPERLINK(\"http://evil\")");
        sheet.Cell(2, 2).DataType.ShouldBe(XLDataType.DateTime);
        sheet.Cell(2, 3).GetValue<int>().ShouldBe(60);
        sheet.SheetView.SplitRow.ShouldBe(1);
        sheet.AutoFilter.IsEnabled.ShouldBeTrue();
    }

    [Fact]
    public void The_generic_export_no_longer_turns_text_into_formulas()
    {
        var result = new ExcelService().ExportToExcel(new[] { new { Name = "=1+1" } }, "late.xlsx");

        using var workbook = new XLWorkbook(result.FileStream);
        var cell = workbook.Worksheet(1).Cell(2, 1);
        cell.HasFormula.ShouldBeFalse();
        cell.GetString().ShouldBe("=1+1");
    }
}
