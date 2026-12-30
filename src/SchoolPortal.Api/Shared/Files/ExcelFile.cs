using System.IO.Compression;
using ClosedXML.Excel;

namespace SchoolPortal.Api.Shared.Files;

/// <summary>Opens the Excel files that people upload, within safe limits.</summary>
public static class ExcelFile
{
    public const string ContentType = "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet";
    public const int MaxFileBytes = 2 * 1024 * 1024;

    /// <summary>The file, and some room for the other fields of the form.</summary>
    public const int MaxRequestBytes = MaxFileBytes + 100_000;
    public const int MaxRows = 1000;
    private const int MaxSheets = 40;
    private const long MaxUnpackedBytes = 50 * 1024 * 1024;

    public static ProblemHttpResult NotReadable() =>
        Problems.BadRequest("Use an .xlsx file of up to 2 MB, with at most 40 sheets and 1000 rows on each.");

    public static async Task<byte[]> Bytes(IFormFile file, CancellationToken stop)
    {
        using var memory = new MemoryStream();
        await file.CopyToAsync(memory, stop);
        return memory.ToArray();
    }

    /// <summary>Null when the file is not an Excel file we can read, or is too big.</summary>
    public static T? Read<T>(byte[] file, Func<XLWorkbook, T?> read) where T : class
    {
        try
        {
            // A small file can unpack into a huge one, so look before opening it.
            using (var zip = new ZipArchive(new MemoryStream(file)))
                if (zip.Entries.Sum(entry => entry.Length) > MaxUnpackedBytes)
                    return null;

            using var workbook = new XLWorkbook(new MemoryStream(file));
            return workbook.Worksheets.Count > MaxSheets
                || workbook.Worksheets.Any(sheet => (sheet.LastRowUsed()?.RowNumber() ?? 0) > MaxRows)
                ? null : read(workbook);
        }
        // The file comes from a person, and a damaged one makes the library throw many kinds of error.
        catch (Exception)
        {
            return null;
        }
    }
}
