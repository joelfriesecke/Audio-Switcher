using AudioSwitcher.Core.Windows;

namespace AudioSwitcher.Core.Tests;

public sealed class EndpointDeviceIdTests
{
    [Theory]
    [InlineData("{0.0.0.00000000}.{8A6B2C0F-1D4E-4B7A-9C3F-2E5D6A7B8C9D}", "8a6b2c0f-1d4e-4b7a-9c3f-2e5d6a7b8c9d")]
    [InlineData("{0.0.1.00000000}.{8a6b2c0f-1d4e-4b7a-9c3f-2e5d6a7b8c9d}", "8a6b2c0f-1d4e-4b7a-9c3f-2e5d6a7b8c9d")]
    public void Extracts_the_endpoint_guid_in_the_format_saved_by_earlier_versions(string endpointId, string expected) =>
        Assert.Equal(expected, EndpointDeviceId.FromEndpointId(endpointId));

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("{0.0.0.00000000}")]
    [InlineData("SWD\\MMDEVAPI\\no-guid")]
    public void Rejects_ids_without_an_endpoint_guid(string? endpointId) =>
        Assert.Null(EndpointDeviceId.FromEndpointId(endpointId));
}
