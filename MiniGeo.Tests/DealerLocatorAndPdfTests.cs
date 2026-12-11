using System.Text;
using System.Text.Json;
using ClosedXML.Excel;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using MiniGeo.Controllers;
using MiniGeo.Data;
using MiniGeo.Services;
using Xunit;

namespace MiniGeo.Tests;

public class DealerLocatorAndPdfTests
{
    private sealed class NoopCache : ICache
    {
        public bool Enabled => false;
        public Task<T?> GetAsync<T>(string key) => Task.FromResult<T?>(default);
        public Task SetAsync<T>(string key, T value, TimeSpan ttl) => Task.CompletedTask;
        public Task RemoveByPrefixAsync(string prefix) => Task.CompletedTask;
    }

    private static async Task<(AppDbContext db, DealerLocatorService dlSvc, DealerLocatorController dlCtrl, GeoExportService expSvc, ExportController expCtrl, SqliteConnection conn)> NewContextAsync()
    {
        var conn = new SqliteConnection("DataSource=:memory:");
        conn.Open();
        var opt = new DbContextOptionsBuilder<AppDbContext>().UseSqlite(conn).Options;
        var db = new AppDbContext(opt);
        await Seeder.SeedAsync(db);

        var logSvc = new LogisticsService(db);
        var dlSvc = new DealerLocatorService(db);
        var expSvc = new GeoExportService(db);
        var dlCtrl = new DealerLocatorController(dlSvc, new NoopCache());
        var expCtrl = new ExportController(expSvc, logSvc);
        return (db, dlSvc, dlCtrl, expSvc, expCtrl, conn);
    }

    [Fact]
    public async Task Seeder_SeedsNationwideDealers_And_HaversineNearest_SortsAccurately()
    {
        var (db, dlSvc, _, _, _, conn) = await NewContextAsync();
        using (conn)
        await using (db)
        {
            Assert.True(await db.DealerLocations.CountAsync() >= 25);
            Assert.True(await db.DealerInquiryLogs.CountAsync() >= 3);

            var all = await db.DealerLocations.AsNoTracking().ToListAsync();
            foreach (var requiredArea in new[] { "Hà Nội", "TP. Hồ Chí Minh", "Đà Nẵng", "Hải Phòng", "Cần Thơ", "Nghệ An", "Bình Dương", "Đồng Nai", "Khánh Hòa", "Quảng Ninh" })
            {
                Assert.Contains(all, d =>
                    d.ProvinceName.Contains(requiredArea, StringComparison.OrdinalIgnoreCase) ||
                    d.DistrictOrWard.Contains(requiredArea, StringComparison.OrdinalIgnoreCase) ||
                    d.Address.Contains(requiredArea, StringComparison.OrdinalIgnoreCase));
            }

            var hnNearest = await dlSvc.FindNearestAsync(21.0285, 105.8542, null, null, null, null, 5);
            Assert.Equal(5, hnNearest.Items.Count);
            Assert.Equal("01", hnNearest.Items[0].Dealer.ProvinceCode);
            Assert.True(hnNearest.Items[0].DistanceKm < 15.0);
            Assert.True(hnNearest.Items[0].WithinGeoFence);

            for (int i = 1; i < hnNearest.Items.Count; i++)
                Assert.True(hnNearest.Items[i].DistanceKm >= hnNearest.Items[i - 1].DistanceKm);

            var hcmNearest = await dlSvc.FindNearestAsync(10.7769, 106.7009, null, null, null, 50, 5);
            Assert.Equal("79", hcmNearest.Items[0].Dealer.ProvinceCode);
            Assert.All(hcmNearest.Items, x => Assert.True(x.DistanceKm <= 50));
        }
    }

    [Fact]
    public async Task DealerLocator_QueryAliases_RadiusAndFlags_Work()
    {
        var (db, _, dlCtrl, _, _, conn) = await NewContextAsync();
        using (conn)
        await using (db)
        {
            // Filter by province name "Bình Dương", serviceType "BodyPaint", and radiusKm from Thủ Dầu Một
            var bdRes = Assert.IsType<OkObjectResult>(await dlCtrl.ListDealers(
                province: "Bình Dương", serviceType: "BodyPaint", lat: 10.9804, lng: 106.6519, radiusKm: 30, page: 1, pageSize: 15));
            using var bdDoc = JsonDocument.Parse(JsonSerializer.Serialize(bdRes.Value));
            Assert.True(bdDoc.RootElement.GetProperty("total").GetInt32() >= 1);
            var first = bdDoc.RootElement.GetProperty("items")[0];
            Assert.Equal("DL-BD-01", first.GetProperty("Code").GetString());
            Assert.True(first.GetProperty("Is3S").GetBoolean());
            Assert.True(first.GetProperty("HasShowroom").GetBoolean());
            Assert.True(first.GetProperty("HasBodyPaint").GetBoolean());
            Assert.True(first.GetProperty("DistanceKm").GetDouble() <= 5.0);

            // Nearest endpoint defaults to limit=5 and sorts ascending by distance
            var nearestRes = Assert.IsType<OkObjectResult>(await dlCtrl.Nearest(lat: 16.0544, lng: 108.2022, limit: 5));
            using var nearDoc = JsonDocument.Parse(JsonSerializer.Serialize(nearestRes.Value));
            var nearItems = nearDoc.RootElement.GetProperty("Items");
            Assert.Equal(5, nearItems.GetArrayLength());
            Assert.Equal("48", nearItems[0].GetProperty("Dealer").GetProperty("ProvinceCode").GetString());
        }
    }

    [Fact]
    public async Task DealerLocator_Crud_Pagination_And_InquiryMatching_Work()
    {
        var (db, _, dlCtrl, _, _, conn) = await NewContextAsync();
        using (conn)
        await using (db)
        {
            var page1 = Assert.IsType<OkObjectResult>(await dlCtrl.ListDealers(null, null, null, null, null, 1, 15));
            var pageJson = JsonSerializer.Serialize(page1.Value);
            Assert.Contains("DL-HN-01", pageJson);

            var create = Assert.IsType<OkObjectResult>(await dlCtrl.CreateDealer(new DealerUpsertDto(
                "DL-TEST-99", "Hyundai Test GeoFence 3S", "3S", "Hyundai", "48", "Cẩm Lệ",
                "123 CMT8, Đà Nẵng", 16.0123, 108.1988, "Sales, Service", "08:00 - 17:30",
                "1900-999-888", "test@hyundai.vn", 25.0, true)));
            using var createDoc = JsonDocument.Parse(JsonSerializer.Serialize(create.Value));
            var id = createDoc.RootElement.GetProperty("dealer").GetProperty("Id").GetInt32();

            var upd = Assert.IsType<OkObjectResult>(await dlCtrl.UpdateDealer(id, new DealerUpsertDto(
                "DL-TEST-99", "Hyundai Test GeoFence Updated", "3S", "Hyundai", "48", "Cẩm Lệ",
                "123 CMT8, Đà Nẵng", 16.0123, 108.1988, "Sales, Service, EV Charging", "08:00 - 18:00",
                "1900-999-888", "test@hyundai.vn", 30.0, true)));
            Assert.Contains("Updated", JsonSerializer.Serialize(upd.Value));

            var inqRes = Assert.IsType<OkObjectResult>(await dlCtrl.CreateInquiry(new DealerInquiryCreateDto(
                "Phạm Văn K", "0905123456", "Hyundai Palisade", "TestDrive", 16.0544, 108.2022, null, "Test API")));
            var inqJson = JsonSerializer.Serialize(inqRes.Value);
            Assert.Contains("DLQ-", inqJson);

            var del = Assert.IsType<OkObjectResult>(await dlCtrl.DeleteDealer(id));
            Assert.Contains("true", JsonSerializer.Serialize(del.Value), StringComparison.OrdinalIgnoreCase);
        }
    }

    [Fact]
    public async Task All_PdfSharpCore_And_DealersExcel_Exports_ReturnValidBinary()
    {
        var (db, _, _, expSvc, expCtrl, conn) = await NewContextAsync();
        using (conn)
        await using (db)
        {
            var geoPdf = Assert.IsType<FileContentResult>(await expCtrl.ExportPdf(null));
            Assert.Equal("%PDF-", Encoding.ASCII.GetString(geoPdf.FileContents, 0, 5));

            var dealerPdf = Assert.IsType<FileContentResult>(await expCtrl.ExportDealersPdf(null, null));
            Assert.Equal("%PDF-", Encoding.ASCII.GetString(dealerPdf.FileContents, 0, 5));

            var dealerXlsx = Assert.IsType<FileContentResult>(await expCtrl.ExportDealersExcel(null, null));
            Assert.Equal(new byte[] { 0x50, 0x4B, 0x03, 0x04 }, dealerXlsx.FileContents[..4]);
            using var ms = new MemoryStream(dealerXlsx.FileContents);
            using var wb = new XLWorkbook(ms);
            Assert.True(wb.Worksheets.Contains("DaiLy_3S_ToanQuoc"));
            Assert.True(wb.Worksheets.Contains("YeuCau_KhachHang"));

            var logPdf = await expSvc.ExportLogisticsMatrixPdfAsync();
            Assert.Equal("%PDF-", Encoding.ASCII.GetString(logPdf, 0, 5));
        }
    }
}
