using System.Text;
using ClosedXML.Excel;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using MiniGeo.Data;
using MiniGeo.Services;
using Xunit;

namespace MiniGeo.Tests;

public class ExportTests
{
    private static async Task<(AppDbContext db, IGeoExportService svc, SqliteConnection conn)> NewExportSvcAsync()
    {
        var conn = new SqliteConnection("DataSource=:memory:");
        conn.Open();
        var opt = new DbContextOptionsBuilder<AppDbContext>().UseSqlite(conn).Options;
        var db = new AppDbContext(opt);
        db.Database.EnsureCreated();
        await Seeder.SeedAsync(db);
        return (db, new GeoExportService(db), conn);
    }

    [Fact]
    public async Task ExportExcel_ReturnsValidXlsxWithProvincesWardsAndRegions()
    {
        var (db, svc, conn) = await NewExportSvcAsync();
        using (conn)
        await using (db)
        {
            var bytes = await svc.ExportExcelAsync();
            Assert.True(bytes.Length > 100);
            Assert.Equal(new byte[] { 0x50, 0x4B, 0x03, 0x04 }, bytes[..4]);

            using var wb = new XLWorkbook(new MemoryStream(bytes));
            Assert.True(wb.Worksheets.Contains("Tỉnh Thành"));
            Assert.True(wb.Worksheets.Contains("Phường Xã"));
            Assert.True(wb.Worksheets.Contains("Vùng phục vụ"));
            Assert.True(wb.Worksheet("Tỉnh Thành").LastRowUsed()!.RowNumber() >= 35);
        }
    }

    [Fact]
    public async Task ExportPdf_ReturnsValidPdfHeader()
    {
        var (db, svc, conn) = await NewExportSvcAsync();
        using (conn)
        await using (db)
        {
            var bytes = await svc.ExportPdfAsync();
            Assert.True(bytes.Length > 500);
            Assert.Equal("%PDF-", Encoding.ASCII.GetString(bytes, 0, 5));
        }
    }
}
