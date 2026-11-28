using System.Runtime.InteropServices;
using System.Runtime.Versioning;

namespace AudioSwitcher.Core.MacOS;

[StructLayout(LayoutKind.Sequential)]
internal readonly record struct AudioObjectPropertyAddress(uint Selector, uint Scope, uint Element);

[SupportedOSPlatform("macos")]
internal static unsafe partial class CoreAudioNative
{
    public const uint SystemObject = 1;
    public const uint UnknownObject = 0;
    public const uint ElementMain = 0;

    public const uint ScopeGlobal = 0x676C6F62;
    public const uint ScopeInput = 0x696E7074;
    public const uint ScopeOutput = 0x6F757470;

    public const uint HardwareDevices = 0x64657623;
    public const uint HardwareDefaultOutputDevice = 0x644F7574;
    public const uint HardwareDefaultInputDevice = 0x64496E20;
    public const uint HardwareDefaultSystemOutputDevice = 0x734F7574;
    public const uint HardwareServiceRestarted = 0x73727374;

    public const uint DeviceUid = 0x75696420;
    public const uint ObjectName = 0x6C6E616D;
    public const uint DeviceStreams = 0x73746D23;
    public const uint DeviceCanBeDefaultDevice = 0x64666C74;
    public const uint DeviceCanBeDefaultSystemDevice = 0x73666C74;

    private const string CoreAudioLibrary = "/System/Library/Frameworks/CoreAudio.framework/CoreAudio";
    private const string CoreFoundationLibrary = "/System/Library/Frameworks/CoreFoundation.framework/CoreFoundation";

    [LibraryImport(CoreAudioLibrary)]
    public static partial int AudioObjectGetPropertyDataSize(
        uint objectId,
        in AudioObjectPropertyAddress address,
        uint qualifierDataSize,
        nint qualifierData,
        out uint dataSize);

    [LibraryImport(CoreAudioLibrary)]
    public static partial int AudioObjectGetPropertyData(
        uint objectId,
        in AudioObjectPropertyAddress address,
        uint qualifierDataSize,
        nint qualifierData,
        ref uint dataSize,
        void* data);

    [LibraryImport(CoreAudioLibrary)]
    public static partial int AudioObjectSetPropertyData(
        uint objectId,
        in AudioObjectPropertyAddress address,
        uint qualifierDataSize,
        nint qualifierData,
        uint dataSize,
        void* data);

    [LibraryImport(CoreAudioLibrary)]
    public static partial int AudioObjectAddPropertyListener(
        uint objectId,
        in AudioObjectPropertyAddress address,
        delegate* unmanaged<uint, uint, AudioObjectPropertyAddress*, nint, int> listener,
        nint clientData);

    [LibraryImport(CoreAudioLibrary)]
    public static partial int AudioObjectRemovePropertyListener(
        uint objectId,
        in AudioObjectPropertyAddress address,
        delegate* unmanaged<uint, uint, AudioObjectPropertyAddress*, nint, int> listener,
        nint clientData);

    [LibraryImport(CoreFoundationLibrary)]
    public static partial nint CFStringGetLength(nint text);

    [LibraryImport(CoreFoundationLibrary)]
    public static partial void CFStringGetCharacters(nint text, CFRange range, char* buffer);

    [LibraryImport(CoreFoundationLibrary)]
    public static partial void CFRelease(nint handle);

    [StructLayout(LayoutKind.Sequential)]
    public readonly record struct CFRange(nint Location, nint Length);
}
