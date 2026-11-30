using vantagePMO_platform.Projects.Domain.Model.Aggregates;
using vantagePMO_platform.Projects.Domain.Model.Commands;
using vantagePMO_platform.Projects.Infrastructure.Persistence.EntityFrameworkCore.Repositories;
using vantagePMO_platform.Tests.Support;

namespace vantagePMO_platform.Tests.Projects;

public class ProjectTests
{
    private static Project Create(string name, int userId) => new(new CreateProjectCommand(
        name, null, null, 0, null, null, null, null, null, userId, null, null));

    [Fact]
    public void Creation_TrimsNameAndProvidesOptionalDefaults()
    {
        var project = Create(" Migration ", 42);
        Assert.Equal("Migration", project.Name);
        Assert.Equal(42, project.UserId);
        Assert.Equal("healthy", project.Status);
        Assert.Equal(string.Empty, project.Description);
        Assert.Empty(project.TeamMembers);
        Assert.Empty(project.Milestones);
    }

    [Fact]
    public async Task Repository_FiltersByOwnerAndOrdersNewestIdFirst()
    {
        await using var db = TestDb.Create();
        var first = Create("First", 42);
        var other = Create("Other owner", 77);
        var last = Create("Last", 42);
        db.AddRange(first, other, last);
        await db.SaveChangesAsync();
        db.ChangeTracker.Clear();
        var repository = new ProjectRepository(db);

        Assert.Equal(new[] { last.Id, first.Id }, (await repository.FindByUserIdAsync(42)).Select(p => p.Id));
        Assert.Equal(new[] { last.Id, other.Id, first.Id }, (await repository.ListOrderedAsync()).Select(p => p.Id));
        Assert.Empty(await repository.FindByUserIdAsync(999));
    }
}
