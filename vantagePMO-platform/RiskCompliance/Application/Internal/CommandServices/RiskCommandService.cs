using vantagePMO_platform.RiskCompliance.Application.CommandServices;
using vantagePMO_platform.RiskCompliance.Domain.Model.Aggregates;
using vantagePMO_platform.RiskCompliance.Domain.Model.Commands;
using vantagePMO_platform.RiskCompliance.Domain.Repositories;
using vantagePMO_platform.Shared.Domain.Repositories;

namespace vantagePMO_platform.RiskCompliance.Application.Internal.CommandServices;

public class RiskCommandService(
    IRiskItemRepository riskItemRepository,
    IUnitOfWork unitOfWork) : IRiskCommandService
{
    public async Task<RiskItem> CreateAsync(
        CreateRiskCommand command,
        CancellationToken cancellationToken = default)
    {
        var risk = new RiskItem(
            command.RiskId,
            command.Description,
            command.Severity,
            command.Likelihood,
            command.Impact,
            command.Status,
            command.AuditTrail,
            command.AuditDate,
            command.FlaggedBy,
            command.DaysOpen,
            command.HasActionPlan,
            command.Segment,
            command.ControlLog);

        await riskItemRepository.AddAsync(risk, cancellationToken);
        await unitOfWork.CompleteAsync(cancellationToken);
        return risk;
    }

    public async Task<RiskItem?> UpdateAsync(
        UpdateRiskCommand command,
        CancellationToken cancellationToken = default)
    {
        var risk = await riskItemRepository.FindByIdAsync(command.RiskId, cancellationToken);
        if (risk is null)
            return null;

        risk.Update(command);
        riskItemRepository.Update(risk);
        await unitOfWork.CompleteAsync(cancellationToken);
        return risk;
    }

    public async Task<bool> DeleteAsync(int riskId, CancellationToken cancellationToken = default)
    {
        var risk = await riskItemRepository.FindByIdAsync(riskId, cancellationToken);
        if (risk is null)
            return false;

        riskItemRepository.Remove(risk);
        await unitOfWork.CompleteAsync(cancellationToken);
        return true;
    }
}
