using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using MiniGeo.Services;

namespace MiniGeo.Controllers;

[ApiController]
[Authorize(Policy = "ApiAccess")]
[Route("api/v1/export")]
public class ExportController(IGeoExportService exportSvc, ILogisticsService logistics) : ControllerBase
{
    [HttpGet("geo.xlsx")]
    public async Task<IActionResult> ExportExcel([FromQuery] string? region = null)
    {
        var bytes = await exportSvc.ExportExcelAsync(region);
        return File(bytes, "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet",
            $"MiniGeo-DiaGioi-{DateTime.Today:yyyyMMdd}.xlsx");
    }

    [HttpGet("geo.pdf")]
    public async Task<IActionResult> ExportPdf([FromQuery] string? region = null)
    {
        var bytes = await exportSvc.ExportPdfAsync(region);
        return File(bytes, "application/pdf", $"MiniGeo-DiaGioi-{DateTime.Today:yyyyMMdd}.pdf");
    }

    [HttpGet("logistics-matrix.xlsx")]
    public async Task<IActionResult> ExportLogisticsExcel()
    {
        var bytes = await exportSvc.ExportLogisticsMatrixExcelAsync();
        return File(bytes, "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet",
            $"MiniGeo-LogisticsMatrix-{DateTime.Today:yyyyMMdd}.xlsx");
    }

    [HttpGet("logistics-matrix.pdf")]
    public async Task<IActionResult> ExportLogisticsPdf()
    {
        var bytes = await exportSvc.ExportLogisticsMatrixPdfAsync();
        return File(bytes, "application/pdf", $"MiniGeo-LogisticsMatrix-{DateTime.Today:yyyyMMdd}.pdf");
    }

    [HttpGet("estimate-quote.xlsx")]
    public async Task<IActionResult> ExportEstimateQuoteExcel(
        [FromQuery] string origin = "20",
        [FromQuery] string dest = "79",
        [FromQuery] string? ward = null,
        [FromQuery] string? gate = null,
        [FromQuery] string service = "Standard",
        [FromQuery] double weight = 10,
        [FromQuery] double l = 40,
        [FromQuery] double w = 30,
        [FromQuery] double h = 25,
        [FromQuery] long cod = 0)
    {
        var est = await logistics.EstimateAsync(new FreightEstimateRequest(origin, dest, ward, gate, service, weight, l, w, h, cod));
        if (!est.Ok) return BadRequest(new { error = est.Error });
        var bytes = exportSvc.ExportEstimateQuoteExcel(est);
        return File(bytes, "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet",
            $"MiniGeo-BaoGia-{origin}-{dest}-{DateTime.Today:yyyyMMdd}.xlsx");
    }

    [HttpGet("estimate-quote.pdf")]
    public async Task<IActionResult> ExportEstimateQuotePdf(
        [FromQuery] string origin = "20",
        [FromQuery] string dest = "79",
        [FromQuery] string? ward = null,
        [FromQuery] string? gate = null,
        [FromQuery] string service = "Standard",
        [FromQuery] double weight = 10,
        [FromQuery] double l = 40,
        [FromQuery] double w = 30,
        [FromQuery] double h = 25,
        [FromQuery] long cod = 0)
    {
        var est = await logistics.EstimateAsync(new FreightEstimateRequest(origin, dest, ward, gate, service, weight, l, w, h, cod));
        if (!est.Ok) return BadRequest(new { error = est.Error });
        var bytes = exportSvc.ExportEstimateQuotePdf(est);
        return File(bytes, "application/pdf",
            $"MiniGeo-BaoGia-{origin}-{dest}-{DateTime.Today:yyyyMMdd}.pdf");
    }

    [HttpGet("dealers.xlsx")]
    public async Task<IActionResult> ExportDealersExcel([FromQuery] string? provinceCode = null, [FromQuery] string? tier = null)
    {
        var bytes = await exportSvc.ExportDealersExcelAsync(provinceCode, tier);
        return File(bytes, "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet",
            $"MiniGeo-DaiLy3S-{DateTime.Today:yyyyMMdd}.xlsx");
    }

    [HttpGet("dealers.pdf")]
    public async Task<IActionResult> ExportDealersPdf([FromQuery] string? provinceCode = null, [FromQuery] string? tier = null)
    {
        var bytes = await exportSvc.ExportDealersPdfAsync(provinceCode, tier);
        return File(bytes, "application/pdf", $"MiniGeo-DaiLy3S-{DateTime.Today:yyyyMMdd}.pdf");
    }

    [HttpPost("table.xlsx")]
    [Authorize(Policy = "ApiMutation")]
    public IActionResult ExportTableExcel([FromBody] GeoExportTableRequest req)
    {
        if (req.Columns is null || req.Columns.Count == 0)
            return BadRequest(new { error = "Cần danh sách Columns." });
        var bytes = exportSvc.ExportTableExcel(req);
        return File(bytes, "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", $"MiniGeo-DuLieu-{DateTime.Today:yyyyMMdd}.xlsx");
    }

    [HttpPost("table.pdf")]
    [Authorize(Policy = "ApiMutation")]
    public IActionResult ExportTablePdf([FromBody] GeoExportTableRequest req)
    {
        if (req.Columns is null || req.Columns.Count == 0)
            return BadRequest(new { error = "Cần danh sách Columns." });
        var bytes = exportSvc.ExportTablePdf(req);
        return File(bytes, "application/pdf", $"MiniGeo-DuLieu-{DateTime.Today:yyyyMMdd}.pdf");
    }
}
