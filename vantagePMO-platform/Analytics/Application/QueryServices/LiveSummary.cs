namespace vantagePMO_platform.Analytics.Application.QueryServices;

public record LiveProjectBreakdown(
    int Id,
    string Name,
    string Status,
    int Progress,
    int TotalTasks,
    int CompletedTasks,
    int OpenRisks);

public record LiveSummary(
    int TotalProjects,
    int HealthyProjects,
    int AtRiskProjects,
    int AverageProgress,
    int TotalTasks,
    int CompletedTasks,
    int PendingTasks,
    int TotalRisks,
    int OpenRisks,
    int HighSeverityRisks,
    IReadOnlyList<LiveProjectBreakdown> ProjectsBreakdown);
