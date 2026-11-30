using vantagePMO_platform.RiskCompliance.Domain.Model.Aggregates;
using vantagePMO_platform.RiskCompliance.Domain.Model.Commands;
using vantagePMO_platform.RiskCompliance.Infrastructure.Persistence.EntityFrameworkCore.Repositories;
using vantagePMO_platform.Tests.Support;
using vantagePMO_platform.RiskCompliance.Interfaces.Rest.Resources;
using vantagePMO_platform.RiskCompliance.Interfaces.Rest.Transform;

namespace vantagePMO_platform.Tests.Risks;

public class RiskTests
{
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData(" ")]
    public void Resource_ProvidesDefaultsForOmittedOrBlankFields(string? blank)
    {
        var command = RiskCommandFromResourceAssembler.ToCommand(new CreateRiskResource(
            blank, " Delay ", blank, blank, blank, blank, blank, blank, blank, null, null, blank, null));
        Assert.StartsWith("RSK-", command.RiskId);
        Assert.Equal("Delay", command.Description);
        Assert.Equal("Medium", command.Severity);
        Assert.Equal("Possible", command.Likelihood);
        Assert.Equal("Medium", command.Impact);
        Assert.Equal("Open", command.Status);
        Assert.Equal("General", command.Segment);
        Assert.Equal(0, command.DaysOpen);
        Assert.False(command.HasActionPlan);
        Assert.Equal(string.Empty, command.ControlLog);
        Assert.True(DateOnly.TryParseExact(command.AuditDate, "yyyy-MM-dd", out _));
    }

    private static RiskItem Create(string segment, string severity = "high") =>
        new("R-1", "Delivery delay", severity, "likely", "high", "open", "", "", "", 0, false, segment, "");

    [Theory]
    [InlineData("low")]
    [InlineData("medium")]
    [InlineData("high")]
    [InlineData("critical")]
    public void Update_ChangesSeverityAndPreservesOmittedFields(string severity)
    {
        var risk = Create("Migration");
        risk.Update(new UpdateRiskCommand(1, null, severity, null, null, null, true, null, null));
        Assert.Equal(severity, risk.Severity);
        Assert.Equal("Delivery delay", risk.Description);
        Assert.Equal("Migration", risk.Segment);
        Assert.Equal("open", risk.Status);
        Assert.True(risk.HasActionPlan);
    }

    [Theory]
    [InlineData(" migration ")]
    [InlineData("MIGRATION")]
    public async Task Repository_FiltersSegmentIgnoringCaseAndInputWhitespace(string filter)
    {
        await using var db = TestDb.Create();
        var first = Create("Migration");
        var other = Create("Finance");
        var last = Create("migration");
        db.AddRange(first, other, last);
        await db.SaveChangesAsync();
        db.ChangeTracker.Clear();
        var repository = new RiskItemRepository(db);
        Assert.Equal(new[] { last.Id, first.Id }, (await repository.ListOrderedAsync(filter)).Select(r => r.Id));
        Assert.Empty(await repository.ListOrderedAsync("missing"));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData(" ")]
    public async Task Repository_NoSegmentReturnsAllRisksNewestFirst(string? filter)
    {
        await using var db = TestDb.Create();
        var first = Create("Migration");
        var last = Create("Finance");
        db.AddRange(first, last);
        await db.SaveChangesAsync();
        var result = await new RiskItemRepository(db).ListOrderedAsync(filter);
        Assert.Equal(new[] { last.Id, first.Id }, result.Select(r => r.Id));
    }
}
