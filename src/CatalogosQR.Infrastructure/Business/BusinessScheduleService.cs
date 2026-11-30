using System.Globalization;
using CatalogosQR.Application.Business;
using CatalogosQR.Application.Common;
using CatalogosQR.Domain.Tenancy;
using CatalogosQR.Infrastructure.Persistence;
using CatalogosQR.Infrastructure.Tenancy;
using Microsoft.EntityFrameworkCore;

namespace CatalogosQR.Infrastructure.Schedules;

public sealed class BusinessScheduleService(
    CatalogosQrDbContext db,
    ITenantContext tenant) : IBusinessScheduleService
{
    private Guid TenantId => tenant.TenantId ?? throw new UnauthorizedAccessException("No hay un negocio activo en el contexto.");

    public async Task<BusinessScheduleResponse> GetScheduleAsync(int? year, int? month, CancellationToken ct)
    {
        var tenantId = TenantId;
        var business = await db.Businesses.AsNoTracking().SingleAsync(x => x.TenantId == tenantId, ct);
        var weekly = await db.BusinessOperatingHours.AsNoTracking()
            .OrderBy(x => x.DayOfWeek)
            .ToListAsync(ct);

        var weeklyDtos = BuildWeeklyDtos(weekly);

        var overridesQuery = db.BusinessScheduleOverrides.AsNoTracking().AsQueryable();
        if (year.HasValue && month.HasValue && month.Value is >= 1 and <= 12)
        {
            var start = new DateOnly(year.Value, month.Value, 1);
            var end = start.AddMonths(1);
            overridesQuery = overridesQuery.Where(x => x.Date >= start && x.Date < end);
        }

        var overrides = await overridesQuery
            .OrderBy(x => x.Date)
            .Select(x => new BusinessScheduleOverrideDto(
                x.Id,
                x.Date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
                x.IsOpen,
                x.OpenTime.HasValue ? x.OpenTime.Value.ToString("HH:mm", CultureInfo.InvariantCulture) : null,
                x.CloseTime.HasValue ? x.CloseTime.Value.ToString("HH:mm", CultureInfo.InvariantCulture) : null,
                x.Note))
            .ToListAsync(ct);

        return new BusinessScheduleResponse(business.EnforceOperatingHours, business.TimeZoneId, weeklyDtos, overrides);
    }

    public async Task<BusinessScheduleResponse> SaveWeeklyScheduleAsync(SaveWeeklyScheduleRequest request, CancellationToken ct)
    {
        var tenantId = TenantId;
        var business = await db.Businesses.SingleAsync(x => x.TenantId == tenantId, ct);
        if (request.WeeklyHours is null || request.WeeklyHours.Count == 0)
            throw new BusinessRuleException("Debes enviar al menos un día de horario semanal.");

        var existing = await db.BusinessOperatingHours.ToListAsync(ct);
        var byDay = existing.ToDictionary(x => x.DayOfWeek);
        var now = DateTime.UtcNow;

        foreach (var item in request.WeeklyHours)
        {
            if (item.DayOfWeek is < 0 or > 6)
                throw new BusinessRuleException("El día de la semana debe estar entre 0 (Domingo) y 6 (Sábado).");

            var open = ParseTime(item.OpenTime, "apertura");
            var close = ParseTime(item.CloseTime, "cierre");
            if (item.IsOpen && close <= open)
                throw new BusinessRuleException("La hora de cierre debe ser posterior a la hora de apertura.");

            var dayByte = (byte)item.DayOfWeek;
            if (!byDay.TryGetValue(dayByte, out var row))
            {
                row = new BusinessOperatingHour { TenantId = tenantId, BusinessId = business.Id, DayOfWeek = dayByte };
                db.BusinessOperatingHours.Add(row);
                byDay[dayByte] = row;
            }

            row.IsOpen = item.IsOpen;
            row.OpenTime = open;
            row.CloseTime = close;
            row.UpdatedAtUtc = now;
        }

        business.EnforceOperatingHours = request.EnforceOperatingHours;
        await db.SaveChangesAsync(ct);

        return await GetScheduleAsync(null, null, ct);
    }

    public async Task<BusinessScheduleOverrideDto> SaveOverrideAsync(SaveScheduleOverrideRequest request, CancellationToken ct)
    {
        var tenantId = TenantId;
        var business = await db.Businesses.AsNoTracking().SingleAsync(x => x.TenantId == tenantId, ct);

        if (!DateOnly.TryParseExact(request.Date?.Trim(), "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var date))
            throw new BusinessRuleException("La fecha debe tener el formato YYYY-MM-DD.");

        TimeOnly? open = null;
        TimeOnly? close = null;
        if (request.IsOpen)
        {
            open = ParseTime(request.OpenTime, "apertura");
            close = ParseTime(request.CloseTime, "cierre");
            if (close <= open)
                throw new BusinessRuleException("La hora de cierre debe ser posterior a la hora de apertura.");
        }

        var row = await db.BusinessScheduleOverrides.SingleOrDefaultAsync(x => x.Date == date, ct);
        if (row is null)
        {
            row = new BusinessScheduleOverride { TenantId = tenantId, BusinessId = business.Id, Date = date };
            db.BusinessScheduleOverrides.Add(row);
        }

        row.IsOpen = request.IsOpen;
        row.OpenTime = open;
        row.CloseTime = close;
        row.Note = string.IsNullOrWhiteSpace(request.Note) ? null : request.Note.Trim();
        row.UpdatedAtUtc = DateTime.UtcNow;

        await db.SaveChangesAsync(ct);

        return new BusinessScheduleOverrideDto(
            row.Id,
            row.Date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
            row.IsOpen,
            row.OpenTime?.ToString("HH:mm", CultureInfo.InvariantCulture),
            row.CloseTime?.ToString("HH:mm", CultureInfo.InvariantCulture),
            row.Note);
    }

    public async Task DeleteOverrideAsync(string dateStr, CancellationToken ct)
    {
        if (!DateOnly.TryParseExact(dateStr?.Trim(), "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var date))
            throw new BusinessRuleException("La fecha debe tener el formato YYYY-MM-DD.");

        var row = await db.BusinessScheduleOverrides.SingleOrDefaultAsync(x => x.Date == date, ct);
        if (row is not null)
        {
            db.BusinessScheduleOverrides.Remove(row);
            await db.SaveChangesAsync(ct);
        }
    }

    public async Task<PublicOperatingStatus> GetPublicOperatingStatusAsync(Guid tenantId, CancellationToken ct)
    {
        var business = await db.Businesses.IgnoreQueryFilters().AsNoTracking()
            .SingleOrDefaultAsync(x => x.TenantId == tenantId, ct);

        if (business is null || !business.EnforceOperatingHours)
            return new PublicOperatingStatus(false, true, null, null, null);

        var tz = ResolveTimeZone(business.TimeZoneId);
        var nowLocal = TimeZoneInfo.ConvertTimeFromUtc(DateTime.UtcNow, tz);
        var today = DateOnly.FromDateTime(nowLocal);
        var currentTime = TimeOnly.FromDateTime(nowLocal);

        var overrideRow = await db.BusinessScheduleOverrides.IgnoreQueryFilters().AsNoTracking()
            .SingleOrDefaultAsync(x => x.TenantId == tenantId && x.Date == today, ct);

        bool isOpenToday;
        TimeOnly? openTime;
        TimeOnly? closeTime;

        if (overrideRow is not null)
        {
            isOpenToday = overrideRow.IsOpen;
            openTime = overrideRow.OpenTime;
            closeTime = overrideRow.CloseTime;
        }
        else
        {
            var dayOfWeek = (byte)nowLocal.DayOfWeek;
            var weeklyRow = await db.BusinessOperatingHours.IgnoreQueryFilters().AsNoTracking()
                .SingleOrDefaultAsync(x => x.TenantId == tenantId && x.DayOfWeek == dayOfWeek, ct);

            if (weeklyRow is null)
            {
                // Si aún no hay filas configuradas para ese día, se permite operar.
                return new PublicOperatingStatus(true, true, null, null, null);
            }

            isOpenToday = weeklyRow.IsOpen;
            openTime = weeklyRow.OpenTime;
            closeTime = weeklyRow.CloseTime;
        }

        var openText = openTime?.ToString("HH:mm", CultureInfo.InvariantCulture);
        var closeText = closeTime?.ToString("HH:mm", CultureInfo.InvariantCulture);

        if (!isOpenToday || !openTime.HasValue || !closeTime.HasValue)
        {
            return new PublicOperatingStatus(
                true,
                false,
                null,
                null,
                "Hoy el negocio se encuentra cerrado. Por favor espera al siguiente día hábil para realizar tu pedido.");
        }

        var isOpenNow = currentTime >= openTime.Value && currentTime <= closeTime.Value;
        var message = isOpenNow
            ? null
            : $"El horario de atención del día de hoy es de {openText} a {closeText} hrs, por lo cual debes esperar al siguiente horario disponible para realizar tu pedido.";

        return new PublicOperatingStatus(true, isOpenNow, openText, closeText, message);
    }

    private static IReadOnlyList<BusinessOperatingHourDto> BuildWeeklyDtos(List<BusinessOperatingHour> existing)
    {
        var map = existing.ToDictionary(x => x.DayOfWeek);
        var order = new byte[] { 1, 2, 3, 4, 5, 6, 0 }; // Lunes .. Domingo
        var list = new List<BusinessOperatingHourDto>(7);

        foreach (var day in order)
        {
            if (map.TryGetValue(day, out var row))
            {
                list.Add(new BusinessOperatingHourDto(
                    day,
                    row.IsOpen,
                    row.OpenTime.ToString("HH:mm", CultureInfo.InvariantCulture),
                    row.CloseTime.ToString("HH:mm", CultureInfo.InvariantCulture)));
            }
            else
            {
                var defaultOpen = day is >= 1 and <= 5;
                list.Add(new BusinessOperatingHourDto(day, defaultOpen, "09:00", "21:00"));
            }
        }
        return list;
    }

    private static TimeOnly ParseTime(string? value, string label)
    {
        if (string.IsNullOrWhiteSpace(value) ||
            !TimeOnly.TryParseExact(value.Trim(), ["HH:mm", "H:mm"], CultureInfo.InvariantCulture, DateTimeStyles.None, out var parsed))
            throw new BusinessRuleException($"La hora de {label} no es válida (usa formato HH:mm).");
        return parsed;
    }

    private static TimeZoneInfo ResolveTimeZone(string? id)
    {
        var candidates = new[] { id, "America/Mexico_City", "Central Standard Time (Mexico)" };
        foreach (var candidate in candidates)
        {
            if (string.IsNullOrWhiteSpace(candidate)) continue;
            try { return TimeZoneInfo.FindSystemTimeZoneById(candidate); } catch { }
        }
        return TimeZoneInfo.Utc;
    }
}
