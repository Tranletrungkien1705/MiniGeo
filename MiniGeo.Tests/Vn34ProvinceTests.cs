using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Data.Sqlite;
using Xunit;

namespace MiniGeo.Tests;

[Collection("MiniGeoWebHost")]
public class Vn34ProvinceTests
{
    [Fact]
    public async Task Vn2025_EndToEnd_Seed34Provinces_Convert63To34_And_BatchMigrateAuditDiff_Pass()
    {
        var dbPath = Path.Combine(Path.GetTempPath(), $"minigeo_vn34_test_{Guid.NewGuid():N}.db");
        var prevConn = Environment.GetEnvironmentVariable("CONNECTION_STRING");
        var prevApiKeys = Environment.GetEnvironmentVariable("MINIGEO_API_KEYS");
        const string testApiKey = "test-minigeo-vn34-key";
        Environment.SetEnvironmentVariable("CONNECTION_STRING", $"Data Source={dbPath}");
        Environment.SetEnvironmentVariable("MINIGEO_API_KEYS", testApiKey);

        try
        {
            await using var factory = new WebApplicationFactory<Program>()
                .WithWebHostBuilder(b => b.UseEnvironment("Development"));
            using var client = factory.CreateClient();
            client.DefaultRequestHeaders.Add("X-Api-Key", testApiKey);

            // 1. Verify exact 34 canonical 2025 provinces seeded with EffectiveDate = 2025-07-01
            var provResp = await client.GetAsync("/api/v1/geo/vn2025/provinces34");
            Assert.Equal(HttpStatusCode.OK, provResp.StatusCode);
            var provJson = await provResp.Content.ReadFromJsonAsync<JsonElement>();
            Assert.Equal("2025-07-01", provJson.GetProperty("effectiveDate").GetString());
            Assert.Equal(34, provJson.GetProperty("total").GetInt32());
            var provItems = provJson.GetProperty("items");
            Assert.Equal(34, provItems.GetArrayLength());

            // Verify region + search filtering (searching legacy 'Bình Dương' resolves to TP. Hồ Chí Minh code 79)
            var filterJson = await client.GetFromJsonAsync<JsonElement>("/api/v1/geo/vn2025/provinces34?region=Nam&q=B%C3%ACnh%20D%C6%B0%C6%A1ng");
            Assert.Equal(1, filterJson.GetProperty("total").GetInt32());
            Assert.Equal("79", filterJson.GetProperty("items")[0].GetProperty("code34").GetString());
            Assert.Equal("TP. Hồ Chí Minh", filterJson.GetProperty("items")[0].GetProperty("name34").GetString());

            // 2. Verify dual-mapping 63 <-> 34 rules (>= 25, specifically all 63 provinces)
            var mapResp = await client.GetAsync("/api/v1/geo/vn2025/mappings");
            Assert.Equal(HttpStatusCode.OK, mapResp.StatusCode);
            var mapJson = await mapResp.Content.ReadFromJsonAsync<JsonElement>();
            Assert.True(mapJson.GetProperty("total").GetInt32() >= 25);
            Assert.Equal(63, mapJson.GetProperty("total").GetInt32());

            var mappingsText = mapJson.GetProperty("items").ToString();
            Assert.Contains("Hải Dương", mappingsText);
            Assert.Contains("Bắc Giang", mappingsText);
            Assert.Contains("Quảng Nam", mappingsText);
            Assert.Contains("Bà Rịa - Vũng Tàu", mappingsText);
            Assert.Contains("Sóc Trăng", mappingsText);
            Assert.Contains("Thái Bình", mappingsText);
            Assert.Contains("Nam Định", mappingsText);

            // 3. Single 3-tier -> 2-tier address conversion (dropping District tier cleanly)
            var convResp = await client.PostAsJsonAsync("/api/v1/geo/vn2025/convert-address", new
            {
                oldProvince63 = "Bình Dương",
                oldDistrict = "TP. Thủ Dầu Một",
                oldWard = "Phường Phú Cường",
                street = "538 Đại lộ Bình Dương"
            });
            Assert.Equal(HttpStatusCode.OK, convResp.StatusCode);
            var convJson = await convResp.Content.ReadFromJsonAsync<JsonElement>();
            Assert.True(convJson.GetProperty("matched").GetBoolean());
            Assert.Equal("TP. Hồ Chí Minh", convJson.GetProperty("newProvince34").GetString());
            Assert.Equal("79", convJson.GetProperty("newProvinceCode34").GetString());
            Assert.Equal("Phường Thủ Dầu Một", convJson.GetProperty("newWard2Tier").GetString());
            Assert.True(convJson.GetProperty("districtDropped").GetBoolean());
            Assert.Equal("TP. Thủ Dầu Một", convJson.GetProperty("droppedDistrict").GetString());
            Assert.True(convJson.GetProperty("confidencePct").GetInt32() >= 95);

            var normalizedAddr = convJson.GetProperty("normalizedAddress2Tier").GetString() ?? "";
            Assert.Equal("538 Đại lộ Bình Dương, Phường Thủ Dầu Một, TP. Hồ Chí Minh", normalizedAddr);
            Assert.DoesNotContain("TP. Thủ Dầu Một", normalizedAddr);
            Assert.Equal(3, normalizedAddr.Split(',').Length);

            // 4. Batch convert-address verifying multiple key 2025 mergers
            var batchConvResp = await client.PostAsJsonAsync("/api/v1/geo/vn2025/convert-address", new
            {
                items = new[]
                {
                    new { oldProvince63 = "Hải Dương", oldDistrict = "TP. Hải Dương", oldWard = "Phường Trần Hưng Đạo", street = "102 Quang Trung" },
                    new { oldProvince63 = "Quảng Nam", oldDistrict = "TP. Hội An", oldWard = "Phường Minh An", street = "28 Trần Phú" },
                    new { oldProvince63 = "Bắc Giang", oldDistrict = "TP. Bắc Giang", oldWard = "Phường Hoàng Văn Thụ", street = "45 Nguyễn Văn Cừ" },
                    new { oldProvince63 = "Nam Định", oldDistrict = "TP. Nam Định", oldWard = "Phường Trần Đăng Ninh", street = "88 Hùng Vương" }
                }
            });
            Assert.Equal(HttpStatusCode.OK, batchConvResp.StatusCode);
            var batchConvJson = await batchConvResp.Content.ReadFromJsonAsync<JsonElement>();
            Assert.Equal(4, batchConvJson.GetProperty("total").GetInt32());
            Assert.Equal(4, batchConvJson.GetProperty("convertedCount").GetInt32());
            Assert.Equal(4, batchConvJson.GetProperty("districtDroppedCount").GetInt32());
            var results = batchConvJson.GetProperty("results");
            Assert.Equal("Hải Phòng", results[0].GetProperty("newProvince34").GetString());
            Assert.Equal("Đà Nẵng", results[1].GetProperty("newProvince34").GetString());
            Assert.Equal("Bắc Ninh", results[2].GetProperty("newProvince34").GetString());
            Assert.Equal("Ninh Bình", results[3].GetProperty("newProvince34").GetString());

            // 5. Batch migration + immutable audit job persistence + field diff for VinaAuditDiffDrawer
            var migResp = await client.PostAsJsonAsync("/api/v1/geo/vn2025/batch-migrate", new
            {
                sourceApp = "QinvoiceLite",
                note = "Kiểm thử chuẩn hóa lô hóa đơn TT78 sang chuẩn 34 tỉnh 2025",
                records = new[]
                {
                    new { recordId = "INV-001", entityName = "Công ty Cơ khí Hải Dương", entityType = "Hóa đơn TT78", oldProvince63 = "Hải Dương", oldDistrict = "TP. Hải Dương", oldWard = "Phường Trần Hưng Đạo", street = "102 Quang Trung" },
                    new { recordId = "INV-002", entityName = "Đại lý Vũng Tàu 3S", entityType = "Đại lý 3S", oldProvince63 = "Bà Rịa - Vũng Tàu", oldDistrict = "TP. Vũng Tàu", oldWard = "Phường Thắng Tam", street = "188 Thùy Vân" },
                    new { recordId = "INV-003", entityName = "Kho Nông sản Hậu Giang", entityType = "Khách hàng B2B", oldProvince63 = "Hậu Giang", oldDistrict = "TP. Vị Thanh", oldWard = "Phường 1", street = "12 Nguyễn Công Trứ" }
                }
            });
            Assert.Equal(HttpStatusCode.OK, migResp.StatusCode);
            var migJson = await migResp.Content.ReadFromJsonAsync<JsonElement>();
            var jobId = migJson.GetProperty("id").GetString();
            Assert.False(string.IsNullOrWhiteSpace(jobId));
            Assert.Equal("Completed", migJson.GetProperty("status").GetString());
            Assert.Equal(3, migJson.GetProperty("totalCount").GetInt32());
            Assert.Equal(3, migJson.GetProperty("convertedCount").GetInt32());
            Assert.Equal(3, migJson.GetProperty("districtDroppedCount").GetInt32());
            Assert.Equal(0, migJson.GetProperty("after").GetProperty("legacyDistrictTierCount").GetInt32());
            Assert.True(migJson.GetProperty("auditDiff").GetArrayLength() >= 4);

            var migItems = migJson.GetProperty("items");
            Assert.Equal(3, migItems.GetArrayLength());
            Assert.Equal("Hải Phòng", migItems[0].GetProperty("newProvince34").GetString());
            Assert.Equal("TP. Hồ Chí Minh", migItems[1].GetProperty("newProvince34").GetString());
            Assert.Equal("Cần Thơ", migItems[2].GetProperty("newProvince34").GetString());

            // 6. Verify immutable migration job can be queried back from SQLite
            var jobsResp = await client.GetFromJsonAsync<JsonElement>("/api/v1/geo/vn2025/migration-jobs?limit=10");
            Assert.True(jobsResp.GetProperty("total").GetInt32() >= 1);
            Assert.Equal(jobId, jobsResp.GetProperty("items")[0].GetProperty("id").GetString());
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
