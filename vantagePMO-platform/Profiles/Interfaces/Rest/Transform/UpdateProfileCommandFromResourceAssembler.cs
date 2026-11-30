using System.Globalization;
using vantagePMO_platform.Profiles.Domain.Model.Commands;
using vantagePMO_platform.Profiles.Interfaces.Rest.Resources;

namespace vantagePMO_platform.Profiles.Interfaces.Rest.Transform;

public static class UpdateProfileCommandFromResourceAssembler
{
    private const string DateOfBirthFormat = "dd/MM/yyyy";
    private const string IsoDateOfBirthFormat = "yyyy-MM-dd";

    public static UpdateProfileCommand ToCommandFromResource(int profileId, UpdateProfileResource resource)
    {
        DateOnly? dateOfBirth = null;
        if (!string.IsNullOrWhiteSpace(resource.DateOfBirth))
        {
            var rawDateOfBirth = resource.DateOfBirth.Trim();
            var parsed = DateOnly.TryParseExact(
                             rawDateOfBirth,
                             DateOfBirthFormat,
                             CultureInfo.InvariantCulture,
                             DateTimeStyles.None,
                             out var localizedDate)
                         ? localizedDate
                         : DateOnly.TryParseExact(
                             rawDateOfBirth,
                             IsoDateOfBirthFormat,
                             CultureInfo.InvariantCulture,
                             DateTimeStyles.None,
                             out var isoDate)
                             ? isoDate
                             : (DateOnly?)null;

            if (parsed is null)
            {
                throw new ArgumentException(
                    $"Date of birth must use the format {DateOfBirthFormat} or {IsoDateOfBirthFormat}.");
            }

            dateOfBirth = parsed.Value;
        }

        return new UpdateProfileCommand(
            profileId,
            resource.Name,
            resource.Email,
            resource.Role,
            dateOfBirth,
            resource.Department,
            resource.Joined,
            resource.AvatarSeed,
            resource.Availability,
            resource.Experience,
            resource.DeliveryRate,
            resource.ActiveBudget,
            resource.Bio,
            resource.Certifications,
            resource.SkillsDescription,
            resource.Location,
            resource.YearsActive,
            resource.AvailabilityLabel);
    }
}
