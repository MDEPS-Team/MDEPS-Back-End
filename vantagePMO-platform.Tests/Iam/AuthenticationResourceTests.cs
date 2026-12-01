using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Localization;
using vantagePMO_platform.Iam.Domain.Model;
using vantagePMO_platform.Iam.Interfaces.Rest.Resources;
using vantagePMO_platform.Iam.Interfaces.Rest.Transform;
using vantagePMO_platform.Shared.Resources.Errors;

namespace vantagePMO_platform.Tests.Iam;

public class AuthenticationResourceTests
{
    private static SignUpResource ValidSignUp => new(" Ana Perez ", " ana ", "manager",
        "2000-02-29", " ana@example.com ", "Password123!", "Password123!");

    [Theory]
    [InlineData("2000-02-29")]
    [InlineData("29/02/2000")]
    public void SignUp_AcceptsSupportedDatesAndTrimsIdentityFields(string date)
    {
        using var services = new ServiceCollection().AddLogging().AddLocalization().BuildServiceProvider();
        var result = SignUpCommandFromResourceAssembler.ToCommandFromResource(
            ValidSignUp with { DateOfBirth = date }, services.GetRequiredService<IStringLocalizer<ErrorMessages>>());

        Assert.True(result.IsSuccess);
        Assert.Equal(new DateOnly(2000, 2, 29), result.Value!.DateOfBirth);
        Assert.Equal("ana", result.Value.Username);
        Assert.Equal("Ana Perez", result.Value.FullName);
        Assert.Equal("ana@example.com", result.Value.Email);
        Assert.Equal("Password123!", result.Value.Password);
    }

    [Fact]
    public void SignUp_RejectsMismatchedPasswords()
    {
        using var services = new ServiceCollection().AddLogging().AddLocalization().BuildServiceProvider();
        var result = SignUpCommandFromResourceAssembler.ToCommandFromResource(
            ValidSignUp with { ConfirmPassword = "different" }, services.GetRequiredService<IStringLocalizer<ErrorMessages>>());
        Assert.True(result.IsFailure);
        Assert.Equal(IamError.PasswordMismatch, result.Error);
    }

    [Theory]
    [InlineData("2001-02-29")]
    [InlineData("31/04/2000")]
    [InlineData("")]
    [InlineData("not-a-date")]
    public void SignUp_RejectsInvalidBirthDates(string date)
    {
        using var services = new ServiceCollection().AddLogging().AddLocalization().BuildServiceProvider();
        var result = SignUpCommandFromResourceAssembler.ToCommandFromResource(
            ValidSignUp with { DateOfBirth = date }, services.GetRequiredService<IStringLocalizer<ErrorMessages>>());
        Assert.True(result.IsFailure);
        Assert.Equal(IamError.InvalidDateOfBirth, result.Error);
    }

    [Theory]
    [InlineData("", "Password123!", "Ana", "ana@example.com")]
    [InlineData("ana", " ", "Ana", "ana@example.com")]
    [InlineData("ana", "Password123!", " ", "ana@example.com")]
    [InlineData("ana", "Password123!", "Ana", " ")]
    public void FrontSignUp_RejectsMissingRequiredFields(string username, string password, string name, string email)
    {
        using var services = new ServiceCollection().AddLogging().AddLocalization().BuildServiceProvider();
        var result = FrontSignUpCommandFromResourceAssembler.ToCommandFromResource(
            new FrontSignUpResource(username, email, password, name, "manager", "2000-01-01"),
            services.GetRequiredService<IStringLocalizer<ErrorMessages>>());
        Assert.True(result.IsFailure);
        Assert.Equal(IamError.InvalidProfileData, result.Error);
    }

    [Fact]
    public void SignIn_TrimsUsernameButPreservesPasswordWhitespace()
    {
        var command = SignInCommandFromResourceAssembler.ToCommandFromResource(new SignInResource(" ana ", " secret "));
        Assert.Equal("ana", command.Username);
        Assert.Equal(" secret ", command.Password);
    }

    [Fact]
    public void SignIn_RejectsNullResource() =>
        Assert.Throws<ArgumentNullException>(() => SignInCommandFromResourceAssembler.ToCommandFromResource(null!));
}

