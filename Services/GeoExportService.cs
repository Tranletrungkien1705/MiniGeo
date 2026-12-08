using ClosedXML.Excel;
using Microsoft.EntityFrameworkCore;
using MiniGeo.Data;
using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;

namespace MiniGeo.Services;

public interface IGeoExportService
{
    Task<byte[]> ExportExcelAsync(string? region = null);
    Task<byte[]> ExportPdfAsync(string? region = null);
    Task<byte[]> ExportLogisticsMatrixExcelAsync();
    Task<byte[]> ExportLogisticsMatrixPdfAsync();
    byte[] ExportEstimateQuoteExcel(FreightEstimateResult est);
    byte[] ExportEstimateQuotePdf(FreightEstimateResult est);
}

public sealed class GeoExportService(AppDbContext db) : IGeoExportService
{
    private static readonly string PdfFont = OperatingSystem.IsLinux() ? "DejaVu Sans" : "Arial";
    private const string TealHex = "#0F766E";
    private const string BrandHex = "#0369A1";

    static GeoExportService()
    {
        QuestPDF.Settings.License = LicenseType.Community;
    }

    public async Task<byte[]> ExportExcelAsync(string? region = null)
    {
        var provQuery = db.Provinces.AsNoTracking()
            .Include(p => p.Wards)
            .Include(p => p.OldUnits)
            .AsQueryable();
        if (!string.IsNullOrWhiteSpace(region))
            provQuery = provQuery.Where(p => p.Region == region);

        var provinces = await provQuery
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

        // 1. Tỉnh / Thành phố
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

        // 2. Phường / Xã / Đặc khu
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

        // 3. Vùng phục vụ & Ánh xạ Tỉnh cũ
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
            .OrderBy(p => p.Region)
            .ThenBy(p => p.Kind == "Tỉnh")
            .ThenBy(p => p.Name)
            .ToListAsync();

        var totalWards = provinces.Sum(p => p.Wards.Count);
        var totalOld = provinces.Sum(p => p.OldUnits.Count);
        var cityCount = provinces.Count(p => p.Kind.Contains("Thành phố"));

        var regionSummaries = new[] { "Bắc", "Trung", "Nam" }
            .Select(reg => new
            {
                Region = reg,
                Provs = provinces.Where(p => p.Region == reg).ToList()
            })
            .Where(x => x.Provs.Count > 0)
            .ToList();

        var doc = Document.Create(container =>
        {
            container.Page(page =>
            {
                page.Size(PageSizes.A4);
                page.Margin(24);
                page.DefaultTextStyle(x => x.FontFamily(PdfFont).FontSize(8.8f).FontColor("#0F172A"));

                page.Header().Column(col =>
                {
                    col.Item().Row(row =>
                    {
                        row.RelativeItem().Column(c =>
                        {
                            c.Item().Text("MINIGEO · DANH MỤC ĐỊA GIỚI HÀNH CHÍNH VIỆT NAM 2025").Bold().FontSize(9.5f).FontColor(TealHex);
                            c.Item().Text("BÁO CÁO ĐỊA GIỚI HÀNH CHÍNH & VÙNG PHỤC VỤ").Bold().FontSize(14.5f);
                        });
                        row.ConstantItem(150).AlignRight().Column(c =>
                        {
                            c.Item().Text($"Ngày xuất: {DateTime.Now:dd/MM/yyyy HH:mm}").FontSize(8).FontColor(Colors.Grey.Darken1);
                            c.Item().Text(string.IsNullOrWhiteSpace(region) ? "Phạm vi: Toàn quốc" : $"Phạm vi: Miền {region}").FontSize(8).FontColor(Colors.Grey.Darken1);
                        });
                    });
                    col.Item().PaddingTop(6).LineHorizontal(1.5f).LineColor(TealHex);
                });

                page.Content().PaddingVertical(10).Column(col =>
                {
                    col.Spacing(12);

                    col.Item().Row(row =>
                    {
                        row.Spacing(8);
                        KpiBox(row.RelativeItem(), "ĐVHC Cấp tỉnh", $"{provinces.Count}", $"TP TW: {cityCount}");
                        KpiBox(row.RelativeItem(), "Phường / Xã / Đặc khu", $"{totalWards:N0}", "Đơn vị cơ sở");
                        KpiBox(row.RelativeItem(), "Tỉnh cũ ánh xạ", $"{totalOld}", "Chuẩn hóa trước 2025");
                        KpiBox(row.RelativeItem(), "Vùng phục vụ", $"{regionSummaries.Count}", "Bắc · Trung · Nam");
                    });

                    col.Item().Text("1. Tổng hợp theo Vùng phục vụ").Bold().FontSize(10.5f).FontColor(TealHex);
                    col.Item().Table(table =>
                    {
                        table.ColumnsDefinition(c =>
                        {
                            c.RelativeColumn(1.2f);
                            c.ConstantColumn(70);
                            c.ConstantColumn(80);
                            c.ConstantColumn(95);
                            c.ConstantColumn(95);
                        });
                        table.Header(h =>
                        {
                            PdfHeaderCell(h, "Vùng phục vụ");
                            PdfHeaderCell(h, "Số Tỉnh/TP", true);
                            PdfHeaderCell(h, "Phường/Xã", true);
                            PdfHeaderCell(h, "Diện tích (km²)", true);
                            PdfHeaderCell(h, "Dân số ước tính", true);
                        });
                        for (int i = 0; i < regionSummaries.Count; i++)
                        {
                            var rs = regionSummaries[i];
                            var bg = i % 2 == 1 ? "#F8FAFC" : "#FFFFFF";
                            PdfBodyCell(table, $"Miền {rs.Region}", bg, false, true);
                            PdfBodyCell(table, rs.Provs.Count.ToString(), bg, true);
                            PdfBodyCell(table, rs.Provs.Sum(p => p.Wards.Count).ToString("N0"), bg, true);
                            PdfBodyCell(table, rs.Provs.Sum(p => p.AreaKm2 ?? 0).ToString("N0"), bg, true);
                            PdfBodyCell(table, rs.Provs.Sum(p => p.Population ?? 0).ToString("N0"), bg, true);
                        }
                    });

                    col.Item().Text($"2. Danh mục Tỉnh / Thành phố ({provinces.Count} đơn vị)").Bold().FontSize(10.5f).FontColor(TealHex);
                    col.Item().Table(table =>
                    {
                        table.ColumnsDefinition(c =>
                        {
                            c.ConstantColumn(36);
                            c.RelativeColumn(1.5f);
                            c.RelativeColumn(1.2f);
                            c.ConstantColumn(44);
                            c.RelativeColumn(1.2f);
                            c.ConstantColumn(62);
                            c.RelativeColumn(1.8f);
                        });
                        table.Header(h =>
                        {
                            PdfHeaderCell(h, "Mã");
                            PdfHeaderCell(h, "Tỉnh / Thành phố");
                            PdfHeaderCell(h, "Loại");
                            PdfHeaderCell(h, "Vùng");
                            PdfHeaderCell(h, "Trung tâm HC");
                            PdfHeaderCell(h, "Diện tích", true);
                            PdfHeaderCell(h, "Sáp nhập từ");
                        });
                        for (int i = 0; i < provinces.Count; i++)
                        {
                            var p = provinces[i];
                            var bg = i % 2 == 1 ? "#F8FAFC" : "#FFFFFF";
                            PdfBodyCell(table, p.Code, bg);
                            PdfBodyCell(table, p.Name, bg, false, true);
                            PdfBodyCell(table, p.Kind, bg);
                            PdfBodyCell(table, p.Region, bg);
                            PdfBodyCell(table, p.AdminCenter ?? "—", bg);
                            PdfBodyCell(table, p.AreaKm2?.ToString("N0") ?? "—", bg, true);
                            PdfBodyCell(table, string.IsNullOrWhiteSpace(p.MergedFrom) ? "Giữ nguyên" : p.MergedFrom, bg);
                        }
                    });

                    var sampleWards = provinces
                        .SelectMany(p => p.Wards.Select(w => (Province: p, Ward: w)))
                        .OrderBy(x => x.Province.Code)
                        .ThenBy(x => x.Ward.Name)
                        .Take(100)
                        .ToList();

                    if (sampleWards.Count > 0)
                    {
                        col.Item().Text($"3. Danh mục Phường / Xã / Hub Phục vụ ({sampleWards.Count} đơn vị)").Bold().FontSize(10.5f).FontColor(TealHex);
                        col.Item().Table(table =>
                        {
                            table.ColumnsDefinition(c =>
                            {
                                c.ConstantColumn(52);
                                c.RelativeColumn(1.6f);
                                c.ConstantColumn(60);
                                c.RelativeColumn(1.3f);
                                c.RelativeColumn(1.5f);
                            });
                            table.Header(h =>
                            {
                                PdfHeaderCell(h, "Mã ĐV");
                                PdfHeaderCell(h, "Phường / Xã / Đặc khu");
                                PdfHeaderCell(h, "Loại");
                                PdfHeaderCell(h, "Tỉnh / TP");
                                PdfHeaderCell(h, "Quận/Huyện cũ");
                            });
                            for (int i = 0; i < sampleWards.Count; i++)
                            {
                                var (p, w) = sampleWards[i];
                                var bg = i % 2 == 1 ? "#F8FAFC" : "#FFFFFF";
                                PdfBodyCell(table, w.Code, bg);
                                PdfBodyCell(table, w.Name, bg);
                                PdfBodyCell(table, w.Kind, bg);
                                PdfBodyCell(table, p.Name, bg);
                                PdfBodyCell(table, w.OldDistrict ?? "—", bg);
                            }
                        });
                    }
                });

                page.Footer().Row(row =>
                {
                    row.RelativeItem().Text("MiniGeo · Danh mục Hành chính 2 cấp VN 2025").FontSize(8).FontColor(Colors.Grey.Darken1);
                    row.RelativeItem().AlignRight().Text(x =>
                    {
                        x.Span("Trang ").FontSize(8);
                        x.CurrentPageNumber().FontSize(8);
                        x.Span(" / ").FontSize(8);
                        x.TotalPages().FontSize(8);
                    });
                });
            });
        });

        return doc.GeneratePdf();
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

        var doc = Document.Create(container =>
        {
            container.Page(page =>
            {
                page.Size(PageSizes.A4);
                page.Margin(22);
                page.DefaultTextStyle(x => x.FontFamily(PdfFont).FontSize(8.4f).FontColor("#0F172A"));

                page.Header().Column(col =>
                {
                    col.Item().Row(row =>
                    {
                        row.RelativeItem().Column(c =>
                        {
                            c.Item().Text("MINIGEO · HẠ TẦNG LOGISTICS & BIỂU CƯỚC VẬN TẢI 2025").Bold().FontSize(9.5f).FontColor(BrandHex);
                            c.Item().Text("MA TRẬN CỬA KHẨU, PHÂN VÙNG CƯỚC & LEAD-TIME SLA").Bold().FontSize(14f);
                        });
                        row.ConstantItem(150).AlignRight().Column(c =>
                        {
                            c.Item().Text($"Ngày xuất: {DateTime.Now:dd/MM/yyyy HH:mm}").FontSize(8).FontColor(Colors.Grey.Darken1);
                            c.Item().Text("Chuẩn ĐVHC 2 cấp VN 2025").FontSize(8).FontColor(Colors.Grey.Darken1);
                        });
                    });
                    col.Item().PaddingTop(6).LineHorizontal(1.5f).LineColor(BrandHex);
                });

                page.Content().PaddingVertical(10).Column(col =>
                {
                    col.Spacing(10);

                    col.Item().Row(row =>
                    {
                        row.Spacing(8);
                        KpiBox(row.RelativeItem(), "Cửa khẩu / Cảng / Hub", $"{gates.Count}", $"Tắc/Chờ: {gates.Count(g => g.OperationalState != "NormalOpen")}");
                        KpiBox(row.RelativeItem(), "Phân vùng Giá cước", $"{zones.Count}", "Hệ số DIM 5000 / 6000");
                        KpiBox(row.RelativeItem(), "Tuyến Lead-Time SLA", $"{matrices.Count}", "Standard · Express · Cold");
                    });

                    col.Item().Text("1. Cửa khẩu Biên giới, Cảng biển & Kho Hub").Bold().FontSize(10.2f).FontColor(BrandHex);
                    col.Item().Table(table =>
                    {
                        table.ColumnsDefinition(c =>
                        {
                            c.ConstantColumn(48);
                            c.RelativeColumn(1.8f);
                            c.ConstantColumn(72);
                            c.RelativeColumn(1.0f);
                            c.ConstantColumn(55);
                            c.ConstantColumn(62);
                            c.ConstantColumn(68);
                        });
                        table.Header(h =>
                        {
                            PdfHeaderCell(h, "Mã");
                            PdfHeaderCell(h, "Tên Cửa khẩu / Cảng / Hub");
                            PdfHeaderCell(h, "Loại hình");
                            PdfHeaderCell(h, "Tỉnh/TP");
                            PdfHeaderCell(h, "TB / Trễ", true);
                            PdfHeaderCell(h, "Phí HQ", true);
                            PdfHeaderCell(h, "Trạng thái");
                        });
                        for (int i = 0; i < gates.Count; i++)
                        {
                            var g = gates[i];
                            var bg = i % 2 == 1 ? "#F8FAFC" : "#FFFFFF";
                            PdfBodyCell(table, g.Code, bg, false, true);
                            PdfBodyCell(table, g.Name, bg);
                            PdfBodyCell(table, g.GateType, bg);
                            PdfBodyCell(table, provNames.GetValueOrDefault(g.ProvinceCode, g.ProvinceCode), bg);
                            PdfBodyCell(table, $"{g.AvgClearanceHours:0.#}h / +{g.CongestionDelayHours:0.#}h", bg, true);
                            PdfBodyCell(table, $"{g.ClearanceFeeVnd:N0}", bg, true);
                            PdfBodyCell(table, g.OperationalState, bg);
                        }
                    });

                    col.Item().Text("2. Phân vùng Giá cước (Freight Rate Zones)").Bold().FontSize(10.2f).FontColor(BrandHex);
                    col.Item().Table(table =>
                    {
                        table.ColumnsDefinition(c =>
                        {
                            c.ConstantColumn(54);
                            c.RelativeColumn(1.8f);
                            c.ConstantColumn(38);
                            c.ConstantColumn(62);
                            c.ConstantColumn(56);
                            c.ConstantColumn(38);
                            c.ConstantColumn(54);
                        });
                        table.Header(h =>
                        {
                            PdfHeaderCell(h, "Mã Zone");
                            PdfHeaderCell(h, "Tên Vùng cước");
                            PdfHeaderCell(h, "DIM", true);
                            PdfHeaderCell(h, "Cơ bản (đ)", true);
                            PdfHeaderCell(h, "Vượt kg", true);
                            PdfHeaderCell(h, "BAF%", true);
                            PdfHeaderCell(h, "ODA (đ)", true);
                        });
                        for (int i = 0; i < zones.Count; i++)
                        {
                            var z = zones[i];
                            var bg = i % 2 == 1 ? "#F8FAFC" : "#FFFFFF";
                            PdfBodyCell(table, z.ZoneCode, bg, false, true);
                            PdfBodyCell(table, z.Name, bg);
                            PdfBodyCell(table, z.VolumetricDivisor.ToString(), bg, true);
                            PdfBodyCell(table, $"{z.BaseRateVnd:N0}", bg, true);
                            PdfBodyCell(table, $"{z.PerExtraKgVnd:N0}", bg, true);
                            PdfBodyCell(table, $"{z.FuelSurchargePct:0.#}%", bg, true);
                            PdfBodyCell(table, $"{z.OdaSurchargeVnd:N0}", bg, true);
                        }
                    });

                    col.Item().Text("3. Ma trận Lead-Time & Cut-Off SLA").Bold().FontSize(10.2f).FontColor(BrandHex);
                    col.Item().Table(table =>
                    {
                        table.ColumnsDefinition(c =>
                        {
                            c.RelativeColumn(1.2f);
                            c.RelativeColumn(1.2f);
                            c.ConstantColumn(52);
                            c.ConstantColumn(48);
                            c.ConstantColumn(52);
                            c.ConstantColumn(44);
                            c.ConstantColumn(60);
                        });
                        table.Header(h =>
                        {
                            PdfHeaderCell(h, "Tỉnh đi");
                            PdfHeaderCell(h, "Tỉnh đến");
                            PdfHeaderCell(h, "Dịch vụ");
                            PdfHeaderCell(h, "Cửa khẩu");
                            PdfHeaderCell(h, "Cự ly", true);
                            PdfHeaderCell(h, "CutOff");
                            PdfHeaderCell(h, "SLA", true);
                        });
                        for (int i = 0; i < matrices.Count; i++)
                        {
                            var m = matrices[i];
                            var bg = i % 2 == 1 ? "#F8FAFC" : "#FFFFFF";
                            PdfBodyCell(table, provNames.GetValueOrDefault(m.OriginProvinceCode, m.OriginProvinceCode), bg);
                            PdfBodyCell(table, provNames.GetValueOrDefault(m.DestProvinceCode, m.DestProvinceCode), bg);
                            PdfBodyCell(table, m.ServiceLevel, bg);
                            PdfBodyCell(table, m.BorderGateCode ?? "Nội địa", bg);
                            PdfBodyCell(table, $"{m.RoadDistanceKm:N0} km", bg, true);
                            PdfBodyCell(table, m.CutOffTime, bg);
                            PdfBodyCell(table, $"{m.MinHours:0.#}-{m.MaxHours:0.#}h ({m.PromisedDays}d)", bg, true);
                        }
                    });
                });

                page.Footer().Row(row =>
                {
                    row.RelativeItem().Text("MiniGeo · Hạ tầng Logistics & Phân vùng Giá cước VN 2025").FontSize(8).FontColor(Colors.Grey.Darken1);
                    row.RelativeItem().AlignRight().Text(x =>
                    {
                        x.Span("Trang ").FontSize(8);
                        x.CurrentPageNumber().FontSize(8);
                        x.Span(" / ").FontSize(8);
                        x.TotalPages().FontSize(8);
                    });
                });
            });
        });

        return doc.GeneratePdf();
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
        var doc = Document.Create(container =>
        {
            container.Page(page =>
            {
                page.Size(PageSizes.A4);
                page.Margin(24);
                page.DefaultTextStyle(x => x.FontFamily(PdfFont).FontSize(9f).FontColor("#0F172A"));

                page.Header().Column(col =>
                {
                    col.Item().Row(row =>
                    {
                        row.RelativeItem().Column(c =>
                        {
                            c.Item().Text("MINIGEO · BÁO GIÁ CƯỚC & LEAD-TIME LOGISTICS 2025").Bold().FontSize(9.5f).FontColor(BrandHex);
                            c.Item().Text("PHIẾU DỰ TOÁN CHI PHÍ VẬN CHUYỂN & CAM KẾT SLA").Bold().FontSize(14f);
                        });
                        row.ConstantItem(155).AlignRight().Column(c =>
                        {
                            c.Item().Text($"Ngày lập: {DateTime.Now:dd/MM/yyyy HH:mm}").FontSize(8).FontColor(Colors.Grey.Darken1);
                            c.Item().Text($"Zone: {est.ZoneCode} · {est.ServiceLevel}").FontSize(8).FontColor(Colors.Grey.Darken1);
                        });
                    });
                    col.Item().PaddingTop(6).LineHorizontal(1.5f).LineColor(BrandHex);
                });

                page.Content().PaddingVertical(12).Column(col =>
                {
                    col.Spacing(12);

                    col.Item().Row(row =>
                    {
                        row.Spacing(8);
                        KpiBox(row.RelativeItem(), "Tổng cước dự kiến", $"{est.TotalFreightVnd:N0} đ", $"{est.ZoneCode} ({est.ServiceLevel})");
                        KpiBox(row.RelativeItem(), "Trọng lượng tính cước", $"{est.ChargeableKg:0.##} kg", $"Thực {est.ActualWeightKg:0.##} / DIM {est.VolumetricKg:0.##}");
                        KpiBox(row.RelativeItem(), "Lead-Time thực tế", $"{est.EffectiveLeadTimeHours:0.#} giờ", $"Cự ly {est.RoadDistanceKm:N0} km");
                        KpiBox(row.RelativeItem(), "Cam kết giao", $"D+{est.PromisedDeliveryDays} ngày", $"Cut-Off {est.CutOffTime}");
                    });

                    col.Item().Text("1. Thông tin Hành trình & Cửa khẩu").Bold().FontSize(10.5f).FontColor(BrandHex);
                    col.Item().Table(table =>
                    {
                        table.ColumnsDefinition(c =>
                        {
                            c.RelativeColumn(1.2f);
                            c.RelativeColumn(2.4f);
                        });
                        PdfBodyCell(table, "Điểm xuất phát", "#F8FAFC", false, true);
                        PdfBodyCell(table, $"{est.OriginProvinceCode} — {est.OriginProvinceName}", "#FFFFFF");
                        PdfBodyCell(table, "Điểm đích", "#F8FAFC", false, true);
                        PdfBodyCell(table, $"{est.DestProvinceCode} — {est.DestProvinceName}" + (est.DestWardName != null ? $" ({est.DestWardName})" : ""), "#FFFFFF");
                        PdfBodyCell(table, "Cửa khẩu / Cảng / Hub", "#F8FAFC", false, true);
                        PdfBodyCell(table, est.BorderGateCode != null ? $"{est.BorderGateCode} — {est.BorderGateName} [{est.BorderGateState}]" : "Vận chuyển nội địa trực tiếp", "#FFFFFF");
                        PdfBodyCell(table, "Phân vùng giá cước", "#F8FAFC", false, true);
                        PdfBodyCell(table, $"{est.ZoneCode} — {est.ZoneName} (DIM /{est.VolumetricDivisor})", "#FFFFFF");
                    });

                    col.Item().Text("2. Chi tiết Bóc tách Cước phí (VNĐ)").Bold().FontSize(10.5f).FontColor(BrandHex);
                    col.Item().Table(table =>
                    {
                        table.ColumnsDefinition(c =>
                        {
                            c.RelativeColumn(2f);
                            c.RelativeColumn(2f);
                            c.ConstantColumn(110);
                        });
                        table.Header(h =>
                        {
                            PdfHeaderCell(h, "Khoản mục");
                            PdfHeaderCell(h, "Diễn giải");
                            PdfHeaderCell(h, "Thành tiền (VNĐ)", true);
                        });
                        var lines = new (string K, string D, long V)[]
                        {
                            ("Cước cơ bản (BaseFee)", "Nấc đầu theo Zone & Dịch vụ", est.BaseFee),
                            ("Cước vượt cân (ExtraKgFee)", $"Trọng lượng tính cước {est.ChargeableKg:0.##} kg", est.ExtraKgFee),
                            ("Phụ phí nhiên liệu (BAF)", "Phụ phí xăng dầu đường bộ/biển", est.BafSurcharge),
                            ("Phụ phí vùng sâu / Hải đảo (ODA)", "Áp dụng tuyến vùng xa / đặc khu", est.OdaSurcharge),
                            ("Phí thông quan cửa khẩu / Cảng", est.BorderGateName ?? "Không áp dụng", est.BorderClearanceFee),
                            ("Phí thu hộ COD", "Tính theo tỷ lệ COD Zone", est.CodFee)
                        };
                        for (int i = 0; i < lines.Length; i++)
                        {
                            var bg = i % 2 == 1 ? "#F8FAFC" : "#FFFFFF";
                            PdfBodyCell(table, lines[i].K, bg);
                            PdfBodyCell(table, lines[i].D, bg);
                            PdfBodyCell(table, $"{lines[i].V:N0} đ", bg, true);
                        }
                        PdfBodyCell(table, "TỔNG CƯỚC DỰ KIẾN", "#F0F9FF", false, true);
                        PdfBodyCell(table, $"Cam kết giao D+{est.PromisedDeliveryDays} ngày ({est.EffectiveLeadTimeHours:0.#}h)", "#F0F9FF", false, true);
                        PdfBodyCell(table, $"{est.TotalFreightVnd:N0} đ", "#F0F9FF", true, true);
                    });

                    if (est.Warnings.Count > 0 || est.AlternativeRoute != null)
                    {
                        col.Item().Text("3. Cảnh báo Vận hành & Tuyến dự phòng").Bold().FontSize(10.5f).FontColor("#D97706");
                        foreach (var w in est.Warnings)
                            col.Item().Background("#FFFBEB").Border(0.5f).BorderColor("#FDE68A").Padding(6).Text("• " + w).FontSize(8.6f);
                    }
                });

                page.Footer().Row(row =>
                {
                    row.RelativeItem().Text("MiniGeo · Báo giá tự động từ DB Biểu cước & Lead-Time VN 2025").FontSize(8).FontColor(Colors.Grey.Darken1);
                    row.RelativeItem().AlignRight().Text(x =>
                    {
                        x.Span("Trang ").FontSize(8);
                        x.CurrentPageNumber().FontSize(8);
                        x.Span(" / ").FontSize(8);
                        x.TotalPages().FontSize(8);
                    });
                });
            });
        });

        return doc.GeneratePdf();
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

    private static void KpiBox(IContainer container, string label, string value, string sub)
    {
        container.Border(1).BorderColor("#CBD5E1").Background("#F8FAFC").Padding(8).Column(c =>
        {
            c.Item().Text(label).FontSize(8).FontColor(Colors.Grey.Darken2);
            c.Item().Text(value).Bold().FontSize(12).FontColor(TealHex);
            c.Item().Text(sub).FontSize(7.5f).FontColor(Colors.Grey.Darken1);
        });
    }

    private static void PdfHeaderCell(TableCellDescriptor h, string text, bool right = false)
    {
        var cell = h.Cell().Background(TealHex).PaddingVertical(5).PaddingHorizontal(6);
        var txt = right ? cell.AlignRight().Text(text) : cell.Text(text);
        txt.Bold().FontSize(8.2f).FontColor(Colors.White);
    }

    private static void PdfBodyCell(TableDescriptor t, string text, string bg, bool right = false, bool bold = false)
    {
        var cell = t.Cell().Background(bg).BorderBottom(0.5f).BorderColor("#E2E8F0").PaddingVertical(3.5f).PaddingHorizontal(6);
        var txt = right ? cell.AlignRight().Text(text) : cell.Text(text);
        txt.FontSize(8.2f);
        if (bold) txt.Bold();
    }
}
