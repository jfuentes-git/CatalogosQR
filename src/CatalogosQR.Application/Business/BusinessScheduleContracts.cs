using System.ComponentModel.DataAnnotations;

namespace CatalogosQR.Application.Business;

public sealed record BusinessOperatingHourDto(
    int DayOfWeek,
    bool IsOpen,
    string OpenTime,
    string CloseTime);

public sealed record BusinessScheduleOverrideDto(
    Guid Id,
    string Date,
    bool IsOpen,
    string? OpenTime,
    string? CloseTime,
    string? Note);

public sealed record BusinessScheduleResponse(
    bool EnforceOperatingHours,
    string TimeZoneId,
    IReadOnlyList<BusinessOperatingHourDto> WeeklyHours,
    IReadOnlyList<BusinessScheduleOverrideDto> Overrides);

public sealed record SaveWeeklyScheduleRequest(
    bool EnforceOperatingHours,
    [Required] IReadOnlyList<BusinessOperatingHourDto> WeeklyHours);

public sealed record SaveScheduleOverrideRequest(
    [Required] string Date,
    bool IsOpen,
    string? OpenTime,
    string? CloseTime,
    [MaxLength(200)] string? Note);

public sealed record PublicOperatingStatus(
    bool IsEnforced,
    bool IsOpenNow,
    string? TodayOpenTime,
    string? TodayCloseTime,
    string? Message);

public interface IBusinessScheduleService
{
    Task<BusinessScheduleResponse> GetScheduleAsync(int? year, int? month, CancellationToken ct);
    Task<BusinessScheduleResponse> SaveWeeklyScheduleAsync(SaveWeeklyScheduleRequest request, CancellationToken ct);
    Task<BusinessScheduleOverrideDto> SaveOverrideAsync(SaveScheduleOverrideRequest request, CancellationToken ct);
    Task DeleteOverrideAsync(string date, CancellationToken ct);
    Task<PublicOperatingStatus> GetPublicOperatingStatusAsync(Guid tenantId, CancellationToken ct);
}
