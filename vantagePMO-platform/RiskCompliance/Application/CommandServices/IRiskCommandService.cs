using vantagePMO_platform.RiskCompliance.Domain.Model.Aggregates;
using vantagePMO_platform.RiskCompliance.Domain.Model.Commands;

namespace vantagePMO_platform.RiskCompliance.Application.CommandServices;

public interface IRiskCommandService
{
    Task<RiskItem> CreateAsync(CreateRiskCommand command, CancellationToken cancellationToken = default);

    Task<RiskItem?> UpdateAsync(UpdateRiskCommand command, CancellationToken cancellationToken = default);

    Task<bool> DeleteAsync(int riskId, CancellationToken cancellationToken = default);
}
