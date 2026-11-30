using Microsoft.EntityFrameworkCore;
using vantagePMO_platform.Analytics.Application.QueryServices;
using vantagePMO_platform.Analytics.Domain.Model.Queries;
using vantagePMO_platform.Analytics.Domain.Repositories;
using vantagePMO_platform.Projects.Domain.Model.Aggregates;
using vantagePMO_platform.RiskCompliance.Domain.Model.Aggregates;
using vantagePMO_platform.Shared.Infrastructure.Persistence.EntityFrameworkCore.Configuration;
using vantagePMO_platform.TaskCollaboration.Domain.Model.Aggregates;

namespace vantagePMO_platform.Analytics.Application.Internal.QueryServices;

public class AnalyticsDashboardQueryService(
    IAnalyticsDashboardRepository analyticsDashboardRepository,
    AppDbContext dbContext)
    : IAnalyticsDashboardQueryService
{
    public async Task<IReadOnlyList<Domain.Model.Aggregates.AnalyticsDashboard>> Handle(
        GetAllAnalyticsDashboardsQuery query,
        CancellationToken cancellationToken = default)
    {
        return await analyticsDashboardRepository.ListOrderedAsync(cancellationToken);
    }

    public async Task<LiveSummary> GetLiveSummaryAsync(
        int? userId,
        CancellationToken cancellationToken = default)
    {
        var projectsQuery = dbContext.Set<Project>().AsNoTracking();
        if (userId is > 0)
            projectsQuery = projectsQuery.Where(project => project.UserId == userId.Value);

        var projects = await projectsQuery
            .OrderByDescending(project => project.Id)
            .ToListAsync(cancellationToken);

        var tasks = await dbContext.Set<CollaborationTask>()
            .AsNoTracking()
            .ToListAsync(cancellationToken);

        var risks = await dbContext.Set<RiskItem>()
            .AsNoTracking()
            .ToListAsync(cancellationToken);

        if (userId is > 0)
        {
            var projectNames = projects
                .Select(project => project.Name)
                .ToHashSet(StringComparer.OrdinalIgnoreCase);

            tasks = tasks
                .Where(task => projectNames.Contains(task.Project))
                .ToList();

            risks = risks
                .Where(risk => projectNames.Contains(risk.Segment))
                .ToList();
        }

        var atRiskProjects = projects.Count(project => IsAtRiskProject(project.Status));
        var completedTasks = tasks.Count(task => task.Completed);
        var openRisks = risks.Count(risk => IsOpenRisk(risk.Status));

        var breakdown = projects.Select(project =>
        {
            var projectTasks = tasks
                .Where(task => string.Equals(task.Project, project.Name, StringComparison.OrdinalIgnoreCase))
                .ToList();
            var projectRisks = risks
                .Where(risk => string.Equals(risk.Segment, project.Name, StringComparison.OrdinalIgnoreCase))
                .ToList();

            return new LiveProjectBreakdown(
                project.Id,
                project.Name,
                project.Status,
                project.Progress,
                projectTasks.Count,
                projectTasks.Count(task => task.Completed),
                projectRisks.Count(risk => IsOpenRisk(risk.Status)));
        }).ToList();

        return new LiveSummary(
            projects.Count,
            projects.Count - atRiskProjects,
            atRiskProjects,
            projects.Count == 0
                ? 0
                : (int)Math.Round(projects.Average(project => project.Progress)),
            tasks.Count,
            completedTasks,
            tasks.Count - completedTasks,
            risks.Count,
            openRisks,
            risks.Count(risk => IsHighSeverityRisk(risk.Severity)),
            breakdown);
    }

    private static bool IsAtRiskProject(string? status) =>
        status?.Trim().ToLowerInvariant() is "at risk" or "at-risk" or "warning" or "critical";

    private static bool IsOpenRisk(string? status) =>
        string.Equals(status?.Trim(), "open", StringComparison.OrdinalIgnoreCase);

    private static bool IsHighSeverityRisk(string? severity) =>
        severity?.Trim().ToLowerInvariant() is "high" or "critical";
}
