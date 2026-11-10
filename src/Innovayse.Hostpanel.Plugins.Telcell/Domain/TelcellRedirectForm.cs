using System.Text;

namespace Innovayse.Hostpanel.Plugins.Telcell.Domain;

/// <summary>
/// The invoice form the payer's browser must submit to Telcell: a target address and the fields, in the order the
/// open source reading of the API lists them.
/// </summary>
/// <param name="ActionUrl">The Telcell invoice form address the form is posted to.</param>
/// <param name="Fields">The fields, in order; names are unique.</param>
public sealed record TelcellRedirectForm(string ActionUrl, IReadOnlyList<KeyValuePair<string, string>> Fields)
{
    /// <summary>
    /// Renders the same fields as a query string appended to <see cref="ActionUrl"/>. This is the only shape the host's
    /// <c>PaymentSession.RedirectUrl</c> can carry. Telcell's form is documented as a POST; whether it also accepts a
    /// GET with the same fields is an open point to confirm with Telcell, see the readme.
    /// </summary>
    /// <returns>The absolute URL with every value percent-encoded.</returns>
    public string ToQueryUrl()
    {
        var builder = new StringBuilder(ActionUrl);
        builder.Append(ActionUrl.Contains('?', StringComparison.Ordinal) ? '&' : '?');
        builder.Append(string.Join(
            '&',
            Fields.Select(field => $"{Uri.EscapeDataString(field.Key)}={Uri.EscapeDataString(field.Value)}")));
        return builder.ToString();
    }
}
