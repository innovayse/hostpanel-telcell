namespace Innovayse.Hostpanel.Plugins.Telcell.Domain.Enums;

/// <summary>
/// The languages the Telcell payment form is shown in. Values start at 1; 0 is not a language.
/// The wire code Telcell expects in <c>lang</c> is produced by <see cref="TelcellLanguageCodes"/>.
/// </summary>
internal enum TelcellLanguage
{
    /// <summary>Armenian, wire code <c>am</c>.</summary>
    Armenian = 1,

    /// <summary>English, wire code <c>en</c>.</summary>
    English = 2,

    /// <summary>Russian, wire code <c>ru</c>.</summary>
    Russian = 3,
}
