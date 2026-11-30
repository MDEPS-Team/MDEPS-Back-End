namespace vantagePMO_platform.RiskCompliance.Domain.Model.Commands;

public record CreateRiskCommand(
    string RiskId,
    string Description,
    string Severity,
    string Likelihood,
    string Impact,
    string Status,
    string AuditTrail,
    string AuditDate,
    string FlaggedBy,
    int DaysOpen,
    bool HasActionPlan,
    string Segment,
    string ControlLog);

public record UpdateRiskCommand(
    int RiskId,
    string? Description,
    string? Severity,
    string? Likelihood,
    string? Impact,
    string? Status,
    bool? HasActionPlan,
    string? Segment,
    string? ControlLog);
