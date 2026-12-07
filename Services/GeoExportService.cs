using ClosedXML.Excel;
using Microsoft.EntityFrameworkCore;
using MiniGeo.Data;
using MiniGeo.Models;
using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;

namespace MiniGeo.Services;

public interface IGeoExportService
{
    Task<byte[]> ExportExcelAsync(string? region = null);
    Task<byte[]> ExportPdfAsync(string? region = null);
}

public sealed class GeoExportService(AppDbContext db) : IGeoExportService
{
    private static readonly string PdfFont = OperatingSystem.IsLinux() ? "DejaVu Sans" : "Arial";
    private const string TealHex = "#0F766E";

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
            .ThenBy(x => x.Old.OldName)
            .ToList();

        using var wb = new XLWorkbook();

        // 1. Tỉnh / Thành phố
        var wsProv = wb.Worksheets.Add("Tỉnh Thành");
        WriteHeader(wsProv, ["STT", "Mã tỉnh", "Tên Tỉnh / Thành phố", "Phân loại", "Vùng miền", "Trung tâm HC", "Diện tích (km²)", "Dân số", "Số Phường/Xã", "Sáp nhập từ"],
            [6, 10, 24, 22, 12, 20, 16, 16, 14, 34]);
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
            wsProv.Cell(r, 7).Value = p.AreaKm2 ?? 0;
            wsProv.Cell(r, 7).Style.NumberFormat.Format = "#,##0.0";
            wsProv.Cell(r, 8).Value = p.Population ?? 0;
            wsProv.Cell(r, 8).Style.NumberFormat.Format = "#,##0";
            wsProv.Cell(r, 9).Value = p.Wards.Count;
            wsProv.Cell(r, 10).Value = string.IsNullOrWhiteSpace(p.MergedFrom) ? "Giữ nguyên" : p.MergedFrom;
        }

        // 2. Phường / Xã / Đặc khu
        var wsWard = wb.Worksheets.Add("Phường Xã");
        WriteHeader(wsWard, ["STT", "Mã ĐV", "Tên Phường / Xã / Đặc khu", "Phân loại", "Mã tỉnh", "Tỉnh / Thành phố", "Quận / Huyện cũ", "Sáp nhập từ"],
            [6, 12, 26, 14, 10, 22, 24, 32]);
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
                        KpiBox(row.RelativeItem(), "Phường / Xã / Đặc khu", $"{totalWards:N0}", "Đơn vị cơ sở mẫu");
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
                        .Take(80)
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
