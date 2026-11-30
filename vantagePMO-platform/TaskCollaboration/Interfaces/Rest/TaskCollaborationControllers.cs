using System.Net.Mime;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Swashbuckle.AspNetCore.Annotations;
using vantagePMO_platform.Dashboard.Application.QueryServices;
using vantagePMO_platform.Dashboard.Domain.Model.Queries;
using vantagePMO_platform.Dashboard.Interfaces.Rest.Transform;
using vantagePMO_platform.Iam.Infrastructure.Pipeline.Middleware.Attributes;
using vantagePMO_platform.TaskCollaboration.Application.CommandServices;
using vantagePMO_platform.TaskCollaboration.Application.QueryServices;
using vantagePMO_platform.TaskCollaboration.Domain.Model.Aggregates;
using vantagePMO_platform.TaskCollaboration.Domain.Model.Queries;
using vantagePMO_platform.TaskCollaboration.Interfaces.Rest.Resources;
using vantagePMO_platform.TaskCollaboration.Interfaces.Rest.Transform;
using vantagePMO_platform.Shared.Infrastructure.Persistence.EntityFrameworkCore.Configuration;

namespace vantagePMO_platform.TaskCollaboration.Interfaces.Rest;

[AllowAnonymous]
[ApiController]
[Route("api/v1/boards")]
[Produces(MediaTypeNames.Application.Json)]
[SwaggerTag("Team boards")]
public class BoardsController(IBoardQueryService boardQueryService) : ControllerBase
{
    [HttpGet]
    [SwaggerOperation(Summary = "Get all boards", OperationId = "GetAllBoards")]
    public async Task<IActionResult> GetAll(CancellationToken cancellationToken)
    {
        var boards = await boardQueryService.Handle(new GetAllBoardsQuery(), cancellationToken);
        return Ok(TaskCollaborationResourceFromEntityAssembler.ToResources(boards));
    }
}

[AllowAnonymous]
[ApiController]
[Route("api/v1/board-members")]
[Produces(MediaTypeNames.Application.Json)]
[SwaggerTag("Board members")]
public class BoardMembersController(IBoardMemberQueryService boardMemberQueryService) : ControllerBase
{
    [HttpGet]
    [SwaggerOperation(Summary = "Get board members by board", OperationId = "GetBoardMembers")]
    public async Task<IActionResult> GetByBoard([FromQuery] int boardId, CancellationToken cancellationToken)
    {
        var members = await boardMemberQueryService.Handle(new GetBoardMembersByBoardQuery(boardId), cancellationToken);
        return Ok(TaskCollaborationResourceFromEntityAssembler.ToResources(members));
    }
}

[AllowAnonymous]
[ApiController]
[Route("api/v1/tasks")]
[Produces(MediaTypeNames.Application.Json)]
[SwaggerTag("Team board tasks")]
public class CollaborationTasksController(
    ICollaborationTaskCommandService collaborationTaskCommandService,
    ICollaborationTaskQueryService collaborationTaskQueryService,
    IDashboardTaskQueryService dashboardTaskQueryService) : ControllerBase
{
    [HttpGet]
    [SwaggerOperation(Summary = "Get dashboard or collaboration tasks", OperationId = "GetCollaborationTasks")]
    public async Task<IActionResult> GetAll(
        [FromQuery] int? boardId,
        [FromQuery] string? scope,
        CancellationToken cancellationToken)
    {
        if (string.Equals(scope, "collaboration", StringComparison.OrdinalIgnoreCase) || boardId.HasValue)
        {
            var tasks = await collaborationTaskQueryService.Handle(new GetCollaborationTasksQuery(boardId), cancellationToken);
            return Ok(TaskCollaborationResourceFromEntityAssembler.ToResources(tasks));
        }

        var dashboardTasks = await dashboardTaskQueryService.Handle(new GetAllDashboardTasksQuery(), cancellationToken);
        return Ok(DashboardTaskResourceFromEntityAssembler.ToResourcesFromEntities(dashboardTasks));
    }

    [HttpPost]
    [SwaggerOperation(Summary = "Create a collaboration task", OperationId = "CreateCollaborationTask")]
    public async Task<IActionResult> Create(
        [FromBody] CreateCollaborationTaskResource resource,
        CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(resource.Title))
        {
            return Problem(
                statusCode: StatusCodes.Status400BadRequest,
                title: "Invalid task data.",
                detail: "Title is required.");
        }

        var command = CollaborationTaskCommandFromResourceAssembler.ToCreateCommand(resource);
        var task = await collaborationTaskCommandService.CreateAsync(command, cancellationToken);
        if (task is null)
            return BadRequest("Could not create task.");

        return CreatedAtAction(nameof(GetAll), new { id = task.Id },
            TaskCollaborationResourceFromEntityAssembler.ToResource(task));
    }

    [HttpPut("{id:int}")]
    [SwaggerOperation(Summary = "Update a collaboration task", OperationId = "UpdateCollaborationTask")]
    public async Task<IActionResult> Update(
        int id,
        [FromBody] UpdateCollaborationTaskResource resource,
        CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(resource.Title))
        {
            return Problem(
                statusCode: StatusCodes.Status400BadRequest,
                title: "Invalid task data.",
                detail: "Title is required.");
        }

        var command = CollaborationTaskCommandFromResourceAssembler.ToUpdateCommand(id, resource);
        var task = await collaborationTaskCommandService.UpdateAsync(command, cancellationToken);
        if (task is null)
            return NotFound($"Task {id} was not found.");

        return Ok(TaskCollaborationResourceFromEntityAssembler.ToResource(task));
    }

    [HttpDelete("{id:int}")]
    [SwaggerOperation(Summary = "Delete a collaboration task", OperationId = "DeleteCollaborationTask")]
    public async Task<IActionResult> Delete(int id, CancellationToken cancellationToken)
    {
        var deleted = await collaborationTaskCommandService.DeleteAsync(id, cancellationToken);
        return deleted ? NoContent() : NotFound($"Task {id} was not found.");
    }
}

[AllowAnonymous]
[ApiController]
[Route("api/v1/collaboration-tasks")]
[Produces(MediaTypeNames.Application.Json)]
[SwaggerTag("Collaboration tasks for mobile clients")]
public class MobileCollaborationTasksController(
    ICollaborationTaskCommandService collaborationTaskCommandService,
    ICollaborationTaskQueryService collaborationTaskQueryService,
    AppDbContext dbContext) : ControllerBase
{
    [HttpGet]
    [SwaggerOperation(Summary = "Get collaboration tasks", OperationId = "GetMobileCollaborationTasks")]
    [SwaggerResponse(StatusCodes.Status200OK, "Collaboration tasks found.", typeof(IEnumerable<CollaborationTaskResource>))]
    public async Task<IActionResult> GetAll(
        [FromQuery] string? project,
        [FromQuery] int? boardId,
        CancellationToken cancellationToken)
    {
        var tasks = await collaborationTaskQueryService.Handle(
            new GetCollaborationTasksQuery(boardId, project),
            cancellationToken);

        return Ok(TaskCollaborationResourceFromEntityAssembler.ToResources(tasks));
    }

    [HttpGet("{id:int}")]
    [SwaggerOperation(Summary = "Get a collaboration task by ID", OperationId = "GetMobileCollaborationTaskById")]
    [SwaggerResponse(StatusCodes.Status200OK, "Collaboration task found.", typeof(CollaborationTaskResource))]
    [SwaggerResponse(StatusCodes.Status404NotFound, "Collaboration task not found.")]
    public async Task<IActionResult> GetById(int id, CancellationToken cancellationToken)
    {
        var task = await dbContext.Set<CollaborationTask>()
            .AsNoTracking()
            .FirstOrDefaultAsync(item => item.Id == id, cancellationToken);

        if (task is null)
        {
            return Problem(
                statusCode: StatusCodes.Status404NotFound,
                title: "Collaboration task not found.",
                detail: $"Collaboration task {id} was not found.");
        }

        return Ok(TaskCollaborationResourceFromEntityAssembler.ToResource(task));
    }

    [HttpPost]
    [SwaggerOperation(Summary = "Create a collaboration task", OperationId = "CreateMobileCollaborationTask")]
    [SwaggerResponse(StatusCodes.Status201Created, "Collaboration task created.", typeof(CollaborationTaskResource))]
    [SwaggerResponse(StatusCodes.Status400BadRequest, "Invalid task data.")]
    public async Task<IActionResult> Create(
        [FromBody] CreateCollaborationTaskResource resource,
        CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(resource.Title))
        {
            return Problem(
                statusCode: StatusCodes.Status400BadRequest,
                title: "Invalid task data.",
                detail: "Title is required.");
        }

        var command = CollaborationTaskCommandFromResourceAssembler.ToCreateCommand(resource);
        var task = await collaborationTaskCommandService.CreateAsync(command, cancellationToken);
        if (task is null)
        {
            return Problem(
                statusCode: StatusCodes.Status400BadRequest,
                title: "Invalid task data.",
                detail: "Could not create task.");
        }

        return CreatedAtAction(
            nameof(GetAll),
            new { id = task.Id },
            TaskCollaborationResourceFromEntityAssembler.ToResource(task));
    }

    [HttpPut("{id:int}")]
    [SwaggerOperation(Summary = "Update a collaboration task", OperationId = "UpdateMobileCollaborationTask")]
    [SwaggerResponse(StatusCodes.Status200OK, "Collaboration task updated.", typeof(CollaborationTaskResource))]
    [SwaggerResponse(StatusCodes.Status400BadRequest, "Invalid task data.")]
    [SwaggerResponse(StatusCodes.Status404NotFound, "Collaboration task not found.")]
    public async Task<IActionResult> Update(
        int id,
        [FromBody] UpdateCollaborationTaskResource resource,
        CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(resource.Title))
        {
            return Problem(
                statusCode: StatusCodes.Status400BadRequest,
                title: "Invalid task data.",
                detail: "Title is required.");
        }

        var command = CollaborationTaskCommandFromResourceAssembler.ToUpdateCommand(id, resource);
        var task = await collaborationTaskCommandService.UpdateAsync(command, cancellationToken);
        if (task is null)
            return NotFound($"Task {id} was not found.");

        return Ok(TaskCollaborationResourceFromEntityAssembler.ToResource(task));
    }

    [HttpDelete("{id:int}")]
    [SwaggerOperation(Summary = "Delete a collaboration task", OperationId = "DeleteMobileCollaborationTask")]
    [SwaggerResponse(StatusCodes.Status204NoContent, "Collaboration task deleted.")]
    [SwaggerResponse(StatusCodes.Status404NotFound, "Collaboration task not found.")]
    public async Task<IActionResult> Delete(int id, CancellationToken cancellationToken)
    {
        var deleted = await collaborationTaskCommandService.DeleteAsync(id, cancellationToken);
        return deleted ? NoContent() : NotFound($"Task {id} was not found.");
    }
}
