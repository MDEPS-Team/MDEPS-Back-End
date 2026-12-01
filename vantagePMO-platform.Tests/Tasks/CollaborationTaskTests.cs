using Microsoft.EntityFrameworkCore;
using vantagePMO_platform.TaskCollaboration.Application.Internal.CommandServices;
using vantagePMO_platform.TaskCollaboration.Domain.Model.Aggregates;
using vantagePMO_platform.TaskCollaboration.Domain.Model.Commands;
using vantagePMO_platform.TaskCollaboration.Infrastructure.Persistence.EntityFrameworkCore.Repositories;
using vantagePMO_platform.Shared.Infrastructure.Persistence.EntityFrameworkCore.Repositories;
using vantagePMO_platform.Tests.Support;
using vantagePMO_platform.TaskCollaboration.Interfaces.Rest.Resources;
using vantagePMO_platform.TaskCollaboration.Interfaces.Rest.Transform;

namespace vantagePMO_platform.Tests.Tasks;

public class CollaborationTaskTests
{
    [Theory]
    [InlineData(null, 0)]
    [InlineData(false, 0)]
    [InlineData(true, 100)]
    public void Resource_DefaultsStatusPriorityAndProgress(bool? completed, int progress)
    {
        var resource = new CreateCollaborationTaskResource(null, null, "Review", null, null, null, null,
            null, null, null, completed, null, null, null, null, null);
        var command = CollaborationTaskCommandFromResourceAssembler.ToCreateCommand(resource);
        Assert.Equal("todo", command.Status);
        Assert.Equal("medium", command.Priority);
        Assert.Equal(progress, command.Progress);
        Assert.Equal(completed ?? false, command.Completed);
        Assert.Equal(0, command.BoardId);
        Assert.Equal(0, command.Comments);
        Assert.Equal(0, command.Attachments);
        Assert.Equal(35, CollaborationTaskCommandFromResourceAssembler.ToCreateCommand(resource with { Progress = 35 }).Progress);
    }

    private static CreateCollaborationTaskCommand Command(string title = "Review") =>
        new(1, null, title, null, null, null, null, "todo", "medium", null, false, 0, 0, null, 0, null);

    [Fact]
    public void Creation_UsesDefaultsForOptionalFields()
    {
        var task = new CollaborationTask(Command());
        Assert.Equal(string.Empty, task.Project);
        Assert.Equal(string.Empty, task.Description);
        Assert.Equal(string.Empty, task.Assignee);
        Assert.Equal(string.Empty, task.DueDate);
        Assert.Equal("#6b7280", task.AssigneeColor);
        Assert.Equal("#6b7280", task.PriorityColor);
        Assert.False(task.Completed);
        Assert.Equal(0, task.Progress);
    }

    [Theory]
    [InlineData("")]
    [InlineData(" ")]
    [InlineData("\t")]
    public async Task Create_RejectsBlankTitlesWithoutPersisting(string title)
    {
        await using var db = TestDb.Create();
        var service = new CollaborationTaskCommandService(new CollaborationTaskRepository(db), new UnitOfWork(db));
        Assert.Null(await service.CreateAsync(Command(title)));
        Assert.Empty(await db.Set<CollaborationTask>().ToListAsync());
        Assert.False(db.ChangeTracker.HasChanges());
    }

    [Fact]
    public async Task Create_PersistsValidTask()
    {
        await using var db = TestDb.Create();
        var service = new CollaborationTaskCommandService(new CollaborationTaskRepository(db), new UnitOfWork(db));
        var task = await service.CreateAsync(Command());
        Assert.NotNull(task);
        db.ChangeTracker.Clear();
        var persisted = await db.Set<CollaborationTask>().SingleAsync();
        Assert.Equal(task.Id, persisted.Id);
        Assert.Equal("Review", persisted.Title);
    }

    [Fact]
    public async Task Update_RejectsBlankTitleAndPreservesExistingTask()
    {
        await using var db = TestDb.Create();
        var service = new CollaborationTaskCommandService(new CollaborationTaskRepository(db), new UnitOfWork(db));
        var task = (await service.CreateAsync(Command()))!;
        var update = new UpdateCollaborationTaskCommand(task.Id, 1, null, " ", null, null, null, null,
            "done", "high", null, true, 0, 0, null, 100, null);
        Assert.Null(await service.UpdateAsync(update));
        db.ChangeTracker.Clear();
        var persisted = await db.Set<CollaborationTask>().SingleAsync();
        Assert.Equal("Review", persisted.Title);
        Assert.False(persisted.Completed);
    }
}
