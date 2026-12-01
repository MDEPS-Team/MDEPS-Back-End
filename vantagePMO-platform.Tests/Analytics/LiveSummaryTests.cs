using vantagePMO_platform.Analytics.Application.Internal.QueryServices;
using vantagePMO_platform.Analytics.Infrastructure.Persistence.EntityFrameworkCore.Repositories;
using vantagePMO_platform.Projects.Domain.Model.Aggregates;
using vantagePMO_platform.Projects.Domain.Model.Commands;
using vantagePMO_platform.RiskCompliance.Domain.Model.Aggregates;
using vantagePMO_platform.TaskCollaboration.Domain.Model.Aggregates;
using vantagePMO_platform.TaskCollaboration.Domain.Model.Commands;
using vantagePMO_platform.Tests.Support;

namespace vantagePMO_platform.Tests.Analytics;

public class LiveSummaryTests
{
    private static Project Project(string name, int userId, int progress = 0, string status = "healthy") =>
        new(new CreateProjectCommand(name, null, null, progress, status, null, null, null, null, userId, null, null));

    private static CollaborationTask CreateTask(string project, bool completed) => new(new CreateCollaborationTaskCommand(
        1, project, "Review", null, null, null, null, completed ? "done" : "todo", "medium", null,
        completed, 0, 0, null, completed ? 100 : 0, null));

    private static RiskItem Risk(string project, string severity, string status = "open") =>
        new("R-1", "Delay", severity, "likely", "high", status, "", "", "", 0, false, project, "");

    [Theory]
    [InlineData(null)]
    [InlineData(42)]
    public async Task EmptyPortfolio_ReturnsZeroTotalsAndProgress(int? userId)
    {
        await using var db = TestDb.Create();
        var summary = await new AnalyticsDashboardQueryService(new AnalyticsDashboardRepository(db), db)
            .GetLiveSummaryAsync(userId);
        Assert.Equal(0, summary.TotalProjects);
        Assert.Equal(0, summary.HealthyProjects);
        Assert.Equal(0, summary.AtRiskProjects);
        Assert.Equal(0, summary.AverageProgress);
        Assert.Equal(0, summary.TotalTasks);
        Assert.Equal(0, summary.CompletedTasks);
        Assert.Equal(0, summary.PendingTasks);
        Assert.Equal(0, summary.TotalRisks);
        Assert.Equal(0, summary.OpenRisks);
        Assert.Equal(0, summary.HighSeverityRisks);
        Assert.Empty(summary.ProjectsBreakdown);
    }

    [Fact]
    public async Task ProjectWithoutTasks_ReturnsZeroTaskCounts()
    {
        await using var db = TestDb.Create();
        db.Add(Project("Migration", 42, 40));
        await db.SaveChangesAsync();
        var summary = await new AnalyticsDashboardQueryService(new AnalyticsDashboardRepository(db), db).GetLiveSummaryAsync(42);
        Assert.Equal(40, summary.AverageProgress);
        Assert.Equal(0, summary.TotalTasks);
        Assert.Equal(0, Assert.Single(summary.ProjectsBreakdown).CompletedTasks);
    }

    [Theory]
    [InlineData(false, 1, 1)]
    [InlineData(true, 2, 0)]
    public async Task Summary_CountsCompletedAndPendingTasks(bool secondCompleted, int completed, int pending)
    {
        await using var db = TestDb.Create();
        db.AddRange(Project("Migration", 42, 100), CreateTask("Migration", true), CreateTask("Migration", secondCompleted));
        await db.SaveChangesAsync();
        var summary = await new AnalyticsDashboardQueryService(new AnalyticsDashboardRepository(db), db).GetLiveSummaryAsync(42);
        Assert.Equal(2, summary.TotalTasks);
        Assert.Equal(completed, summary.CompletedTasks);
        Assert.Equal(pending, summary.PendingTasks);
        Assert.Equal(completed, Assert.Single(summary.ProjectsBreakdown).CompletedTasks);
    }

    [Fact]
    public async Task Summary_FiltersOwnersAndMatchesProjectNamesIgnoringCase()
    {
        await using var db = TestDb.Create();
        db.AddRange(Project("Migration", 42, 20, " AT-RISK "), Project("Finance", 42, 60), Project("Other", 77, 100),
            CreateTask("MIGRATION", true), CreateTask("Finance", false), CreateTask("Other", true),
            Risk("migration", " HIGH "), Risk("Finance", "low", "closed"), Risk("Other", "critical"));
        await db.SaveChangesAsync();
        var service = new AnalyticsDashboardQueryService(new AnalyticsDashboardRepository(db), db);
        var summary = await service.GetLiveSummaryAsync(42);
        Assert.Equal(2, summary.TotalProjects);
        Assert.Equal(1, summary.AtRiskProjects);
        Assert.Equal(1, summary.HealthyProjects);
        Assert.Equal(40, summary.AverageProgress);
        Assert.Equal(2, summary.TotalTasks);
        Assert.Equal(1, summary.CompletedTasks);
        Assert.Equal(2, summary.TotalRisks);
        Assert.Equal(1, summary.OpenRisks);
        Assert.Equal(1, summary.HighSeverityRisks);
        Assert.Equal(new[] { "Finance", "Migration" }, summary.ProjectsBreakdown.Select(p => p.Name));
        var migration = summary.ProjectsBreakdown.Single(p => p.Name == "Migration");
        Assert.Equal(1, migration.TotalTasks);
        Assert.Equal(1, migration.CompletedTasks);
        Assert.Equal(1, migration.OpenRisks);
        Assert.Equal(3, (await service.GetLiveSummaryAsync(null)).TotalProjects);
        Assert.Equal(0, (await service.GetLiveSummaryAsync(999)).TotalTasks);
    }
}
