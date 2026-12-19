using System.Data.Common;
using System.Globalization;
using System.Security.Claims;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using VinaCore.Core.Data;

namespace MiniGeo.Endpoints;

public sealed record Vn34ProvinceDto(
    string Code34,
    string Name34,
    string Kind,
    string Region,
    string[] MergedFrom63,
    string MergedFrom63Json,
    bool IsMerged,
    double CenterLat,
    double CenterLng,
    string LogisticsZone,
    string TaxAuthorityCode,
    string AdminCenter,
    double AreaKm2,
    long Population,
    string EffectiveDate);

public sealed record Vn63To34MappingDto(
    string Id,
    string OldProvinceCode63,
    string OldProvinceName63,
    string OldDistrictSample,
    string OldWardSample,
    string NewProvinceCode34,
    string NewProvinceName34,
    string NewWard2TierSample,
    bool DistrictDropped,
    string MappingType,
    string MergedNote,
    string EffectiveDate);

public sealed record ConvertAddressItemRequest(
    string? OldProvince63,
    string? OldDistrict,
    string? OldWard,
    string? Street);

public sealed record ConvertAddressRequest(
    string? OldProvince63,
    string? OldDistrict,
    string? OldWard,
    string? Street,
    List<ConvertAddressItemRequest>? Items);

public sealed record ConvertAddressResultDto(
    bool Matched,
    string OldProvince63,
    string OldDistrict,
    string OldWard,
    string Street,
    string NewProvince34,
    string NewProvinceCode34,
    string NewWard2Tier,
    string DroppedDistrict,
    bool DistrictDropped,
    string NormalizedAddress2Tier,
    string LogisticsZone,
    string TaxAuthorityCode,
    string Region,
    bool IsMerged,
    string EffectiveDate,
    string MergedNote,
    int ConfidencePct);

public sealed record BatchMigrateRecordRequest(
    string? RecordId,
    string? EntityName,
    string? EntityType,
    string? OldProvince63,
    string? OldDistrict,
    string? OldWard,
    string? Street);

public sealed record BatchMigrateRequest(
    string? SourceApp,
    string? Note,
    List<BatchMigrateRecordRequest>? Records);

public sealed record BatchMigratedItemDto(
    string RecordId,
    string EntityName,
    string EntityType,
    string BeforeAddress3Tier,
    string AfterAddress2Tier,
    string OldProvince63,
    string DroppedDistrict,
    string OldWard,
    string NewProvince34,
    string NewProvinceCode34,
    string NewWard2Tier,
    string LogisticsZone,
    string TaxAuthorityCode,
    string MergedNote,
    int ConfidencePct,
    bool Matched,
    bool DistrictDropped,
    Dictionary<string, object?> BeforeSnapshot,
    Dictionary<string, object?> AfterSnapshot);

public sealed record AuditFieldDiffDto(
    string Field,
    string Label,
    string BeforeValue,
    string AfterValue,
    string Status);

public sealed record BatchMigrationJobDto(
    string Id,
    string JobCode,
    string SourceApp,
    string Actor,
    string ActorRole,
    string Note,
    int TotalCount,
    int ConvertedCount,
    int UnmatchedCount,
    int DistrictDroppedCount,
    string Status,
    string CreatedAtUtc,
    Dictionary<string, object?> Before,
    Dictionary<string, object?> After,
    List<AuditFieldDiffDto> AuditDiff,
    List<BatchMigratedItemDto> Items);

/// <summary>
/// Kho dữ liệu ADO.NET tự khởi tạo (SQLite + PostgreSQL) cho Bản đồ Hành chính Sáp nhập 34 Tỉnh/TP VN 2025
/// (Dual-Mapping 63 ↔ 34 Tỉnh &amp; bỏ cấp Huyện dùng chung cho 40 App hệ sinh thái VinaCore).
/// </summary>
public sealed class Vn34ProvinceStore : IAsyncDisposable
{
    public const string CanonicalEffectiveDate = "2025-07-01";

    private static readonly JsonSerializerOptions JsonOpts = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping
    };

    private readonly VinaDbConnectionPool _pool;
    private readonly SemaphoreSlim _initGate = new(1, 1);
    private bool _initialized;

    // 34 tỉnh/TP chuẩn 2025 (6 TP Trung ương + 28 Tỉnh) — khớp hoàn toàn danh mục chuẩn toàn hệ sinh thái.
    private static readonly (
        string Code34, string Name34, string Kind, string Region, string[] MergedFrom63,
        double Lat, double Lng, string Zone, string TaxCode, string AdminCenter, double AreaKm2, long Pop
    )[] CanonicalProvinces34 =
    [
        ("01", "Hà Nội", "Thành phố Trung ương", "Bắc", ["Hà Nội"], 21.0285, 105.8542, "Z1", "CQT-HN-01", "Hoàn Kiếm", 3359.8, 8500000),
        ("31", "Hải Phòng", "Thành phố Trung ương", "Bắc", ["Hải Phòng", "Hải Dương"], 20.8449, 106.6881, "Z2", "CQT-HP-31", "Hồng Bàng", 3194.7, 4100000),
        ("46", "Huế", "Thành phố Trung ương", "Trung", ["Thừa Thiên Huế"], 16.4637, 107.5909, "Z3", "CQT-HUE-46", "Thuận Hóa", 4947.1, 1230000),
        ("48", "Đà Nẵng", "Thành phố Trung ương", "Trung", ["Đà Nẵng", "Quảng Nam"], 16.0544, 108.2022, "Z3", "CQT-DN-48", "Hải Châu", 11859.6, 2750000),
        ("79", "TP. Hồ Chí Minh", "Thành phố Trung ương", "Nam", ["TP. Hồ Chí Minh", "Bình Dương", "Bà Rịa - Vũng Tàu"], 10.7769, 106.7009, "Z1", "CQT-HCM-79", "Sài Gòn", 6772.6, 13600000),
        ("92", "Cần Thơ", "Thành phố Trung ương", "Nam", ["Cần Thơ", "Sóc Trăng", "Hậu Giang"], 10.0452, 105.7469, "Z3", "CQT-CT-92", "Ninh Kiều", 6360.8, 3250000),
        ("04", "Cao Bằng", "Tỉnh", "Bắc", ["Cao Bằng"], 22.6663, 106.2522, "Z5", "CQT-CB-04", "Thục Phán", 6700.4, 550000),
        ("08", "Tuyên Quang", "Tỉnh", "Bắc", ["Tuyên Quang", "Hà Giang"], 21.8236, 105.2142, "Z6", "CQT-TQ-08", "Minh Xuân", 13795.5, 1740000),
        ("10", "Lào Cai", "Tỉnh", "Bắc", ["Lào Cai", "Yên Bái"], 22.4809, 103.9755, "Z5", "CQT-LC-10", "Lào Cai", 13257.0, 1660000),
        ("11", "Điện Biên", "Tỉnh", "Bắc", ["Điện Biên"], 21.3860, 103.0230, "Z6", "CQT-DB-11", "Điện Biên Phủ", 9539.9, 650000),
        ("12", "Lai Châu", "Tỉnh", "Bắc", ["Lai Châu"], 22.3862, 103.4703, "Z6", "CQT-LCH-12", "Tân Phong", 9068.7, 490000),
        ("14", "Sơn La", "Tỉnh", "Bắc", ["Sơn La"], 21.3256, 103.9188, "Z6", "CQT-SL-14", "Chiềng Cơi", 14109.8, 1320000),
        ("19", "Thái Nguyên", "Tỉnh", "Bắc", ["Thái Nguyên", "Bắc Kạn"], 21.5942, 105.8482, "Z2", "CQT-TN-19", "Phan Đình Phùng", 8375.3, 1670000),
        ("20", "Lạng Sơn", "Tỉnh", "Bắc", ["Lạng Sơn"], 21.8537, 106.7615, "Z5", "CQT-LS-20", "Lương Văn Tri", 8310.2, 810000),
        ("22", "Quảng Ninh", "Tỉnh", "Bắc", ["Quảng Ninh"], 20.9599, 107.0425, "Z5", "CQT-QN-22", "Hạ Long", 6207.9, 1380000),
        ("25", "Phú Thọ", "Tỉnh", "Bắc", ["Phú Thọ", "Vĩnh Phúc", "Hòa Bình"], 21.3227, 105.4020, "Z2", "CQT-PT-25", "Việt Trì", 9361.4, 3660000),
        ("27", "Bắc Ninh", "Tỉnh", "Bắc", ["Bắc Ninh", "Bắc Giang"], 21.1861, 106.0763, "Z2", "CQT-BN-27", "Kinh Bắc", 4718.6, 3500000),
        ("33", "Hưng Yên", "Tỉnh", "Bắc", ["Hưng Yên", "Thái Bình"], 20.6464, 106.0511, "Z2", "CQT-HY-33", "Phố Hiến", 2514.8, 3200000),
        ("37", "Ninh Bình", "Tỉnh", "Bắc", ["Ninh Bình", "Hà Nam", "Nam Định"], 20.2506, 105.9745, "Z2", "CQT-NB-37", "Hoa Lư", 3942.6, 3820000),
        ("38", "Thanh Hóa", "Tỉnh", "Trung", ["Thanh Hóa"], 19.8067, 105.7852, "Z3", "CQT-TH-38", "Hạc Thành", 11114.7, 3740000),
        ("40", "Nghệ An", "Tỉnh", "Trung", ["Nghệ An"], 18.6796, 105.6813, "Z3", "CQT-NA-40", "Thành Vinh", 16486.5, 3470000),
        ("42", "Hà Tĩnh", "Tỉnh", "Trung", ["Hà Tĩnh"], 18.3428, 105.9057, "Z3", "CQT-HT-42", "Thành Sen", 5994.4, 1320000),
        ("45", "Quảng Trị", "Tỉnh", "Trung", ["Quảng Trị", "Quảng Bình"], 16.8163, 107.1003, "Z5", "CQT-QT-45", "Đông Hà", 12700.0, 1580000),
        ("51", "Quảng Ngãi", "Tỉnh", "Trung", ["Quảng Ngãi", "Kon Tum"], 15.1214, 108.8044, "Z3", "CQT-QNG-51", "Cẩm Thành", 14832.6, 1860000),
        ("52", "Gia Lai", "Tỉnh", "Trung", ["Gia Lai", "Bình Định"], 13.9833, 108.0000, "Z4", "CQT-GL-52", "Quy Nhơn", 21576.5, 3150000),
        ("56", "Khánh Hòa", "Tỉnh", "Trung", ["Khánh Hòa", "Ninh Thuận"], 12.2388, 109.1967, "Z3", "CQT-KH-56", "Nha Trang", 8555.9, 1880000),
        ("66", "Đắk Lắk", "Tỉnh", "Trung", ["Đắk Lắk", "Phú Yên"], 12.6662, 108.0378, "Z4", "CQT-DL-66", "Buôn Ma Thuột", 18096.4, 2830000),
        ("68", "Lâm Đồng", "Tỉnh", "Trung", ["Lâm Đồng", "Đắk Nông", "Bình Thuận"], 11.9404, 108.4583, "Z4", "CQT-LD-68", "Xuân Hương - Đà Lạt", 24233.1, 3320000),
        ("70", "Đồng Nai", "Tỉnh", "Nam", ["Đồng Nai", "Bình Phước"], 10.9453, 106.8243, "Z2", "CQT-DNA-70", "Trấn Biên", 12737.2, 4420000),
        ("72", "Tây Ninh", "Tỉnh", "Nam", ["Tây Ninh", "Long An"], 11.3352, 106.1099, "Z5", "CQT-TNI-72", "Tân Ninh", 8536.4, 2950000),
        ("82", "Đồng Tháp", "Tỉnh", "Nam", ["Đồng Tháp", "Tiền Giang"], 10.4938, 105.6882, "Z3", "CQT-DT-82", "Cao Lãnh", 5938.6, 3390000),
        ("86", "Vĩnh Long", "Tỉnh", "Nam", ["Vĩnh Long", "Bến Tre", "Trà Vinh"], 10.2537, 105.9722, "Z3", "CQT-VL-86", "Long Châu", 6296.2, 3360000),
        ("89", "An Giang", "Tỉnh", "Nam", ["An Giang", "Kiên Giang"], 10.5216, 105.1259, "Z6", "CQT-AG-89", "Rạch Giá", 9888.9, 3680000),
        ("96", "Cà Mau", "Tỉnh", "Nam", ["Cà Mau", "Bạc Liêu"], 9.1768, 105.1524, "Z6", "CQT-CM-96", "Tân Thành", 7942.4, 2140000)
    ];

    // 63 quy tắc ánh xạ 63 tỉnh (3 cấp) → 34 tỉnh (2 cấp, bỏ cấp Huyện) đầy đủ toàn quốc.
    private static readonly (
        string Id, string OldCode63, string OldName63, string OldDistrictSample, string OldWardSample,
        string NewCode34, string NewName34, string NewWard2TierSample, string MappingType, string Note
    )[] LegacyMappings63 =
    [
        ("MAP-30-31", "30", "Hải Dương", "TP. Hải Dương", "Phường Trần Hưng Đạo", "31", "Hải Phòng", "Phường Hải Dương", "Merged", "Sáp nhập Hải Dương vào TP. Hải Phòng; bỏ cấp quận/huyện sang mô hình 2 cấp."),
        ("MAP-24-27", "24", "Bắc Giang", "TP. Bắc Giang", "Phường Hoàng Văn Thụ", "27", "Bắc Ninh", "Phường Bắc Giang", "Merged", "Sáp nhập Bắc Giang vào tỉnh Bắc Ninh; bỏ cấp huyện, kết nối trực tiếp Phường/Xã → Tỉnh."),
        ("MAP-74-79", "74", "Bình Dương", "TP. Thủ Dầu Một", "Phường Phú Cường", "79", "TP. Hồ Chí Minh", "Phường Thủ Dầu Một", "Merged", "Sáp nhập Bình Dương vào TP. Hồ Chí Minh; bỏ cấp TP trực thuộc tỉnh/huyện sang chuẩn 2 cấp."),
        ("MAP-77-79", "77", "Bà Rịa - Vũng Tàu", "TP. Vũng Tàu", "Phường Thắng Tam", "79", "TP. Hồ Chí Minh", "Phường Vũng Tàu", "Merged", "Sáp nhập Bà Rịa - Vũng Tàu vào TP. Hồ Chí Minh; bỏ cấp huyện/thị xã/TP cũ."),
        ("MAP-49-48", "49", "Quảng Nam", "TP. Hội An", "Phường Minh An", "48", "Đà Nẵng", "Phường Hội An", "Merged", "Sáp nhập Quảng Nam vào TP. Đà Nẵng; bỏ cấp huyện sang mô hình 2 cấp."),
        ("MAP-93-92", "93", "Hậu Giang", "TP. Vị Thanh", "Phường 1", "92", "Cần Thơ", "Phường Vị Thanh", "Merged", "Sáp nhập Hậu Giang vào TP. Cần Thơ; bỏ cấp huyện."),
        ("MAP-94-92", "94", "Sóc Trăng", "TP. Sóc Trăng", "Phường 2", "92", "Cần Thơ", "Phường Sóc Trăng", "Merged", "Sáp nhập Sóc Trăng vào TP. Cần Thơ; bỏ cấp huyện."),
        ("MAP-34-33", "34", "Thái Bình", "TP. Thái Bình", "Phường Lê Hồng Phong", "33", "Hưng Yên", "Phường Thái Bình", "Merged", "Hợp nhất Hưng Yên + Thái Bình lấy tên tỉnh Hưng Yên; bỏ cấp huyện."),
        ("MAP-35-37", "35", "Hà Nam", "TP. Phủ Lý", "Phường Minh Khai", "37", "Ninh Bình", "Phường Phủ Lý", "Merged", "Hợp nhất Ninh Bình + Hà Nam + Nam Định thành tỉnh Ninh Bình; bỏ cấp huyện."),
        ("MAP-36-37", "36", "Nam Định", "TP. Nam Định", "Phường Trần Đăng Ninh", "37", "Ninh Bình", "Phường Nam Định", "Merged", "Hợp nhất Ninh Bình + Hà Nam + Nam Định thành tỉnh Ninh Bình; bỏ cấp huyện."),
        ("MAP-02-08", "02", "Hà Giang", "TP. Hà Giang", "Phường Nguyễn Trãi", "08", "Tuyên Quang", "Phường Hà Giang", "Merged", "Sáp nhập Hà Giang vào tỉnh Tuyên Quang; bỏ cấp huyện."),
        ("MAP-15-10", "15", "Yên Bái", "TP. Yên Bái", "Phường Đồng Tâm", "10", "Lào Cai", "Phường Yên Bái", "Merged", "Sáp nhập Yên Bái vào tỉnh Lào Cai; bỏ cấp huyện."),
        ("MAP-06-19", "06", "Bắc Kạn", "TP. Bắc Kạn", "Phường Đức Xuân", "19", "Thái Nguyên", "Phường Bắc Kạn", "Merged", "Sáp nhập Bắc Kạn vào tỉnh Thái Nguyên; bỏ cấp huyện."),
        ("MAP-26-25", "26", "Vĩnh Phúc", "TP. Vĩnh Yên", "Phường Liên Bảo", "25", "Phú Thọ", "Phường Vĩnh Yên", "Merged", "Hợp nhất Phú Thọ + Vĩnh Phúc + Hòa Bình thành tỉnh Phú Thọ; bỏ cấp huyện."),
        ("MAP-17-25", "17", "Hòa Bình", "TP. Hòa Bình", "Phường Tân Thịnh", "25", "Phú Thọ", "Phường Hòa Bình", "Merged", "Hợp nhất Phú Thọ + Vĩnh Phúc + Hòa Bình thành tỉnh Phú Thọ; bỏ cấp huyện."),
        ("MAP-44-45", "44", "Quảng Bình", "TP. Đồng Hới", "Phường Hải Thành", "45", "Quảng Trị", "Phường Đồng Hới", "Merged", "Sáp nhập Quảng Bình vào tỉnh Quảng Trị; bỏ cấp huyện."),
        ("MAP-62-51", "62", "Kon Tum", "TP. Kon Tum", "Phường Quyết Thắng", "51", "Quảng Ngãi", "Phường Kon Tum", "Merged", "Sáp nhập Kon Tum vào tỉnh Quảng Ngãi; bỏ cấp huyện."),
        ("MAP-52-52", "52", "Bình Định", "TP. Quy Nhơn", "Phường Lê Hồng Phong", "52", "Gia Lai", "Phường Quy Nhơn", "Merged", "Hợp nhất Gia Lai + Bình Định thành tỉnh Gia Lai (trung tâm Quy Nhơn); bỏ cấp huyện."),
        ("MAP-58-56", "58", "Ninh Thuận", "TP. Phan Rang - Tháp Chàm", "Phường Mỹ Bình", "56", "Khánh Hòa", "Phường Phan Rang", "Merged", "Sáp nhập Ninh Thuận vào tỉnh Khánh Hòa; bỏ cấp huyện."),
        ("MAP-54-66", "54", "Phú Yên", "TP. Tuy Hòa", "Phường 5", "66", "Đắk Lắk", "Phường Tuy Hòa", "Merged", "Sáp nhập Phú Yên vào tỉnh Đắk Lắk; bỏ cấp huyện."),
        ("MAP-67-68", "67", "Đắk Nông", "TP. Gia Nghĩa", "Phường Nghĩa Trung", "68", "Lâm Đồng", "Phường Gia Nghĩa", "Merged", "Hợp nhất Lâm Đồng + Đắk Nông + Bình Thuận thành tỉnh Lâm Đồng; bỏ cấp huyện."),
        ("MAP-60-68", "60", "Bình Thuận", "TP. Phan Thiết", "Phường Phú Thủy", "68", "Lâm Đồng", "Phường Phan Thiết", "Merged", "Hợp nhất Lâm Đồng + Đắk Nông + Bình Thuận thành tỉnh Lâm Đồng; bỏ cấp huyện."),
        ("MAP-70-70", "70", "Bình Phước", "TP. Đồng Xoài", "Phường Tân Phú", "70", "Đồng Nai", "Phường Đồng Xoài", "Merged", "Sáp nhập Bình Phước vào tỉnh Đồng Nai; bỏ cấp huyện."),
        ("MAP-80-72", "80", "Long An", "TP. Tân An", "Phường 2", "72", "Tây Ninh", "Phường Long An", "Merged", "Sáp nhập Long An vào tỉnh Tây Ninh; bỏ cấp huyện."),
        ("MAP-82-82", "82", "Tiền Giang", "TP. Mỹ Tho", "Phường 1", "82", "Đồng Tháp", "Phường Mỹ Tho", "Merged", "Sáp nhập Tiền Giang vào tỉnh Đồng Tháp; bỏ cấp huyện."),
        ("MAP-83-86", "83", "Bến Tre", "TP. Bến Tre", "Phường An Hội", "86", "Vĩnh Long", "Phường Bến Tre", "Merged", "Hợp nhất Vĩnh Long + Bến Tre + Trà Vinh thành tỉnh Vĩnh Long; bỏ cấp huyện."),
        ("MAP-84-86", "84", "Trà Vinh", "TP. Trà Vinh", "Phường 1", "86", "Vĩnh Long", "Phường Trà Vinh", "Merged", "Hợp nhất Vĩnh Long + Bến Tre + Trà Vinh thành tỉnh Vĩnh Long; bỏ cấp huyện."),
        ("MAP-91-89", "91", "Kiên Giang", "TP. Phú Quốc", "Phường Dương Đông", "89", "An Giang", "Đặc khu Phú Quốc", "Merged", "Sáp nhập Kiên Giang vào tỉnh An Giang; đảo Phú Quốc tổ chức thành Đặc khu trực thuộc tỉnh."),
        ("MAP-95-96", "95", "Bạc Liêu", "TP. Bạc Liêu", "Phường 1", "96", "Cà Mau", "Phường Bạc Liêu", "Merged", "Sáp nhập Bạc Liêu vào tỉnh Cà Mau; bỏ cấp huyện."),
        // Các tỉnh trung tâm trong cụm sáp nhập (giữ tên, mở rộng địa giới & bỏ cấp huyện)
        ("MAP-31-31", "31", "Hải Phòng", "Quận Hồng Bàng", "Phường Hoàng Văn Thụ", "31", "Hải Phòng", "Phường Hồng Bàng", "Merged", "Hải Phòng mở rộng (gồm Hải Dương); bỏ cấp quận/huyện sang 2 cấp."),
        ("MAP-48-48", "48", "Đà Nẵng", "Quận Hải Châu", "Phường Hải Châu 1", "48", "Đà Nẵng", "Phường Hải Châu", "Merged", "Đà Nẵng mở rộng (gồm Quảng Nam); bỏ cấp quận/huyện sang 2 cấp."),
        ("MAP-79-79", "79", "TP. Hồ Chí Minh", "Quận 1", "Phường Bến Nghé", "79", "TP. Hồ Chí Minh", "Phường Sài Gòn", "Merged", "TP. Hồ Chí Minh mở rộng (gồm Bình Dương, BR-VT); bỏ cấp quận/huyện sang 2 cấp."),
        ("MAP-92-92", "92", "Cần Thơ", "Quận Ninh Kiều", "Phường Tân An", "92", "Cần Thơ", "Phường Ninh Kiều", "Merged", "Cần Thơ mở rộng (gồm Sóc Trăng, Hậu Giang); bỏ cấp quận/huyện."),
        ("MAP-08-08", "08", "Tuyên Quang", "TP. Tuyên Quang", "Phường Minh Xuân", "08", "Tuyên Quang", "Phường Minh Xuân", "Merged", "Tuyên Quang mở rộng (gồm Hà Giang); bỏ cấp huyện."),
        ("MAP-10-10", "10", "Lào Cai", "TP. Lào Cai", "Phường Cốc Lếu", "10", "Lào Cai", "Phường Lào Cai", "Merged", "Lào Cai mở rộng (gồm Yên Bái); bỏ cấp huyện."),
        ("MAP-19-19", "19", "Thái Nguyên", "TP. Thái Nguyên", "Phường Phan Đình Phùng", "19", "Thái Nguyên", "Phường Phan Đình Phùng", "Merged", "Thái Nguyên mở rộng (gồm Bắc Kạn); bỏ cấp huyện."),
        ("MAP-25-25", "25", "Phú Thọ", "TP. Việt Trì", "Phường Gia Cẩm", "25", "Phú Thọ", "Phường Việt Trì", "Merged", "Phú Thọ mở rộng (gồm Vĩnh Phúc, Hòa Bình); bỏ cấp huyện."),
        ("MAP-27-27", "27", "Bắc Ninh", "TP. Bắc Ninh", "Phường Suối Hoa", "27", "Bắc Ninh", "Phường Kinh Bắc", "Merged", "Bắc Ninh mở rộng (gồm Bắc Giang); bỏ cấp huyện."),
        ("MAP-33-33", "33", "Hưng Yên", "TP. Hưng Yên", "Phường Hiến Nam", "33", "Hưng Yên", "Phường Phố Hiến", "Merged", "Hưng Yên mở rộng (gồm Thái Bình); bỏ cấp huyện."),
        ("MAP-37-37", "37", "Ninh Bình", "TP. Hoa Lư", "Phường Đông Thành", "37", "Ninh Bình", "Phường Hoa Lư", "Merged", "Ninh Bình mở rộng (gồm Hà Nam, Nam Định); bỏ cấp huyện."),
        ("MAP-45-45", "45", "Quảng Trị", "TP. Đông Hà", "Phường 1", "45", "Quảng Trị", "Phường Đông Hà", "Merged", "Quảng Trị mở rộng (gồm Quảng Bình); bỏ cấp huyện."),
        ("MAP-51-51", "51", "Quảng Ngãi", "TP. Quảng Ngãi", "Phường Nghĩa Lộ", "51", "Quảng Ngãi", "Phường Cẩm Thành", "Merged", "Quảng Ngãi mở rộng (gồm Kon Tum); bỏ cấp huyện."),
        ("MAP-64-52", "64", "Gia Lai", "TP. Pleiku", "Phường Hoa Lư", "52", "Gia Lai", "Phường Pleiku", "Merged", "Gia Lai mở rộng (gồm Bình Định); bỏ cấp huyện."),
        ("MAP-56-56", "56", "Khánh Hòa", "TP. Nha Trang", "Phường Lộc Thọ", "56", "Khánh Hòa", "Phường Nha Trang", "Merged", "Khánh Hòa mở rộng (gồm Ninh Thuận); bỏ cấp huyện."),
        ("MAP-66-66", "66", "Đắk Lắk", "TP. Buôn Ma Thuột", "Phường Thắng Lợi", "66", "Đắk Lắk", "Phường Buôn Ma Thuột", "Merged", "Đắk Lắk mở rộng (gồm Phú Yên); bỏ cấp huyện."),
        ("MAP-68-68", "68", "Lâm Đồng", "TP. Đà Lạt", "Phường 1", "68", "Lâm Đồng", "Phường Xuân Hương - Đà Lạt", "Merged", "Lâm Đồng mở rộng (gồm Đắk Nông, Bình Thuận); bỏ cấp huyện."),
        ("MAP-75-70", "75", "Đồng Nai", "TP. Biên Hòa", "Phường Bửu Long", "70", "Đồng Nai", "Phường Trấn Biên", "Merged", "Đồng Nai mở rộng (gồm Bình Phước); bỏ cấp huyện."),
        ("MAP-72-72", "72", "Tây Ninh", "TP. Tây Ninh", "Phường 1", "72", "Tây Ninh", "Phường Tân Ninh", "Merged", "Tây Ninh mở rộng (gồm Long An); bỏ cấp huyện."),
        ("MAP-87-82", "87", "Đồng Tháp", "TP. Cao Lãnh", "Phường 1", "82", "Đồng Tháp", "Phường Cao Lãnh", "Merged", "Đồng Tháp mở rộng (gồm Tiền Giang); bỏ cấp huyện."),
        ("MAP-86-86", "86", "Vĩnh Long", "TP. Vĩnh Long", "Phường 1", "86", "Vĩnh Long", "Phường Long Châu", "Merged", "Vĩnh Long mở rộng (gồm Bến Tre, Trà Vinh); bỏ cấp huyện."),
        ("MAP-89-89", "89", "An Giang", "TP. Long Xuyên", "Phường Mỹ Long", "89", "An Giang", "Phường Long Xuyên", "Merged", "An Giang mở rộng (gồm Kiên Giang); bỏ cấp huyện."),
        ("MAP-96-96", "96", "Cà Mau", "TP. Cà Mau", "Phường 2", "96", "Cà Mau", "Phường Tân Thành", "Merged", "Cà Mau mở rộng (gồm Bạc Liêu); bỏ cấp huyện."),
        // 11 tỉnh/TP giữ nguyên địa giới cấp tỉnh nhưng bỏ cấp quận/huyện sang mô hình 2 cấp
        ("MAP-01-01", "01", "Hà Nội", "Quận Hoàn Kiếm", "Phường Hàng Bạc", "01", "Hà Nội", "Phường Hoàn Kiếm", "Retained", "Giữ nguyên địa giới TP. Hà Nội; bỏ cấp quận/huyện sang mô hình 2 cấp."),
        ("MAP-46-46", "46", "Thừa Thiên Huế", "Quận Thuận Hóa", "Phường Phú Hội", "46", "Huế", "Phường Thuận Hóa", "Retained", "TP. Huế trực thuộc Trung ương; bỏ cấp quận/huyện sang mô hình 2 cấp."),
        ("MAP-04-04", "04", "Cao Bằng", "TP. Cao Bằng", "Phường Hợp Giang", "04", "Cao Bằng", "Phường Thục Phán", "Retained", "Giữ nguyên địa giới tỉnh Cao Bằng; bỏ cấp huyện sang 2 cấp."),
        ("MAP-11-11", "11", "Điện Biên", "TP. Điện Biên Phủ", "Phường Mường Thanh", "11", "Điện Biên", "Phường Điện Biên Phủ", "Retained", "Giữ nguyên địa giới tỉnh Điện Biên; bỏ cấp huyện sang 2 cấp."),
        ("MAP-12-12", "12", "Lai Châu", "TP. Lai Châu", "Phường Tân Phong", "12", "Lai Châu", "Phường Tân Phong", "Retained", "Giữ nguyên địa giới tỉnh Lai Châu; bỏ cấp huyện sang 2 cấp."),
        ("MAP-14-14", "14", "Sơn La", "TP. Sơn La", "Phường Chiềng Lề", "14", "Sơn La", "Phường Chiềng Cơi", "Retained", "Giữ nguyên địa giới tỉnh Sơn La; bỏ cấp huyện sang 2 cấp."),
        ("MAP-20-20", "20", "Lạng Sơn", "TP. Lạng Sơn", "Phường Chi Lăng", "20", "Lạng Sơn", "Phường Lương Văn Tri", "Retained", "Giữ nguyên địa giới tỉnh Lạng Sơn; bỏ cấp huyện sang 2 cấp."),
        ("MAP-22-22", "22", "Quảng Ninh", "Huyện Vân Đồn", "Thị trấn Cái Rồng", "22", "Quảng Ninh", "Đặc khu Vân Đồn", "Retained", "Giữ nguyên địa giới tỉnh Quảng Ninh; bỏ cấp huyện, đảo Vân Đồn tổ chức thành Đặc khu."),
        ("MAP-38-38", "38", "Thanh Hóa", "TP. Thanh Hóa", "Phường Lam Sơn", "38", "Thanh Hóa", "Phường Hạc Thành", "Retained", "Giữ nguyên địa giới tỉnh Thanh Hóa; bỏ cấp huyện sang 2 cấp."),
        ("MAP-40-40", "40", "Nghệ An", "TP. Vinh", "Phường Hưng Bình", "40", "Nghệ An", "Phường Thành Vinh", "Retained", "Giữ nguyên địa giới tỉnh Nghệ An; bỏ cấp huyện sang 2 cấp."),
        ("MAP-42-42", "42", "Hà Tĩnh", "TP. Hà Tĩnh", "Phường Bắc Hà", "42", "Hà Tĩnh", "Phường Thành Sen", "Retained", "Giữ nguyên địa giới tỉnh Hà Tĩnh; bỏ cấp huyện sang 2 cấp.")
    ];

    // Quy tắc chuẩn hóa phường/xã tiêu biểu khi chuyển đổi 3 cấp → 2 cấp, gắn phạm vi theo mã tỉnh cũ (63).
    private static readonly Dictionary<(string OldProvinceCode63, string FoldedWard), string> WardNormalizationHints = new()
    {
        [("79", "ben nghe")] = "Phường Sài Gòn",
        [("79", "ben thanh")] = "Phường Sài Gòn",
        [("79", "da kao")] = "Phường Sài Gòn",
        [("74", "phu cuong")] = "Phường Thủ Dầu Một",
        [("74", "hiep thanh")] = "Phường Thủ Dầu Một",
        [("74", "chanh nghia")] = "Phường Thủ Dầu Một",
        [("77", "thang tam")] = "Phường Vũng Tàu",
        [("49", "minh an")] = "Phường Hội An",
        [("49", "cam pho")] = "Phường Hội An",
        [("30", "tran hung dao")] = "Phường Hải Dương",
        [("01", "hang bac")] = "Phường Hoàn Kiếm",
        [("01", "hang dao")] = "Phường Hoàn Kiếm",
        [("01", "dich vong")] = "Phường Cầu Giấy",
        [("48", "hai chau 1")] = "Phường Hải Châu",
        [("31", "hoang van thu")] = "Phường Hồng Bàng",
        [("91", "duong dong")] = "Đặc khu Phú Quốc",
        [("91", "an thoi")] = "Đặc khu Phú Quốc",
        [("22", "cai rong")] = "Đặc khu Vân Đồn",
        [("77", "con dao")] = "Đặc khu Côn Đảo",
        [("46", "phu hoi")] = "Phường Thuận Hóa",
        [("56", "loc tho")] = "Phường Nha Trang",
        [("38", "lam son")] = "Phường Hạc Thành",
        [("40", "hung binh")] = "Phường Thành Vinh",
        [("42", "bac ha")] = "Phường Thành Sen"
    };

    public Vn34ProvinceStore(string connectionString)
    {
        _pool = new VinaDbConnectionPool(connectionString);
    }

    public async Task EnsureInitializedAsync(CancellationToken ct = default)
    {
        if (_initialized) return;
        await _initGate.WaitAsync(ct);
        try
        {
            if (_initialized) return;
            await _pool.ExecuteAsync(async conn =>
            {
                var ddl = _pool.IsPostgreSql
                    ? """
                      CREATE TABLE IF NOT EXISTS "VnAdminProvince2025" (
                          "Code34" VARCHAR(16) PRIMARY KEY,
                          "Name34" VARCHAR(128) NOT NULL,
                          "Kind" VARCHAR(64) NOT NULL,
                          "Region" VARCHAR(32) NOT NULL,
                          "MergedFrom63Json" TEXT NOT NULL,
                          "CenterLat" DOUBLE PRECISION NOT NULL,
                          "CenterLng" DOUBLE PRECISION NOT NULL,
                          "LogisticsZone" VARCHAR(32) NOT NULL,
                          "TaxAuthorityCode" VARCHAR(32) NOT NULL,
                          "AdminCenter" VARCHAR(128) NOT NULL,
                          "AreaKm2" DOUBLE PRECISION NOT NULL,
                          "Population" BIGINT NOT NULL,
                          "EffectiveDate" VARCHAR(32) NOT NULL
                      );
                      CREATE INDEX IF NOT EXISTS "IX_VnAdminProvince2025_Region" ON "VnAdminProvince2025" ("Region");

                      CREATE TABLE IF NOT EXISTS "VnAdminUnitLegacyMapping" (
                          "Id" VARCHAR(64) PRIMARY KEY,
                          "OldProvinceCode63" VARCHAR(16) NOT NULL,
                          "OldProvinceName63" VARCHAR(128) NOT NULL,
                          "OldDistrictSample" VARCHAR(128) NOT NULL,
                          "OldWardSample" VARCHAR(128) NOT NULL,
                          "NewProvinceCode34" VARCHAR(16) NOT NULL,
                          "NewProvinceName34" VARCHAR(128) NOT NULL,
                          "NewWard2TierSample" VARCHAR(128) NOT NULL,
                          "DistrictDropped" BOOLEAN NOT NULL,
                          "MappingType" VARCHAR(32) NOT NULL,
                          "MergedNote" TEXT NOT NULL,
                          "EffectiveDate" VARCHAR(32) NOT NULL
                      );
                      CREATE INDEX IF NOT EXISTS "IX_VnAdminUnitLegacyMapping_OldCode" ON "VnAdminUnitLegacyMapping" ("OldProvinceCode63");
                      CREATE INDEX IF NOT EXISTS "IX_VnAdminUnitLegacyMapping_NewCode" ON "VnAdminUnitLegacyMapping" ("NewProvinceCode34");

                      CREATE TABLE IF NOT EXISTS "VnAddressMigrationJobs" (
                          "Id" VARCHAR(64) PRIMARY KEY,
                          "JobCode" VARCHAR(64) NOT NULL,
                          "SourceApp" VARCHAR(64) NOT NULL,
                          "Actor" VARCHAR(128) NOT NULL,
                          "ActorRole" VARCHAR(64) NOT NULL,
                          "Note" TEXT NOT NULL,
                          "TotalCount" INTEGER NOT NULL,
                          "ConvertedCount" INTEGER NOT NULL,
                          "UnmatchedCount" INTEGER NOT NULL,
                          "DistrictDroppedCount" INTEGER NOT NULL,
                          "Status" VARCHAR(32) NOT NULL,
                          "CreatedAtUtc" VARCHAR(64) NOT NULL,
                          "BeforeJson" TEXT NOT NULL,
                          "AfterJson" TEXT NOT NULL,
                          "DiffSummaryJson" TEXT NOT NULL,
                          "ItemsJson" TEXT NOT NULL
                      );
                      CREATE INDEX IF NOT EXISTS "IX_VnAddressMigrationJobs_CreatedAt" ON "VnAddressMigrationJobs" ("CreatedAtUtc");
                      """
                    : """
                      CREATE TABLE IF NOT EXISTS "VnAdminProvince2025" (
                          "Code34" TEXT PRIMARY KEY,
                          "Name34" TEXT NOT NULL,
                          "Kind" TEXT NOT NULL,
                          "Region" TEXT NOT NULL,
                          "MergedFrom63Json" TEXT NOT NULL,
                          "CenterLat" REAL NOT NULL,
                          "CenterLng" REAL NOT NULL,
                          "LogisticsZone" TEXT NOT NULL,
                          "TaxAuthorityCode" TEXT NOT NULL,
                          "AdminCenter" TEXT NOT NULL,
                          "AreaKm2" REAL NOT NULL,
                          "Population" INTEGER NOT NULL,
                          "EffectiveDate" TEXT NOT NULL
                      );
                      CREATE INDEX IF NOT EXISTS "IX_VnAdminProvince2025_Region" ON "VnAdminProvince2025" ("Region");

                      CREATE TABLE IF NOT EXISTS "VnAdminUnitLegacyMapping" (
                          "Id" TEXT PRIMARY KEY,
                          "OldProvinceCode63" TEXT NOT NULL,
                          "OldProvinceName63" TEXT NOT NULL,
                          "OldDistrictSample" TEXT NOT NULL,
                          "OldWardSample" TEXT NOT NULL,
                          "NewProvinceCode34" TEXT NOT NULL,
                          "NewProvinceName34" TEXT NOT NULL,
                          "NewWard2TierSample" TEXT NOT NULL,
                          "DistrictDropped" INTEGER NOT NULL,
                          "MappingType" TEXT NOT NULL,
                          "MergedNote" TEXT NOT NULL,
                          "EffectiveDate" TEXT NOT NULL
                      );
                      CREATE INDEX IF NOT EXISTS "IX_VnAdminUnitLegacyMapping_OldCode" ON "VnAdminUnitLegacyMapping" ("OldProvinceCode63");
                      CREATE INDEX IF NOT EXISTS "IX_VnAdminUnitLegacyMapping_NewCode" ON "VnAdminUnitLegacyMapping" ("NewProvinceCode34");

                      CREATE TABLE IF NOT EXISTS "VnAddressMigrationJobs" (
                          "Id" TEXT PRIMARY KEY,
                          "JobCode" TEXT NOT NULL,
                          "SourceApp" TEXT NOT NULL,
                          "Actor" TEXT NOT NULL,
                          "ActorRole" TEXT NOT NULL,
                          "Note" TEXT NOT NULL,
                          "TotalCount" INTEGER NOT NULL,
                          "ConvertedCount" INTEGER NOT NULL,
                          "UnmatchedCount" INTEGER NOT NULL,
                          "DistrictDroppedCount" INTEGER NOT NULL,
                          "Status" TEXT NOT NULL,
                          "CreatedAtUtc" TEXT NOT NULL,
                          "BeforeJson" TEXT NOT NULL,
                          "AfterJson" TEXT NOT NULL,
                          "DiffSummaryJson" TEXT NOT NULL,
                          "ItemsJson" TEXT NOT NULL
                      );
                      CREATE INDEX IF NOT EXISTS "IX_VnAddressMigrationJobs_CreatedAt" ON "VnAddressMigrationJobs" ("CreatedAtUtc");
                      """;

                await VinaSafeMigrator.ExecuteDdlAsync(conn, ddl, ct);
                await SeedCanonicalDataAsync(conn, ct);
            }, ct);
            _initialized = true;
        }
        finally
        {
            _initGate.Release();
        }
    }

    private async Task SeedCanonicalDataAsync(DbConnection conn, CancellationToken ct)
    {
        var provSql = _pool.IsPostgreSql
            ? """
              INSERT INTO "VnAdminProvince2025"
              ("Code34","Name34","Kind","Region","MergedFrom63Json","CenterLat","CenterLng","LogisticsZone","TaxAuthorityCode","AdminCenter","AreaKm2","Population","EffectiveDate")
              VALUES (@c,@n,@k,@r,@m,@lat,@lng,@z,@tax,@ac,@area,@pop,@eff)
              ON CONFLICT ("Code34") DO NOTHING;
              """
            : """
              INSERT OR IGNORE INTO "VnAdminProvince2025"
              ("Code34","Name34","Kind","Region","MergedFrom63Json","CenterLat","CenterLng","LogisticsZone","TaxAuthorityCode","AdminCenter","AreaKm2","Population","EffectiveDate")
              VALUES (@c,@n,@k,@r,@m,@lat,@lng,@z,@tax,@ac,@area,@pop,@eff);
              """;

        foreach (var p in CanonicalProvinces34)
        {
            await using var cmd = conn.CreateCommand();
            cmd.CommandText = provSql;
            VinaDbUtil.AddParameter(cmd, "@c", p.Code34);
            VinaDbUtil.AddParameter(cmd, "@n", p.Name34);
            VinaDbUtil.AddParameter(cmd, "@k", p.Kind);
            VinaDbUtil.AddParameter(cmd, "@r", p.Region);
            VinaDbUtil.AddParameter(cmd, "@m", JsonSerializer.Serialize(p.MergedFrom63, JsonOpts));
            VinaDbUtil.AddParameter(cmd, "@lat", p.Lat);
            VinaDbUtil.AddParameter(cmd, "@lng", p.Lng);
            VinaDbUtil.AddParameter(cmd, "@z", p.Zone);
            VinaDbUtil.AddParameter(cmd, "@tax", p.TaxCode);
            VinaDbUtil.AddParameter(cmd, "@ac", p.AdminCenter);
            VinaDbUtil.AddParameter(cmd, "@area", p.AreaKm2);
            VinaDbUtil.AddParameter(cmd, "@pop", p.Pop);
            VinaDbUtil.AddParameter(cmd, "@eff", CanonicalEffectiveDate);
            await cmd.ExecuteNonQueryAsync(ct);
        }

        var mapSql = _pool.IsPostgreSql
            ? """
              INSERT INTO "VnAdminUnitLegacyMapping"
              ("Id","OldProvinceCode63","OldProvinceName63","OldDistrictSample","OldWardSample","NewProvinceCode34","NewProvinceName34","NewWard2TierSample","DistrictDropped","MappingType","MergedNote","EffectiveDate")
              VALUES (@id,@oc,@on,@od,@ow,@nc,@nn,@nw,@dd,@mt,@note,@eff)
              ON CONFLICT ("Id") DO NOTHING;
              """
            : """
              INSERT OR IGNORE INTO "VnAdminUnitLegacyMapping"
              ("Id","OldProvinceCode63","OldProvinceName63","OldDistrictSample","OldWardSample","NewProvinceCode34","NewProvinceName34","NewWard2TierSample","DistrictDropped","MappingType","MergedNote","EffectiveDate")
              VALUES (@id,@oc,@on,@od,@ow,@nc,@nn,@nw,@dd,@mt,@note,@eff);
              """;

        foreach (var m in LegacyMappings63)
        {
            await using var cmd = conn.CreateCommand();
            cmd.CommandText = mapSql;
            VinaDbUtil.AddParameter(cmd, "@id", m.Id);
            VinaDbUtil.AddParameter(cmd, "@oc", m.OldCode63);
            VinaDbUtil.AddParameter(cmd, "@on", m.OldName63);
            VinaDbUtil.AddParameter(cmd, "@od", m.OldDistrictSample);
            VinaDbUtil.AddParameter(cmd, "@ow", m.OldWardSample);
            VinaDbUtil.AddParameter(cmd, "@nc", m.NewCode34);
            VinaDbUtil.AddParameter(cmd, "@nn", m.NewName34);
            VinaDbUtil.AddParameter(cmd, "@nw", m.NewWard2TierSample);
            VinaDbUtil.AddParameter(cmd, "@dd", _pool.IsPostgreSql ? true : 1);
            VinaDbUtil.AddParameter(cmd, "@mt", m.MappingType);
            VinaDbUtil.AddParameter(cmd, "@note", m.Note);
            VinaDbUtil.AddParameter(cmd, "@eff", CanonicalEffectiveDate);
            await cmd.ExecuteNonQueryAsync(ct);
        }
    }

    public async Task<List<Vn34ProvinceDto>> GetProvinces34Async(string? region = null, string? q = null, bool? mergedOnly = null, CancellationToken ct = default)
    {
        await EnsureInitializedAsync(ct);

        var all = await _pool.ExecuteAsync(async conn =>
        {
            var list = new List<Vn34ProvinceDto>();
            await using var cmd = conn.CreateCommand();
            cmd.CommandText = """
                SELECT "Code34","Name34","Kind","Region","MergedFrom63Json","CenterLat","CenterLng",
                       "LogisticsZone","TaxAuthorityCode","AdminCenter","AreaKm2","Population","EffectiveDate"
                FROM "VnAdminProvince2025"
                ORDER BY "Code34" ASC
                """;
            await using var reader = await cmd.ExecuteReaderAsync(ct);
            while (await reader.ReadAsync(ct))
            {
                var mergedJson = reader.GetString(4);
                var mergedArr = SafeDeserializeStringArray(mergedJson);
                list.Add(new Vn34ProvinceDto(
                    Code34: reader.GetString(0),
                    Name34: reader.GetString(1),
                    Kind: reader.GetString(2),
                    Region: reader.GetString(3),
                    MergedFrom63: mergedArr,
                    MergedFrom63Json: mergedJson,
                    IsMerged: mergedArr.Length > 1,
                    CenterLat: reader.GetDouble(5),
                    CenterLng: reader.GetDouble(6),
                    LogisticsZone: reader.GetString(7),
                    TaxAuthorityCode: reader.GetString(8),
                    AdminCenter: reader.GetString(9),
                    AreaKm2: reader.GetDouble(10),
                    Population: reader.GetInt64(11),
                    EffectiveDate: reader.GetString(12)));
            }
            return list;
        }, ct);

        IEnumerable<Vn34ProvinceDto> query = all;
        if (!string.IsNullOrWhiteSpace(region))
        {
            var regNorm = FoldVi(region);
            query = query.Where(p => FoldVi(p.Region) == regNorm);
        }
        if (mergedOnly == true)
        {
            query = query.Where(p => p.IsMerged);
        }
        else if (mergedOnly == false)
        {
            query = query.Where(p => !p.IsMerged);
        }
        if (!string.IsNullOrWhiteSpace(q))
        {
            var qNorm = FoldVi(q);
            query = query.Where(p =>
                FoldVi(p.Code34).Contains(qNorm) ||
                FoldVi(p.Name34).Contains(qNorm) ||
                FoldVi(p.AdminCenter).Contains(qNorm) ||
                FoldVi(p.TaxAuthorityCode).Contains(qNorm) ||
                FoldVi(p.LogisticsZone).Contains(qNorm) ||
                p.MergedFrom63.Any(m => FoldVi(m).Contains(qNorm)));
        }

        return query.ToList();
    }

    public async Task<List<Vn63To34MappingDto>> GetMappingsAsync(
        string? q = null,
        string? newCode34 = null,
        string? oldCode63 = null,
        string? mappingType = null,
        CancellationToken ct = default)
    {
        await EnsureInitializedAsync(ct);

        var all = await _pool.ExecuteAsync(async conn =>
        {
            var list = new List<Vn63To34MappingDto>();
            await using var cmd = conn.CreateCommand();
            cmd.CommandText = """
                SELECT "Id","OldProvinceCode63","OldProvinceName63","OldDistrictSample","OldWardSample",
                       "NewProvinceCode34","NewProvinceName34","NewWard2TierSample","DistrictDropped",
                       "MappingType","MergedNote","EffectiveDate"
                FROM "VnAdminUnitLegacyMapping"
                ORDER BY "OldProvinceCode63" ASC
                """;
            await using var reader = await cmd.ExecuteReaderAsync(ct);
            while (await reader.ReadAsync(ct))
            {
                var droppedVal = reader.GetValue(8);
                var dropped = droppedVal switch
                {
                    bool b => b,
                    long l => l != 0,
                    int i => i != 0,
                    _ => true
                };
                list.Add(new Vn63To34MappingDto(
                    Id: reader.GetString(0),
                    OldProvinceCode63: reader.GetString(1),
                    OldProvinceName63: reader.GetString(2),
                    OldDistrictSample: reader.GetString(3),
                    OldWardSample: reader.GetString(4),
                    NewProvinceCode34: reader.GetString(5),
                    NewProvinceName34: reader.GetString(6),
                    NewWard2TierSample: reader.GetString(7),
                    DistrictDropped: dropped,
                    MappingType: reader.GetString(9),
                    MergedNote: reader.GetString(10),
                    EffectiveDate: reader.GetString(11)));
            }
            return list;
        }, ct);

        IEnumerable<Vn63To34MappingDto> query = all;
        if (!string.IsNullOrWhiteSpace(newCode34))
        {
            query = query.Where(m => m.NewProvinceCode34.Equals(newCode34.Trim(), StringComparison.OrdinalIgnoreCase));
        }
        if (!string.IsNullOrWhiteSpace(oldCode63))
        {
            query = query.Where(m => m.OldProvinceCode63.Equals(oldCode63.Trim(), StringComparison.OrdinalIgnoreCase));
        }
        if (!string.IsNullOrWhiteSpace(mappingType))
        {
            query = query.Where(m => m.MappingType.Equals(mappingType.Trim(), StringComparison.OrdinalIgnoreCase));
        }
        if (!string.IsNullOrWhiteSpace(q))
        {
            var qNorm = FoldVi(q);
            query = query.Where(m =>
                FoldVi(m.OldProvinceCode63).Contains(qNorm) ||
                FoldVi(m.OldProvinceName63).Contains(qNorm) ||
                FoldVi(m.OldDistrictSample).Contains(qNorm) ||
                FoldVi(m.OldWardSample).Contains(qNorm) ||
                FoldVi(m.NewProvinceCode34).Contains(qNorm) ||
                FoldVi(m.NewProvinceName34).Contains(qNorm) ||
                FoldVi(m.NewWard2TierSample).Contains(qNorm));
        }

        return query.ToList();
    }

    public async Task<ConvertAddressResultDto> ConvertSingleAddressAsync(ConvertAddressItemRequest req, CancellationToken ct = default)
    {
        var provinces = await GetProvinces34Async(ct: ct);
        var mappings = await GetMappingsAsync(ct: ct);
        return ConvertCore(req, provinces, mappings);
    }

    public async Task<List<ConvertAddressResultDto>> ConvertBatchAddressesAsync(IEnumerable<ConvertAddressItemRequest> items, CancellationToken ct = default)
    {
        var provinces = await GetProvinces34Async(ct: ct);
        var mappings = await GetMappingsAsync(ct: ct);
        return items.Select(it => ConvertCore(it, provinces, mappings)).ToList();
    }

    private static ConvertAddressResultDto ConvertCore(
        ConvertAddressItemRequest req,
        List<Vn34ProvinceDto> provinces,
        List<Vn63To34MappingDto> mappings)
    {
        var oldProvRaw = (req.OldProvince63 ?? "").Trim();
        var oldDistRaw = (req.OldDistrict ?? "").Trim();
        var oldWardRaw = (req.OldWard ?? "").Trim();
        var streetRaw = (req.Street ?? "").Trim();

        var oldProvNorm = CleanAdminPrefix(FoldVi(oldProvRaw));
        // Alias phổ biến
        if (oldProvNorm is "tphcm" or "tp hcm" or "hcm" or "sai gon" or "ho chi minh") oldProvNorm = "ho chi minh";
        else if (oldProvNorm is "brvt" or "br vt" or "vung tau" or "ba ria vung tau" or "ba ria - vung tau") oldProvNorm = "ba ria - vung tau";
        else if (oldProvNorm is "hue" or "thua thien hue" or "thua thien - hue") oldProvNorm = "thua thien hue";
        else if (oldProvNorm is "hn" or "ha noi") oldProvNorm = "ha noi";
        else if (oldProvNorm is "hp" or "hai phong") oldProvNorm = "hai phong";
        else if (oldProvNorm is "dn" or "da nang") oldProvNorm = "da nang";

        Vn63To34MappingDto? matchedMapping = null;
        if (!string.IsNullOrEmpty(oldProvNorm))
        {
            matchedMapping = mappings.FirstOrDefault(m =>
                m.OldProvinceCode63.Equals(oldProvRaw, StringComparison.OrdinalIgnoreCase) ||
                CleanAdminPrefix(FoldVi(m.OldProvinceName63)) == oldProvNorm);

            matchedMapping ??= mappings.FirstOrDefault(m =>
                CleanAdminPrefix(FoldVi(m.OldProvinceName63)).Contains(oldProvNorm) ||
                oldProvNorm.Contains(CleanAdminPrefix(FoldVi(m.OldProvinceName63))));
        }

        Vn34ProvinceDto? targetProv = null;
        if (matchedMapping != null)
        {
            targetProv = provinces.FirstOrDefault(p => p.Code34 == matchedMapping.NewProvinceCode34);
        }
        else if (!string.IsNullOrEmpty(oldProvNorm))
        {
            targetProv = provinces.FirstOrDefault(p =>
                p.Code34.Equals(oldProvRaw, StringComparison.OrdinalIgnoreCase) ||
                CleanAdminPrefix(FoldVi(p.Name34)) == oldProvNorm ||
                CleanAdminPrefix(FoldVi(p.Name34)).Contains(oldProvNorm));
        }

        if (targetProv == null)
        {
            var fallbackAddr = JoinParts(streetRaw, oldWardRaw, oldProvRaw);
            return new ConvertAddressResultDto(
                Matched: false,
                OldProvince63: oldProvRaw,
                OldDistrict: oldDistRaw,
                OldWard: oldWardRaw,
                Street: streetRaw,
                NewProvince34: "",
                NewProvinceCode34: "",
                NewWard2Tier: oldWardRaw,
                DroppedDistrict: oldDistRaw,
                DistrictDropped: false,
                NormalizedAddress2Tier: fallbackAddr,
                LogisticsZone: "",
                TaxAuthorityCode: "",
                Region: "",
                IsMerged: false,
                EffectiveDate: CanonicalEffectiveDate,
                MergedNote: $"Chưa tìm thấy tỉnh/TP cũ '{oldProvRaw}' trong bảng ánh xạ 63 → 34 tỉnh 2025.",
                ConfidencePct: 0);
        }

        var districtDropped = !string.IsNullOrWhiteSpace(oldDistRaw);
        var newWard2Tier = ResolveWard2Tier(oldWardRaw, oldDistRaw, matchedMapping);
        var normalized2Tier = JoinParts(streetRaw, newWard2Tier, targetProv.Name34);

        var isMerged = matchedMapping != null
            ? !CleanAdminPrefix(FoldVi(matchedMapping.OldProvinceName63)).Equals(CleanAdminPrefix(FoldVi(targetProv.Name34)), StringComparison.OrdinalIgnoreCase)
              || targetProv.IsMerged
            : targetProv.IsMerged;

        var confidence = 92;
        if (matchedMapping != null && CleanAdminPrefix(FoldVi(matchedMapping.OldProvinceName63)) == oldProvNorm)
            confidence = 96;
        if (!string.IsNullOrWhiteSpace(oldWardRaw))
            confidence += 2;
        var foldedWard = CleanWardPrefix(FoldVi(oldWardRaw));
        if (matchedMapping != null &&
            (CleanWardPrefix(FoldVi(matchedMapping.OldWardSample)) == foldedWard ||
             WardNormalizationHints.ContainsKey((matchedMapping.OldProvinceCode63, foldedWard))))
            confidence = 99;
        confidence = Math.Clamp(confidence, 80, 99);

        var noteBuilder = new StringBuilder();
        if (matchedMapping != null && !matchedMapping.OldProvinceName63.Equals(targetProv.Name34, StringComparison.OrdinalIgnoreCase))
        {
            noteBuilder.Append($"Sáp nhập {matchedMapping.OldProvinceName63} ({matchedMapping.OldProvinceCode63}) → {targetProv.Name34} ({targetProv.Code34}). ");
        }
        else if (targetProv.IsMerged)
        {
            noteBuilder.Append($"Giữ tên {targetProv.Name34} ({targetProv.Code34}) sau mở rộng địa giới ({string.Join(" + ", targetProv.MergedFrom63)}). ");
        }
        else
        {
            noteBuilder.Append($"Giữ nguyên cấp tỉnh {targetProv.Name34} ({targetProv.Code34}). ");
        }

        if (districtDropped)
        {
            noteBuilder.Append($"Đã loại bỏ cấp Quận/Huyện cũ ({oldDistRaw}) → chuẩn 2 cấp Phường/Xã → Tỉnh/TP.");
        }
        else
        {
            noteBuilder.Append("Chuẩn hóa địa chỉ 2 cấp Phường/Xã → Tỉnh/TP (hiệu lực 01/07/2025).");
        }

        return new ConvertAddressResultDto(
            Matched: true,
            OldProvince63: matchedMapping?.OldProvinceName63 ?? oldProvRaw,
            OldDistrict: oldDistRaw,
            OldWard: oldWardRaw,
            Street: streetRaw,
            NewProvince34: targetProv.Name34,
            NewProvinceCode34: targetProv.Code34,
            NewWard2Tier: newWard2Tier,
            DroppedDistrict: oldDistRaw,
            DistrictDropped: districtDropped,
            NormalizedAddress2Tier: normalized2Tier,
            LogisticsZone: targetProv.LogisticsZone,
            TaxAuthorityCode: targetProv.TaxAuthorityCode,
            Region: targetProv.Region,
            IsMerged: isMerged,
            EffectiveDate: CanonicalEffectiveDate,
            MergedNote: noteBuilder.ToString().Trim(),
            ConfidencePct: confidence);
    }

    private static string ResolveWard2Tier(string oldWardRaw, string oldDistRaw, Vn63To34MappingDto? mapping)
    {
        if (!string.IsNullOrWhiteSpace(oldWardRaw))
        {
            var foldedWard = CleanWardPrefix(FoldVi(oldWardRaw));
            if (mapping != null && CleanWardPrefix(FoldVi(mapping.OldWardSample)) == foldedWard)
            {
                return mapping.NewWard2TierSample;
            }

            if (mapping != null && WardNormalizationHints.TryGetValue((mapping.OldProvinceCode63, foldedWard), out var canonicalWard))
            {
                return canonicalWard;
            }

            // Đảm bảo giữ tiền tố chuẩn Phường / Xã / Đặc khu
            var lower = oldWardRaw.ToLowerInvariant();
            if (lower.StartsWith("phường ") || lower.StartsWith("xã ") || lower.StartsWith("đặc khu "))
                return oldWardRaw;
            if (lower.StartsWith("thị trấn "))
                return "Xã " + oldWardRaw["thị trấn ".Length..].Trim();
            if (lower.StartsWith("p.") || lower.StartsWith("p "))
                return "Phường " + oldWardRaw[2..].Trim();
            if (lower.StartsWith("x.") || lower.StartsWith("x "))
                return "Xã " + oldWardRaw[2..].Trim();

            return "Phường " + oldWardRaw;
        }

        if (!string.IsNullOrWhiteSpace(oldDistRaw))
        {
            var distNorm = FoldVi(oldDistRaw);
            if (distNorm.Contains("phu quoc")) return "Đặc khu Phú Quốc";
            if (distNorm.Contains("van don")) return "Đặc khu Vân Đồn";
            if (distNorm.Contains("con dao")) return "Đặc khu Côn Đảo";
            if (distNorm.Contains("ly son")) return "Đặc khu Lý Sơn";
        }

        return mapping?.NewWard2TierSample ?? "Phường Trung Tâm";
    }

    public async Task<BatchMigrationJobDto> RunBatchMigrateAsync(
        BatchMigrateRequest req,
        string actor,
        string actorRole,
        CancellationToken ct = default)
    {
        await EnsureInitializedAsync(ct);

        var records = req.Records ?? [];
        var provinces = await GetProvinces34Async(ct: ct);
        var mappings = await GetMappingsAsync(ct: ct);

        var migratedItems = new List<BatchMigratedItemDto>(records.Count);
        int converted = 0;
        int unmatched = 0;
        int districtDroppedCount = 0;

        for (var i = 0; i < records.Count; i++)
        {
            var rec = records[i];
            var recordId = string.IsNullOrWhiteSpace(rec.RecordId) ? $"REC-{(i + 1):D3}" : rec.RecordId.Trim();
            var entityName = string.IsNullOrWhiteSpace(rec.EntityName) ? $"Bản ghi #{i + 1}" : rec.EntityName.Trim();
            var entityType = string.IsNullOrWhiteSpace(rec.EntityType) ? "Customer" : rec.EntityType.Trim();

            var conv = ConvertCore(
                new ConvertAddressItemRequest(rec.OldProvince63, rec.OldDistrict, rec.OldWard, rec.Street),
                provinces,
                mappings);

            if (conv.Matched) converted++;
            else unmatched++;
            if (conv.DistrictDropped) districtDroppedCount++;

            var before3Tier = JoinParts(conv.Street, conv.OldWard, conv.OldDistrict, conv.OldProvince63);
            var after2Tier = conv.NormalizedAddress2Tier;

            var beforeSnap = new Dictionary<string, object?>
            {
                ["recordId"] = recordId,
                ["entityName"] = entityName,
                ["entityType"] = entityType,
                ["adminSchema"] = "63 Tỉnh/TP · 3 cấp (Phường/Xã → Quận/Huyện → Tỉnh/TP)",
                ["province"] = conv.OldProvince63,
                ["district"] = string.IsNullOrWhiteSpace(conv.OldDistrict) ? null : conv.OldDistrict,
                ["ward"] = conv.OldWard,
                ["street"] = conv.Street,
                ["fullAddress"] = before3Tier
            };

            var afterSnap = new Dictionary<string, object?>
            {
                ["recordId"] = recordId,
                ["entityName"] = entityName,
                ["entityType"] = entityType,
                ["adminSchema"] = "34 Tỉnh/TP 2025 · 2 cấp (Phường/Xã → Tỉnh/TP)",
                ["province"] = string.IsNullOrWhiteSpace(conv.NewProvince34) ? conv.OldProvince63 : $"{conv.NewProvince34} ({conv.NewProvinceCode34})",
                ["district"] = null, // Bỏ cấp Quận/Huyện!
                ["ward"] = conv.NewWard2Tier,
                ["street"] = conv.Street,
                ["fullAddress"] = after2Tier,
                ["logisticsZone"] = conv.LogisticsZone,
                ["taxAuthorityCode"] = conv.TaxAuthorityCode,
                ["confidencePct"] = conv.ConfidencePct
            };

            migratedItems.Add(new BatchMigratedItemDto(
                RecordId: recordId,
                EntityName: entityName,
                EntityType: entityType,
                BeforeAddress3Tier: before3Tier,
                AfterAddress2Tier: after2Tier,
                OldProvince63: conv.OldProvince63,
                DroppedDistrict: conv.DroppedDistrict,
                OldWard: conv.OldWard,
                NewProvince34: conv.NewProvince34,
                NewProvinceCode34: conv.NewProvinceCode34,
                NewWard2Tier: conv.NewWard2Tier,
                LogisticsZone: conv.LogisticsZone,
                TaxAuthorityCode: conv.TaxAuthorityCode,
                MergedNote: conv.MergedNote,
                ConfidencePct: conv.ConfidencePct,
                Matched: conv.Matched,
                DistrictDropped: conv.DistrictDropped,
                BeforeSnapshot: beforeSnap,
                AfterSnapshot: afterSnap));
        }

        var jobId = $"mig_{Guid.NewGuid():N}";
        var nowUtc = DateTimeOffset.UtcNow.ToString("O");
        var jobCode = $"VN34-{DateTimeOffset.UtcNow:yyyyMMdd-HHmmss}-{jobId[^4..].ToUpperInvariant()}";
        var sourceApp = string.IsNullOrWhiteSpace(req.SourceApp) ? "MiniGeo" : req.SourceApp.Trim();
        var note = string.IsNullOrWhiteSpace(req.Note)
            ? $"Chuẩn hóa hàng loạt {converted}/{records.Count} địa chỉ 63 tỉnh (3 cấp) → 34 tỉnh (2 cấp, bỏ {districtDroppedCount} cấp quận/huyện)."
            : req.Note.Trim();
        var status = unmatched == 0 ? "Completed" : (converted > 0 ? "PartialSuccess" : "Failed");

        // Snapshot tổng hợp cấp trường phục vụ VinaAuditDiffDrawer
        var beforeAggregate = new Dictionary<string, object?>
        {
            ["schemaStandard"] = "63 Tỉnh/TP (3 cấp: Phường/Xã → Quận/Huyện → Tỉnh/TP)",
            ["legacyProvincesInBatch"] = string.Join(", ", migratedItems.Select(x => x.OldProvince63).Where(s => !string.IsNullOrWhiteSpace(s)).Distinct()),
            ["legacyDistrictTierCount"] = districtDroppedCount,
            ["sampleAddress"] = migratedItems.FirstOrDefault()?.BeforeAddress3Tier ?? "—",
            ["unnormalizedRecords"] = records.Count
        };
        var afterAggregate = new Dictionary<string, object?>
        {
            ["schemaStandard"] = "34 Tỉnh/TP 2025 (2 cấp: Phường/Xã → Tỉnh/TP)",
            ["canonicalProvinces34InBatch"] = string.Join(", ", migratedItems.Select(x => x.NewProvince34).Where(s => !string.IsNullOrWhiteSpace(s)).Distinct()),
            ["legacyDistrictTierCount"] = 0,
            ["sampleAddress"] = migratedItems.FirstOrDefault()?.AfterAddress2Tier ?? "—",
            ["unnormalizedRecords"] = unmatched,
            ["effectiveDate"] = CanonicalEffectiveDate,
            ["convertedRecords"] = converted
        };

        var auditDiff = new List<AuditFieldDiffDto>
        {
            new("schemaStandard", "Chuẩn địa giới hành chính", beforeAggregate["schemaStandard"]?.ToString() ?? "", afterAggregate["schemaStandard"]?.ToString() ?? "", "changed"),
            new("provinces", "Tỉnh/Thành phố", beforeAggregate["legacyProvincesInBatch"]?.ToString() ?? "—", afterAggregate["canonicalProvinces34InBatch"]?.ToString() ?? "—", "changed"),
            new("districtTier", "Cấp Quận/Huyện trung gian", $"{districtDroppedCount} địa chỉ còn cấp Quận/Huyện", "0 (đã lược bỏ sạch sang 2 cấp)", districtDroppedCount > 0 ? "removed" : "unchanged"),
            new("sampleAddress", "Địa chỉ đại diện trong lô", beforeAggregate["sampleAddress"]?.ToString() ?? "—", afterAggregate["sampleAddress"]?.ToString() ?? "—", "changed"),
            new("convertedRecords", "Bản ghi đã chuẩn hóa 2025", "0", $"{converted} / {records.Count} bản ghi", "added")
        };

        var beforeJson = JsonSerializer.Serialize(beforeAggregate, JsonOpts);
        var afterJson = JsonSerializer.Serialize(afterAggregate, JsonOpts);
        var diffJson = JsonSerializer.Serialize(auditDiff, JsonOpts);
        var itemsJson = JsonSerializer.Serialize(migratedItems, JsonOpts);

        await _pool.ExecuteAsync(async conn =>
        {
            await using var cmd = conn.CreateCommand();
            cmd.CommandText = """
                INSERT INTO "VnAddressMigrationJobs"
                ("Id","JobCode","SourceApp","Actor","ActorRole","Note","TotalCount","ConvertedCount","UnmatchedCount","DistrictDroppedCount","Status","CreatedAtUtc","BeforeJson","AfterJson","DiffSummaryJson","ItemsJson")
                VALUES (@id,@jc,@app,@actor,@role,@note,@tot,@conv,@unm,@dd,@st,@at,@bj,@aj,@dj,@ij);
                """;
            VinaDbUtil.AddParameter(cmd, "@id", jobId);
            VinaDbUtil.AddParameter(cmd, "@jc", jobCode);
            VinaDbUtil.AddParameter(cmd, "@app", sourceApp);
            VinaDbUtil.AddParameter(cmd, "@actor", actor);
            VinaDbUtil.AddParameter(cmd, "@role", actorRole);
            VinaDbUtil.AddParameter(cmd, "@note", note);
            VinaDbUtil.AddParameter(cmd, "@tot", records.Count);
            VinaDbUtil.AddParameter(cmd, "@conv", converted);
            VinaDbUtil.AddParameter(cmd, "@unm", unmatched);
            VinaDbUtil.AddParameter(cmd, "@dd", districtDroppedCount);
            VinaDbUtil.AddParameter(cmd, "@st", status);
            VinaDbUtil.AddParameter(cmd, "@at", nowUtc);
            VinaDbUtil.AddParameter(cmd, "@bj", beforeJson);
            VinaDbUtil.AddParameter(cmd, "@aj", afterJson);
            VinaDbUtil.AddParameter(cmd, "@dj", diffJson);
            VinaDbUtil.AddParameter(cmd, "@ij", itemsJson);
            await cmd.ExecuteNonQueryAsync(ct);
        }, ct);

        return new BatchMigrationJobDto(
            Id: jobId,
            JobCode: jobCode,
            SourceApp: sourceApp,
            Actor: actor,
            ActorRole: actorRole,
            Note: note,
            TotalCount: records.Count,
            ConvertedCount: converted,
            UnmatchedCount: unmatched,
            DistrictDroppedCount: districtDroppedCount,
            Status: status,
            CreatedAtUtc: nowUtc,
            Before: beforeAggregate,
            After: afterAggregate,
            AuditDiff: auditDiff,
            Items: migratedItems);
    }

    public async Task<List<BatchMigrationJobDto>> ListMigrationJobsAsync(int limit = 25, CancellationToken ct = default)
    {
        await EnsureInitializedAsync(ct);
        var safeLimit = Math.Clamp(limit, 1, 100);

        return await _pool.ExecuteAsync(async conn =>
        {
            var list = new List<BatchMigrationJobDto>();
            await using var cmd = conn.CreateCommand();
            cmd.CommandText = """
                SELECT "Id","JobCode","SourceApp","Actor","ActorRole","Note","TotalCount","ConvertedCount",
                       "UnmatchedCount","DistrictDroppedCount","Status","CreatedAtUtc",
                       "BeforeJson","AfterJson","DiffSummaryJson","ItemsJson"
                FROM "VnAddressMigrationJobs"
                ORDER BY "CreatedAtUtc" DESC
                LIMIT @limit
                """;
            VinaDbUtil.AddParameter(cmd, "@limit", safeLimit);
            await using var reader = await cmd.ExecuteReaderAsync(ct);
            while (await reader.ReadAsync(ct))
            {
                list.Add(new BatchMigrationJobDto(
                    Id: reader.GetString(0),
                    JobCode: reader.GetString(1),
                    SourceApp: reader.GetString(2),
                    Actor: reader.GetString(3),
                    ActorRole: reader.GetString(4),
                    Note: reader.GetString(5),
                    TotalCount: reader.GetInt32(6),
                    ConvertedCount: reader.GetInt32(7),
                    UnmatchedCount: reader.GetInt32(8),
                    DistrictDroppedCount: reader.GetInt32(9),
                    Status: reader.GetString(10),
                    CreatedAtUtc: reader.GetString(11),
                    Before: SafeDeserializeDict(reader.GetString(12)),
                    After: SafeDeserializeDict(reader.GetString(13)),
                    AuditDiff: SafeDeserializeList<AuditFieldDiffDto>(reader.GetString(14)),
                    Items: SafeDeserializeList<BatchMigratedItemDto>(reader.GetString(15))));
            }
            return list;
        }, ct);
    }

    private static string[] SafeDeserializeStringArray(string json)
    {
        try { return JsonSerializer.Deserialize<string[]>(json, JsonOpts) ?? []; }
        catch { return []; }
    }

    private static Dictionary<string, object?> SafeDeserializeDict(string json)
    {
        try { return JsonSerializer.Deserialize<Dictionary<string, object?>>(json, JsonOpts) ?? new(); }
        catch { return new(); }
    }

    private static List<T> SafeDeserializeList<T>(string json)
    {
        try { return JsonSerializer.Deserialize<List<T>>(json, JsonOpts) ?? []; }
        catch { return []; }
    }

    private static string JoinParts(params string?[] parts)
        => string.Join(", ", parts.Where(s => !string.IsNullOrWhiteSpace(s)).Select(s => s!.Trim()));

    private static string CleanAdminPrefix(string folded)
    {
        var s = Regex.Replace(folded, @"\s+", " ").Trim();
        foreach (var prefix in new[] { "thanh pho ", "tp. ", "tp.", "tp ", "tinh ", "t. " })
        {
            if (s.StartsWith(prefix, StringComparison.Ordinal))
            {
                s = s[prefix.Length..].Trim();
                break;
            }
        }
        return s;
    }

    private static string CleanWardPrefix(string folded)
    {
        var s = Regex.Replace(folded, @"\s+", " ").Trim();
        foreach (var prefix in new[] { "phuong ", "p. ", "p.", "xa ", "x. ", "x.", "thi tran ", "tt. ", "tt.", "dac khu " })
        {
            if (s.StartsWith(prefix, StringComparison.Ordinal))
            {
                s = s[prefix.Length..].Trim();
                break;
            }
        }
        return s;
    }

    public static string FoldVi(string? input)
    {
        if (string.IsNullOrWhiteSpace(input)) return string.Empty;
        var norm = input.Trim().ToLowerInvariant().Replace('đ', 'd').Normalize(NormalizationForm.FormD);
        var sb = new StringBuilder(norm.Length);
        foreach (var c in norm)
        {
            if (CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark)
                sb.Append(c);
        }
        return sb.ToString().Normalize(NormalizationForm.FormC);
    }

    public ValueTask DisposeAsync() => _pool.DisposeAsync();
}

public static class Vn34ProvinceEndpoints
{
    public static IServiceCollection AddVn34ProvinceModule(this IServiceCollection services, string connectionString)
    {
        services.AddSingleton(_ => new Vn34ProvinceStore(connectionString));
        return services;
    }

    public static RouteGroupBuilder MapVn34ProvinceEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/v1/geo/vn2025").WithTags("VN 2025 · Sáp nhập 34 Tỉnh/TP");

        // 1. Master data 34 tỉnh/TP 2025 dùng chung cho 40 App
        group.MapGet("/provinces34", async (
            string? region,
            string? q,
            bool? mergedOnly,
            Vn34ProvinceStore store,
            CancellationToken ct) =>
        {
            var items = await store.GetProvinces34Async(region, q, mergedOnly, ct);
            return Results.Ok(new
            {
                effectiveDate = Vn34ProvinceStore.CanonicalEffectiveDate,
                total = items.Count,
                mergedCount = items.Count(x => x.IsMerged),
                retainedCount = items.Count(x => !x.IsMerged),
                items
            });
        });

        // 2. Dual-mapping 63 <-> 34 lookup
        group.MapGet("/mappings", async (
            string? q,
            string? newCode34,
            string? oldCode63,
            string? mappingType,
            Vn34ProvinceStore store,
            CancellationToken ct) =>
        {
            var items = await store.GetMappingsAsync(q, newCode34, oldCode63, mappingType, ct);
            return Results.Ok(new
            {
                effectiveDate = Vn34ProvinceStore.CanonicalEffectiveDate,
                total = items.Count,
                mergedCount = items.Count(x => x.MappingType.Equals("Merged", StringComparison.OrdinalIgnoreCase)),
                retainedCount = items.Count(x => x.MappingType.Equals("Retained", StringComparison.OrdinalIgnoreCase)),
                items
            });
        });

        // 3. Chuyển đổi đơn lẻ hoặc hàng loạt địa chỉ 63 tỉnh (3 cấp) -> 34 tỉnh (2 cấp, bỏ cấp Huyện)
        group.MapPost("/convert-address", async (
            ConvertAddressRequest req,
            Vn34ProvinceStore store,
            CancellationToken ct) =>
        {
            if (req.Items is { Count: > 0 })
            {
                if (req.Items.Count > 500)
                {
                    return Results.BadRequest(new { error = "Tối đa 500 địa chỉ mỗi lần chuyển đổi hàng loạt." });
                }
                var results = await store.ConvertBatchAddressesAsync(req.Items, ct);
                var convertedCount = results.Count(r => r.Matched);
                var avgConfidence = results.Count == 0 ? 0 : (int)Math.Round(results.Average(r => r.ConfidencePct));
                return Results.Ok(new
                {
                    mode = "batch",
                    total = results.Count,
                    convertedCount,
                    districtDroppedCount = results.Count(r => r.DistrictDropped),
                    avgConfidencePct = avgConfidence,
                    results
                });
            }

            if (string.IsNullOrWhiteSpace(req.OldProvince63))
            {
                return Results.BadRequest(new { error = "Vui lòng nhập tỉnh/thành phố cũ (oldProvince63) cần chuyển đổi." });
            }

            var single = await store.ConvertSingleAddressAsync(
                new ConvertAddressItemRequest(req.OldProvince63, req.OldDistrict, req.OldWard, req.Street),
                ct);
            return Results.Ok(single);
        });

        // 4. Chuẩn hóa hàng loạt địa chỉ khách hàng/đại lý/hóa đơn & ghi nhật ký bất biến kèm field diff
        group.MapPost("/batch-migrate", async (
            BatchMigrateRequest req,
            HttpContext http,
            Vn34ProvinceStore store,
            CancellationToken ct) =>
        {
            if (req.Records is null || req.Records.Count == 0)
            {
                return Results.BadRequest(new { error = "Danh sách bản ghi (records) không được để trống." });
            }
            if (req.Records.Count > 500)
            {
                return Results.BadRequest(new { error = "Tối đa 500 bản ghi mỗi lô chuẩn hóa địa chỉ." });
            }

            var actor = ResolveActorName(http);
            var role = ResolveActorRole(http);
            var job = await store.RunBatchMigrateAsync(req, actor, role, ct);
            return Results.Ok(job);
        });

        // 5. Danh sách lịch sử các lô chuẩn hóa địa chỉ đã thực hiện (phục vụ VinaAuditDiffDrawer)
        group.MapGet("/migration-jobs", async (
            int? limit,
            Vn34ProvinceStore store,
            CancellationToken ct) =>
        {
            var items = await store.ListMigrationJobsAsync(limit ?? 25, ct);
            return Results.Ok(new { total = items.Count, items });
        });

        return group;
    }

    private static string ResolveActorName(HttpContext http)
    {
        if (http.User.Identity?.IsAuthenticated == true)
        {
            var name = http.User.FindFirstValue("name")
                ?? http.User.FindFirstValue(ClaimTypes.Name)
                ?? http.User.FindFirstValue("email")
                ?? http.User.FindFirstValue(ClaimTypes.Email);
            if (!string.IsNullOrWhiteSpace(name)) return name.Trim();
        }
        return "Chuyên viên Điều phối MiniGeo";
    }

    private static string ResolveActorRole(HttpContext http)
    {
        if (http.User.Identity?.IsAuthenticated == true)
        {
            var role = http.User.FindFirstValue("role") ?? http.User.FindFirstValue(ClaimTypes.Role);
            if (!string.IsNullOrWhiteSpace(role)) return role.Trim();
        }
        return "Điều phối Logistics";
    }
}
