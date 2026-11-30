using vantagePMO_platform.Settings.Domain.Model.Aggregates;
using vantagePMO_platform.Settings.Domain.Model.Commands;
using vantagePMO_platform.Settings.Interfaces.Rest.Resources;

namespace vantagePMO_platform.Settings.Interfaces.Rest.Transform;

public static class UserSettingsResourceFromEntityAssembler
{
    public static UserSettingsResource ToResourceFromEntity(UserSettings settings) =>
        new(
            settings.Id,
            settings.UserId,
            settings.Theme,
            settings.Language,
            settings.Timezone,
            settings.Methodology,
            settings.SummaryFrequency,
            settings.DarkMode,
            settings.DateFormat,
            settings.TimeFormat,
            settings.FirstDayOfWeek,
            settings.Currency,
            settings.AccentColor,
            settings.Density,
            settings.EmailNotifications,
            settings.PushNotifications,
            settings.WeeklyDigest,
            settings.MentionAlerts,
            settings.TwoFactorEnabled,
            settings.ProfileVisibility,
            settings.DisplayName,
            settings.JobTitle,
            settings.Bio,
            settings.Phone,
            settings.Department,
            settings.UpdatedAt);
}

public static class UpdateUserSettingsCommandFromResourceAssembler
{
    public static UpdateUserSettingsCommand ToCommandFromResource(
        UpdateUserSettingsResource resource,
        UserSettings current) =>
        new(
            resource.Theme ?? current.Theme,
            resource.Language ?? current.Language,
            resource.TimeZone ?? current.Timezone,
            resource.DateFormat ?? current.DateFormat,
            resource.TimeFormat ?? current.TimeFormat,
            resource.FirstDayOfWeek ?? current.FirstDayOfWeek,
            resource.Currency ?? current.Currency,
            resource.AccentColor ?? current.AccentColor,
            resource.Density ?? current.Density,
            resource.EmailNotifications ?? current.EmailNotifications,
            resource.PushNotifications ?? current.PushNotifications,
            resource.WeeklyDigest ?? current.WeeklyDigest,
            resource.MentionAlerts ?? current.MentionAlerts,
            resource.TwoFactorEnabled ?? current.TwoFactorEnabled,
            resource.ProfileVisibility ?? current.ProfileVisibility,
            resource.DisplayName ?? current.DisplayName,
            resource.JobTitle ?? current.JobTitle,
            resource.Bio ?? current.Bio,
            resource.Phone ?? current.Phone,
            resource.Department ?? current.Department,
            DateTime.UtcNow.ToString("yyyy-MM-dd"));
}
