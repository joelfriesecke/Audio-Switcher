namespace AudioSwitcher.Core.Windows;

internal static class EndpointDeviceId
{
    public static string? FromEndpointId(string? endpointId)
    {
        if (string.IsNullOrEmpty(endpointId))
        {
            return null;
        }

        var guidStart = endpointId.LastIndexOf('{');
        return guidStart >= 0 && Guid.TryParse(endpointId.AsSpan(guidStart), out var guid)
            ? guid.ToString()
            : null;
    }
}
