using System.Text.Json;
using ClosedXML.Excel;
using Microsoft.EntityFrameworkCore;
using MiniGeo.Data;
using VinaCore.Core.Excel;
using VinaCore.Core.Pdf;

namespace MiniGeo.Services;

public sealed record GeoExportTableRequest(string? Title, List<string>? Columns, List<List<JsonElement>>? Rows, string? SheetName = null);

public interface IGeoExportService
{
    Task<byte[]> ExportExcelAsync(string? region = null);
    Task<byte[]> ExportPdfAsync(string? region = null);
    Task<byte[]> ExportLogisticsMatrixExcelAsync();
    Task<byte[]> ExportLogisticsMatrixPdfAsync();
    byte[] ExportEstimateQuoteExcel(FreightEstimateResult est);
    byte[] ExportEstimateQuotePdf(FreightEstimateResult est);
    Task<byte[]> ExportDealersExcelAsync(string? provinceCode = null, string? tier = null);
    Task<byte[]> ExportDealersPdfAsync(string? provinceCode = null, string? tier = null);
    byte[] ExportTableExcel(GeoExportTableRequest req);
    byte[] ExportTablePdf(GeoExportTableRequest req);
}

public sealed class GeoExportService(AppDbContext db) : IGeoExportService
{
    private const string TealHex = "#0F766E";

    public async Task<byte[]> ExportExcelAsync(string? region = null)
    {
        var provQuery = db.Provinces.AsNoTracking()
            .Include(p => p.Wards)
            .Include(p => p.OldUnits)
            .AsQueryable();
        if (!string.IsNullOrWhiteSpace(region))
            provQuery = provQuery.Where(p => p.Region == region);

        var provinces = await provQuery
            .AsNoTracking()
            .OrderBy(p => p.Region)
            .ThenBy(p => p.Kind == "Tỉnh")
            .ThenBy(p => p.Name)
            .ToListAsync();

        var wards = provinces
            .SelectMany(p => p.Wards.Select(w => (Province: p, Ward: w)))
            .OrderBy(x => x.Province.Code)
            .ThenBy(x => x.Ward.Name)
            .ToList();

        var oldUnits = provinces
            .SelectMany(p => p.OldUnits.Select(o => (Province: p, Old: o)))
            .OrderBy(x => x.Province.Region)
            .ThenBy(x => x.Old.OldCode)
            .ThenBy(x => x.Old.OldName)
            .ToList();

        using var wb = new XLWorkbook();

        var wsProv = wb.Worksheets.Add("Tỉnh Thành");
        WriteHeader(wsProv, ["STT", "Mã tỉnh", "Tên Tỉnh / Thành phố", "Phân loại", "Vùng miền", "Trung tâm HC", "Mã CQT", "Vùng cước", "Diện tích (km²)", "Dân số", "Số Phường/Xã", "Sáp nhập từ"],
            [6, 10, 24, 22, 12, 20, 14, 12, 16, 16, 14, 34]);
        for (int i = 0; i < provinces.Count; i++)
        {
            var p = provinces[i];
            var r = i + 2;
            wsProv.Cell(r, 1).Value = i + 1;
            wsProv.Cell(r, 2).Value = p.Code;
            wsProv.Cell(r, 3).Value = p.Name;
            wsProv.Cell(r, 4).Value = p.Kind;
            wsProv.Cell(r, 5).Value = p.Region;
            wsProv.Cell(r, 6).Value = p.AdminCenter ?? "";
            wsProv.Cell(r, 7).Value = p.TaxAuthorityCode ?? "";
            wsProv.Cell(r, 8).Value = p.DefaultZoneCode ?? "";
            wsProv.Cell(r, 9).Value = p.AreaKm2 ?? 0;
            wsProv.Cell(r, 9).Style.NumberFormat.Format = "#,##0.0";
            wsProv.Cell(r, 10).Value = p.Population ?? 0;
            wsProv.Cell(r, 10).Style.NumberFormat.Format = "#,##0";
            wsProv.Cell(r, 11).Value = p.Wards.Count;
            wsProv.Cell(r, 12).Value = string.IsNullOrWhiteSpace(p.MergedFrom) ? "Giữ nguyên" : p.MergedFrom;
        }

        var wsWard = wb.Worksheets.Add("Phường Xã");
        WriteHeader(wsWard, ["STT", "Mã ĐV", "Tên Phường / Xã / Đặc khu", "Phân loại", "Mã tỉnh", "Tỉnh / Thành phố", "Quận / Huyện cũ", "Sáp nhập từ", "Phân hạng / ODA"],
            [6, 12, 28, 16, 10, 22, 24, 30, 18]);
        for (int i = 0; i < wards.Count; i++)
        {
            var (p, w) = wards[i];
            var r = i + 2;
            wsWard.Cell(r, 1).Value = i + 1;
            wsWard.Cell(r, 2).Value = w.Code;
            wsWard.Cell(r, 3).Value = w.Name;
            wsWard.Cell(r, 4).Value = w.Kind;
            wsWard.Cell(r, 5).Value = p.Code;
            wsWard.Cell(r, 6).Value = p.Name;
            wsWard.Cell(r, 7).Value = w.OldDistrict ?? "";
            wsWard.Cell(r, 8).Value = w.MergedFrom ?? "";
            wsWard.Cell(r, 9).Value = w.IsRemoteOda ? $"{w.GeographyTier ?? "ODA"} (ODA)" : (w.GeographyTier ?? "Đô thị");
        }

        var wsReg = wb.Worksheets.Add("Vùng phục vụ");
        WriteHeader(wsReg, ["STT", "Vùng phục vụ", "Mã tỉnh mới", "Tên Tỉnh / TP mới", "Trung tâm phục vụ", "Mã tỉnh cũ", "Tên Tỉnh cũ (trước 2025)", "Ghi chú sáp nhập"],
            [6, 14, 12, 24, 22, 12, 24, 30]);
        for (int i = 0; i < oldUnits.Count; i++)
        {
            var (p, o) = oldUnits[i];
            var r = i + 2;
            var unchanged = string.Equals(o.OldName, p.Name, StringComparison.OrdinalIgnoreCase);
            wsReg.Cell(r, 1).Value = i + 1;
            wsReg.Cell(r, 2).Value = $"Miền {p.Region}";
            wsReg.Cell(r, 3).Value = p.Code;
            wsReg.Cell(r, 4).Value = p.Name;
            wsReg.Cell(r, 5).Value = p.AdminCenter ?? p.Name;
            wsReg.Cell(r, 6).Value = o.OldCode;
            wsReg.Cell(r, 7).Value = o.OldName;
            wsReg.Cell(r, 8).Value = unchanged ? "Giữ nguyên" : $"Sáp nhập → {p.Name}";
        }

        using var ms = new MemoryStream();
        wb.SaveAs(ms);
        return ms.ToArray();
    }

    public async Task<byte[]> ExportPdfAsync(string? region = null)
    {
        var provQuery = db.Provinces.AsNoTracking()
            .Include(p => p.Wards)
            .Include(p => p.OldUnits)
            .AsQueryable();
        if (!string.IsNullOrWhiteSpace(region))
            provQuery = provQuery.Where(p => p.Region == region);

        var provinces = await provQuery
            .AsNoTracking()
            .OrderBy(p => p.Region)
            .ThenBy(p => p.Kind == "Tỉnh")
            .ThenBy(p => p.Name)
            .ToListAsync();

        var totalWards = provinces.Sum(p => p.Wards.Count);
        var totalOld = provinces.Sum(p => p.OldUnits.Count);
        var cityCount = provinces.Count(p => p.Kind.Contains("Thành phố"));

        var regionSummaries = new[] { "Bắc", "Trung", "Nam" }
            .Select(reg => new { Region = reg, Provs = provinces.Where(p => p.Region == reg).ToList() })
            .Where(x => x.Provs.Count > 0)
            .ToList();

        using var pdf = new LowMemPdfWriter(
            "MINIGEO · DANH MỤC ĐỊA GIỚI HÀNH CHÍNH VIỆT NAM 2025",
            "BÁO CÁO ĐỊA GIỚI HÀNH CHÍNH & VÙNG PHỤC VỤ",
            string.IsNullOrWhiteSpace(region) ? "Phạm vi: Toàn quốc (34 ĐVHC 2 cấp)" : $"Phạm vi: Miền {region}",
            $"Ngày xuất: {DateTime.Now:dd/MM/yyyy HH:mm}",
            "MiniGeo · Danh mục Hành chính 2 cấp VN 2025 (Managed PdfSharpCore)",
            landscape: false,
            useTealAccent: true);

        pdf.AddKpiRow(
        [
            ("ĐVHC Cấp tỉnh", $"{provinces.Count}", $"TP TW: {cityCount}"),
            ("Phường / Xã / Đặc khu", $"{totalWards:N0}", "Đơn vị cơ sở"),
            ("Tỉnh cũ ánh xạ", $"{totalOld}", "Chuẩn hóa trước 2025"),
            ("Vùng phục vụ", $"{regionSummaries.Count}", "Bắc · Trung · Nam")
        ]);

        pdf.AddSectionHeading("1. Tổng hợp theo Vùng phục vụ");
        pdf.AddTable(
            ["Vùng phục vụ", "Số Tỉnh/TP", "Phường/Xã", "Diện tích (km²)", "Dân số ước tính"],
            [1.4, 0.9, 1.0, 1.2, 1.3],
            regionSummaries.Select(rs => (IReadOnlyList<string>)new[]
            {
                $"Miền {rs.Region}",
                rs.Provs.Count.ToString(),
                rs.Provs.Sum(p => p.Wards.Count).ToString("N0"),
                rs.Provs.Sum(p => p.AreaKm2 ?? 0).ToString("N0"),
                rs.Provs.Sum(p => p.Population ?? 0).ToString("N0")
            }).ToList());

        pdf.AddSectionHeading($"2. Danh mục Tỉnh / Thành phố ({provinces.Count} đơn vị)");
        pdf.AddTable(
            ["Mã", "Tỉnh / Thành phố", "Loại", "Vùng", "Trung tâm HC", "Diện tích", "Sáp nhập từ"],
            [0.6, 1.6, 1.2, 0.7, 1.3, 0.9, 1.8],
            provinces.Select(p => (IReadOnlyList<string>)new[]
            {
                p.Code, p.Name, p.Kind, p.Region, p.AdminCenter ?? "—",
                p.AreaKm2?.ToString("N0") ?? "—",
                string.IsNullOrWhiteSpace(p.MergedFrom) ? "Giữ nguyên" : p.MergedFrom
            }).ToList());

        var sampleWards = provinces
            .SelectMany(p => p.Wards.Select(w => (Province: p, Ward: w)))
            .OrderBy(x => x.Province.Code)
            .ThenBy(x => x.Ward.Name)
            .Take(80)
            .ToList();

        if (sampleWards.Count > 0)
        {
            pdf.AddSectionHeading($"3. Danh mục Phường / Xã / Hub Phục vụ ({sampleWards.Count} đơn vị)");
            pdf.AddTable(
                ["Mã ĐV", "Phường / Xã / Đặc khu", "Loại", "Tỉnh / TP", "Quận/Huyện cũ"],
                [0.8, 1.7, 0.9, 1.3, 1.5],
                sampleWards.Select(x => (IReadOnlyList<string>)new[]
                {
                    x.Ward.Code, x.Ward.Name, x.Ward.Kind, x.Province.Name, x.Ward.OldDistrict ?? "—"
                }).ToList());
        }

        return pdf.Finish();
    }

    public async Task<byte[]> ExportLogisticsMatrixExcelAsync()
    {
        var provNames = await db.Provinces.AsNoTracking().ToDictionaryAsync(p => p.Code, p => p.Name);
        var gates = await db.BorderGatePorts.AsNoTracking().OrderBy(g => g.Code).ToListAsync();
        var zones = await db.FreightRateZones.AsNoTracking().OrderBy(z => z.ZoneCode).ToListAsync();
        var matrices = await db.LeadTimeMatrices.AsNoTracking()
            .OrderBy(m => m.OriginProvinceCode).ThenBy(m => m.DestProvinceCode).ThenBy(m => m.ServiceLevel)
            .ToListAsync();

        using var wb = new XLWorkbook();

        var wsG = wb.Worksheets.Add("Cửa khẩu & Cảng");
        WriteHeader(wsG, ["STT", "Mã điểm", "Mã Hải quan", "Tên Cửa khẩu / Cảng / Hub", "Loại hình", "Quốc gia", "Tỉnh/TP", "Thông quan TB (h)", "Trễ tắc biên (h)", "Phí thông quan (đ)", "Trạng thái", "Tuyến dự phòng"],
            [6, 11, 13, 32, 18, 10, 20, 16, 16, 18, 16, 14]);
        for (int i = 0; i < gates.Count; i++)
        {
            var g = gates[i];
            var r = i + 2;
            wsG.Cell(r, 1).Value = i + 1;
            wsG.Cell(r, 2).Value = g.Code;
            wsG.Cell(r, 3).Value = g.CustomsCode;
            wsG.Cell(r, 4).Value = g.Name;
            wsG.Cell(r, 5).Value = g.GateType;
            wsG.Cell(r, 6).Value = g.BorderCountry;
            wsG.Cell(r, 7).Value = provNames.GetValueOrDefault(g.ProvinceCode, g.ProvinceCode);
            wsG.Cell(r, 8).Value = g.AvgClearanceHours;
            wsG.Cell(r, 9).Value = g.CongestionDelayHours;
            wsG.Cell(r, 10).Value = g.ClearanceFeeVnd;
            wsG.Cell(r, 10).Style.NumberFormat.Format = "#,##0";
            wsG.Cell(r, 11).Value = g.OperationalState;
            wsG.Cell(r, 12).Value = g.AlternativeGateCode ?? "—";
        }

        var wsZ = wb.Worksheets.Add("Phân vùng Giá cước");
        WriteHeader(wsZ, ["STT", "Mã Zone", "Tên Vùng cước", "Vùng xuất phát", "Phân hạng đích", "Hệ số DIM", "Cước cơ bản (đ)", "Vượt kg (đ/kg)", "BAF (%)", "Phụ phí ODA (đ)", "COD (%)", "Tối thiểu (đ)", "Hiệu lực"],
            [6, 12, 34, 15, 22, 11, 16, 15, 10, 15, 10, 15, 12]);
        for (int i = 0; i < zones.Count; i++)
        {
            var z = zones[i];
            var r = i + 2;
            wsZ.Cell(r, 1).Value = i + 1;
            wsZ.Cell(r, 2).Value = z.ZoneCode;
            wsZ.Cell(r, 3).Value = z.Name;
            wsZ.Cell(r, 4).Value = z.OriginRegion;
            wsZ.Cell(r, 5).Value = z.DestTier;
            wsZ.Cell(r, 6).Value = z.VolumetricDivisor;
            wsZ.Cell(r, 7).Value = z.BaseRateVnd;
            wsZ.Cell(r, 7).Style.NumberFormat.Format = "#,##0";
            wsZ.Cell(r, 8).Value = z.PerExtraKgVnd;
            wsZ.Cell(r, 8).Style.NumberFormat.Format = "#,##0";
            wsZ.Cell(r, 9).Value = z.FuelSurchargePct;
            wsZ.Cell(r, 10).Value = z.OdaSurchargeVnd;
            wsZ.Cell(r, 10).Style.NumberFormat.Format = "#,##0";
            wsZ.Cell(r, 11).Value = z.CodFeePct;
            wsZ.Cell(r, 12).Value = z.MinFeeVnd;
            wsZ.Cell(r, 12).Style.NumberFormat.Format = "#,##0";
            wsZ.Cell(r, 13).Value = z.IsActive ? "Active" : "Inactive";
        }

        var wsM = wb.Worksheets.Add("Ma trận Lead-Time");
        WriteHeader(wsM, ["STT", "Tỉnh đi", "Tỉnh đến", "Dịch vụ", "Cửa khẩu/Cảng", "Cự ly (km)", "Hệ số đèo", "Cut-Off", "Min (h)", "Max (h)", "Cam kết (ngày)", "Phạt SLA (%)"],
            [6, 20, 20, 12, 14, 12, 11, 10, 10, 10, 14, 13]);
        for (int i = 0; i < matrices.Count; i++)
        {
            var m = matrices[i];
            var r = i + 2;
            wsM.Cell(r, 1).Value = i + 1;
            wsM.Cell(r, 2).Value = $"{m.OriginProvinceCode} — {provNames.GetValueOrDefault(m.OriginProvinceCode, "")}";
            wsM.Cell(r, 3).Value = $"{m.DestProvinceCode} — {provNames.GetValueOrDefault(m.DestProvinceCode, "")}";
            wsM.Cell(r, 4).Value = m.ServiceLevel;
            wsM.Cell(r, 5).Value = m.BorderGateCode ?? "Nội địa";
            wsM.Cell(r, 6).Value = m.RoadDistanceKm;
            wsM.Cell(r, 6).Style.NumberFormat.Format = "#,##0.0";
            wsM.Cell(r, 7).Value = m.TerrainFactor;
            wsM.Cell(r, 8).Value = m.CutOffTime;
            wsM.Cell(r, 9).Value = m.MinHours;
            wsM.Cell(r, 10).Value = m.MaxHours;
            wsM.Cell(r, 11).Value = m.PromisedDays;
            wsM.Cell(r, 12).Value = m.SlaPenaltyPct;
        }

        using var ms = new MemoryStream();
        wb.SaveAs(ms);
        return ms.ToArray();
    }

    public async Task<byte[]> ExportLogisticsMatrixPdfAsync()
    {
        var provNames = await db.Provinces.AsNoTracking().ToDictionaryAsync(p => p.Code, p => p.Name);
        var gates = await db.BorderGatePorts.AsNoTracking().OrderBy(g => g.Code).ToListAsync();
        var zones = await db.FreightRateZones.AsNoTracking().OrderBy(z => z.ZoneCode).ToListAsync();
        var matrices = await db.LeadTimeMatrices.AsNoTracking()
            .OrderBy(m => m.OriginProvinceCode).ThenBy(m => m.DestProvinceCode).ThenBy(m => m.ServiceLevel)
            .Take(50).ToListAsync();

        using var pdf = new LowMemPdfWriter(
            "MINIGEO · HẠ TẦNG LOGISTICS & BIỂU CƯỚC VẬN TẢI 2025",
            "MA TRẬN CỬA KHẨU, PHÂN VÙNG CƯỚC & LEAD-TIME SLA",
            "Chuẩn ĐVHC 2 cấp VN 2025 · Tự động định tuyến dự phòng",
            $"Ngày xuất: {DateTime.Now:dd/MM/yyyy HH:mm}",
            "MiniGeo · Hạ tầng Logistics & Phân vùng Giá cước VN 2025 (Managed PdfSharpCore)",
            landscape: false);

        pdf.AddKpiRow(
        [
            ("Cửa khẩu / Cảng / Hub", $"{gates.Count}", $"Tắc/Chờ: {gates.Count(g => g.OperationalState != "NormalOpen")}"),
            ("Phân vùng Giá cước", $"{zones.Count}", "Hệ số DIM 5000 / 6000"),
            ("Tuyến Lead-Time SLA", $"{matrices.Count}", "Standard · Express · Cold")
        ]);

        pdf.AddSectionHeading("1. Cửa khẩu Biên giới, Cảng biển & Kho Hub");
        pdf.AddTable(
            ["Mã", "Tên Cửa khẩu / Cảng / Hub", "Loại hình", "Tỉnh/TP", "TB / Trễ", "Phí HQ", "Trạng thái"],
            [0.7, 2.0, 1.0, 1.1, 0.9, 0.9, 1.0],
            gates.Select(g => (IReadOnlyList<string>)new[]
            {
                g.Code, g.Name, g.GateType, provNames.GetValueOrDefault(g.ProvinceCode, g.ProvinceCode),
                $"{g.AvgClearanceHours:0.#}h / +{g.CongestionDelayHours:0.#}h", $"{g.ClearanceFeeVnd:N0}", g.OperationalState
            }).ToList());

        pdf.AddSectionHeading("2. Phân vùng Giá cước (Freight Rate Zones)");
        pdf.AddTable(
            ["Mã Zone", "Tên Vùng cước", "DIM", "Cơ bản (đ)", "Vượt kg", "BAF%", "ODA (đ)"],
            [0.8, 2.0, 0.6, 0.9, 0.9, 0.6, 0.9],
            zones.Select(z => (IReadOnlyList<string>)new[]
            {
                z.ZoneCode, z.Name, z.VolumetricDivisor.ToString(), $"{z.BaseRateVnd:N0}",
                $"{z.PerExtraKgVnd:N0}", $"{z.FuelSurchargePct:0.#}%", $"{z.OdaSurchargeVnd:N0}"
            }).ToList());

        pdf.AddSectionHeading("3. Ma trận Lead-Time & Cut-Off SLA");
        pdf.AddTable(
            ["Tỉnh đi", "Tỉnh đến", "Dịch vụ", "Cửa khẩu", "Cự ly", "CutOff", "SLA"],
            [1.2, 1.2, 0.8, 0.8, 0.8, 0.7, 1.0],
            matrices.Select(m => (IReadOnlyList<string>)new[]
            {
                provNames.GetValueOrDefault(m.OriginProvinceCode, m.OriginProvinceCode),
                provNames.GetValueOrDefault(m.DestProvinceCode, m.DestProvinceCode),
                m.ServiceLevel, m.BorderGateCode ?? "Nội địa", $"{m.RoadDistanceKm:N0} km",
                m.CutOffTime, $"{m.MinHours:0.#}-{m.MaxHours:0.#}h ({m.PromisedDays}d)"
            }).ToList());

        return pdf.Finish();
    }

    public byte[] ExportEstimateQuoteExcel(FreightEstimateResult est)
    {
        using var wb = new XLWorkbook();
        var ws = wb.Worksheets.Add("Báo giá Vận tải");

        WriteHeader(ws, ["Hạng mục Báo giá", "Chi tiết / Công thức", "Giá trị"], [30, 44, 24]);
        var rows = new (string Item, string Detail, string Value)[]
        {
            ("Tuyến xuất phát", $"{est.OriginProvinceCode} — {est.OriginProvinceName}", est.BorderGateCode != null ? $"Qua {est.BorderGateName} ({est.BorderGateState})" : "Nội địa trực tiếp"),
            ("Tuyến đích", $"{est.DestProvinceCode} — {est.DestProvinceName}", est.DestWardName ?? "Trung tâm tỉnh"),
            ("Gói dịch vụ & Zone", $"{est.ServiceLevel} · Cut-off {est.CutOffTime}", $"{est.ZoneCode} — {est.ZoneName}"),
            ("Trọng lượng thực / Quy đổi DIM", $"Thực tế {est.ActualWeightKg:0.##} kg | DIM {est.VolumetricKg:0.##} kg (/{est.VolumetricDivisor})", $"{est.ChargeableKg:0.##} kg tính cước"),
            ("Cước cơ bản (BaseFee)", "Nấc kg đầu tiên theo Zone & Dịch vụ", $"{est.BaseFee:N0} đ"),
            ("Cước vượt cân (ExtraKgFee)", "Các kg tiếp theo làm tròn lên", $"{est.ExtraKgFee:N0} đ"),
            ("Phụ phí nhiên liệu (BAF)", "Tỷ lệ phụ phí xăng dầu theo Zone", $"{est.BafSurcharge:N0} đ"),
            ("Phụ phí vùng sâu / Hải đảo (ODA)", "Áp dụng tuyến vùng sâu / đặc khu", $"{est.OdaSurcharge:N0} đ"),
            ("Phí thông quan cửa khẩu / Cảng", est.BorderGateName ?? "Không qua cửa khẩu", $"{est.BorderClearanceFee:N0} đ"),
            ("Phí thu hộ COD", "Tính theo tỷ lệ COD Zone", $"{est.CodFee:N0} đ"),
            ("TỔNG CƯỚC DỰ KIẾN", "Đã bao gồm phụ phí & thông quan", $"{est.TotalFreightVnd:N0} đ"),
            ("Cự ly đường bộ", est.UsedLeadTimeMatrix ? "Theo Ma trận Lead-Time DB" : "Ước tính Haversine + Hệ số", $"{est.RoadDistanceKm:N1} km"),
            ("Thời gian xe chạy + Thông quan", $"Chạy {est.BaseTransitHours:0.#}h + Thông quan {est.BorderClearanceHours:0.#}h", $"{est.BaseTransitHours + est.BorderClearanceHours:0.#} giờ"),
            ("Trễ tắc biên / Kiểm dịch", est.BorderGateState ?? "NormalOpen", $"+{est.CongestionDelayHours:0.#} giờ"),
            ("LEAD-TIME THỰC TẾ & SLA", "Tổng giờ vận chuyển & cam kết giao", $"{est.EffectiveLeadTimeHours:0.#} giờ (D+{est.PromisedDeliveryDays} ngày)")
        };

        for (int i = 0; i < rows.Length; i++)
        {
            var r = i + 2;
            ws.Cell(r, 1).Value = rows[i].Item;
            ws.Cell(r, 2).Value = rows[i].Detail;
            ws.Cell(r, 3).Value = rows[i].Value;
            if (rows[i].Item.StartsWith("TỔNG") || rows[i].Item.StartsWith("LEAD-TIME"))
            {
                ws.Range(r, 1, r, 3).Style.Font.Bold = true;
                ws.Range(r, 1, r, 3).Style.Fill.BackgroundColor = XLColor.FromHtml("#F0F9FF");
            }
        }

        if (est.AlternativeRoute != null)
        {
            var r = rows.Length + 3;
            ws.Cell(r, 1).Value = "Gợi ý Auto-Reroute";
            ws.Cell(r, 2).Value = $"Chuyển qua {est.AlternativeRoute.AlternativeGateCode} — {est.AlternativeRoute.AlternativeGateName}";
            ws.Cell(r, 3).Value = $"{est.AlternativeRoute.AlternativeEffectiveHours:0.#} giờ (tiết kiệm {est.AlternativeRoute.EstimatedHoursSaved:0.#}h)";
            ws.Range(r, 1, r, 3).Style.Font.Bold = true;
            ws.Range(r, 1, r, 3).Style.Fill.BackgroundColor = XLColor.FromHtml("#FFFBEB");
        }

        using var ms = new MemoryStream();
        wb.SaveAs(ms);
        return ms.ToArray();
    }

    public byte[] ExportEstimateQuotePdf(FreightEstimateResult est)
    {
        using var pdf = new LowMemPdfWriter(
            "MINIGEO · BÁO GIÁ CƯỚC & LEAD-TIME LOGISTICS 2025",
            "PHIẾU DỰ TOÁN CHI PHÍ VẬN CHUYỂN & CAM KẾT SLA",
            $"Zone: {est.ZoneCode} · Dịch vụ: {est.ServiceLevel}",
            $"Ngày lập: {DateTime.Now:dd/MM/yyyy HH:mm}",
            "MiniGeo · Báo giá tự động từ DB Biểu cước & Lead-Time VN 2025 (Managed PdfSharpCore)",
            landscape: false);

        pdf.AddKpiRow(
        [
            ("Tổng cước dự kiến", $"{est.TotalFreightVnd:N0} đ", $"{est.ZoneCode} ({est.ServiceLevel})"),
            ("Trọng lượng tính cước", $"{est.ChargeableKg:0.##} kg", $"Thực {est.ActualWeightKg:0.##} / DIM {est.VolumetricKg:0.##}"),
            ("Lead-Time thực tế", $"{est.EffectiveLeadTimeHours:0.#} giờ", $"Cự ly {est.RoadDistanceKm:N0} km"),
            ("Cam kết giao", $"D+{est.PromisedDeliveryDays} ngày", $"Cut-Off {est.CutOffTime}")
        ]);

        pdf.AddSectionHeading("1. Thông tin Hành trình & Cửa khẩu");
        pdf.AddKeyValueGrid(
        [
            ("Điểm xuất phát", $"{est.OriginProvinceCode} — {est.OriginProvinceName}"),
            ("Điểm đích", $"{est.DestProvinceCode} — {est.DestProvinceName}" + (est.DestWardName != null ? $" ({est.DestWardName})" : "")),
            ("Cửa khẩu / Cảng / Hub", est.BorderGateCode != null ? $"{est.BorderGateCode} — {est.BorderGateName} [{est.BorderGateState}]" : "Vận chuyển nội địa trực tiếp"),
            ("Phân vùng giá cước", $"{est.ZoneCode} — {est.ZoneName} (DIM /{est.VolumetricDivisor})")
        ]);

        pdf.AddSectionHeading("2. Chi tiết Bóc tách Cước phí (VNĐ)");
        var rows = new List<IReadOnlyList<string>>
        {
            new[] { "Cước cơ bản (BaseFee)", "Nấc đầu theo Zone & Dịch vụ", $"{est.BaseFee:N0} đ" },
            new[] { "Cước vượt cân (ExtraKgFee)", $"Trọng lượng tính cước {est.ChargeableKg:0.##} kg", $"{est.ExtraKgFee:N0} đ" },
            new[] { "Phụ phí nhiên liệu (BAF)", "Phụ phí xăng dầu đường bộ/biển", $"{est.BafSurcharge:N0} đ" },
            new[] { "Phụ phí vùng sâu / Hải đảo (ODA)", "Áp dụng tuyến vùng xa / đặc khu", $"{est.OdaSurcharge:N0} đ" },
            new[] { "Phí thông quan cửa khẩu / Cảng", est.BorderGateName ?? "Không áp dụng", $"{est.BorderClearanceFee:N0} đ" },
            new[] { "Phí thu hộ COD", "Tính theo tỷ lệ COD Zone", $"{est.CodFee:N0} đ" },
            new[] { "TỔNG CƯỚC DỰ KIẾN", $"Cam kết giao D+{est.PromisedDeliveryDays} ngày ({est.EffectiveLeadTimeHours:0.#}h)", $"{est.TotalFreightVnd:N0} đ" }
        };
        pdf.AddTable(["Khoản mục", "Diễn giải", "Thành tiền (VNĐ)"], [1.8, 2.2, 1.2], rows);

        if (est.Warnings.Count > 0)
        {
            pdf.AddSectionHeading("3. Cảnh báo Vận hành & Tuyến dự phòng");
            pdf.AddWarningBoxes(est.Warnings);
        }

        return pdf.Finish();
    }

    public async Task<byte[]> ExportDealersExcelAsync(string? provinceCode = null, string? tier = null)
    {
        var list = (await db.DealerLocations.AsNoTracking().OrderBy(d => d.Code).ToListAsync())
            .Where(d =>
                (string.IsNullOrWhiteSpace(provinceCode) || d.ProvinceCode.Equals(provinceCode.Trim(), StringComparison.OrdinalIgnoreCase)) &&
                (string.IsNullOrWhiteSpace(tier) || d.DealerTier.Equals(tier.Trim(), StringComparison.OrdinalIgnoreCase)))
            .ToList();

        var inquiries = await db.DealerInquiryLogs.AsNoTracking().OrderByDescending(i => i.Id).Take(200).ToListAsync();

        using var wb = new XLWorkbook();
        var wsD = wb.Worksheets.Add("DaiLy_3S_ToanQuoc");
        WriteHeader(wsD,
            ["STT", "Mã ĐL", "Tên Đại lý", "Hạng", "Hãng", "Tỉnh/TP", "Địa chỉ", "Lat", "Lng", "Bán kính (km)", "Dịch vụ", "Giờ mở cửa", "Hotline"],
            [6, 12, 34, 12, 12, 18, 38, 11, 11, 13, 28, 16, 15]);
        for (int i = 0; i < list.Count; i++)
        {
            var d = list[i];
            var r = i + 2;
            wsD.Cell(r, 1).Value = i + 1;
            wsD.Cell(r, 2).Value = d.Code;
            wsD.Cell(r, 3).Value = d.Name;
            wsD.Cell(r, 4).Value = d.DealerTier;
            wsD.Cell(r, 5).Value = d.Brand;
            wsD.Cell(r, 6).Value = $"{d.ProvinceCode} — {d.ProvinceName}";
            wsD.Cell(r, 7).Value = d.Address;
            wsD.Cell(r, 8).Value = d.Latitude;
            wsD.Cell(r, 9).Value = d.Longitude;
            wsD.Cell(r, 10).Value = d.GeoFenceRadiusKm;
            wsD.Cell(r, 11).Value = d.Services;
            wsD.Cell(r, 12).Value = d.OperatingHours;
            wsD.Cell(r, 13).Value = d.Hotline;
        }

        var wsI = wb.Worksheets.Add("YeuCau_KhachHang");
        WriteHeader(wsI, ["STT", "Mã YC", "Mã ĐL", "Khách hàng", "SĐT", "Dòng xe", "Dịch vụ", "Khoảng cách (km)", "Trạng thái"],
            [6, 18, 12, 24, 15, 26, 14, 16, 14]);
        for (int i = 0; i < inquiries.Count; i++)
        {
            var q = inquiries[i];
            var r = i + 2;
            wsI.Cell(r, 1).Value = i + 1;
            wsI.Cell(r, 2).Value = q.RequestCode;
            wsI.Cell(r, 3).Value = q.DealerCode;
            wsI.Cell(r, 4).Value = q.CustomerName;
            wsI.Cell(r, 5).Value = q.CustomerPhone;
            wsI.Cell(r, 6).Value = q.ProductOrVehicle;
            wsI.Cell(r, 7).Value = q.ServiceType;
            wsI.Cell(r, 8).Value = q.DistanceKm;
            wsI.Cell(r, 9).Value = q.Status;
        }

        using var ms = new MemoryStream();
        wb.SaveAs(ms);
        return ms.ToArray();
    }

    public async Task<byte[]> ExportDealersPdfAsync(string? provinceCode = null, string? tier = null)
    {
        var list = (await db.DealerLocations.AsNoTracking().OrderBy(d => d.Code).ToListAsync())
            .Where(d =>
                (string.IsNullOrWhiteSpace(provinceCode) || d.ProvinceCode.Equals(provinceCode.Trim(), StringComparison.OrdinalIgnoreCase)) &&
                (string.IsNullOrWhiteSpace(tier) || d.DealerTier.Equals(tier.Trim(), StringComparison.OrdinalIgnoreCase)))
            .ToList();

        using var pdf = new LowMemPdfWriter(
            "MINIGEO DEALER LOCATOR · MẠNG LƯỚI ĐẠI LÝ & GEO-FENCING TOÀN QUỐC",
            "DANH BẠ ĐẠI LÝ 3S / 1S / TRẠM DỊCH VỤ & TỌA ĐỘ HAVERSINE",
            $"Tổng đại lý: {list.Count} · 3S: {list.Count(d => d.DealerTier == "3S")} · 1S/Service: {list.Count(d => d.DealerTier != "3S")}",
            $"Ngày xuất: {DateTime.Now:dd/MM/yyyy HH:mm}",
            "MiniGeo Dealer Locator & Geo-Fencing Hub · Managed PdfSharpCore",
            landscape: true);

        pdf.AddKpiRow(
        [
            ("Tổng Đại lý toàn quốc", list.Count.ToString(), "Bắc · Trung · Nam"),
            ("Chuẩn Hyundai 3S", list.Count(d => d.DealerTier == "3S").ToString(), "Sales · Service · SpareParts"),
            ("1S & Service Center", list.Count(d => d.DealerTier != "3S").ToString(), "Showroom & Bảo hành"),
            ("Bán kính Geo-Fence TB", $"{(list.Count > 0 ? list.Average(d => d.GeoFenceRadiusKm) : 0):0.#} km", "Phủ 63→34 Tỉnh/TP")
        ]);

        pdf.AddSectionHeading($"DANH SÁCH ĐẠI LÝ ({list.Count} ĐIỂM)");
        pdf.AddTable(
            ["Mã ĐL", "Tên Đại lý", "Hạng", "Tỉnh/TP", "Địa chỉ", "Tọa độ GPS", "GeoFence", "Hotline"],
            [1.0, 2.0, 0.7, 1.1, 2.3, 1.3, 0.8, 1.1],
            list.Select(d => (IReadOnlyList<string>)new[]
            {
                d.Code, d.Name, d.DealerTier, d.ProvinceName, d.Address,
                $"{d.Latitude:0.###}, {d.Longitude:0.###}", $"{d.GeoFenceRadiusKm:0.#} km", d.Hotline
            }).ToList(),
            "Chưa có đại lý nào.");

        return pdf.Finish();
    }

    private static void WriteHeader(IXLWorksheet ws, string[] headers, double[] widths)
    {
        for (int i = 0; i < headers.Length; i++)
        {
            var cell = ws.Cell(1, i + 1);
            cell.Value = headers[i];
            cell.Style.Fill.BackgroundColor = XLColor.FromHtml(TealHex);
            cell.Style.Font.FontColor = XLColor.White;
            cell.Style.Font.Bold = true;
            cell.Style.Alignment.Vertical = XLAlignmentVerticalValues.Center;
            ws.Column(i + 1).Width = widths[i];
        }
        ws.Row(1).Height = 24;
        ws.SheetView.FreezeRows(1);
    }

    public byte[] ExportTableExcel(GeoExportTableRequest req)
    {
        var title = string.IsNullOrWhiteSpace(req.Title) ? "Báo cáo Dữ liệu MiniGeo" : req.Title.Trim();
        var cols = (req.Columns ?? []).Select(c => new VinaExcelColumn(c, VinaExcelFormat.Text)).ToList();
        if (cols.Count == 0) cols.Add(new VinaExcelColumn("Dữ liệu", VinaExcelFormat.Text));
        var rows = (req.Rows ?? []).Select(r => (IReadOnlyList<object?>)r.Select(ExtractJsonCell).ToList()).ToList();
        return VinaExcelWriter.GenerateSingleSheet(
            string.IsNullOrWhiteSpace(req.SheetName) ? "MiniGeo" : req.SheetName.Trim(),
            cols,
            rows,
            title,
            $"MiniGeo · Xuất ngày {DateTime.UtcNow.AddHours(7):dd/MM/yyyy HH:mm}");
    }

    public byte[] ExportTablePdf(GeoExportTableRequest req)
    {
        var title = string.IsNullOrWhiteSpace(req.Title) ? "BÁO CÁO DỮ LIỆU MINIGEO" : req.Title.Trim();
        var rawCols = req.Columns is { Count: > 0 } ? req.Columns : ["Dữ liệu"];
        var cols = rawCols.Select(c => new VinaPdfColumn(c, 1.0)).ToList();
        var rows = (req.Rows ?? []).Select(r => (IReadOnlyList<string>)r.Select(el => ExtractJsonCell(el)?.ToString() ?? string.Empty).ToList()).ToList();
        return VinaPdfWriter.Generate(new VinaPdfDocumentRequest
        {
            Title = title,
            Subtitle = $"Dữ liệu trực tiếp theo màn hình · Tổng {rows.Count} dòng",
            SystemName = "MiniGeo · Địa giới 2025 & Logistics VN",
            Landscape = cols.Count > 5,
            Columns = cols,
            Rows = rows
        });
    }

    private static object? ExtractJsonCell(JsonElement el) => el.ValueKind switch
    {
        JsonValueKind.Null or JsonValueKind.Undefined => "",
        JsonValueKind.String => el.GetString() ?? "",
        JsonValueKind.Number => el.TryGetInt64(out var lv) ? lv : el.TryGetDouble(out var dv) ? dv : el.ToString(),
        JsonValueKind.True => "Có",
        JsonValueKind.False => "Không",
        _ => el.ToString()
    };
}
