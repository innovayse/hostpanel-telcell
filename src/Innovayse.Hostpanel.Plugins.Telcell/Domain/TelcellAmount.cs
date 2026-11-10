using System.Globalization;

namespace Innovayse.Hostpanel.Plugins.Telcell.Domain;

/// <summary>
/// Converts between the host's minor units (luma) and the decimal text Telcell uses in <c>price</c> and <c>sum</c>.
/// Telcell settles in Armenian dram only, which has two decimals. The two-decimal format follows the open source reading of the API and must be confirmed against Telcell's official merchant specification.
/// </summary>
internal static class TelcellAmount
{
    /// <summary>Minor units in one main unit.</summary>
    private const int MinorPerMajor = 100;

    /// <summary>Formats an amount the way Telcell expects it: invariant culture, dot separator, two decimals.</summary>
    /// <param name="amountMinor">The amount in minor units; must be positive.</param>
    /// <returns>The text, for example <c>1500.50</c>.</returns>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="amountMinor"/> is zero or negative.</exception>
    public static string ToWire(long amountMinor)
    {
        if (amountMinor <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(amountMinor), amountMinor, "The amount must be positive.");
        }

        return (amountMinor / (decimal)MinorPerMajor).ToString("F2", CultureInfo.InvariantCulture);
    }

    /// <summary>Reads Telcell's amount text into minor units, refusing anything finer than a luma.</summary>
    /// <param name="wire">The text received in <c>sum</c>.</param>
    /// <param name="amountMinor">The amount in minor units when the text is a valid positive amount.</param>
    /// <returns><see langword="true"/> when the text parsed.</returns>
    public static bool TryParseMinor(string? wire, out long amountMinor)
    {
        amountMinor = 0;
        if (!decimal.TryParse(wire, NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out var main))
        {
            return false;
        }

        var minor = main * MinorPerMajor;
        if (minor <= 0 || minor != decimal.Truncate(minor) || minor > long.MaxValue)
        {
            return false;
        }

        amountMinor = (long)minor;
        return true;
    }
}
