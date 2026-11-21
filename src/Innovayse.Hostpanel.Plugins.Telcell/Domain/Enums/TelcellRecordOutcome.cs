namespace Innovayse.Hostpanel.Plugins.Telcell.Domain.Enums;

/// <summary>What recording a reported payment in the ledger came to. Values start at 1; 0 is not an outcome.</summary>
public enum TelcellRecordOutcome
{
    /// <summary>This call wrote the payment: the first time Telcell reported the order.</summary>
    Recorded = 1,

    /// <summary>The order was already recorded with exactly this amount: a repeated callback.</summary>
    AlreadyRecorded = 2,

    /// <summary>The order was already recorded with another amount, or the stored record cannot be read.</summary>
    Refused = 3,
}
