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
    public List<Ward> Wards { get; set; } = new();
    public List<OldProvince> OldUnits { get; set; } = new();
}

public class Ward
{
    public int Id { get; set; }
    public string Code { get; set; } = "";
    public string Name { get; set; } = "";
    public string Kind { get; set; } = "Phường";      // Phường | Xã | Đặc khu
    public int ProvinceId { get; set; }
    public Province? Province { get; set; }
    public string? MergedFrom { get; set; }           // các xã/phường cũ nhập lại
    public string? OldDistrict { get; set; }          // quận/huyện trước sáp nhập 2025
    public double? Latitude { get; set; }
    public double? Longitude { get; set; }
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
