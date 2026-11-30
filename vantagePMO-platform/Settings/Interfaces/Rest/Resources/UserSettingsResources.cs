namespace vantagePMO_platform.Settings.Interfaces.Rest.Resources;

public record UserSettingsResource(
    int Id,
    int UserId,
    string Theme,
    string Language,
    string TimeZone,
    string Methodology,
    string SummaryFrequency,
    bool DarkMode,
    string DateFormat,
    string TimeFormat,
    string FirstDayOfWeek,
    string Currency,
    string AccentColor,
    string Density,
    bool EmailNotifications,
    bool PushNotifications,
    bool WeeklyDigest,
    bool MentionAlerts,
    bool TwoFactorEnabled,
    string ProfileVisibility,
    string DisplayName,
    string JobTitle,
    string Bio,
    string Phone,
    string Department,
    string UpdatedAt);

public class UpdateUserSettingsResource
{
    public int? Id { get; init; }
    public int? UserId { get; init; }
    public string? TimeZone { get; init; }
    public string? Methodology { get; init; }
    public string? SummaryFrequency { get; init; }
    public bool? DarkMode { get; init; }
    public string? Language { get; init; }

    // Legacy fields remain optional so existing web clients keep working.
    public string? Theme { get; init; }
    public string? DateFormat { get; init; }
    public string? TimeFormat { get; init; }
    public string? FirstDayOfWeek { get; init; }
    public string? Currency { get; init; }
    public string? AccentColor { get; init; }
    public string? Density { get; init; }
    public bool? EmailNotifications { get; init; }
    public bool? PushNotifications { get; init; }
    public bool? WeeklyDigest { get; init; }
    public bool? MentionAlerts { get; init; }
    public bool? TwoFactorEnabled { get; init; }
    public string? ProfileVisibility { get; init; }
    public string? DisplayName { get; init; }
    public string? JobTitle { get; init; }
    public string? Bio { get; init; }
    public string? Phone { get; init; }
    public string? Department { get; init; }
    public string? UpdatedAt { get; init; }
}
