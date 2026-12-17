using System;
using ClassIsland.Assets.Localization.Services.App;

namespace ClassIsland.Models.Profile;

internal class ProfileLoadException(string message, Exception? innerException = null)
    : Exception(message, innerException);

internal sealed class ProfileDowngradeException(string migrationId)
    : ProfileLoadException(string.Format(Localization.ProfileDowngradeDisallowedFmt, migrationId));

internal sealed class ProfileReadException(Exception innerException)
    : ProfileLoadException(Localization.ProfileReadFailedError, innerException);
