using Innovayse.Hostpanel.Plugins.Telcell.Domain.Enums;

namespace Innovayse.Hostpanel.Plugins.Telcell.Domain;

/// <summary>The outcome of one Telcell callback: what was decided and the plain-text body to answer with.</summary>
/// <param name="Verdict">What the plugin decided.</param>
/// <param name="ResponseBody">The body to return with HTTP 200: <c>OK</c> for an accepted callback, <c>REJECTED</c> otherwise.</param>
/// <param name="Reason">A short log-safe reason for a rejection; <see langword="null"/> when accepted. Never contains the shop key.</param>
/// <param name="OrderNumber">
/// The order number of a payment this callback recorded for the first time; <see langword="null"/> for a refusal and
/// for a repeated callback, which records nothing new.
/// </param>
public sealed record TelcellCallbackResult(
    TelcellCallbackVerdict Verdict, string ResponseBody, string? Reason = null, string? OrderNumber = null)
{
    /// <summary>Builds an accepted result.</summary>
    /// <param name="verdict">Always <see cref="TelcellCallbackVerdict.PaymentConfirmed"/> today.</param>
    /// <param name="orderNumber">
    /// The order number when this callback recorded the payment first; otherwise <see langword="null"/>.
    /// </param>
    /// <returns>The result carrying the <c>OK</c> body.</returns>
    internal static TelcellCallbackResult Accept(TelcellCallbackVerdict verdict, string? orderNumber = null)
    {
        return new TelcellCallbackResult(verdict, TelcellFormFields.AcceptBody, OrderNumber: orderNumber);
    }

    /// <summary>Builds a refusal.</summary>
    /// <param name="reason">A short log-safe reason.</param>
    /// <returns>The result carrying the rejection body.</returns>
    internal static TelcellCallbackResult Reject(string reason)
    {
        return new TelcellCallbackResult(TelcellCallbackVerdict.Rejected, TelcellFormFields.RejectBody, reason);
    }
}
