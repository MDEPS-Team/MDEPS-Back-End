using System.Net.Mime;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Swashbuckle.AspNetCore.Annotations;
using vantagePMO_platform.Iam.Infrastructure.Pipeline.Middleware.Attributes;
using vantagePMO_platform.Settings.Domain.Model.Aggregates;
using vantagePMO_platform.Settings.Interfaces.Rest.Resources;
using vantagePMO_platform.Settings.Interfaces.Rest.Transform;
using vantagePMO_platform.Shared.Infrastructure.Persistence.EntityFrameworkCore.Configuration;

namespace vantagePMO_platform.Settings.Interfaces.Rest;

[AllowAnonymous]
[ApiController]
[Route("api/v1/user-settings")]
[Produces(MediaTypeNames.Application.Json)]
[SwaggerTag("User settings")]
public class UserSettingsController(AppDbContext dbContext) : ControllerBase
{
    [HttpGet]
    [SwaggerOperation(Summary = "Get user settings", OperationId = "GetUserSettings")]
    [SwaggerResponse(StatusCodes.Status200OK, "User settings found.", typeof(UserSettingsResource))]
    public async Task<IActionResult> Get(
        [FromQuery] int? userId,
        CancellationToken cancellationToken)
    {
        var effectiveUserId = userId ?? UserSettings.DefaultUserId;
        if (effectiveUserId <= 0)
            return BadRequest("userId must be greater than zero.");

        var settings = await dbContext.Set<UserSettings>()
            .FirstOrDefaultAsync(item => item.UserId == effectiveUserId, cancellationToken);

        if (settings is null)
        {
            settings = UserSettings.CreateDefault(effectiveUserId);
            await dbContext.Set<UserSettings>().AddAsync(settings, cancellationToken);
            await dbContext.SaveChangesAsync(cancellationToken);
        }

        return Ok(UserSettingsResourceFromEntityAssembler.ToResourceFromEntity(settings));
    }

    [HttpPut]
    [SwaggerOperation(Summary = "Update user settings", OperationId = "UpdateUserSettings")]
    [SwaggerResponse(StatusCodes.Status200OK, "User settings updated.", typeof(UserSettingsResource))]
    [SwaggerResponse(StatusCodes.Status400BadRequest, "Invalid user settings data.")]
    public async Task<IActionResult> Update(
        [FromBody] UpdateUserSettingsResource resource,
        CancellationToken cancellationToken)
    {
        var userId = resource.UserId ?? resource.Id;
        if (userId is null or <= 0)
            return BadRequest("userId must be greater than zero.");

        var settings = await dbContext.Set<UserSettings>()
            .FirstOrDefaultAsync(item => item.UserId == userId.Value, cancellationToken);

        if (settings is null)
        {
            settings = UserSettings.CreateDefault(userId.Value);
            await dbContext.Set<UserSettings>().AddAsync(settings, cancellationToken);
        }

        var legacyCommand = UpdateUserSettingsCommandFromResourceAssembler.ToCommandFromResource(resource, settings);
        settings.Update(legacyCommand);

        var timeZone = resource.TimeZone ?? settings.Timezone;
        var methodology = resource.Methodology ?? settings.Methodology;
        var summaryFrequency = resource.SummaryFrequency ?? settings.SummaryFrequency;
        var darkMode = resource.DarkMode
                       ?? (resource.Theme is not null
                           ? string.Equals(resource.Theme, "dark", StringComparison.OrdinalIgnoreCase)
                           : settings.DarkMode);
        var language = resource.Language ?? settings.Language;

        if (string.IsNullOrWhiteSpace(timeZone)
            || string.IsNullOrWhiteSpace(methodology)
            || string.IsNullOrWhiteSpace(summaryFrequency)
            || string.IsNullOrWhiteSpace(language))
        {
            return BadRequest("timeZone, methodology, summaryFrequency and language cannot be empty.");
        }

        settings.UpdatePreferences(timeZone, methodology, summaryFrequency, darkMode, language);
        await dbContext.SaveChangesAsync(cancellationToken);

        return Ok(UserSettingsResourceFromEntityAssembler.ToResourceFromEntity(settings));
    }
}
