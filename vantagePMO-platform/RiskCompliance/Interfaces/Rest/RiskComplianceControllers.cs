using System.Net.Mime;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Swashbuckle.AspNetCore.Annotations;
using vantagePMO_platform.Iam.Infrastructure.Pipeline.Middleware.Attributes;
using vantagePMO_platform.RiskCompliance.Application.CommandServices;
using vantagePMO_platform.RiskCompliance.Application.QueryServices;
using vantagePMO_platform.RiskCompliance.Domain.Model.Aggregates;
using vantagePMO_platform.RiskCompliance.Domain.Model.Queries;
using vantagePMO_platform.RiskCompliance.Interfaces.Rest.Resources;
using vantagePMO_platform.RiskCompliance.Interfaces.Rest.Transform;
using vantagePMO_platform.Shared.Infrastructure.Persistence.EntityFrameworkCore.Configuration;

namespace vantagePMO_platform.RiskCompliance.Interfaces.Rest;

[AllowAnonymous]
[ApiController]
[Route("api/v1/risks")]
[Produces(MediaTypeNames.Application.Json)]
[SwaggerTag("Risk register")]
public class RisksController(
    IRiskCommandService riskCommandService,
    IRiskComplianceQueryService riskComplianceQueryService,
    AppDbContext dbContext) : ControllerBase
{
    [HttpGet]
    [SwaggerOperation(Summary = "Get all risks", OperationId = "GetAllRisks")]
    [SwaggerResponse(StatusCodes.Status200OK, "Risks found.", typeof(IEnumerable<RiskResource>))]
    public async Task<IActionResult> GetAll(
        [FromQuery] string? segment,
        CancellationToken cancellationToken)
    {
        var risks = await riskComplianceQueryService.Handle(new GetAllRisksQuery(segment), cancellationToken);
        return Ok(RiskComplianceResourceFromEntityAssembler.ToResources(risks));
    }

    [HttpGet("{id:int}")]
    [SwaggerOperation(Summary = "Get a risk by ID", OperationId = "GetRiskById")]
    [SwaggerResponse(StatusCodes.Status200OK, "Risk found.", typeof(RiskResource))]
    [SwaggerResponse(StatusCodes.Status404NotFound, "Risk not found.")]
    public async Task<IActionResult> GetById(int id, CancellationToken cancellationToken)
    {
        var risk = await dbContext.Set<RiskItem>()
            .AsNoTracking()
            .FirstOrDefaultAsync(item => item.Id == id, cancellationToken);

        if (risk is null)
        {
            return Problem(
                statusCode: StatusCodes.Status404NotFound,
                title: "Risk not found.",
                detail: $"Risk {id} was not found.");
        }

        return Ok(RiskComplianceResourceFromEntityAssembler.ToResource(risk));
    }

    [HttpPost]
    [SwaggerOperation(Summary = "Create a risk", OperationId = "CreateRisk")]
    [SwaggerResponse(StatusCodes.Status201Created, "Risk created.", typeof(RiskResource))]
    [SwaggerResponse(StatusCodes.Status400BadRequest, "Invalid risk data.")]
    public async Task<IActionResult> Create(
        [FromBody] CreateRiskResource resource,
        CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(resource.Description))
        {
            return Problem(
                statusCode: StatusCodes.Status400BadRequest,
                title: "Invalid risk data.",
                detail: "Description is required.");
        }

        var command = RiskCommandFromResourceAssembler.ToCommand(resource);
        var risk = await riskCommandService.CreateAsync(command, cancellationToken);
        var response = RiskComplianceResourceFromEntityAssembler.ToResource(risk);

        return Created($"/api/v1/risks/{risk.Id}", response);
    }

    [HttpPut("{id:int}")]
    [SwaggerOperation(Summary = "Update a risk", OperationId = "UpdateRisk")]
    [SwaggerResponse(StatusCodes.Status200OK, "Risk updated.", typeof(RiskResource))]
    [SwaggerResponse(StatusCodes.Status404NotFound, "Risk not found.")]
    public async Task<IActionResult> Update(
        int id,
        [FromBody] UpdateRiskResource resource,
        CancellationToken cancellationToken)
    {
        var command = RiskCommandFromResourceAssembler.ToCommand(id, resource);
        var risk = await riskCommandService.UpdateAsync(command, cancellationToken);
        if (risk is null)
        {
            return Problem(
                statusCode: StatusCodes.Status404NotFound,
                title: "Risk not found.",
                detail: $"Risk {id} was not found.");
        }

        return Ok(RiskComplianceResourceFromEntityAssembler.ToResource(risk));
    }

    [HttpDelete("{id:int}")]
    [SwaggerOperation(Summary = "Delete a risk", OperationId = "DeleteRisk")]
    [SwaggerResponse(StatusCodes.Status204NoContent, "Risk deleted.")]
    [SwaggerResponse(StatusCodes.Status404NotFound, "Risk not found.")]
    public async Task<IActionResult> Delete(int id, CancellationToken cancellationToken)
    {
        var deleted = await riskCommandService.DeleteAsync(id, cancellationToken);
        if (!deleted)
        {
            return Problem(
                statusCode: StatusCodes.Status404NotFound,
                title: "Risk not found.",
                detail: $"Risk {id} was not found.");
        }

        return NoContent();
    }
}

[AllowAnonymous]
[ApiController]
[Route("api/v1/risk-matrix")]
[Produces(MediaTypeNames.Application.Json)]
[SwaggerTag("Risk matrix")]
public class RiskMatrixController(IRiskComplianceQueryService riskComplianceQueryService) : ControllerBase
{
    [HttpGet]
    [SwaggerOperation(Summary = "Get risk matrices", OperationId = "GetAllRiskMatrices")]
    [SwaggerResponse(StatusCodes.Status200OK, "Risk matrices found.", typeof(IEnumerable<RiskMatrixResource>))]
    public async Task<IActionResult> GetAll(CancellationToken cancellationToken)
    {
        var matrices = await riskComplianceQueryService.Handle(new GetAllRiskMatricesQuery(), cancellationToken);
        return Ok(RiskComplianceResourceFromEntityAssembler.ToResources(matrices));
    }
}

[AllowAnonymous]
[ApiController]
[Route("api/v1/compliance-metrics")]
[Produces(MediaTypeNames.Application.Json)]
[SwaggerTag("Compliance metrics")]
public class ComplianceMetricsController(IRiskComplianceQueryService riskComplianceQueryService) : ControllerBase
{
    [HttpGet]
    [SwaggerOperation(Summary = "Get compliance metrics", OperationId = "GetAllComplianceMetrics")]
    [SwaggerResponse(StatusCodes.Status200OK, "Compliance metrics found.", typeof(IEnumerable<ComplianceMetricsResource>))]
    public async Task<IActionResult> GetAll(CancellationToken cancellationToken)
    {
        var metrics = await riskComplianceQueryService.Handle(new GetAllComplianceMetricsQuery(), cancellationToken);
        return Ok(RiskComplianceResourceFromEntityAssembler.ToResources(metrics));
    }
}
