using System.ComponentModel.DataAnnotations.Schema;

namespace MiniGeo.Models;

// Đơn vị hành chính VN sau sáp nhập 2025 (2 cấp: Tỉnh/Thành → Phường/Xã; bỏ cấp huyện).
public class Province
{
    public int Id { get; set; }
    public string Code { get; set; } = "";           // mã tỉnh
    public string Name { get; set; } = "";
    public string Kind { get; set; } = "Tỉnh";        // Tỉnh | Thành phố Trung ương
    public string Region { get; set; } = "";          // Bắc | Trung | Nam
    public string? MergedFrom { get; set; }           // các tỉnh cũ đã nhập (nếu có)
    public double? Latitude { get; set; }
    public double? Longitude { get; set; }
    public double? AreaKm2 { get; set; }
    public long? Population { get; set; }
    public string? AdminCenter { get; set; }
    public string? BoundaryGeoJson { get; set; }
    public string? TaxAuthorityCode { get; set; }     // Mã CQT khu vực (TT78 / 2025)
    public string? DefaultZoneCode { get; set; }      // Phân vùng giá cước mặc định (Z1..Z6)
    public List<Ward> Wards { get; set; } = new();
    public List<OldProvince> OldUnits { get; set; } = new();
}

public class Ward
{
    public int Id { get; set; }
    public string Code { get; set; } = "";
    public string Name { get; set; } = "";
    public string Kind { get; set; } = "Phường";      // Phường | Xã | Đặc khu | Cửa khẩu | Cảng biển | Kho trung chuyển
    public int ProvinceId { get; set; }
    public Province? Province { get; set; }
    public string? MergedFrom { get; set; }           // các xã/phường cũ nhập lại
    public string? OldDistrict { get; set; }          // quận/huyện trước sáp nhập 2025
    public double? Latitude { get; set; }
    public double? Longitude { get; set; }
    public bool IsRemoteOda { get; set; }
    public string? GeographyTier { get; set; }        // Đô thị | Ngoại thành | Miền núi | Hải đảo | Hạ tầng Hub
}

// Bản đồ tỉnh CŨ (trước 2025) → tỉnh MỚI, phục vụ chuyển đổi địa chỉ cũ.
public class OldProvince
{
    public int Id { get; set; }
    public string OldCode { get; set; } = "";
    public string OldName { get; set; } = "";
    public int NewProvinceId { get; set; }
    public Province? NewProvince { get; set; }
}

// Hạ tầng Cửa khẩu biên giới, Cảng biển & Kho Trung chuyển trọng điểm.
public class BorderGatePort
{
    public int Id { get; set; }
    public string Code { get; set; } = "";                 // VD: 20CK01, 31CB01, 79KH01
    public string CustomsCode { get; set; } = "";          // Mã Chi cục Hải quan (VNACCS)
    public string Name { get; set; } = "";
    public string GateType { get; set; } = "Biên giới bộ"; // Biên giới bộ | Cảng biển | Kho trung chuyển | Hàng không
    public string BorderCountry { get; set; } = "CN";      // CN | LA | KH | INTL | VN
    public string ProvinceCode { get; set; } = "";
    public double AvgClearanceHours { get; set; } = 6.0;
    public double CongestionDelayHours { get; set; } = 0.0;
    public long ClearanceFeeVnd { get; set; }
    public string OperationalState { get; set; } = "NormalOpen"; // NormalOpen | PeakQueue | Congested | CustomsHold | EmergencyClosed
    public string? AlternativeGateCode { get; set; }
    public bool IsActive { get; set; } = true;
}

// Phân vùng Giá cước Vận tải (Freight Rate Zone Z1..Z6+).
public class FreightRateZone
{
    public int Id { get; set; }
    public string ZoneCode { get; set; } = "";            // Z1..Z6
    public string Name { get; set; } = "";
    public string OriginRegion { get; set; } = "Toàn quốc"; // Bắc | Trung | Nam | Biên giới CN | Toàn quốc
    public string DestTier { get; set; } = "Nội miền";
    public int VolumetricDivisor { get; set; } = 5000;    // 5000 (Air/Express) | 6000 (Road/Standard)
    public long BaseRateVnd { get; set; }
    public long PerExtraKgVnd { get; set; }
    public double FuelSurchargePct { get; set; }
    public long OdaSurchargeVnd { get; set; }
    public double CodFeePct { get; set; }
    public long MinFeeVnd { get; set; }
    public bool IsActive { get; set; } = true;
}

// Ma trận Thời gian Vận chuyển & Cut-off SLA theo cặp Tỉnh/Cửa khẩu & Dịch vụ.
public class LeadTimeMatrix
{
    public int Id { get; set; }
    public string OriginProvinceCode { get; set; } = "";
    public string DestProvinceCode { get; set; } = "";
    public string ServiceLevel { get; set; } = "Standard"; // Standard | Express | Cold
    public string? BorderGateCode { get; set; }
    public double RoadDistanceKm { get; set; }
    public double TerrainFactor { get; set; } = 1.0;
    public string CutOffTime { get; set; } = "16:30";
    public double MinHours { get; set; }
    public double MaxHours { get; set; }
    public int PromisedDays { get; set; } = 2;
    public double SlaPenaltyPct { get; set; } = 5.0;
    public bool IsActive { get; set; } = true;
}

// Điểm Đại lý 3S/1S & Geo-Fencing toàn quốc (tích hợp từ DealerLocator).
public class DealerLocation
{
    public int Id { get; set; }
    public string Code { get; set; } = "";                 // VD: DL-HN-01, DL-HCM-01
    public string Name { get; set; } = "";
    public string DealerTier { get; set; } = "3S";         // 3S | 1S | ServiceCenter
    public string Brand { get; set; } = "Hyundai";         // Hyundai | VinaCore
    public string ProvinceCode { get; set; } = "";
    public string ProvinceName { get; set; } = "";
    public string DistrictOrWard { get; set; } = "";
    public string Address { get; set; } = "";
    public double Latitude { get; set; }
    public double Longitude { get; set; }
    public string Services { get; set; } = "Sales, Service, SpareParts";
    public string OperatingHours { get; set; } = "08:00 - 18:00";
    public string Hotline { get; set; } = "";
    public string Email { get; set; } = "";
    public double GeoFenceRadiusKm { get; set; } = 15.0;
    public bool FlagActive { get; set; } = true;
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    [NotMapped]
    public bool Is3S => string.Equals(DealerTier, "3S", StringComparison.OrdinalIgnoreCase);

    [NotMapped]
    public bool HasShowroom => Is3S
        || string.Equals(DealerTier, "1S", StringComparison.OrdinalIgnoreCase)
        || Services.Contains("Sales", StringComparison.OrdinalIgnoreCase)
        || Services.Contains("Showroom", StringComparison.OrdinalIgnoreCase);

    [NotMapped]
    public bool HasBodyPaint => Services.Contains("BodyPaint", StringComparison.OrdinalIgnoreCase)
        || Services.Contains("Paint", StringComparison.OrdinalIgnoreCase)
        || Services.Contains("Đồng sơn", StringComparison.OrdinalIgnoreCase);

    [NotMapped]
    public double? DistanceKm { get; set; }

    [NotMapped]
    public bool? WithinGeoFence { get; set; }
}

public class DealerInquiryLog
{
    public int Id { get; set; }
    public string RequestCode { get; set; } = "";
    public int DealerId { get; set; }
    public string DealerCode { get; set; } = "";
    public string CustomerName { get; set; } = "";
    public string CustomerPhone { get; set; } = "";
    public string ProductOrVehicle { get; set; } = "";
    public string ServiceType { get; set; } = "TestDrive"; // TestDrive | Maintenance | SpareParts
    public double Latitude { get; set; }
    public double Longitude { get; set; }
    public double DistanceKm { get; set; }
    public string Status { get; set; } = "MATCHED";        // MATCHED | CONTACTED | COMPLETED
    public string? Note { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}
