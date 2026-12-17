using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Data.Sqlite;
using MiniGeo.Services;
using Xunit;

namespace MiniGeo.Tests;

/// <summary>
/// Kiểm thử E2E nghiệp vụ MiniGeo qua HTTP pipeline thực (WebApplicationFactory):
/// Guest 401 + Public Health, Region/Hierarchy CRUD, Boundary &amp; Warehouse/Dealer Proximity Resolve, và Export Binary.
/// </summary>
[Collection("MiniGeoWebHost")]
public class DomainWorkflowE2ETests
{
    [Fact]
    public async Task RegionHierarchyCrud_BoundaryAndWarehouseProximityResolve_Export_And_Guest401_E2E()
    {
        var dbPath = Path.Combine(Path.GetTempPath(), $"minigeo_e2e_{Guid.NewGuid():N}.db");
        var prevConn = Environment.GetEnvironmentVariable("CONNECTION_STRING");
        var prevApiKeys = Environment.GetEnvironmentVariable("MINIGEO_API_KEYS");
        const string testApiKey = "test-minigeo-e2e-key";
        Environment.SetEnvironmentVariable("CONNECTION_STRING", $"Data Source={dbPath}");
        Environment.SetEnvironmentVariable("MINIGEO_API_KEYS", testApiKey);
        try
        {
            await using var factory = new WebApplicationFactory<Program>()
                .WithWebHostBuilder(b => b.UseEnvironment("Development"));
            using var guest = factory.CreateClient();
            using var client = factory.CreateClient();
            client.DefaultRequestHeaders.Add("X-Api-Key", testApiKey);

            // 1. Public health stays 200 OK; unauthenticated guest gets 401 on protected endpoints
            var healthResp = await guest.GetAsync("/healthz");
            Assert.Equal(HttpStatusCode.OK, healthResp.StatusCode);

            var guestProvinces = await guest.GetAsync("/api/v1/provinces");
            Assert.Equal(HttpStatusCode.Unauthorized, guestProvinces.StatusCode);

            var guestCreateGate = await guest.PostAsJsonAsync("/api/v1/border-gates", new BorderGateUpsertDto(
                "20CK90", "11CC90", "Guest Blocked", "Biên giới bộ", "CN", "20", 4.0, 0, 200000, "NormalOpen", "20CK01", true));
            Assert.Equal(HttpStatusCode.Unauthorized, guestCreateGate.StatusCode);

            var guestCreateDealer = await guest.PostAsJsonAsync("/api/v1/dealer-locator/dealers", new DealerUpsertDto(
                "WH-GUEST", "Guest Blocked WH", "3S", "VinaCore", "79", "Thủ Đức", "123 XLHN", 10.8, 106.7, "Sales", "08:00-17:00", "19001000", "guest@test.vn", 20.0, true));
            Assert.Equal(HttpStatusCode.Unauthorized, guestCreateDealer.StatusCode);

            var guestExport = await guest.PostAsJsonAsync("/api/v1/export/table.xlsx", new { title = "Blocked", columns = new[] { "A" }, rows = new[] { new[] { "1" } } });
            Assert.Equal(HttpStatusCode.Unauthorized, guestExport.StatusCode);

            // 2. Region / Hierarchy CRUD (inspect hierarchy + CRUD BorderGate & Warehouse/3S Hub)
            var hierarchy = await client.GetFromJsonAsync<JsonElement>("/api/v1/hierarchy");
            var regions = hierarchy.GetProperty("regions");
            Assert.Equal(JsonValueKind.Array, regions.ValueKind);
            Assert.True(regions.GetArrayLength() >= 3); // Bắc, Trung, Nam

            var northProvs = await client.GetFromJsonAsync<JsonElement>("/api/v1/provinces?region=B%E1%BA%AFc");
            Assert.True(northProvs.GetArrayLength() >= 10);

            var gateCreateResp = await client.PostAsJsonAsync("/api/v1/border-gates", new BorderGateUpsertDto(
                "20CK77", "11CC77", "Cửa khẩu Bắc Luân E2E", "Biên giới bộ", "CN", "22",
                4.5, 0, 210000, "NormalOpen", "20CK01", true));
            Assert.Equal(HttpStatusCode.Created, gateCreateResp.StatusCode);

            var gateUpdateResp = await client.PutAsJsonAsync("/api/v1/border-gates/20CK77", new BorderGateUpsertDto(
                "20CK77", "11CC77", "Cửa khẩu Bắc Luân E2E (Mở rộng)", "Biên giới bộ", "CN", "22",
                3.5, 2.0, 225000, "NormalOpen", "20CK01", true));
            Assert.Equal(HttpStatusCode.OK, gateUpdateResp.StatusCode);

            var warehouseCreateResp = await client.PostAsJsonAsync("/api/v1/dealer-locator/dealers", new DealerUpsertDto(
                "WH-E2E-79", "Kho Hub Thủ Đức E2E", "3S", "VinaCore Logistics", "79", "TP. Thủ Đức",
                "99 Xa lộ Hà Nội, TP. Hồ Chí Minh", 10.8492, 106.7717, "Warehouse, Service", "07:30 - 18:00",
                "1900-888-777", "hub79@vinacore.vn", 35.0, true));
            Assert.Equal(HttpStatusCode.OK, warehouseCreateResp.StatusCode);
            var whCreated = await warehouseCreateResp.Content.ReadFromJsonAsync<JsonElement>();
            var whId = whCreated.GetProperty("dealer").GetProperty("id").GetInt32();

            var warehouseUpdateResp = await client.PutAsJsonAsync($"/api/v1/dealer-locator/dealers/{whId}", new DealerUpsertDto(
                "WH-E2E-79", "Kho Hub Thủ Đức E2E (Updated)", "3S", "VinaCore Logistics", "79", "TP. Thủ Đức",
                "99 Xa lộ Hà Nội, TP. Hồ Chí Minh", 10.8492, 106.7717, "Warehouse, Service, BodyPaint", "07:00 - 19:00",
                "1900-888-777", "hub79@vinacore.vn", 40.0, true));
            Assert.Equal(HttpStatusCode.OK, warehouseUpdateResp.StatusCode);

            // 3. Boundary & Warehouse Proximity Resolve
            var boundaryResp = await client.GetAsync("/api/v1/provinces/79/boundary");
            Assert.Equal(HttpStatusCode.OK, boundaryResp.StatusCode);
            var boundaryJson = await boundaryResp.Content.ReadFromJsonAsync<JsonElement>();
            Assert.Equal("79", boundaryJson.GetProperty("code").GetString());

            var nearestResp = await client.GetFromJsonAsync<JsonElement>(
                "/api/v1/dealer-locator/nearest?lat=10.8490&lng=106.7715&province=79&radiusKm=40&limit=5");
            var nearestItems = nearestResp.GetProperty("items");
            Assert.True(nearestItems.GetArrayLength() >= 1);
            Assert.Equal("WH-E2E-79", nearestItems[0].GetProperty("dealer").GetProperty("code").GetString());
            Assert.True(nearestItems[0].GetProperty("distanceKm").GetDouble() < 2.0);
            Assert.True(nearestItems[0].GetProperty("withinGeoFence").GetBoolean());

            var resolveConv = await client.GetFromJsonAsync<JsonElement>("/api/v1/convert?old=74"); // Bình Dương -> TP.HCM (79)
            Assert.True(resolveConv.GetProperty("ok").GetBoolean());
            Assert.Equal("79", resolveConv.GetProperty("newCode").GetString());

            // Cleanup created E2E records
            Assert.Equal(HttpStatusCode.OK, (await client.DeleteAsync($"/api/v1/dealer-locator/dealers/{whId}")).StatusCode);
            Assert.Equal(HttpStatusCode.OK, (await client.DeleteAsync("/api/v1/border-gates/20CK77")).StatusCode);

            // 4. Export (geo + dealers + custom table xlsx & pdf)
            foreach (var path in new[] { "/api/v1/export/geo.xlsx", "/api/v1/export/dealers.xlsx" })
            {
                var xlsx = await client.GetByteArrayAsync(path);
                Assert.Equal(new byte[] { 0x50, 0x4B, 0x03, 0x04 }, xlsx[..4]);
            }
            foreach (var path in new[] { "/api/v1/export/geo.pdf", "/api/v1/export/dealers.pdf" })
            {
                var pdf = await client.GetByteArrayAsync(path);
                Assert.Equal("%PDF-", Encoding.ASCII.GetString(pdf, 0, 5));
            }

            var tablePayload = new
            {
                title = "Báo cáo Địa giới & Kho gần nhất E2E",
                columns = new[] { "Mã Hub", "Tỉnh mới", "Khoảng cách (km)" },
                rows = new[] { new[] { "WH-E2E-79", "TP. Hồ Chí Minh (79)", "0.05" } },
                sheetName = "GeoProximity"
            };
            var tblXlsxResp = await client.PostAsJsonAsync("/api/v1/export/table.xlsx", tablePayload);
            Assert.Equal(HttpStatusCode.OK, tblXlsxResp.StatusCode);
            var tblXlsx = await tblXlsxResp.Content.ReadAsByteArrayAsync();
            Assert.Equal(new byte[] { 0x50, 0x4B, 0x03, 0x04 }, tblXlsx[..4]);

            var tblPdfResp = await client.PostAsJsonAsync("/api/v1/export/table.pdf", tablePayload);
            Assert.Equal(HttpStatusCode.OK, tblPdfResp.StatusCode);
            var tblPdf = await tblPdfResp.Content.ReadAsByteArrayAsync();
            Assert.Equal("%PDF-", Encoding.ASCII.GetString(tblPdf, 0, 5));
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
