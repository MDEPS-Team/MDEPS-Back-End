using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Localization;
using Microsoft.Extensions.Options;
using vantagePMO_platform.Iam.Application.Internal.CommandServices;
using vantagePMO_platform.Iam.Domain.Model;
using vantagePMO_platform.Iam.Domain.Model.Aggregates;
using vantagePMO_platform.Iam.Domain.Model.Commands;
using vantagePMO_platform.Iam.Infrastructure.Hashing.BCrypt.Services;
using vantagePMO_platform.Iam.Infrastructure.Persistence.EntityFrameworkCore.Repositories;
using vantagePMO_platform.Iam.Infrastructure.Tokens.Jwt.Configuration;
using vantagePMO_platform.Iam.Infrastructure.Tokens.Jwt.Services;
using vantagePMO_platform.Profiles.Application.Internal.CommandServices;
using vantagePMO_platform.Profiles.Domain.Model;
using vantagePMO_platform.Profiles.Infrastructure.Persistence.EntityFrameworkCore.Repositories;
using vantagePMO_platform.Profiles.Interfaces.Acl;
using vantagePMO_platform.Shared.Application.Model;
using vantagePMO_platform.Shared.Infrastructure.Persistence.EntityFrameworkCore.Configuration;
using vantagePMO_platform.Shared.Infrastructure.Persistence.EntityFrameworkCore.Repositories;
using vantagePMO_platform.Shared.Resources.Errors;
using vantagePMO_platform.Tests.Support;

namespace vantagePMO_platform.Tests.Iam;

public class UserCommandServiceTests
{
    private static readonly TokenService Tokens = new(Options.Create(new TokenSettings
    {
        Secret = "unit-tests-only-signing-key-at-least-32-characters"
    }));

    private sealed class RejectingProfiles : IProfilesContextFacade
    {
        public int Calls { get; private set; }
        public Task<Result<int>> CreateProfile(CreateProfileRequest request, CancellationToken cancellationToken)
        {
            Calls++;
            return Task.FromResult(Result<int>.Failure(ProfilesError.InvalidProfileData, "Invalid profile"));
        }
    }

    private static UserCommandService CreateService(AppDbContext db, IProfilesContextFacade profiles,
        IStringLocalizer<ErrorMessages> localizer) => new(
        new UserRepository(db), Tokens, new HashingService(), profiles,
        new ProfileRelatedDataSeeder(new ProfileStatsRepository(db), new ProfileSkillRepository(db), new EndorsementRepository(db)),
        new UnitOfWork(db), localizer);

    [Theory]
    [InlineData("missing", "Password123!", false)]
    [InlineData("ana", "wrong-password", false)]
    [InlineData("ana", "Password123!", true)]
    public async Task SignIn_ChecksCredentialsAndIssuesTokenOnlyOnSuccess(string username, string password, bool succeeds)
    {
        await using var db = TestDb.Create();
        using var services = new ServiceCollection().AddLogging().AddLocalization().BuildServiceProvider();
        var user = new User("ana", new HashingService().HashPassword("Password123!"));
        db.Add(user);
        await db.SaveChangesAsync();
        var profiles = new RejectingProfiles();
        var service = CreateService(db, profiles, services.GetRequiredService<IStringLocalizer<ErrorMessages>>());

        var result = await service.Handle(new SignInCommand(username, password), default);

        Assert.Equal(succeeds, result.IsSuccess);
        Assert.Equal(0, profiles.Calls);
        if (succeeds)
        {
            Assert.Equal(user.Id, result.Value.user.Id);
            Assert.Equal(user.Id, await Tokens.ValidateToken(result.Value.token));
        }
        else
        {
            Assert.Equal(IamError.InvalidCredentials, result.Error);
            Assert.Null(result.Value.token);
        }
    }

    [Fact]
    public async Task SignUp_RejectsDuplicateUsernameBeforeCreatingProfile()
    {
        await using var db = TestDb.Create();
        using var services = new ServiceCollection().AddLogging().AddLocalization().BuildServiceProvider();
        db.Add(new User("ana", "existing-hash"));
        await db.SaveChangesAsync();
        var profiles = new RejectingProfiles();
        var service = CreateService(db, profiles, services.GetRequiredService<IStringLocalizer<ErrorMessages>>());

        var result = await service.Handle(new SignUpCommand("ana", "Password123!", "Ana Perez",
            "ana@example.com", "manager", new DateOnly(2000, 1, 1)), default);

        Assert.True(result.IsFailure);
        Assert.Equal(IamError.UsernameAlreadyTaken, result.Error);
        Assert.Equal(0, profiles.Calls);
        Assert.Equal("existing-hash", (await db.Set<User>().SingleAsync()).PasswordHash);
    }

    [Fact]
    public async Task SignUp_RemovesPersistedUserWhenProfileCreationFails()
    {
        await using var db = TestDb.Create();
        using var services = new ServiceCollection().AddLogging().AddLocalization().BuildServiceProvider();
        var profiles = new RejectingProfiles();
        var service = CreateService(db, profiles, services.GetRequiredService<IStringLocalizer<ErrorMessages>>());

        var result = await service.Handle(new SignUpCommand("ana", "Password123!", "Ana Perez",
            "invalid-email", "manager", new DateOnly(2000, 1, 1)), default);

        Assert.True(result.IsFailure);
        Assert.Equal(IamError.InvalidProfileData, result.Error);
        Assert.Equal(1, profiles.Calls);
        db.ChangeTracker.Clear();
        Assert.Empty(await db.Set<User>().ToListAsync());
    }
}
