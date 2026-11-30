using vantagePMO_platform.RiskCompliance.Domain.Model.Aggregates;
using vantagePMO_platform.RiskCompliance.Domain.Model.Commands;
using vantagePMO_platform.RiskCompliance.Interfaces.Rest.Resources;

namespace vantagePMO_platform.RiskCompliance.Interfaces.Rest.Transform;

public static class RiskComplianceResourceFromEntityAssembler
{
    public static RiskResource ToResource(RiskItem entity) =>
        new(
            entity.Id,
            entity.RiskId,
            entity.Description,
            entity.Severity,
            entity.Likelihood,
            entity.Impact,
            entity.Status,
            entity.AuditTrail,
            entity.AuditDate,
            entity.FlaggedBy,
            entity.DaysOpen,
            entity.HasActionPlan,
            entity.Segment,
            entity.ControlLog);

    public static IEnumerable<RiskResource> ToResources(IEnumerable<RiskItem> entities) =>
        entities.Select(ToResource);

    public static RiskMatrixResource ToResource(RiskMatrix entity) =>
        new(
            entity.Id,
            entity.Segment,
            entity.Environment,
            entity.HeatmapCells
                .Select(cell => new HeatmapCellResource(cell.Impact, cell.Likelihood, cell.Value, cell.Level))
                .ToList());

    public static IEnumerable<RiskMatrixResource> ToResources(IEnumerable<RiskMatrix> entities) =>
        entities.Select(ToResource);

    public static ComplianceMetricsResource ToResource(ComplianceMetrics entity) =>
        new(
            entity.Id,
            entity.IntegrityPulse,
            entity.IntegrityDelta,
            entity.DocCompliance,
            entity.SlaCompliance,
            entity.SystemIntegrityAlerts
                .Select(alert => new SystemIntegrityAlertResource(
                    alert.Id,
                    alert.Code,
                    alert.Title,
                    alert.Description,
                    alert.Severity,
                    alert.Time,
                    alert.Status))
                .ToList());

    public static IEnumerable<ComplianceMetricsResource> ToResources(IEnumerable<ComplianceMetrics> entities) =>
        entities.Select(ToResource);
}

public static class RiskCommandFromResourceAssembler
{
    public static CreateRiskCommand ToCommand(CreateRiskResource resource)
    {
        var now = DateTime.UtcNow;

        return new CreateRiskCommand(
            string.IsNullOrWhiteSpace(resource.RiskId)
                ? $"RSK-{now:yyyyMMddHHmmss}"
                : resource.RiskId.Trim(),
            resource.Description!.Trim(),
            string.IsNullOrWhiteSpace(resource.Severity) ? "Medium" : resource.Severity.Trim(),
            string.IsNullOrWhiteSpace(resource.Likelihood) ? "Possible" : resource.Likelihood.Trim(),
            string.IsNullOrWhiteSpace(resource.Impact) ? "Medium" : resource.Impact.Trim(),
            string.IsNullOrWhiteSpace(resource.Status) ? "Open" : resource.Status.Trim(),
            string.IsNullOrWhiteSpace(resource.AuditTrail) ? "Created from mobile" : resource.AuditTrail.Trim(),
            string.IsNullOrWhiteSpace(resource.AuditDate) ? now.ToString("yyyy-MM-dd") : resource.AuditDate.Trim(),
            string.IsNullOrWhiteSpace(resource.FlaggedBy) ? "Mobile PMO" : resource.FlaggedBy.Trim(),
            resource.DaysOpen ?? 0,
            resource.HasActionPlan ?? false,
            string.IsNullOrWhiteSpace(resource.Segment) ? "General" : resource.Segment.Trim(),
            resource.ControlLog?.Trim() ?? string.Empty);
    }

    public static UpdateRiskCommand ToCommand(int id, UpdateRiskResource resource) =>
        new(
            id,
            resource.Description?.Trim(),
            resource.Severity?.Trim(),
            resource.Likelihood?.Trim(),
            resource.Impact?.Trim(),
            resource.Status?.Trim(),
            resource.HasActionPlan,
            resource.Segment?.Trim(),
            resource.ControlLog?.Trim());
}
