using Microsoft.AspNetCore.Mvc;
using MiniGeo.Services;

namespace MiniGeo.Controllers;

[ApiController]
[Route("api/v1/export")]
public class ExportController(IGeoExportService exportSvc) : ControllerBase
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
}
