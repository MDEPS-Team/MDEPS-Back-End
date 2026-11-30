using System.Security.Claims;
using System.Text;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;
using vantagePMO_platform.Iam.Domain.Model.Aggregates;
using vantagePMO_platform.Iam.Infrastructure.Tokens.Jwt.Configuration;
using vantagePMO_platform.Iam.Infrastructure.Tokens.Jwt.Services;
using vantagePMO_platform.Tests.Support;

namespace vantagePMO_platform.Tests.Iam;

public class TokenServiceTests
{
    // Test-only signing material; never reads application secrets.
    private const string Secret = "unit-tests-only-signing-key-at-least-32-characters";
    private static TokenService CreateService(string secret = Secret) =>
        new(Options.Create(new TokenSettings { Secret = secret }));

    [Fact]
    public async Task GeneratedToken_ContainsIdentityAndResolvesPersistedUserId()
    {
        await using var db = TestDb.Create();
        var user = new User("ana", "test-hash");
        db.Add(user);
        await db.SaveChangesAsync();
        var service = CreateService();

        var token = service.GenerateToken(user);
        var jwt = new JsonWebToken(token);

        Assert.True(user.Id > 0);
        Assert.Equal(user.Id, await service.ValidateToken(token));
        Assert.Equal("ana", jwt.Claims.Single(c => c.Type == ClaimTypes.Name).Value);
        Assert.InRange(jwt.ValidTo, DateTime.UtcNow.AddDays(6), DateTime.UtcNow.AddDays(8));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("invalid-token")]
    public async Task ValidateToken_RejectsMissingOrMalformedTokens(string? token) =>
        Assert.Null(await CreateService().ValidateToken(token!));

    [Fact]
    public async Task ValidateToken_RejectsDifferentSigningKey()
    {
        var token = CreateService().GenerateToken(new User("ana", "hash"));
        Assert.Null(await CreateService(new string('x', 64)).ValidateToken(token));
    }

    [Fact]
    public async Task ValidateToken_RejectsExpiredToken()
    {
        var token = new JsonWebTokenHandler().CreateToken(new SecurityTokenDescriptor
        {
            Subject = new ClaimsIdentity([new Claim(ClaimTypes.Sid, "42")]),
            IssuedAt = DateTime.UtcNow.AddHours(-2),
            NotBefore = DateTime.UtcNow.AddHours(-2),
            Expires = DateTime.UtcNow.AddHours(-1),
            SigningCredentials = new SigningCredentials(new SymmetricSecurityKey(Encoding.ASCII.GetBytes(Secret)),
                SecurityAlgorithms.HmacSha256Signature)
        });
        Assert.Null(await CreateService().ValidateToken(token));
    }
}
