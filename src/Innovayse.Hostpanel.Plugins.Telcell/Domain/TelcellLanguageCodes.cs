using Innovayse.Hostpanel.Plugins.Telcell.Domain.Enums;

namespace Innovayse.Hostpanel.Plugins.Telcell.Domain;

/// <summary>Converts between the languages Telcell supports, their wire codes and the host's ISO 639-1 codes.</summary>
internal static class TelcellLanguageCodes
{
    /// <summary>The <c>lang</c> wire code for Armenian.</summary>
    public const string ArmenianWire = "am";

    /// <summary>The <c>lang</c> wire code for English.</summary>
    public const string EnglishWire = "en";

    /// <summary>The <c>lang</c> wire code for Russian.</summary>
    public const string RussianWire = "ru";

    /// <summary>The ISO 639-1 code the host uses for Armenian.</summary>
    public const string ArmenianIso = "hy";

    /// <summary>The ISO 639-1 code the host uses for English.</summary>
    public const string EnglishIso = "en";

    /// <summary>The ISO 639-1 code the host uses for Russian.</summary>
    public const string RussianIso = "ru";

    /// <summary>Gets the code Telcell expects in <c>lang</c>.</summary>
    /// <param name="language">The language.</param>
    /// <returns>The two-letter lower case wire code.</returns>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="language"/> is not a defined language.</exception>
    public static string ToWire(TelcellLanguage language)
    {
        return language switch
        {
            TelcellLanguage.Armenian => ArmenianWire,
            TelcellLanguage.English => EnglishWire,
            TelcellLanguage.Russian => RussianWire,
            _ => throw new ArgumentOutOfRangeException(nameof(language), language, "Not an Telcell language."),
        };
    }

    /// <summary>Reads a wire code (as stored in the settings), without regard to case.</summary>
    /// <param name="code">The code, for example <c>am</c>; may be <see langword="null"/>.</param>
    /// <returns>The language, or <see langword="null"/> when the code is empty or unknown.</returns>
    public static TelcellLanguage? FromWire(string? code)
    {
        return code?.Trim().ToLowerInvariant() switch
        {
            ArmenianWire => TelcellLanguage.Armenian,
            EnglishWire => TelcellLanguage.English,
            RussianWire => TelcellLanguage.Russian,
            _ => null,
        };
    }

    /// <summary>Reads the ISO 639-1 language the host passes in a payment instruction.</summary>
    /// <param name="iso">The code, for example <c>hy</c>; may be <see langword="null"/>.</param>
    /// <returns>The language, or <see langword="null"/> when the code is empty or Telcell does not offer it.</returns>
    public static TelcellLanguage? FromIso(string? iso)
    {
        return iso?.Trim().ToLowerInvariant() switch
        {
            ArmenianIso => TelcellLanguage.Armenian,
            EnglishIso => TelcellLanguage.English,
            RussianIso => TelcellLanguage.Russian,
            _ => null,
        };
    }
}
