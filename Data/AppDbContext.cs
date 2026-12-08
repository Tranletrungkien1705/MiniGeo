using Microsoft.EntityFrameworkCore;
using MiniGeo.Models;

namespace MiniGeo.Data;

public class AppDbContext(DbContextOptions<AppDbContext> options) : DbContext(options)
{
    public DbSet<Province> Provinces => Set<Province>();
    public DbSet<Ward> Wards => Set<Ward>();
    public DbSet<OldProvince> OldProvinces => Set<OldProvince>();
    public DbSet<BorderGatePort> BorderGatePorts => Set<BorderGatePort>();
    public DbSet<FreightRateZone> FreightRateZones => Set<FreightRateZone>();
    public DbSet<LeadTimeMatrix> LeadTimeMatrices => Set<LeadTimeMatrix>();
    public DbSet<DealerLocation> DealerLocations => Set<DealerLocation>();
    public DbSet<DealerInquiryLog> DealerInquiryLogs => Set<DealerInquiryLog>();

    protected override void OnModelCreating(ModelBuilder b)
    {
        if (Database.IsNpgsql()) b.HasDefaultSchema("minigeo");
        b.Entity<Province>().HasIndex(x => x.Code).IsUnique();
        b.Entity<Ward>(e =>
        {
            e.HasIndex(x => x.Code).IsUnique();
            e.HasOne(x => x.Province).WithMany(x => x.Wards).HasForeignKey(x => x.ProvinceId);
        });
        b.Entity<OldProvince>(e =>
        {
            e.HasIndex(x => x.OldName);
            e.HasIndex(x => x.OldCode);
            e.HasOne(x => x.NewProvince).WithMany(x => x.OldUnits).HasForeignKey(x => x.NewProvinceId);
        });
        b.Entity<BorderGatePort>(e =>
        {
            e.HasIndex(x => x.Code).IsUnique();
            e.HasIndex(x => x.ProvinceCode);
        });
        b.Entity<FreightRateZone>(e =>
        {
            e.HasIndex(x => x.ZoneCode).IsUnique();
        });
        b.Entity<LeadTimeMatrix>(e =>
        {
            e.HasIndex(x => new { x.OriginProvinceCode, x.DestProvinceCode, x.ServiceLevel });
        });
        b.Entity<DealerLocation>(e =>
        {
            e.HasIndex(x => x.Code).IsUnique();
            e.HasIndex(x => x.ProvinceCode);
        });
        b.Entity<DealerInquiryLog>(e =>
        {
            e.HasIndex(x => x.RequestCode).IsUnique();
            e.HasIndex(x => x.DealerId);
        });
    }
}
