using vantagePMO_platform.Profiles.Domain.Model.Aggregates;
using vantagePMO_platform.Profiles.Domain.Model.Commands;
using vantagePMO_platform.Profiles.Domain.Model.ValueObjects;
using vantagePMO_platform.Profiles.Infrastructure.Persistence.EntityFrameworkCore.Repositories;
using vantagePMO_platform.Profiles.Interfaces.Rest.Resources;
using vantagePMO_platform.Profiles.Interfaces.Rest.Transform;
using vantagePMO_platform.Tests.Support;

namespace vantagePMO_platform.Tests.Profiles;

public class ProfileTests
{
    private static Profile Create(int userId, DateOnly? birthDate = null) => new(new CreateProfileCommand(
        userId, "Ana Perez", birthDate, $"ana{userId}@example.com", "manager", "", "", "", "", "", "", "",
        [], [], "", "", "", ""));

    private static UpdateProfileResource Update(string? date) =>
        new(null, null, null, date, null, null, null, null, null, null, null, null, null, null, null, null, null);

    [Fact]
    public void Resource_FormatsBirthDateAndCanExposeUserId()
    {
        var profile = Create(42, new DateOnly(2000, 2, 29));
        var resource = ProfileResourceFromEntityAssembler.ToResourceFromEntity(profile, exposeUserId: true);
        Assert.Equal("29/02/2000", resource.DateOfBirth);
        Assert.Equal(42, resource.Id);
    }

    [Fact]
    public void Resource_PreservesMissingBirthDate() =>
        Assert.Null(ProfileResourceFromEntityAssembler.ToResourceFromEntity(Create(42)).DateOfBirth);

    [Theory]
    [InlineData("29/02/2000")]
    [InlineData("2000-02-29")]
    [InlineData(" 2000-02-29 ")]
    public void Update_ParsesSupportedDates(string date) =>
        Assert.Equal(new DateOnly(2000, 2, 29), UpdateProfileCommandFromResourceAssembler.ToCommandFromResource(1, Update(date)).DateOfBirth);

    [Theory]
    [InlineData("29/02/2001")]
    [InlineData("31/04/2000")]
    [InlineData("not-a-date")]
    public void Update_RejectsInvalidDates(string date) =>
        Assert.Throws<ArgumentException>(() => UpdateProfileCommandFromResourceAssembler.ToCommandFromResource(1, Update(date)));

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData(" ")]
    public void Update_OmittedBirthDateKeepsExistingValue(string? date)
    {
        var profile = Create(42, new DateOnly(2000, 2, 29));
        profile.Update(UpdateProfileCommandFromResourceAssembler.ToCommandFromResource(1, Update(date)));
        Assert.Equal(new DateOnly(2000, 2, 29), profile.DateOfBirth);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public void Creation_RejectsInvalidUserId(int id) => Assert.Throws<ArgumentException>(() => Create(id));

    [Theory]
    [InlineData("")]
    [InlineData(" ")]
    [InlineData("ana")]
    [InlineData("ana@domain")]
    [InlineData("@example.com")]
    public void Email_RejectsInvalidAddresses(string email) => Assert.Throws<ArgumentException>(() => new EmailAddress(email));

    [Fact]
    public async Task Lookup_UsesUserIdRatherThanProfileIdAndReturnsNullWhenMissing()
    {
        await using var db = TestDb.Create();
        db.AddRange(Create(42), Create(77));
        await db.SaveChangesAsync();
        db.ChangeTracker.Clear();
        var repository = new ProfileRepository(db);

        var found = await repository.FindByUserIdAsync(77);
        Assert.NotNull(found);
        Assert.Equal(77, found.UserId);
        Assert.NotEqual(77, found.Id);
        Assert.Equal("ana77@example.com", found.Email.Value);
        Assert.Null(await repository.FindByUserIdAsync(999));
    }
}
