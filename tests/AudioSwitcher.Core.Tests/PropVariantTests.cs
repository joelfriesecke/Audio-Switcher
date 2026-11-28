using System.Runtime.CompilerServices;
using AudioSwitcher.Core.Windows;

namespace AudioSwitcher.Core.Tests;

public sealed class PropVariantTests
{
    [Fact]
    public void Matches_the_size_of_the_native_64_bit_propvariant()
    {
        Assert.SkipUnless(Environment.Is64BitProcess, "The plugin host is a 64-bit process.");

        Assert.Equal(24, Unsafe.SizeOf<PropVariant>());
    }
}
