namespace Innovayse.Hostpanel.Plugins.Telcell.Domain;

/// <summary>
/// The names and fixed values of the form fields exchanged with Telcell Wallet, as the open source reading of the
/// merchant API spells them. To be confirmed against Telcell's official merchant specification before a release.
/// </summary>
internal static class TelcellFormFields
{
    /// <summary>Outbound: the merchant shop id.</summary>
    public const string Issuer = "issuer";

    /// <summary>Outbound: the operation requested, always <see cref="PostInvoiceAction"/>.</summary>
    public const string Action = "action";

    /// <summary>Outbound and inbound: the currency, always <see cref="DramSign"/>.</summary>
    public const string Currency = "currency";

    /// <summary>Outbound: the amount in main currency units with a dot.</summary>
    public const string Price = "price";

    /// <summary>Outbound: the base64 of the description shown to the payer.</summary>
    public const string Product = "product";

    /// <summary>Outbound and inbound: the base64 of the merchant order number.</summary>
    public const string IssuerId = "issuer_id";

    /// <summary>Outbound and inbound: how many days the invoice stays payable.</summary>
    public const string ValidDays = "valid_days";

    /// <summary>Outbound: the payment page language.</summary>
    public const string Language = "lang";

    /// <summary>Outbound: the MD5 security code of the invoice, see <see cref="TelcellSecurityCode"/>.</summary>
    public const string SecurityCode = "security_code";

    /// <summary>Inbound: the payer's wallet identifier.</summary>
    public const string Buyer = "buyer";

    /// <summary>Inbound: the amount paid, in main currency units.</summary>
    public const string Sum = "sum";

    /// <summary>Inbound: the description as Telcell echoes it.</summary>
    public const string Description = "description";

    /// <summary>Inbound: the upper case MD5 checksum, see <see cref="TelcellChecksum"/>.</summary>
    public const string Checksum = "checksum";

    /// <summary>Inbound, optional: extra information; part of the checksum when present.</summary>
    public const string Info = "info";

    /// <summary>The value of <see cref="Action"/> that creates an invoice.</summary>
    public const string PostInvoiceAction = "PostInvoice";

    /// <summary>The value of <see cref="Currency"/>: the Armenian dram sign, sent and hashed as UTF-8.</summary>
    public const string DramSign = "֏";

    /// <summary>The ISO 4217 code of the Armenian dram, accepted in a callback as an alternative to <see cref="DramSign"/>.</summary>
    public const string DramIsoCode = "AMD";

    /// <summary>The body Telcell requires to treat a callback as accepted.</summary>
    public const string AcceptBody = "OK";

    /// <summary>The body this plugin answers a refused callback with; anything but <see cref="AcceptBody"/> is a refusal.</summary>
    public const string RejectBody = "REJECTED";
}
