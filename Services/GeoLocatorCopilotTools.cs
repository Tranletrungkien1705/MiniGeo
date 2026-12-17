using System.Globalization;
using System.Security.Claims;
using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.EntityFrameworkCore;
using MiniGeo.Data;
using VinaCore.Core;
using VinaCore.Core.Copilot;

namespace MiniGeo.Services;

public static partial class GeoLocatorCopilotPlatformExtensions
{
    public const string SessionCookieName = "vc_geo_session";
    private const string SessionPurpose = "MiniGeo.WorkspaceSession.v1";

    public static IServiceCollection AddMiniGeoVinaPlatform(
        this IServiceCollection services,
        string connectionString)
    {
        services.AddDataProtection();
        services.AddSingleton<IVinaCopilotTool, FindNearestDealersTool>();
        services.AddSingleton<IVinaCopilotTool, ListDealersByProvinceTool>();
        services.AddSingleton<IVinaCopilotTool, CreateDealerInquiryDraftTool>();
        services.AddSingleton<IVinaCopilotTool, CheckServiceCoverageZoneTool>();

        services.AddVinaCorePlatform(opts =>
        {
            opts.ConnectionString = connectionString;
            opts.SystemCode = "MiniGeo";
            opts.GeminiModel = VinaGeminiOpenAiClient.DefaultGeminiModel;
            opts.Persona = new VinaCopilotPersona(
                BotName: "GeoLocatorCopilot",
                SystemCode: "MiniGeo",
                RoleTitle: "Trợ lý Điều phối Địa giới & Đại lý 3S (Điều phối Logistics · CSKH · Admin)",
                WelcomeMessage: "Xin chào! Tôi là GeoLocatorCopilot. Tôi hỗ trợ tìm đại lý 3S gần nhất theo Haversine, liệt kê đại lý theo tỉnh/thành mới 2025, kiểm tra vùng phủ Geo-Fence/giá cước và tạo phiếu điều phối khách hàng.",
                SuggestedPrompts:
                [
                    "Tìm đại lý 3S gần nhất tại Hà Nội",
                    "Danh sách đại lý tại TP. Hồ Chí Minh",
                    "Kiểm tra vùng phủ dịch vụ và giá cước khu vực TP. Hồ Chí Minh",
                    "Tạo phiếu tư vấn đại lý cho anh Minh 0903123456 quan tâm Hyundai Tucson"
                ],
                SystemInstruction: "Luôn gọi tool để tìm đại lý gần nhất theo Haversine, liệt kê đại lý theo tỉnh, kiểm tra vùng phủ/giá cước hoặc tạo phiếu điều phối đại lý (cần Confirm Card trước khi ghi DB).");
            opts.ResolveActor = http => ResolveActor(http);
        });

        return services;
    }

    public static CopilotActorContext ResolveActor(HttpContext http)
    {
        var user = http.User;
        if (user.Identity?.IsAuthenticated == true)
        {
            var uid = user.FindFirstValue("sub")
                ?? user.FindFirstValue(ClaimTypes.NameIdentifier)
                ?? user.FindFirstValue("email")
                ?? user.Identity.Name
                ?? "authenticated-user";
            var email = user.FindFirstValue("email") ?? user.FindFirstValue(ClaimTypes.Email);
            var fullName = user.FindFirstValue("name") ?? user.FindFirstValue(ClaimTypes.Name) ?? email ?? uid;
            var roles = user.FindAll(ClaimTypes.Role)
                .Concat(user.FindAll("role"))
                .Concat(user.FindAll("roles"))
                .SelectMany(c => c.Value.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToList();
            if (roles.Count == 0) roles.Add("CSKH");

            return new CopilotActorContext(
                UserId: uid,
                Email: email,
                FullName: fullName,
                Roles: roles,
                TenantId: user.FindFirstValue("tenant_id"),
                IpAddress: http.Connection.RemoteIpAddress?.ToString());
        }

        if (http.Request.Cookies.TryGetValue(SessionCookieName, out var token) && !string.IsNullOrWhiteSpace(token))
        {
            try
            {
                var dp = http.RequestServices.GetService<IDataProtectionProvider>()
                    ?? DataProtectionProvider.Create("MiniGeo");
                var json = dp.CreateProtector(SessionPurpose).Unprotect(token);
                var payload = JsonSerializer.Deserialize<GeoWorkspaceSession>(json);
                if (payload is not null && payload.Exp > DateTimeOffset.UtcNow.ToUnixTimeSeconds())
                {
                    return new CopilotActorContext(
                        UserId: payload.UserId,
                        Email: payload.Email,
                        FullName: payload.FullName,
                        Roles: MapRole(payload.Role),
                        IpAddress: http.Connection.RemoteIpAddress?.ToString());
                }
            }
            catch (Exception ex) { System.Diagnostics.Trace.TraceWarning("[VinaCore] Suppressed error: {0}", ex.Message); }
        }

        return new CopilotActorContext(
            UserId: "guest",
            Email: null,
            FullName: "Khách truy cập",
            Roles: ["Guest"],
            IpAddress: http.Connection.RemoteIpAddress?.ToString());
    }

    public static string ProtectSessionCookie(IDataProtectionProvider provider, string userId, string? email, string fullName, string role)
    {
        var payload = new GeoWorkspaceSession(userId, email, fullName, role, DateTimeOffset.UtcNow.AddHours(12).ToUnixTimeSeconds());
        return provider.CreateProtector(SessionPurpose).Protect(JsonSerializer.Serialize(payload));
    }

    public static IReadOnlyList<string> MapRole(string? role) => (role ?? "").Trim().ToLowerInvariant() switch
    {
        "admin" => ["Admin", "Điều phối Logistics", "CSKH"],
        "logistics" or "điều phối logistics" or "dieu phoi" => ["Điều phối Logistics", "CSKH"],
        "cskh" => ["CSKH"],
        _ => ["Guest"]
    };

    private sealed record GeoWorkspaceSession(string UserId, string? Email, string FullName, string Role, long Exp);

    internal static string Arg(IReadOnlyDictionary<string, object?> args, params string[] keys)
    {
        foreach (var k in keys)
        {
            if (args.TryGetValue(k, out var val) && val is not null)
            {
                var s = val.ToString()?.Trim();
                if (!string.IsNullOrWhiteSpace(s)) return s;
            }
        }
        return string.Empty;
    }

    internal static (double? lat, double? lng) ExtractLatLng(string text, IReadOnlyDictionary<string, object?> args)
    {
        double? lat = null;
        double? lng = null;
        if (args.TryGetValue("latitude", out var latRaw) && latRaw is not null && double.TryParse(latRaw.ToString(), CultureInfo.InvariantCulture, out var la))
            lat = la;
        if (args.TryGetValue("longitude", out var lngRaw) && lngRaw is not null && double.TryParse(lngRaw.ToString(), CultureInfo.InvariantCulture, out var lo))
            lng = lo;
        if (lat.HasValue && lng.HasValue) return (lat, lng);

        var m = LatLngPairRegex().Match(text);
        if (m.Success
            && double.TryParse(m.Groups[1].Value, CultureInfo.InvariantCulture, out var pLat)
            && double.TryParse(m.Groups[2].Value, CultureInfo.InvariantCulture, out var pLng))
        {
            return (pLat, pLng);
        }
        return (lat, lng);
    }

    internal static async Task<string?> MatchProvinceCodeAsync(AppDbContext db, string text, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(text)) return null;
        var folded = GeoService.FoldVietnamese(text);
        var provinces = await db.Provinces.AsNoTracking().ToListAsync(ct);

        if (folded.Contains("hcm") || folded.Contains("sai gon") || folded.Contains("ho chi minh"))
            return "79";
        if (folded.Contains("ha noi"))
            return "01";
        if (folded.Contains("da nang"))
            return "48";
        if (folded.Contains("hai phong"))
            return "31";
        if (folded.Contains("can tho"))
            return "92";

        foreach (var p in provinces)
        {
            var pf = GeoService.FoldVietnamese(p.Name);
            if (folded.Contains(pf, StringComparison.Ordinal) || folded.Contains(p.Code, StringComparison.Ordinal))
                return p.Code;
        }
        return null;
    }

    [GeneratedRegex(@"(\d{1,2}\.\d{2,6})[,\s]+(\d{2,3}\.\d{2,6})")]
    private static partial Regex LatLngPairRegex();
}

public sealed class FindNearestDealersTool(IServiceScopeFactory scopeFactory) : IVinaCopilotTool
{
    public string Name => "find_nearest_dealers";
    public string DisplayName => "Tìm Đại lý 3S gần nhất (Haversine)";
    public string Description => "Tìm các đại lý gần nhất theo tọa độ GPS (lat/lng) hoặc tỉnh/thành phố bằng công thức khoảng cách Haversine.";
    public CopilotAccessMode AccessMode => CopilotAccessMode.ReadOnly;
    public IReadOnlyList<string> AllowedRoles => ["Admin", "Điều phối Logistics", "CSKH", "Guest"];
    public IReadOnlyList<VinaCopilotParameter> Parameters =>
    [
        new("query", "string", "Tên tỉnh/thành phố hoặc cặp tọa độ lat, lng", true),
        new("latitude", "number", "Vĩ độ GPS (tùy chọn)", false),
        new("longitude", "number", "Kinh độ GPS (tùy chọn)", false)
    ];
    public IReadOnlyList<string> VietnameseKeywords =>
    [
        "gan nhat", "nearest", "tim dai ly", "haversine", "toa do", "dai ly gan"
    ];

    public async Task<CopilotToolResult> ExecuteAsync(
        IReadOnlyDictionary<string, object?> arguments,
        CopilotActorContext actor,
        CancellationToken ct = default)
    {
        var raw = GeoLocatorCopilotPlatformExtensions.Arg(arguments, "province", "city", "query");
        var (lat, lng) = GeoLocatorCopilotPlatformExtensions.ExtractLatLng(raw, arguments);

        using var scope = scopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var locator = scope.ServiceProvider.GetRequiredService<IDealerLocatorService>();

        var provCode = await GeoLocatorCopilotPlatformExtensions.MatchProvinceCodeAsync(db, raw, ct);
        var nearest = await locator.FindNearestAsync(lat, lng, provCode, null, null, null, 8);

        var rows = nearest.Items.Select(x => (IReadOnlyList<string>)new[]
        {
            x.Dealer.Code,
            x.Dealer.Name,
            x.Dealer.DealerTier,
            x.Dealer.ProvinceName,
            $"{x.DistanceKm:0.##} km",
            x.WithinGeoFence ? $"Trong Geo-Fence (≤{x.Dealer.GeoFenceRadiusKm} km)" : $"Ngoài ({x.Dealer.GeoFenceRadiusKm} km)",
            x.Dealer.Hotline
        }).ToList();

        return new CopilotToolResult(
            Summary: $"Từ {nearest.OriginLabel} ({nearest.OriginLat:0.####}, {nearest.OriginLng:0.####}): tìm thấy {nearest.TotalMatched} đại lý gần nhất.",
            Table: new CopilotTableData("Đại lý gần nhất theo Haversine", ["Mã ĐL", "Tên Đại lý", "Hạng", "Tỉnh/TP", "Khoảng cách", "Geo-Fence", "Hotline"], rows),
            ExportLinks:
            [
                new("Xuất Excel Đại lý (.xlsx)", "xlsx", "/api/v1/export/dealers.xlsx"),
                new("In Mạng lưới Đại lý (.pdf)", "pdf", "/api/v1/export/dealers.pdf")
            ],
            EntityCode: nearest.Items.FirstOrDefault()?.Dealer.Code);
    }
}

public sealed class ListDealersByProvinceTool(IServiceScopeFactory scopeFactory) : IVinaCopilotTool
{
    public string Name => "list_dealers_by_province";
    public string DisplayName => "Danh sách Đại lý theo Tỉnh/Thành";
    public string Description => "Liệt kê các đại lý 3S/1S/ServiceCenter đang hoạt động theo tỉnh/thành phố mới sau sáp nhập 2025.";
    public CopilotAccessMode AccessMode => CopilotAccessMode.ReadOnly;
    public IReadOnlyList<string> AllowedRoles => ["Admin", "Điều phối Logistics", "CSKH", "Guest"];
    public IReadOnlyList<VinaCopilotParameter> Parameters =>
    [
        new("province", "string", "Tên hoặc mã tỉnh/thành phố (ví dụ Hà Nội, TP. Hồ Chí Minh, 79)", false)
    ];
    public IReadOnlyList<string> VietnameseKeywords =>
    [
        "danh sach dai ly", "dai ly tai", "dai ly theo tinh", "mang luoi dai ly", "list dealer"
    ];

    public async Task<CopilotToolResult> ExecuteAsync(
        IReadOnlyDictionary<string, object?> arguments,
        CopilotActorContext actor,
        CancellationToken ct = default)
    {
        var raw = GeoLocatorCopilotPlatformExtensions.Arg(arguments, "province", "query");

        using var scope = scopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var locator = scope.ServiceProvider.GetRequiredService<IDealerLocatorService>();

        var provCode = await GeoLocatorCopilotPlatformExtensions.MatchProvinceCodeAsync(db, raw, ct);
        var (items, total, _, _, _) = await locator.ListDealersAsync(
            provCode is null && !IsGenericPrompt(raw) ? raw : null,
            provCode,
            null,
            null,
            true,
            1,
            15);

        if (items.Count == 0 && provCode is null)
        {
            (items, total, _, _, _) = await locator.ListDealersAsync(null, null, null, null, true, 1, 15);
        }

        var rows = items.Select(d => (IReadOnlyList<string>)new[]
        {
            d.Code,
            d.Name,
            d.DealerTier,
            d.ProvinceName,
            d.Address,
            d.Services,
            d.Hotline
        }).ToList();

        return new CopilotToolResult(
            Summary: $"Tìm thấy {total} đại lý đang hoạt động{(provCode is null ? "" : $" tại mã tỉnh {provCode}")}.",
            Table: new CopilotTableData("Danh sách Đại lý theo Tỉnh/Thành", ["Mã ĐL", "Tên Đại lý", "Hạng", "Tỉnh/TP", "Địa chỉ", "Dịch vụ", "Hotline"], rows),
            ExportLinks:
            [
                new("Xuất Excel Đại lý (.xlsx)", "xlsx", "/api/v1/export/dealers.xlsx"),
                new("In Mạng lưới Đại lý (.pdf)", "pdf", "/api/v1/export/dealers.pdf")
            ],
            EntityCode: items.FirstOrDefault()?.Code);
    }

    private static bool IsGenericPrompt(string s)
    {
        var n = VinaVietnameseIntentRouter.Normalize(s);
        return string.IsNullOrWhiteSpace(n) || n.Contains("danh sach") || n.Contains("dai ly");
    }
}

public sealed class CreateDealerInquiryDraftTool(IServiceScopeFactory scopeFactory) : IVinaCopilotTool
{
    public string Name => "create_dealer_inquiry_draft";
    public string DisplayName => "Tạo Phiếu Điều phối / Tư vấn Đại lý";
    public string Description => "Tạo phiếu tiếp nhận nhu cầu khách hàng (Lái thử / Bảo dưỡng / Phụ tùng) và tự động định tuyến đến đại lý gần nhất.";
    public CopilotAccessMode AccessMode => CopilotAccessMode.Mutating;
    public IReadOnlyList<string> AllowedRoles => ["Admin", "Điều phối Logistics", "CSKH"];
    public IReadOnlyList<VinaCopilotParameter> Parameters =>
    [
        new("customerName", "string", "Họ tên khách hàng", true),
        new("customerPhone", "string", "Số điện thoại khách hàng", true),
        new("productOrVehicle", "string", "Dòng xe hoặc sản phẩm quan tâm", false),
        new("serviceType", "string", "Loại dịch vụ: TestDrive, Maintenance hoặc SpareParts", false, ["TestDrive", "Maintenance", "SpareParts"]),
        new("note", "string", "Ghi chú thêm", false)
    ];
    public IReadOnlyList<string> VietnameseKeywords =>
    [
        "phieu tu van", "tao yeu cau", "dat lich dai ly", "dieu phoi khach", "inquiry", "khach hang quan tam"
    ];

    public async Task<CopilotToolResult> ExecuteAsync(
        IReadOnlyDictionary<string, object?> arguments,
        CopilotActorContext actor,
        CancellationToken ct = default)
    {
        var rawQuery = GeoLocatorCopilotPlatformExtensions.Arg(arguments, "query");
        var customerName = GeoLocatorCopilotPlatformExtensions.Arg(arguments, "customerName", "name");
        if (string.IsNullOrWhiteSpace(customerName)) customerName = "Khách hàng tiềm năng";

        var phone = GeoLocatorCopilotPlatformExtensions.Arg(arguments, "customerPhone", "phone");
        if (string.IsNullOrWhiteSpace(phone)) phone = "0900000000";

        var vehicle = GeoLocatorCopilotPlatformExtensions.Arg(arguments, "productOrVehicle");
        if (string.IsNullOrWhiteSpace(vehicle))
        {
            vehicle = rawQuery.Contains("Tucson", StringComparison.OrdinalIgnoreCase) ? "Hyundai Tucson"
                : rawQuery.Contains("SantaFe", StringComparison.OrdinalIgnoreCase) ? "Hyundai SantaFe"
                : "Hyundai Accent / Creta";
        }

        var svcType = GeoLocatorCopilotPlatformExtensions.Arg(arguments, "serviceType");
        if (string.IsNullOrWhiteSpace(svcType))
        {
            var norm = VinaVietnameseIntentRouter.Normalize(rawQuery);
            svcType = norm.Contains("bao duong") ? "Maintenance"
                : norm.Contains("phu tung") ? "SpareParts"
                : "TestDrive";
        }

        var (lat, lng) = GeoLocatorCopilotPlatformExtensions.ExtractLatLng(rawQuery, arguments);
        var note = GeoLocatorCopilotPlatformExtensions.Arg(arguments, "note");
        if (string.IsNullOrWhiteSpace(note)) note = $"Điều phối qua GeoLocatorCopilot bởi {actor.FullName ?? actor.UserId}";

        using var scope = scopeFactory.CreateScope();
        var locator = scope.ServiceProvider.GetRequiredService<IDealerLocatorService>();
        var (ok, err, inquiry) = await locator.CreateInquiryAsync(new DealerInquiryCreateDto(
            CustomerName: customerName,
            CustomerPhone: phone,
            ProductOrVehicle: vehicle,
            ServiceType: svcType,
            Latitude: lat,
            Longitude: lng,
            DealerId: null,
            Note: note));

        if (!ok || inquiry is null)
        {
            return new CopilotToolResult($"Không thể tạo phiếu điều phối đại lý: {err}");
        }

        return new CopilotToolResult(
            Summary: $"Đã tạo phiếu điều phối {inquiry.RequestCode} cho khách {inquiry.CustomerName} ({inquiry.CustomerPhone}) → Đại lý {inquiry.DealerCode} (cách {inquiry.DistanceKm:0.##} km).",
            Table: new CopilotTableData("Phiếu Điều phối Đại lý vừa tạo", ["Mã phiếu", "Khách hàng", "SĐT", "Xe/SP", "Dịch vụ", "Đại lý tiếp nhận", "Khoảng cách"],
            [[inquiry.RequestCode, inquiry.CustomerName, inquiry.CustomerPhone, inquiry.ProductOrVehicle, inquiry.ServiceType, inquiry.DealerCode, $"{inquiry.DistanceKm:0.##} km"]]),
            EntityCode: inquiry.RequestCode);
    }
}

public sealed class CheckServiceCoverageZoneTool(IServiceScopeFactory scopeFactory) : IVinaCopilotTool
{
    public string Name => "check_service_coverage_zone";
    public string DisplayName => "Kiểm tra Vùng phủ & Phân vùng Giá cước";
    public string Description => "Kiểm tra vùng phủ Geo-Fence đại lý 3S, phân vùng giá cước FreightRateZone (Z1-Z6) và cửa khẩu phụ trách theo khu vực.";
    public CopilotAccessMode AccessMode => CopilotAccessMode.ReadOnly;
    public IReadOnlyList<string> AllowedRoles => ["Admin", "Điều phối Logistics", "CSKH", "Guest"];
    public IReadOnlyList<VinaCopilotParameter> Parameters =>
    [
        new("query", "string", "Tên tỉnh/thành phố hoặc địa chỉ cần kiểm tra vùng phủ", true)
    ];
    public IReadOnlyList<string> VietnameseKeywords =>
    [
        "vung phu", "coverage", "geo-fence", "geofence", "gia cuoc", "zone", "phan vung", "pham vi"
    ];

    public async Task<CopilotToolResult> ExecuteAsync(
        IReadOnlyDictionary<string, object?> arguments,
        CopilotActorContext actor,
        CancellationToken ct = default)
    {
        var raw = GeoLocatorCopilotPlatformExtensions.Arg(arguments, "province", "query");

        using var scope = scopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var logistics = scope.ServiceProvider.GetRequiredService<ILogisticsService>();
        var locator = scope.ServiceProvider.GetRequiredService<IDealerLocatorService>();

        var provCode = await GeoLocatorCopilotPlatformExtensions.MatchProvinceCodeAsync(db, raw, ct) ?? "01";
        var prov = await db.Provinces.AsNoTracking().FirstOrDefaultAsync(p => p.Code == provCode, ct);
        var nearest = await locator.FindNearestAsync(null, null, provCode, null, null, null, 3);
        var zones = await logistics.ListFreightZonesAsync(null, null, true, 1, 10);
        var gates = await logistics.ListBorderGatesAsync(null, null, null, 1, 5);

        var zoneRows = zones.Items.Select(z => (IReadOnlyList<string>)new[]
        {
            z.ZoneCode,
            z.Name,
            z.OriginRegion,
            z.DestTier,
            $"{z.BaseRateVnd:N0} đ",
            $"{z.MinFeeVnd:N0} đ"
        }).ToList();

        var topDealer = nearest.Items.FirstOrDefault();
        var coverageSummary = topDealer is null
            ? "Chưa có đại lý gần nhất."
            : $"Đại lý gần nhất: {topDealer.Dealer.Name} ({topDealer.DistanceKm:0.##} km · {(topDealer.WithinGeoFence ? "Trong vùng phủ Geo-Fence" : "Ngoài bán kính Geo-Fence")}).";

        return new CopilotToolResult(
            Summary: $"Vùng phủ {(prov?.Name ?? provCode)} (Zone mặc định: {prov?.DefaultZoneCode ?? "Z1"}, CQT: {prov?.TaxAuthorityCode ?? "—"}): {coverageSummary} Hiện có {gates.Total} cửa khẩu/hub đang quản lý.",
            Table: new CopilotTableData("Bảng phân vùng Giá cước (FreightRateZone)", ["Mã Zone", "Tên vùng", "Xuất phát", "Cấp đích", "Cước cơ bản", "Tối thiểu"], zoneRows),
            ExportLinks:
            [
                new("Xuất Ma trận Logistics (.xlsx)", "xlsx", "/api/v1/export/logistics-matrix.xlsx"),
                new("In Ma trận Logistics (.pdf)", "pdf", "/api/v1/export/logistics-matrix.pdf")
            ],
            EntityCode: prov?.DefaultZoneCode ?? provCode);
    }
}
