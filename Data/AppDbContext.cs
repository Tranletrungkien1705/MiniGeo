using Microsoft.EntityFrameworkCore;
using MiniGeo.Models;

namespace MiniGeo.Data;

public class AppDbContext(DbContextOptions<AppDbContext> options) : DbContext(options)
{
    public DbSet<Province> Provinces => Set<Province>();
    public DbSet<Ward> Wards => Set<Ward>();
    public DbSet<OldProvince> OldProvinces => Set<OldProvince>();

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
            e.HasOne(x => x.NewProvince).WithMany(x => x.OldUnits).HasForeignKey(x => x.NewProvinceId);
        });
    }
}
