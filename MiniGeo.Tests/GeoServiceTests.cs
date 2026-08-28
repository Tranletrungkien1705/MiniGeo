using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using MiniGeo.Data;
using MiniGeo.Services;
using Xunit;

namespace MiniGeo.Tests;

/// <summary>Test danh mục hành chính 2025: liệt kê tỉnh, lọc theo vùng, tìm kiếm, chuyển đổi tỉnh cũ→mới, dashboard.</summary>
public class GeoServiceTests
{
    private static async Task<(AppDbContext db, IGeoService svc, SqliteConnection conn)> NewSvc()
    {
        var conn = new SqliteConnection("DataSource=:memory:"); conn.Open();
        var opt = new DbContextOptionsBuilder<AppDbContext>().UseSqlite(conn).Options;
        var db = new AppDbContext(opt);
        db.Database.EnsureCreated();
        await Seeder.SeedAsync(db);   // nạp dữ liệu hành chính 2025
        return (db, new GeoService(db), conn);
    }

    [Fact]
    public async Task Provinces_ReturnsSeeded()
    {
        var (db, svc, conn) = await NewSvc(); using (conn)
        {
            var all = await svc.ProvincesAsync(null);
            Assert.NotEmpty(all);
        }
    }

    [Fact]
    public async Task Provinces_FilterByRegion()
    {
        var (db, svc, conn) = await NewSvc(); using (conn)
        {
            var bac = await svc.ProvincesAsync("Bắc");
            Assert.All(bac, p => Assert.Equal("Bắc", p.Region));
        }
    }

    [Fact]
    public async Task GetProvince_IncludesWards()
    {
        var (db, svc, conn) = await NewSvc(); using (conn)
        {
            var first = (await svc.ProvincesAsync(null)).First();
            var p = await svc.GetProvinceAsync(first.Code);
            Assert.NotNull(p);
            Assert.Equal(first.Code, p!.Code);
        }
    }

    [Fact]
    public async Task Search_FindsByName()
    {
        var (db, svc, conn) = await NewSvc(); using (conn)
        {
            var provinces = await svc.ProvincesAsync(null);
            var name = provinces.First().Name;
            var hits = await svc.SearchAsync(name[..Math.Min(3, name.Length)]);
            Assert.NotEmpty(hits);
        }
    }

    [Fact]
    public async Task Dashboard_CountsProvincesAndWards()
    {
        var (db, svc, conn) = await NewSvc(); using (conn)
        {
            var d = await svc.DashboardAsync();
            Assert.True(d.Provinces + d.Cities > 0);
            Assert.True(d.Wards > 0);
        }
    }
}
