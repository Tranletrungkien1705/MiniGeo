using Microsoft.EntityFrameworkCore;
using MiniGeo.Data;
using MiniGeo.Models;

namespace MiniGeo.Services;

public record BorderGateDto(
    int Id, string Code, string CustomsCode, string Name, string GateType, string BorderCountry,
    string ProvinceCode, string ProvinceName, double AvgClearanceHours, double CongestionDelayHours,
    long ClearanceFeeVnd, string OperationalState, string? AlternativeGateCode, string? AlternativeGateName, bool IsActive);

public record BorderGateUpsertDto(
    string Code, string CustomsCode, string Name, string GateType, string BorderCountry,
    string ProvinceCode, double AvgClearanceHours, double CongestionDelayHours,
    long ClearanceFeeVnd, string OperationalState, string? AlternativeGateCode, bool IsActive = true);

public record BorderGateStateReq(string? OperationalState, double? CongestionDelayHours = null, string? Action = null);

public record BorderGateStateResult(
    BorderGateDto Gate, bool RerouteSuggested, string? RecommendedGateCode, string? RecommendedGateName,
    double RecommendedClearanceHours, string Advisory);

public record FreightRateZoneDto(
    string ZoneCode, string Name, string OriginRegion, string DestTier, int VolumetricDivisor,
    long BaseRateVnd, long PerExtraKgVnd, double FuelSurchargePct, long OdaSurchargeVnd,
    double CodFeePct, long MinFeeVnd, bool IsActive = true);

public record LeadTimeDto(
    int Id, string OriginProvinceCode, string OriginProvinceName, string DestProvinceCode, string DestProvinceName,
    string ServiceLevel, string? BorderGateCode, string? BorderGateName, double RoadDistanceKm,
    double TerrainFactor, string CutOffTime, double MinHours, double MaxHours, int PromisedDays,
    double SlaPenaltyPct, bool IsActive);

public record LeadTimeUpsertDto(
    string OriginProvinceCode, string DestProvinceCode, string ServiceLevel, string? BorderGateCode,
    double RoadDistanceKm, double TerrainFactor, string CutOffTime, double MinHours, double MaxHours,
    int PromisedDays, double SlaPenaltyPct, bool IsActive = true);

public record FreightEstimateRequest(
    string OriginProvinceCode,
    string DestProvinceCode,
    string? DestWardCode = null,
    string? BorderGateCode = null,
    string ServiceLevel = "Standard",
    double ActualWeightKg = 1.0,
    double LengthCm = 0,
    double WidthCm = 0,
    double HeightCm = 0,
    long CodAmountVnd = 0);

public record AlternativeRouteDto(
    string AlternativeGateCode,
    string AlternativeGateName,
    string OperationalState,
    double AlternativeEffectiveHours,
    double EstimatedHoursSaved,
    long ClearanceFeeVnd);

public record FreightEstimateResult(
    bool Ok,
    string? Error,
    string OriginProvinceCode,
    string OriginProvinceName,
    string DestProvinceCode,
    string DestProvinceName,
    string? DestWardName,
    string? BorderGateCode,
    string? BorderGateName,
    string? BorderGateState,
    string ServiceLevel,
    double ActualWeightKg,
    double VolumetricKg,
    int VolumetricDivisor,
    double ChargeableKg,
    string ZoneCode,
    string ZoneName,
    long BaseFee,
    long ExtraKgFee,
    long BafSurcharge,
    long OdaSurcharge,
    long BorderClearanceFee,
    long CodFee,
    long TotalFreightVnd,
    double RoadDistanceKm,
    double BaseTransitHours,
    double BorderClearanceHours,
    double CongestionDelayHours,
    double EffectiveLeadTimeHours,
    int PromisedDeliveryDays,
    string CutOffTime,
    bool UsedLeadTimeMatrix,
    AlternativeRouteDto? AlternativeRoute,
    List<string> Warnings);

public interface ILogisticsService
{
    Task<PagedResult<BorderGateDto>> ListBorderGatesAsync(string? q, string? gateType, string? state, int page = 1, int pageSize = 15);
    Task<BorderGateDto?> GetBorderGateAsync(string code);
    Task<(bool ok, string? error, BorderGateDto? gate)> CreateBorderGateAsync(BorderGateUpsertDto dto);
    Task<(bool ok, string? error, BorderGateDto? gate)> UpdateBorderGateAsync(string code, BorderGateUpsertDto dto);
    Task<(bool ok, string? error, BorderGateStateResult? result)> ToggleBorderGateStateAsync(string code, BorderGateStateReq req);
    Task<(bool ok, string? error)> DeleteBorderGateAsync(string code);

    Task<PagedResult<FreightRateZone>> ListFreightZonesAsync(string? q, string? originRegion, bool? isActive, int page = 1, int pageSize = 15);
    Task<FreightRateZone?> GetFreightZoneAsync(string zoneCode);
    Task<(bool ok, string? error, FreightRateZone? zone)> CreateFreightZoneAsync(FreightRateZoneDto dto);
    Task<(bool ok, string? error, FreightRateZone? zone)> UpdateFreightZoneAsync(string zoneCode, FreightRateZoneDto dto);
    Task<(bool ok, string? error)> DeleteFreightZoneAsync(string zoneCode);

    Task<PagedResult<LeadTimeDto>> ListLeadTimesAsync(string? q, string? origin, string? dest, string? serviceLevel, int page = 1, int pageSize = 15);
    Task<LeadTimeDto?> GetLeadTimeAsync(int id);
    Task<(bool ok, string? error, LeadTimeDto? item)> CreateLeadTimeAsync(LeadTimeUpsertDto dto);
    Task<(bool ok, string? error, LeadTimeDto? item)> UpdateLeadTimeAsync(int id, LeadTimeUpsertDto dto);
    Task<(bool ok, string? error)> DeleteLeadTimeAsync(int id);

    Task<FreightEstimateResult> EstimateAsync(FreightEstimateRequest req);
}

public class LogisticsService(AppDbContext db) : ILogisticsService
{
    public static readonly string[] ValidGateStates = { "NormalOpen", "PeakQueue", "Congested", "CustomsHold", "EmergencyClosed" };
    public static readonly string[] ValidServiceLevels = { "Standard", "Express", "Cold" };

    private static string Fold(string? s) => GeoService.FoldVietnamese(s);

    public async Task<PagedResult<BorderGateDto>> ListBorderGatesAsync(string? q, string? gateType, string? state, int page = 1, int pageSize = 15)
    {
        page = Math.Max(1, page);
        pageSize = Math.Clamp(pageSize, 1, 200);

        var provNames = await db.Provinces.AsNoTracking().ToDictionaryAsync(p => p.Code, p => p.Name);
        var allGates = await db.BorderGatePorts.AsNoTracking().OrderBy(g => g.Code).ToListAsync();
        var gateNames = allGates.ToDictionary(g => g.Code, g => g.Name, StringComparer.OrdinalIgnoreCase);

        var filtered = allGates.AsEnumerable();
        if (!string.IsNullOrWhiteSpace(gateType))
            filtered = filtered.Where(g => string.Equals(g.GateType, gateType.Trim(), StringComparison.OrdinalIgnoreCase));
        if (!string.IsNullOrWhiteSpace(state))
            filtered = filtered.Where(g => string.Equals(g.OperationalState, state.Trim(), StringComparison.OrdinalIgnoreCase));
        if (!string.IsNullOrWhiteSpace(q))
        {
            var fq = Fold(q);
            filtered = filtered.Where(g =>
                Fold(g.Code).Contains(fq) ||
                Fold(g.CustomsCode).Contains(fq) ||
                Fold(g.Name).Contains(fq) ||
                Fold(g.ProvinceCode).Contains(fq) ||
                Fold(provNames.GetValueOrDefault(g.ProvinceCode)).Contains(fq) ||
                Fold(g.BorderCountry).Contains(fq));
        }

        var list = filtered.ToList();
        var total = list.Count;
        var totalPages = Math.Max(1, (int)Math.Ceiling(total / (double)pageSize));
        page = Math.Min(page, totalPages);

        var items = list.Skip((page - 1) * pageSize).Take(pageSize)
            .Select(g => ToGateDto(g, provNames, gateNames))
            .ToList();

        return new PagedResult<BorderGateDto>(items, total, page, pageSize, totalPages);
    }

    public async Task<BorderGateDto?> GetBorderGateAsync(string code)
    {
        var g = await db.BorderGatePorts.AsNoTracking().FirstOrDefaultAsync(x => x.Code == code.Trim());
        if (g == null) return null;
        var provNames = await db.Provinces.AsNoTracking().ToDictionaryAsync(p => p.Code, p => p.Name);
        var gateNames = await db.BorderGatePorts.AsNoTracking().ToDictionaryAsync(x => x.Code, x => x.Name, StringComparer.OrdinalIgnoreCase);
        return ToGateDto(g, provNames, gateNames);
    }

    public async Task<(bool ok, string? error, BorderGateDto? gate)> CreateBorderGateAsync(BorderGateUpsertDto dto)
    {
        var err = ValidateGate(dto);
        if (err != null) return (false, err, null);
        var code = dto.Code.Trim().ToUpperInvariant();
        if (await db.BorderGatePorts.AnyAsync(g => g.Code == code))
            return (false, $"Mã cửa khẩu/cảng \"{code}\" đã tồn tại.", null);
        if (!await db.Provinces.AnyAsync(p => p.Code == dto.ProvinceCode.Trim()))
            return (false, $"Không tìm thấy tỉnh mã \"{dto.ProvinceCode}\".", null);

        var entity = new BorderGatePort
        {
            Code = code,
            CustomsCode = dto.CustomsCode.Trim(),
            Name = dto.Name.Trim(),
            GateType = dto.GateType.Trim(),
            BorderCountry = dto.BorderCountry.Trim().ToUpperInvariant(),
            ProvinceCode = dto.ProvinceCode.Trim(),
            AvgClearanceHours = dto.AvgClearanceHours,
            CongestionDelayHours = dto.OperationalState == "NormalOpen" ? 0 : dto.CongestionDelayHours,
            ClearanceFeeVnd = dto.ClearanceFeeVnd,
            OperationalState = dto.OperationalState.Trim(),
            AlternativeGateCode = string.IsNullOrWhiteSpace(dto.AlternativeGateCode) ? null : dto.AlternativeGateCode.Trim().ToUpperInvariant(),
            IsActive = dto.IsActive
        };
        db.BorderGatePorts.Add(entity);
        await db.SaveChangesAsync();
        return (true, null, await GetBorderGateAsync(entity.Code));
    }

    public async Task<(bool ok, string? error, BorderGateDto? gate)> UpdateBorderGateAsync(string code, BorderGateUpsertDto dto)
    {
        var err = ValidateGate(dto);
        if (err != null) return (false, err, null);
        var entity = await db.BorderGatePorts.FirstOrDefaultAsync(g => g.Code == code.Trim());
        if (entity == null) return (false, $"Không tìm thấy cửa khẩu/cảng \"{code}\".", null);
        if (!await db.Provinces.AnyAsync(p => p.Code == dto.ProvinceCode.Trim()))
            return (false, $"Không tìm thấy tỉnh mã \"{dto.ProvinceCode}\".", null);

        entity.CustomsCode = dto.CustomsCode.Trim();
        entity.Name = dto.Name.Trim();
        entity.GateType = dto.GateType.Trim();
        entity.BorderCountry = dto.BorderCountry.Trim().ToUpperInvariant();
        entity.ProvinceCode = dto.ProvinceCode.Trim();
        entity.AvgClearanceHours = dto.AvgClearanceHours;
        entity.OperationalState = dto.OperationalState.Trim();
        entity.CongestionDelayHours = entity.OperationalState == "NormalOpen" ? 0 : dto.CongestionDelayHours;
        entity.ClearanceFeeVnd = dto.ClearanceFeeVnd;
        entity.AlternativeGateCode = string.IsNullOrWhiteSpace(dto.AlternativeGateCode) ? null : dto.AlternativeGateCode.Trim().ToUpperInvariant();
        entity.IsActive = dto.IsActive;
        await db.SaveChangesAsync();
        return (true, null, await GetBorderGateAsync(entity.Code));
    }

    public async Task<(bool ok, string? error, BorderGateStateResult? result)> ToggleBorderGateStateAsync(string code, BorderGateStateReq req)
    {
        var entity = await db.BorderGatePorts.FirstOrDefaultAsync(g => g.Code == code.Trim());
        if (entity == null) return (false, $"Không tìm thấy cửa khẩu/cảng \"{code}\".", null);

        var action = (req.Action ?? "").Trim().ToLowerInvariant();
        string targetState = (req.OperationalState ?? "").Trim();

        if (action == "reroute")
        {
            targetState = "Congested";
        }
        else if (action == "cycle" || string.IsNullOrWhiteSpace(targetState))
        {
            targetState = entity.OperationalState switch
            {
                "NormalOpen" => "Congested",
                "PeakQueue" => "Congested",
                "Congested" => "CustomsHold",
                "CustomsHold" => "NormalOpen",
                _ => "NormalOpen"
            };
        }

        if (!ValidGateStates.Contains(targetState))
            return (false, $"Trạng thái không hợp lệ. Chấp nhận: {string.Join(", ", ValidGateStates)}.", null);

        entity.OperationalState = targetState;
        if (req.CongestionDelayHours.HasValue)
        {
            entity.CongestionDelayHours = Math.Max(0, req.CongestionDelayHours.Value);
        }
        else
        {
            entity.CongestionDelayHours = targetState switch
            {
                "NormalOpen" => 0,
                "PeakQueue" => Math.Max(6, entity.CongestionDelayHours),
                "Congested" => entity.CongestionDelayHours > 0 ? entity.CongestionDelayHours : 24,
                "CustomsHold" => Math.Max(36, entity.CongestionDelayHours),
                "EmergencyClosed" => Math.Max(72, entity.CongestionDelayHours),
                _ => entity.CongestionDelayHours
            };
        }

        await db.SaveChangesAsync();

        var dto = (await GetBorderGateAsync(entity.Code))!;
        BorderGatePort? alt = !string.IsNullOrWhiteSpace(entity.AlternativeGateCode)
            ? await db.BorderGatePorts.AsNoTracking().FirstOrDefaultAsync(g => g.Code == entity.AlternativeGateCode)
            : null;

        var reroute = entity.OperationalState is "Congested" or "CustomsHold" or "EmergencyClosed";
        var advisory = reroute
            ? (alt != null
                ? $"Cửa khẩu {entity.Name} đang {entity.OperationalState} (+{entity.CongestionDelayHours}h). Đề xuất Auto-Reroute qua {alt.Code} ({alt.Name})."
                : $"Cửa khẩu {entity.Name} đang {entity.OperationalState} (+{entity.CongestionDelayHours}h).")
            : $"Cửa khẩu {entity.Name} ở trạng thái {entity.OperationalState} (trễ +{entity.CongestionDelayHours}h).";

        return (true, null, new BorderGateStateResult(
            dto, reroute && alt != null, alt?.Code, alt?.Name,
            alt != null ? alt.AvgClearanceHours + (alt.OperationalState == "NormalOpen" ? 0 : alt.CongestionDelayHours) : 0,
            advisory));
    }

    public async Task<(bool ok, string? error)> DeleteBorderGateAsync(string code)
    {
        var entity = await db.BorderGatePorts.FirstOrDefaultAsync(g => g.Code == code.Trim());
        if (entity == null) return (false, $"Không tìm thấy cửa khẩu/cảng \"{code}\".");
        db.BorderGatePorts.Remove(entity);
        await db.SaveChangesAsync();
        return (true, null);
    }

    public async Task<PagedResult<FreightRateZone>> ListFreightZonesAsync(string? q, string? originRegion, bool? isActive, int page = 1, int pageSize = 15)
    {
        page = Math.Max(1, page);
        pageSize = Math.Clamp(pageSize, 1, 200);

        var all = await db.FreightRateZones.AsNoTracking().OrderBy(z => z.ZoneCode).ToListAsync();
        var filtered = all.AsEnumerable();
        if (!string.IsNullOrWhiteSpace(originRegion))
            filtered = filtered.Where(z => string.Equals(z.OriginRegion, originRegion.Trim(), StringComparison.OrdinalIgnoreCase));
        if (isActive.HasValue)
            filtered = filtered.Where(z => z.IsActive == isActive.Value);
        if (!string.IsNullOrWhiteSpace(q))
        {
            var fq = Fold(q);
            filtered = filtered.Where(z =>
                Fold(z.ZoneCode).Contains(fq) ||
                Fold(z.Name).Contains(fq) ||
                Fold(z.OriginRegion).Contains(fq) ||
                Fold(z.DestTier).Contains(fq));
        }

        var list = filtered.ToList();
        var total = list.Count;
        var totalPages = Math.Max(1, (int)Math.Ceiling(total / (double)pageSize));
        page = Math.Min(page, totalPages);
        var items = list.Skip((page - 1) * pageSize).Take(pageSize).ToList();
        return new PagedResult<FreightRateZone>(items, total, page, pageSize, totalPages);
    }

    public Task<FreightRateZone?> GetFreightZoneAsync(string zoneCode) =>
        db.FreightRateZones.AsNoTracking().FirstOrDefaultAsync(z => z.ZoneCode == zoneCode.Trim());

    public async Task<(bool ok, string? error, FreightRateZone? zone)> CreateFreightZoneAsync(FreightRateZoneDto dto)
    {
        var err = ValidateZone(dto);
        if (err != null) return (false, err, null);
        var code = dto.ZoneCode.Trim().ToUpperInvariant();
        if (await db.FreightRateZones.AnyAsync(z => z.ZoneCode == code))
            return (false, $"Mã vùng cước \"{code}\" đã tồn tại.", null);

        var entity = new FreightRateZone
        {
            ZoneCode = code,
            Name = dto.Name.Trim(),
            OriginRegion = dto.OriginRegion.Trim(),
            DestTier = dto.DestTier.Trim(),
            VolumetricDivisor = dto.VolumetricDivisor,
            BaseRateVnd = dto.BaseRateVnd,
            PerExtraKgVnd = dto.PerExtraKgVnd,
            FuelSurchargePct = dto.FuelSurchargePct,
            OdaSurchargeVnd = dto.OdaSurchargeVnd,
            CodFeePct = dto.CodFeePct,
            MinFeeVnd = dto.MinFeeVnd,
            IsActive = dto.IsActive
        };
        db.FreightRateZones.Add(entity);
        await db.SaveChangesAsync();
        return (true, null, entity);
    }

    public async Task<(bool ok, string? error, FreightRateZone? zone)> UpdateFreightZoneAsync(string zoneCode, FreightRateZoneDto dto)
    {
        var err = ValidateZone(dto);
        if (err != null) return (false, err, null);
        var entity = await db.FreightRateZones.FirstOrDefaultAsync(z => z.ZoneCode == zoneCode.Trim());
        if (entity == null) return (false, $"Không tìm thấy vùng cước \"{zoneCode}\".", null);

        entity.Name = dto.Name.Trim();
        entity.OriginRegion = dto.OriginRegion.Trim();
        entity.DestTier = dto.DestTier.Trim();
        entity.VolumetricDivisor = dto.VolumetricDivisor;
        entity.BaseRateVnd = dto.BaseRateVnd;
        entity.PerExtraKgVnd = dto.PerExtraKgVnd;
        entity.FuelSurchargePct = dto.FuelSurchargePct;
        entity.OdaSurchargeVnd = dto.OdaSurchargeVnd;
        entity.CodFeePct = dto.CodFeePct;
        entity.MinFeeVnd = dto.MinFeeVnd;
        entity.IsActive = dto.IsActive;
        await db.SaveChangesAsync();
        return (true, null, entity);
    }

    public async Task<(bool ok, string? error)> DeleteFreightZoneAsync(string zoneCode)
    {
        var entity = await db.FreightRateZones.FirstOrDefaultAsync(z => z.ZoneCode == zoneCode.Trim());
        if (entity == null) return (false, $"Không tìm thấy vùng cước \"{zoneCode}\".");
        db.FreightRateZones.Remove(entity);
        await db.SaveChangesAsync();
        return (true, null);
    }

    public async Task<PagedResult<LeadTimeDto>> ListLeadTimesAsync(string? q, string? origin, string? dest, string? serviceLevel, int page = 1, int pageSize = 15)
    {
        page = Math.Max(1, page);
        pageSize = Math.Clamp(pageSize, 1, 200);

        var provNames = await db.Provinces.AsNoTracking().ToDictionaryAsync(p => p.Code, p => p.Name);
        var gateNames = await db.BorderGatePorts.AsNoTracking().ToDictionaryAsync(g => g.Code, g => g.Name, StringComparer.OrdinalIgnoreCase);

        var all = await db.LeadTimeMatrices.AsNoTracking()
            .OrderBy(m => m.OriginProvinceCode).ThenBy(m => m.DestProvinceCode).ThenBy(m => m.ServiceLevel)
            .ToListAsync();

        var filtered = all.AsEnumerable();
        if (!string.IsNullOrWhiteSpace(origin))
            filtered = filtered.Where(m => m.OriginProvinceCode == origin.Trim());
        if (!string.IsNullOrWhiteSpace(dest))
            filtered = filtered.Where(m => m.DestProvinceCode == dest.Trim());
        if (!string.IsNullOrWhiteSpace(serviceLevel))
            filtered = filtered.Where(m => string.Equals(m.ServiceLevel, serviceLevel.Trim(), StringComparison.OrdinalIgnoreCase));
        if (!string.IsNullOrWhiteSpace(q))
        {
            var fq = Fold(q);
            filtered = filtered.Where(m =>
                Fold(m.OriginProvinceCode).Contains(fq) ||
                Fold(m.DestProvinceCode).Contains(fq) ||
                Fold(provNames.GetValueOrDefault(m.OriginProvinceCode)).Contains(fq) ||
                Fold(provNames.GetValueOrDefault(m.DestProvinceCode)).Contains(fq) ||
                Fold(m.BorderGateCode).Contains(fq) ||
                Fold(gateNames.GetValueOrDefault(m.BorderGateCode ?? "")).Contains(fq) ||
                Fold(m.ServiceLevel).Contains(fq));
        }

        var list = filtered.ToList();
        var total = list.Count;
        var totalPages = Math.Max(1, (int)Math.Ceiling(total / (double)pageSize));
        page = Math.Min(page, totalPages);

        var items = list.Skip((page - 1) * pageSize).Take(pageSize)
            .Select(m => ToLeadTimeDto(m, provNames, gateNames))
            .ToList();

        return new PagedResult<LeadTimeDto>(items, total, page, pageSize, totalPages);
    }

    public async Task<LeadTimeDto?> GetLeadTimeAsync(int id)
    {
        var m = await db.LeadTimeMatrices.AsNoTracking().FirstOrDefaultAsync(x => x.Id == id);
        if (m == null) return null;
        var provNames = await db.Provinces.AsNoTracking().ToDictionaryAsync(p => p.Code, p => p.Name);
        var gateNames = await db.BorderGatePorts.AsNoTracking().ToDictionaryAsync(g => g.Code, g => g.Name, StringComparer.OrdinalIgnoreCase);
        return ToLeadTimeDto(m, provNames, gateNames);
    }

    public async Task<(bool ok, string? error, LeadTimeDto? item)> CreateLeadTimeAsync(LeadTimeUpsertDto dto)
    {
        var err = await ValidateLeadTimeAsync(dto);
        if (err != null) return (false, err, null);

        var entity = new LeadTimeMatrix
        {
            OriginProvinceCode = dto.OriginProvinceCode.Trim(),
            DestProvinceCode = dto.DestProvinceCode.Trim(),
            ServiceLevel = NormalizeServiceLevel(dto.ServiceLevel),
            BorderGateCode = string.IsNullOrWhiteSpace(dto.BorderGateCode) ? null : dto.BorderGateCode.Trim().ToUpperInvariant(),
            RoadDistanceKm = dto.RoadDistanceKm,
            TerrainFactor = dto.TerrainFactor,
            CutOffTime = string.IsNullOrWhiteSpace(dto.CutOffTime) ? "16:30" : dto.CutOffTime.Trim(),
            MinHours = dto.MinHours,
            MaxHours = dto.MaxHours,
            PromisedDays = dto.PromisedDays,
            SlaPenaltyPct = dto.SlaPenaltyPct,
            IsActive = dto.IsActive
        };
        db.LeadTimeMatrices.Add(entity);
        await db.SaveChangesAsync();
        return (true, null, await GetLeadTimeAsync(entity.Id));
    }

    public async Task<(bool ok, string? error, LeadTimeDto? item)> UpdateLeadTimeAsync(int id, LeadTimeUpsertDto dto)
    {
        var err = await ValidateLeadTimeAsync(dto);
        if (err != null) return (false, err, null);

        var entity = await db.LeadTimeMatrices.FirstOrDefaultAsync(x => x.Id == id);
        if (entity == null) return (false, $"Không tìm thấy dòng ma trận #{id}.", null);

        entity.OriginProvinceCode = dto.OriginProvinceCode.Trim();
        entity.DestProvinceCode = dto.DestProvinceCode.Trim();
        entity.ServiceLevel = NormalizeServiceLevel(dto.ServiceLevel);
        entity.BorderGateCode = string.IsNullOrWhiteSpace(dto.BorderGateCode) ? null : dto.BorderGateCode.Trim().ToUpperInvariant();
        entity.RoadDistanceKm = dto.RoadDistanceKm;
        entity.TerrainFactor = dto.TerrainFactor;
        entity.CutOffTime = string.IsNullOrWhiteSpace(dto.CutOffTime) ? "16:30" : dto.CutOffTime.Trim();
        entity.MinHours = dto.MinHours;
        entity.MaxHours = dto.MaxHours;
        entity.PromisedDays = dto.PromisedDays;
        entity.SlaPenaltyPct = dto.SlaPenaltyPct;
        entity.IsActive = dto.IsActive;
        await db.SaveChangesAsync();
        return (true, null, await GetLeadTimeAsync(entity.Id));
    }

    public async Task<(bool ok, string? error)> DeleteLeadTimeAsync(int id)
    {
        var entity = await db.LeadTimeMatrices.FirstOrDefaultAsync(x => x.Id == id);
        if (entity == null) return (false, $"Không tìm thấy dòng ma trận #{id}.");
        db.LeadTimeMatrices.Remove(entity);
        await db.SaveChangesAsync();
        return (true, null);
    }

    public async Task<FreightEstimateResult> EstimateAsync(FreightEstimateRequest req)
    {
        var svc = NormalizeServiceLevel(req.ServiceLevel);
        if (req.ActualWeightKg <= 0)
            return FailEstimate(req, svc, "Trọng lượng thực tế phải lớn hơn 0 kg.");
        if (req.LengthCm < 0 || req.WidthCm < 0 || req.HeightCm < 0 || req.CodAmountVnd < 0)
            return FailEstimate(req, svc, "Kích thước và tiền thu hộ COD không được âm.");

        var origin = await db.Provinces.AsNoTracking().FirstOrDefaultAsync(p => p.Code == req.OriginProvinceCode.Trim());
        var dest = await db.Provinces.AsNoTracking().FirstOrDefaultAsync(p => p.Code == req.DestProvinceCode.Trim());
        if (origin == null || dest == null)
            return FailEstimate(req, svc, "Không tìm thấy tỉnh xuất phát hoặc tỉnh đích trong danh mục 2025.");

        Ward? destWard = null;
        if (!string.IsNullOrWhiteSpace(req.DestWardCode))
            destWard = await db.Wards.AsNoTracking().FirstOrDefaultAsync(w => w.Code == req.DestWardCode.Trim());

        BorderGatePort? gate = null;
        if (!string.IsNullOrWhiteSpace(req.BorderGateCode))
        {
            gate = await db.BorderGatePorts.AsNoTracking().FirstOrDefaultAsync(g => g.Code == req.BorderGateCode.Trim());
            if (gate == null)
                return FailEstimate(req, svc, $"Không tìm thấy cửa khẩu/cảng/hub mã \"{req.BorderGateCode}\".");
        }

        // 1. Tra LeadTimeMatrix từ DB (ưu tiên khớp chính xác cặp tỉnh + dịch vụ + cửa khẩu)
        var matrices = await db.LeadTimeMatrices.AsNoTracking().Where(m => m.IsActive).ToListAsync();
        var matrix = (gate != null
            ? matrices.FirstOrDefault(m => m.OriginProvinceCode == origin.Code && m.DestProvinceCode == dest.Code && string.Equals(m.ServiceLevel, svc, StringComparison.OrdinalIgnoreCase) && string.Equals(m.BorderGateCode, gate.Code, StringComparison.OrdinalIgnoreCase))
            : null)
            ?? matrices.FirstOrDefault(m => m.OriginProvinceCode == origin.Code && m.DestProvinceCode == dest.Code && string.Equals(m.ServiceLevel, svc, StringComparison.OrdinalIgnoreCase))
            ?? matrices.FirstOrDefault(m => m.OriginProvinceCode == origin.Code && m.DestProvinceCode == dest.Code);

        bool usedMatrix = matrix != null;
        double roadKm;
        double baseTransitHours;
        string cutOffTime;

        if (matrix != null)
        {
            roadKm = matrix.RoadDistanceKm;
            var avgHours = (matrix.MinHours + matrix.MaxHours) / 2.0;
            if (!string.Equals(matrix.ServiceLevel, svc, StringComparison.OrdinalIgnoreCase))
                avgHours = svc == "Express" ? avgHours * 0.58 : svc == "Cold" ? avgHours * 1.12 : avgHours;
            baseTransitHours = Math.Round(avgHours, 1);
            cutOffTime = matrix.CutOffTime;
        }
        else
        {
            var airKm = HaversineKm(origin.Latitude ?? 21.0285, origin.Longitude ?? 105.8542, dest.Latitude ?? 10.7769, dest.Longitude ?? 106.7009);
            roadKm = Math.Round(Math.Max(15.0, airKm * 1.24), 1);
            double terrain = (dest.DefaultZoneCode == "Z6" || destWard?.IsRemoteOda == true) ? 1.32 : 1.08;
            double speed = svc == "Express" ? 76.0 : svc == "Cold" ? 50.0 : 56.0;
            baseTransitHours = Math.Round((roadKm * terrain) / speed + (origin.Code == dest.Code ? 1.5 : 3.5), 1);
            cutOffTime = svc == "Express" ? "17:30" : svc == "Cold" ? "15:00" : "16:30";
        }

        // 2. Xác định FreightRateZone từ DB
        string baseTier;
        if (gate != null && gate.BorderCountry != "VN")
            baseTier = "Z5";
        else if (dest.DefaultZoneCode == "Z6" || destWard?.IsRemoteOda == true)
            baseTier = "Z6";
        else if (origin.Code == dest.Code)
            baseTier = "Z1";
        else if (origin.Region == dest.Region)
            baseTier = "Z2";
        else if ((origin.Region == "Bắc" && dest.Region == "Nam") || (origin.Region == "Nam" && dest.Region == "Bắc"))
            baseTier = "Z4";
        else
            baseTier = "Z3";

        var activeZones = await db.FreightRateZones.AsNoTracking().Where(z => z.IsActive).ToListAsync();
        var preferredCode = svc switch
        {
            "Express" => $"{baseTier}-EXP",
            "Cold" => $"{baseTier}-COLD",
            _ => baseTier
        };

        var zone = activeZones.FirstOrDefault(z => string.Equals(z.ZoneCode, preferredCode, StringComparison.OrdinalIgnoreCase))
                ?? activeZones.FirstOrDefault(z => string.Equals(z.ZoneCode, baseTier, StringComparison.OrdinalIgnoreCase))
                ?? activeZones.FirstOrDefault();

        if (zone == null)
            return FailEstimate(req, svc, "Chưa có phân vùng giá cước đang hoạt động trong DB.");

        double serviceMult = 1.0;
        if (svc == "Express" && !zone.ZoneCode.EndsWith("-EXP", StringComparison.OrdinalIgnoreCase))
            serviceMult = 1.35;
        else if (svc == "Cold" && !zone.ZoneCode.EndsWith("-COLD", StringComparison.OrdinalIgnoreCase))
            serviceMult = 1.50;

        // 3. Trọng lượng quy đổi (DIM) & bóc tách cước
        int divisor = Math.Max(1000, zone.VolumetricDivisor);
        double volumetricKg = (req.LengthCm > 0 && req.WidthCm > 0 && req.HeightCm > 0)
            ? Math.Round((req.LengthCm * req.WidthCm * req.HeightCm) / divisor, 2)
            : 0.0;
        double chargeableKg = Math.Round(Math.Max(req.ActualWeightKg, volumetricKg), 2);
        double extraKgUnits = Math.Ceiling(Math.Max(0.0, chargeableKg - 1.0));

        long baseFee = (long)Math.Round(zone.BaseRateVnd * serviceMult);
        long extraKgFee = (long)Math.Round(extraKgUnits * zone.PerExtraKgVnd * serviceMult);
        long linehaul = Math.Max(zone.MinFeeVnd, baseFee + extraKgFee);
        long bafSurcharge = (long)Math.Round(linehaul * (zone.FuelSurchargePct / 100.0));
        long odaSurcharge = (zone.OdaSurchargeVnd > 0 || destWard?.IsRemoteOda == true || dest.DefaultZoneCode == "Z6")
            ? Math.Max(zone.OdaSurchargeVnd, destWard?.IsRemoteOda == true ? 55000L : 0L)
            : 0L;
        long borderFee = gate?.ClearanceFeeVnd ?? 0L;
        long codFee = req.CodAmountVnd > 0 ? (long)Math.Round(req.CodAmountVnd * (zone.CodFeePct / 100.0)) : 0L;
        long totalFreight = Math.Max(zone.MinFeeVnd, linehaul + bafSurcharge + odaSurcharge + borderFee + codFee);

        // 4. Thông quan cửa khẩu, độ trễ tắc nghẽn & tuyến thay thế
        var warnings = new List<string>();
        double clearanceHours = gate?.AvgClearanceHours ?? 0.0;
        double congestionDelay = 0.0;
        if (gate != null)
        {
            congestionDelay = gate.OperationalState switch
            {
                "NormalOpen" => 0.0,
                "PeakQueue" => gate.CongestionDelayHours > 0 ? gate.CongestionDelayHours : 6.0,
                "Congested" => gate.CongestionDelayHours > 0 ? gate.CongestionDelayHours : 24.0,
                "CustomsHold" => gate.CongestionDelayHours > 0 ? gate.CongestionDelayHours : 36.0,
                "EmergencyClosed" => gate.CongestionDelayHours > 0 ? gate.CongestionDelayHours : 72.0,
                _ => gate.CongestionDelayHours
            };

            if (gate.OperationalState != "NormalOpen")
                warnings.Add($"Cửa khẩu/Cảng {gate.Name} đang ở trạng thái {gate.OperationalState} (+{congestionDelay}h chờ).");
        }

        if (volumetricKg > req.ActualWeightKg)
            warnings.Add($"Áp dụng trọng lượng quy đổi DIM {volumetricKg:0.##} kg (lớn hơn thực tế {req.ActualWeightKg:0.##} kg, hệ số /{divisor}).");

        if (odaSurcharge > 0)
            warnings.Add($"Tuyến đến vùng sâu/hải đảo ODA — áp dụng phụ phí ODA {odaSurcharge:N0} đ.");

        double effectiveLeadTimeHours = Math.Round(baseTransitHours + clearanceHours + congestionDelay, 1);
        int promisedDays = Math.Max(1, (int)Math.Ceiling(effectiveLeadTimeHours / 24.0));

        AlternativeRouteDto? altRoute = null;
        if (gate != null && gate.OperationalState is "Congested" or "CustomsHold" or "EmergencyClosed" && !string.IsNullOrWhiteSpace(gate.AlternativeGateCode))
        {
            var alt = await db.BorderGatePorts.AsNoTracking().FirstOrDefaultAsync(g => g.Code == gate.AlternativeGateCode && g.IsActive);
            if (alt != null)
            {
                double altDelay = alt.OperationalState == "NormalOpen" ? 0.0 : alt.CongestionDelayHours;
                double altEffective = Math.Round(baseTransitHours + alt.AvgClearanceHours + altDelay, 1);
                double saved = Math.Round(effectiveLeadTimeHours - altEffective, 1);
                altRoute = new AlternativeRouteDto(alt.Code, alt.Name, alt.OperationalState, altEffective, saved, alt.ClearanceFeeVnd);
                warnings.Add($"Gợi ý Auto-Reroute qua {alt.Code} ({alt.Name}) — dự kiến {(saved >= 0 ? $"tiết kiệm {saved:0.#}h" : $"tổng {altEffective:0.#}h")}.");
            }
        }

        return new FreightEstimateResult(
            true, null,
            origin.Code, origin.Name, dest.Code, dest.Name, destWard?.Name,
            gate?.Code, gate?.Name, gate?.OperationalState,
            svc, req.ActualWeightKg, volumetricKg, divisor, chargeableKg,
            zone.ZoneCode, zone.Name,
            baseFee, extraKgFee, bafSurcharge, odaSurcharge, borderFee, codFee, totalFreight,
            roadKm, baseTransitHours, clearanceHours, congestionDelay, effectiveLeadTimeHours, promisedDays,
            cutOffTime, usedMatrix, altRoute, warnings);
    }

    private static FreightEstimateResult FailEstimate(FreightEstimateRequest req, string svc, string error) =>
        new(false, error, req.OriginProvinceCode, "", req.DestProvinceCode, "", null, req.BorderGateCode, null, null,
            svc, req.ActualWeightKg, 0, 5000, req.ActualWeightKg, "", "", 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, "16:30", false, null, new());

    private static BorderGateDto ToGateDto(BorderGatePort g, Dictionary<string, string> provNames, Dictionary<string, string> gateNames) =>
        new(g.Id, g.Code, g.CustomsCode, g.Name, g.GateType, g.BorderCountry,
            g.ProvinceCode, provNames.GetValueOrDefault(g.ProvinceCode, g.ProvinceCode),
            g.AvgClearanceHours, g.CongestionDelayHours, g.ClearanceFeeVnd,
            g.OperationalState, g.AlternativeGateCode,
            string.IsNullOrWhiteSpace(g.AlternativeGateCode) ? null : gateNames.GetValueOrDefault(g.AlternativeGateCode),
            g.IsActive);

    private static LeadTimeDto ToLeadTimeDto(LeadTimeMatrix m, Dictionary<string, string> provNames, Dictionary<string, string> gateNames) =>
        new(m.Id, m.OriginProvinceCode, provNames.GetValueOrDefault(m.OriginProvinceCode, m.OriginProvinceCode),
            m.DestProvinceCode, provNames.GetValueOrDefault(m.DestProvinceCode, m.DestProvinceCode),
            m.ServiceLevel, m.BorderGateCode,
            string.IsNullOrWhiteSpace(m.BorderGateCode) ? null : gateNames.GetValueOrDefault(m.BorderGateCode),
            m.RoadDistanceKm, m.TerrainFactor, m.CutOffTime, m.MinHours, m.MaxHours, m.PromisedDays, m.SlaPenaltyPct, m.IsActive);

    private static string? ValidateGate(BorderGateUpsertDto dto)
    {
        if (string.IsNullOrWhiteSpace(dto.Code) || string.IsNullOrWhiteSpace(dto.Name))
            return "Cần nhập Mã và Tên cửa khẩu/cảng.";
        if (string.IsNullOrWhiteSpace(dto.ProvinceCode))
            return "Cần chọn Tỉnh/TP trực thuộc.";
        if (!ValidGateStates.Contains(dto.OperationalState?.Trim()))
            return $"Trạng thái không hợp lệ. Chấp nhận: {string.Join(", ", ValidGateStates)}.";
        if (dto.AvgClearanceHours < 0 || dto.CongestionDelayHours < 0 || dto.ClearanceFeeVnd < 0)
            return "Thời gian và phí thông quan không được âm.";
        return null;
    }

    private static string? ValidateZone(FreightRateZoneDto dto)
    {
        if (string.IsNullOrWhiteSpace(dto.ZoneCode) || string.IsNullOrWhiteSpace(dto.Name))
            return "Cần nhập Mã vùng cước và Tên vùng cước.";
        if (dto.VolumetricDivisor < 1000 || dto.VolumetricDivisor > 10000)
            return "Hệ số quy đổi thể tích (DIM) hợp lệ từ 1000 đến 10000 (thường 5000 hoặc 6000).";
        if (dto.BaseRateVnd < 0 || dto.PerExtraKgVnd < 0 || dto.MinFeeVnd < 0 || dto.OdaSurchargeVnd < 0 || dto.FuelSurchargePct < 0 || dto.CodFeePct < 0)
            return "Đơn giá và phụ phí không được âm.";
        return null;
    }

    private async Task<string?> ValidateLeadTimeAsync(LeadTimeUpsertDto dto)
    {
        if (string.IsNullOrWhiteSpace(dto.OriginProvinceCode) || string.IsNullOrWhiteSpace(dto.DestProvinceCode))
            return "Cần chọn Tỉnh xuất phát và Tỉnh đích.";
        if (!await db.Provinces.AnyAsync(p => p.Code == dto.OriginProvinceCode.Trim()))
            return $"Không tìm thấy tỉnh xuất phát \"{dto.OriginProvinceCode}\".";
        if (!await db.Provinces.AnyAsync(p => p.Code == dto.DestProvinceCode.Trim()))
            return $"Không tìm thấy tỉnh đích \"{dto.DestProvinceCode}\".";
        if (dto.RoadDistanceKm <= 0 || dto.TerrainFactor <= 0 || dto.MinHours < 0 || dto.MaxHours < dto.MinHours || dto.PromisedDays < 1)
            return "Cự ly, hệ số địa hình, khoảng giờ (Min <= Max) và số ngày cam kết phải hợp lệ.";
        return null;
    }

    private static string NormalizeServiceLevel(string? svc)
    {
        var s = (svc ?? "").Trim();
        if (s.Equals("Express", StringComparison.OrdinalIgnoreCase)) return "Express";
        if (s.Equals("Cold", StringComparison.OrdinalIgnoreCase)) return "Cold";
        return "Standard";
    }

    private static double HaversineKm(double lat1, double lon1, double lat2, double lon2)
    {
        const double R = 6371.0;
        double dLat = (lat2 - lat1) * Math.PI / 180.0;
        double dLon = (lon2 - lon1) * Math.PI / 180.0;
        double a = Math.Sin(dLat / 2) * Math.Sin(dLat / 2)
                 + Math.Cos(lat1 * Math.PI / 180.0) * Math.Cos(lat2 * Math.PI / 180.0)
                 * Math.Sin(dLon / 2) * Math.Sin(dLon / 2);
        return R * 2 * Math.Atan2(Math.Sqrt(a), Math.Sqrt(1 - a));
    }
}
