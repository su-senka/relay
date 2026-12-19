namespace Relay.Core.Contracts.Excel;

/// <summary>One column of an export: its header and how to read the value from a row.</summary>
/// <remarks>
/// Return typed values (<see cref="DateTime"/>, numbers) rather than formatted strings, so Excel can
/// sort and filter them; the export formats them for display.
/// </remarks>
public sealed record ExcelColumn<T>(string Header, Func<T, object?> Value);
