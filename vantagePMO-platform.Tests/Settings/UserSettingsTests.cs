using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using vantagePMO_platform.Settings.Domain.Model.Aggregates;
using vantagePMO_platform.Settings.Interfaces.Rest;
using vantagePMO_platform.Settings.Interfaces.Rest.Resources;
using vantagePMO_platform.Tests.Support;

namespace vantagePMO_platform.Tests.Settings;

public class UserSettingsTests
{
    [Fact]
    public async Task Get_CreatesDefaultsOnceForRequestedUser()
    {
        await using var db = TestDb.Create();
        var controller = new UserSettingsController(db);
        var result = Assert.IsType<OkObjectResult>(await controller.Get(42, default));
        var settings = Assert.IsType<UserSettingsResource>(result.Value);
        Assert.Equal(42, settings.UserId);
        Assert.Equal("UTC", settings.TimeZone);
        Assert.Equal("agile", settings.Methodology);
        Assert.Equal("weekly", settings.SummaryFrequency);
        Assert.False(settings.DarkMode);
        await controller.Get(42, default);
        Assert.Single(await db.Set<UserSettings>().ToListAsync());
    }

    [Fact]
    public async Task Update_InsertsThenUpdatesSameUserAndPreservesOtherUsers()
    {
        await using var db = TestDb.Create();
        var controller = new UserSettingsController(db);
        await controller.Get(77, default);
        Assert.IsType<OkObjectResult>(await controller.Update(new UpdateUserSettingsResource
        {
            UserId = 42, TimeZone = "America/Lima", Language = "es", DarkMode = true
        }, default));
        db.ChangeTracker.Clear();
        Assert.IsType<OkObjectResult>(await controller.Update(new UpdateUserSettingsResource
        {
            UserId = 42, Methodology = "scrum"
        }, default));
        db.ChangeTracker.Clear();
        var settings = await db.Set<UserSettings>().SingleAsync(s => s.UserId == 42);
        Assert.Equal("America/Lima", settings.Timezone);
        Assert.Equal("es", settings.Language);
        Assert.Equal("scrum", settings.Methodology);
        Assert.True(settings.DarkMode);
        Assert.Equal(2, await db.Set<UserSettings>().CountAsync());
        Assert.Equal("UTC", (await db.Set<UserSettings>().SingleAsync(s => s.UserId == 77)).Timezone);
    }

    [Theory]
    [InlineData(null)]
    [InlineData(0)]
    [InlineData(-1)]
    public async Task Update_RejectsMissingOrInvalidUserWithoutPersisting(int? userId)
    {
        await using var db = TestDb.Create();
        var controller = new UserSettingsController(db);
        Assert.IsType<BadRequestObjectResult>(await controller.Update(new UpdateUserSettingsResource { UserId = userId }, default));
        Assert.Empty(await db.Set<UserSettings>().ToListAsync());
    }

    [Fact]
    public async Task Update_SupportsLegacyIdAndTheme()
    {
        await using var db = TestDb.Create();
        var controller = new UserSettingsController(db);
        Assert.IsType<OkObjectResult>(await controller.Update(new UpdateUserSettingsResource { Id = 42, Theme = "dark" }, default));
        var settings = await db.Set<UserSettings>().SingleAsync();
        Assert.Equal(42, settings.UserId);
        Assert.True(settings.DarkMode);
        Assert.Equal("dark", settings.Theme);
    }
}
