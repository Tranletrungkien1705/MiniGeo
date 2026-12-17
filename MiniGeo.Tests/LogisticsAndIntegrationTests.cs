using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using ClosedXML.Excel;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using MiniGeo.Data;
using MiniGeo.Services;
using Xunit;

namespace MiniGeo.Tests;

[Collection("MiniGeoWebHost")]
public class LogisticsAndIntegrationTests
{
    private static async Task<(AppDbContext db, IGeoService geo, ILogisticsService logistics, IGeoExportService export, SqliteConnection conn)> NewServicesAsync()
    {
        var conn = new SqliteConnection("DataSource=:memory:");
        conn.Open();
        var opt = new DbContextOptionsBuilder<AppDbContext>().UseSqlite(conn).Options;
        var db = new AppDbContext(opt);
        await Seeder.SeedAsync(db);
        return (db, new GeoService(db), new LogisticsService(db), new GeoExportService(db), conn);
    }

    [Fact]
    public async Task Seeder_Populates63OldCodes_And_LogisticsTables_Idempotently()
    {
        var (db, _, _, _, conn) = await NewServicesAsync();
        using (conn)
        await using (db)
        {
            var olds = await db.OldProvinces.ToListAsync();
            Assert.Equal(63, olds.Count);
            Assert.All(olds, o => Assert.False(string.IsNullOrWhiteSpace(o.OldCode)));
            Assert.Equal(63, olds.Select(o => o.OldCode).Distinct().Count());

            Assert.True(await db.BorderGatePorts.CountAsync() >= 15);
            Assert.True(await db.FreightRateZones.CountAsync() >= 12);
            Assert.True(await db.LeadTimeMatrices.CountAsync() >= 25);

            // Đảm bảo giữ nguyên các cửa khẩu trọng điểm
            Assert.True(await db.BorderGatePorts.AnyAsync(g => g.Code == "20CK01"));
            Assert.True(await db.BorderGatePorts.AnyAsync(g => g.Code == "31CB01"));
            Assert.True(await db.BorderGatePorts.AnyAsync(g => g.Code == "79CB01"));
            Assert.True(await db.FreightRateZones.AnyAsync(z => z.ZoneCode == "Z5"));

            // Chạy lại lần 2 không nhân bản
            var gCount = await db.BorderGatePorts.CountAsync();
            var zCount = await db.FreightRateZones.CountAsync();
            var mCount = await db.LeadTimeMatrices.CountAsync();
            await Seeder.SeedAsync(db);
            Assert.Equal(gCount, await db.BorderGatePorts.CountAsync());
            Assert.Equal(zCount, await db.FreightRateZones.CountAsync());
            Assert.Equal(mCount, await db.LeadTimeMatrices.CountAsync());
        }
    }

    [Fact]
    public async Task BidirectionalResolver_And_BatchLookup_WorkWithCodesAndDiacritics()
    {
        var (db, geo, _, _, conn) = await NewServicesAsync();
        using (conn)
        await using (db)
        {
            var byCode = await geo.ConvertAsync("26"); // Vĩnh Phúc -> Phú Thọ
            Assert.True(byCode.ok);
            Assert.Equal("Vĩnh Phúc", byCode.oldName);
            Assert.Equal("25", byCode.newCode);
            Assert.Equal("Phú Thọ", byCode.newProvince);

            var byNoDiacritic = await geo.ConvertAsync("binh duong");
            Assert.True(byNoDiacritic.ok);
            Assert.Equal("79", byNoDiacritic.newCode);

            var newToOld = await geo.ResolveNewToOldAsync("79");
            Assert.NotNull(newToOld);
            var json = JsonSerializer.Serialize(newToOld, new JsonSerializerOptions
            {
                Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping
            });
            Assert.Contains("Bình Dương", json);
            Assert.Contains("Bà Rịa - Vũng Tàu", json);

            var batch = await geo.LookupBatchAsync(new[]
            {
                "Phường Sài Gòn, Quận 1, Bình Dương",
                "phuong thu dau mot, tinh binh duong",
                "Đặc khu Phú Quốc, Kiên Giang"
            });
            Assert.Equal(3, batch.Total);
            Assert.Equal(3, batch.MatchedCount);
            Assert.True(batch.AvgConfidence >= 0.85);
            Assert.All(batch.Results, r => Assert.True(r.Ok));
        }
    }

    [Fact]
    public async Task WardsDirectory_Pagination_15_25_50_Works()
    {
        var (db, geo, _, _, conn) = await NewServicesAsync();
        using (conn)
        await using (db)
        {
            var p1 = await geo.WardsAsync(null, null, null, page: 1, pageSize: 15);
            Assert.Equal(15, p1.Items.Count);
            Assert.True(p1.Total >= 60);
            Assert.True(p1.TotalPages >= 4);

            var p2 = await geo.WardsAsync(null, null, null, page: 2, pageSize: 25);
            Assert.Equal(2, p2.Page);
            Assert.Equal(25, p2.Items.Count);

            var filtered = await geo.WardsAsync("79", null, "Thủ Đức", page: 1, pageSize: 15);
            Assert.NotEmpty(filtered.Items);
            Assert.All(filtered.Items, w => Assert.Equal("79", w.ProvinceCode));
        }
    }

    [Fact]
    public async Task BorderGate_Crud_And_CongestionDelay_AffectsEstimatorAndReroute()
    {
        var (db, _, logistics, _, conn) = await NewServicesAsync();
        using (conn)
        await using (db)
        {
            // Create
            var (okC, errC, created) = await logistics.CreateBorderGateAsync(new BorderGateUpsertDto(
                "20CK99", "11CC99", "Cửa khẩu Chi Ma Test", "Biên giới bộ", "CN", "20",
                5.5, 0, 220000, "NormalOpen", "20CK01", true));
            Assert.True(okC, errC);
            Assert.Equal("20CK99", created!.Code);

            // Toggle to Congested
            var (okT, errT, toggleRes) = await logistics.ToggleBorderGateStateAsync("20CK01", new BorderGateStateReq("Congested", 30.0));
            Assert.True(okT, errT);
            Assert.True(toggleRes!.RerouteSuggested);
            Assert.Equal("20CK02", toggleRes.RecommendedGateCode);

            // Estimate through congested 20CK01 (60x40x40 DIM = 19.2 kg vs 10 kg actual)
            var est = await logistics.EstimateAsync(new FreightEstimateRequest(
                "20", "79", null, "20CK01", "Standard", 10.0, 60, 40, 40, 2_000_000));
            Assert.True(est.Ok, est.Error);
            Assert.Equal("Z5", est.ZoneCode);
            Assert.Equal(19.2, est.VolumetricKg);
            Assert.Equal(19.2, est.ChargeableKg);
            Assert.Equal(30.0, est.CongestionDelayHours);
            Assert.NotNull(est.AlternativeRoute);
            Assert.Equal("20CK02", est.AlternativeRoute!.AlternativeGateCode);
            Assert.True(est.TotalFreightVnd > est.BaseFee + est.ExtraKgFee);
            Assert.True(est.BorderClearanceFee > 0);
            Assert.True(est.CodFee > 0);

            // Delete custom gate
            var (okD, errD) = await logistics.DeleteBorderGateAsync("20CK99");
            Assert.True(okD, errD);
        }
    }

    [Fact]
    public async Task FreightZone_And_LeadTimeMatrix_Crud_Work()
    {
        var (db, _, logistics, _, conn) = await NewServicesAsync();
        using (conn)
        await using (db)
        {
            var (okZ, errZ, z) = await logistics.CreateFreightZoneAsync(new FreightRateZoneDto(
                "Z9-TEST", "Zone Test", "Bắc", "Đô thị", 5000, 30000, 6000, 10, 0, 1.0, 30000, true));
            Assert.True(okZ, errZ);
            Assert.Equal("Z9-TEST", z!.ZoneCode);

            var (okZU, _, zUpd) = await logistics.UpdateFreightZoneAsync("Z9-TEST", new FreightRateZoneDto(
                "Z9-TEST", "Zone Test Updated", "Bắc", "Đô thị", 6000, 35000, 7000, 12, 5000, 1.2, 35000, true));
            Assert.True(okZU);
            Assert.Equal(6000, zUpd!.VolumetricDivisor);

            var (okZD, _) = await logistics.DeleteFreightZoneAsync("Z9-TEST");
            Assert.True(okZD);

            var (okM, errM, m) = await logistics.CreateLeadTimeAsync(new LeadTimeUpsertDto(
                "01", "31", "Express", "31CB01", 115, 1.0, "17:00", 2.0, 3.5, 1, 6.0, true));
            Assert.True(okM, errM);
            Assert.True(m!.Id > 0);

            var (okMU, _, mUpd) = await logistics.UpdateLeadTimeAsync(m.Id, new LeadTimeUpsertDto(
                "01", "31", "Express", "31CB01", 120, 1.05, "18:00", 2.5, 4.0, 1, 8.0, true));
            Assert.True(okMU);
            Assert.Equal(120, mUpd!.RoadDistanceKm);

            var (okMD, _) = await logistics.DeleteLeadTimeAsync(m.Id);
            Assert.True(okMD);
        }
    }

    [Fact]
    public async Task LogisticsAndQuoteExports_ReturnValidXlsxAndPdf()
    {
        var (db, _, logistics, export, conn) = await NewServicesAsync();
        using (conn)
        await using (db)
        {
            var xlsx = await export.ExportLogisticsMatrixExcelAsync();
            Assert.Equal(new byte[] { 0x50, 0x4B, 0x03, 0x04 }, xlsx[..4]);
            using var wb = new XLWorkbook(new MemoryStream(xlsx));
            Assert.True(wb.Worksheets.Contains("Cửa khẩu & Cảng"));
            Assert.True(wb.Worksheets.Contains("Phân vùng Giá cước"));
            Assert.True(wb.Worksheets.Contains("Ma trận Lead-Time"));

            var pdf = await export.ExportLogisticsMatrixPdfAsync();
            Assert.Equal("%PDF-", Encoding.ASCII.GetString(pdf, 0, 5));

            var est = await logistics.EstimateAsync(new FreightEstimateRequest("20", "79", null, "20CK01", "Standard", 12, 60, 40, 40, 1500000));
            Assert.True(est.Ok);
            var qXlsx = export.ExportEstimateQuoteExcel(est);
            Assert.Equal(new byte[] { 0x50, 0x4B, 0x03, 0x04 }, qXlsx[..4]);
            var qPdf = export.ExportEstimateQuotePdf(est);
            Assert.Equal("%PDF-", Encoding.ASCII.GetString(qPdf, 0, 5));
        }
    }

    [Fact]
    public async Task WebApplicationFactory_Endpoints_SpaFallback_Crud_And_Exports_Pass()
    {
        var dbPath = Path.Combine(Path.GetTempPath(), $"minigeo_test_{Guid.NewGuid():N}.db");
        var prevConn = Environment.GetEnvironmentVariable("CONNECTION_STRING");
        var prevApiKeys = Environment.GetEnvironmentVariable("MINIGEO_API_KEYS");
        const string testApiKey = "test-minigeo-api-key";
        Environment.SetEnvironmentVariable("CONNECTION_STRING", $"Data Source={dbPath}");
        Environment.SetEnvironmentVariable("MINIGEO_API_KEYS", testApiKey);
        try
        {
            await using var factory = new WebApplicationFactory<Program>()
                .WithWebHostBuilder(b => b.UseEnvironment("Development"));
            using var client = factory.CreateClient();
            client.DefaultRequestHeaders.Add("X-Api-Key", testApiKey);

            // 1. Health & Seed status & Favicon
            var hz = await client.GetAsync("/healthz");
            Assert.Equal(HttpStatusCode.OK, hz.StatusCode);
            Assert.Equal("ok", await hz.Content.ReadAsStringAsync());

            var seedResp = await client.GetFromJsonAsync<JsonElement>("/api/seed-status");
            Assert.Equal("ok", seedResp.GetProperty("seedState").GetString());

            var fav = await client.GetAsync("/favicon.ico");
            Assert.Equal(HttpStatusCode.OK, fav.StatusCode);

            // 2. Pure React SPA at / and fallback at /Province (no Razor!)
            var spaHtml = await client.GetStringAsync("/");
            Assert.Contains("MiniGeo", spaHtml);
            Assert.DoesNotContain("ecore", spaHtml, StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain("idocnet", spaHtml, StringComparison.OrdinalIgnoreCase);

            var legacyRoute = await client.GetStringAsync("/Province");
            Assert.Contains("<div id=\"root\"></div>", legacyRoute);

            // 3. Wards pagination endpoint
            var wardsJson = await client.GetFromJsonAsync<JsonElement>("/api/v1/wards?page=1&pageSize=15");
            Assert.Equal(15, wardsJson.GetProperty("items").GetArrayLength());
            Assert.True(wardsJson.GetProperty("total").GetInt32() >= 60);

            // 4. Border Gate HTTP CRUD + state toggle
            var createGate = await client.PostAsJsonAsync("/api/v1/border-gates", new BorderGateUpsertDto(
                "22CK88", "15CC88", "Cảng Vạn Gia Test", "Cảng biển", "CN", "22",
                6.0, 0, 260000, "NormalOpen", "22CK01", true));
            Assert.Equal(HttpStatusCode.Created, createGate.StatusCode);

            var stateToggle = await client.PostAsJsonAsync("/api/v1/border-gates/22CK88/state", new BorderGateStateReq("Congested", 18.0));
            Assert.Equal(HttpStatusCode.OK, stateToggle.StatusCode);
            var toggleBody = await stateToggle.Content.ReadFromJsonAsync<JsonElement>();
            Assert.True(toggleBody.GetProperty("rerouteSuggested").GetBoolean());

            var delGate = await client.DeleteAsync("/api/v1/border-gates/22CK88");
            Assert.Equal(HttpStatusCode.OK, delGate.StatusCode);

            // 5. Bidirectional Resolver, Batch Lookup, FreightZone & LeadTime HTTP CRUD, Estimator HTTP
            var conv = await client.GetFromJsonAsync<JsonElement>("/api/v1/convert?old=26");
            Assert.True(conv.GetProperty("ok").GetBoolean());
            Assert.Equal("Phú Thọ", conv.GetProperty("newProvince").GetString());

            var rev = await client.GetFromJsonAsync<JsonElement>("/api/v1/resolver/new-to-old/79");
            Assert.Equal(3, rev.GetProperty("predecessors").GetArrayLength());

            var batchResp = await client.PostAsJsonAsync("/api/v1/lookup/batch", new
            {
                addresses = new[] { "Phường Sài Gòn, Bình Dương", "phuong hoi an, quang nam" }
            });
            Assert.Equal(HttpStatusCode.OK, batchResp.StatusCode);
            var batchJson = await batchResp.Content.ReadFromJsonAsync<JsonElement>();
            Assert.Equal(2, batchJson.GetProperty("matchedCount").GetInt32());

            var createZone = await client.PostAsJsonAsync("/api/v1/freight-zones", new FreightRateZoneDto(
                "Z8-HTTP", "Zone HTTP Test", "Nam", "Đô thị", 5000, 28000, 5500, 9.0, 0, 1.0, 28000, true));
            Assert.Equal(HttpStatusCode.Created, createZone.StatusCode);
            Assert.Equal(HttpStatusCode.OK, (await client.DeleteAsync("/api/v1/freight-zones/Z8-HTTP")).StatusCode);

            var createLt = await client.PostAsJsonAsync("/api/v1/lead-times", new LeadTimeUpsertDto(
                "79", "31", "Standard", "31CB01", 1580, 1.1, "15:00", 72, 96, 4, 5, true));
            Assert.Equal(HttpStatusCode.Created, createLt.StatusCode);
            var ltCreated = await createLt.Content.ReadFromJsonAsync<JsonElement>();
            var ltId = ltCreated.GetProperty("id").GetInt32();
            Assert.Equal(HttpStatusCode.OK, (await client.DeleteAsync($"/api/v1/lead-times/{ltId}")).StatusCode);

            var estResp = await client.PostAsJsonAsync("/api/v1/logistics/estimate", new FreightEstimateRequest(
                "20", "79", null, "20CK01", "Express", 8, 50, 40, 30, 1000000));
            Assert.Equal(HttpStatusCode.OK, estResp.StatusCode);
            var estBody = await estResp.Content.ReadFromJsonAsync<JsonElement>();
            Assert.True(estBody.GetProperty("totalFreightVnd").GetInt64() > 0);

            // 6. Export Binary Endpoints over HTTP
            foreach (var path in new[] { "/api/v1/export/geo.xlsx", "/api/v1/export/logistics-matrix.xlsx", "/api/v1/export/estimate-quote.xlsx?origin=20&dest=79" })
            {
                var bytes = await client.GetByteArrayAsync(path);
                Assert.Equal(new byte[] { 0x50, 0x4B, 0x03, 0x04 }, bytes[..4]);
            }
            foreach (var path in new[] { "/api/v1/export/geo.pdf", "/api/v1/export/logistics-matrix.pdf", "/api/v1/export/estimate-quote.pdf?origin=20&dest=79" })
            {
                var bytes = await client.GetByteArrayAsync(path);
                Assert.Equal("%PDF-", Encoding.ASCII.GetString(bytes, 0, 5));
            }
        }
        finally
        {
            Environment.SetEnvironmentVariable("CONNECTION_STRING", prevConn);
            Environment.SetEnvironmentVariable("MINIGEO_API_KEYS", prevApiKeys);
            SqliteConnection.ClearAllPools();
            foreach (var f in new[] { dbPath, dbPath + "-shm", dbPath + "-wal" })
            {
                try { if (File.Exists(f)) File.Delete(f); } catch { /* ignore cleanup lock */ }
            }
        }
    }
}
