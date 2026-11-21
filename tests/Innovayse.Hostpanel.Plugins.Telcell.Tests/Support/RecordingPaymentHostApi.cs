using Hostpanel.Sdk.Plugins.Host;

namespace Innovayse.Hostpanel.Plugins.Telcell.Tests.Support;

/// <summary>
/// A host API with the payment capability that records the gateway orders a plugin asked it to read, and can be told to
/// fail the request. Like <see cref="UnusedHostApi"/>, it answers no host fact: a callback has no client.
/// </summary>
internal sealed class RecordingPaymentHostApi : IPluginHostPaymentApi
{
    /// <summary>Gets the gateway order ids of the requests, in the order they arrived.</summary>
    public List<string> Requested { get; } = [];

    /// <summary>Gets or sets the exception every request throws; <see langword="null"/> lets the request succeed.</summary>
    public Exception? Failure { get; set; }

    /// <inheritdoc/>
    public Task<PluginClientProfile?> GetProfileAsync(CancellationToken ct)
    {
        throw new NotSupportedException();
    }

    /// <inheritdoc/>
    public Task<IReadOnlyList<PluginClientService>> ListServicesAsync(CancellationToken ct)
    {
        throw new NotSupportedException();
    }

    /// <inheritdoc/>
    public Task<IReadOnlyList<PluginClientInvoice>> ListInvoicesAsync(CancellationToken ct)
    {
        throw new NotSupportedException();
    }

    /// <inheritdoc/>
    public Task<PluginSshAccess> IssueSshAccessAsync(int serviceId, string label, CancellationToken ct)
    {
        throw new NotSupportedException();
    }

    /// <inheritdoc/>
    public Task RevokeSshAccessAsync(int serviceId, Guid keyId, CancellationToken ct)
    {
        throw new NotSupportedException();
    }

    /// <inheritdoc/>
    public Task RequestOrderReadAsync(string gatewayOrderId, CancellationToken ct)
    {
        Requested.Add(gatewayOrderId);
        return Failure is null ? Task.CompletedTask : throw Failure;
    }
}
