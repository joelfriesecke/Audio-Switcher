using System.Buffers.Binary;
using System.Runtime.Versioning;
using System.Text;

namespace AudioSwitcher.Core.MacOS;

[SupportedOSPlatform("macos")]
internal static unsafe class AudioObject
{
    public static uint ReadObjectId(uint objectId, uint selector)
    {
        uint value = 0;
        var size = (uint)sizeof(uint);
        ThrowIfFailed(
            CoreAudioNative.AudioObjectGetPropertyData(objectId, Address(selector), 0, 0, ref size, &value),
            selector);
        return value;
    }

    public static void WriteObjectId(uint objectId, uint selector, uint value)
    {
        ThrowIfFailed(
            CoreAudioNative.AudioObjectSetPropertyData(objectId, Address(selector), 0, 0, (uint)sizeof(uint), &value),
            selector);
    }

    public static bool TryWriteObjectId(uint objectId, uint selector, uint value) =>
        CoreAudioNative.AudioObjectSetPropertyData(objectId, Address(selector), 0, 0, (uint)sizeof(uint), &value) == 0;

    public static uint[] ReadObjectIds(uint objectId, uint selector)
    {
        var address = Address(selector);
        ThrowIfFailed(CoreAudioNative.AudioObjectGetPropertyDataSize(objectId, address, 0, 0, out var size), selector);
        if (size < sizeof(uint))
        {
            return [];
        }

        var ids = new uint[size / sizeof(uint)];
        fixed (uint* buffer = ids)
        {
            ThrowIfFailed(CoreAudioNative.AudioObjectGetPropertyData(objectId, address, 0, 0, ref size, buffer), selector);
        }

        return ids[..(int)(size / sizeof(uint))];
    }

    public static string? ReadString(uint objectId, uint selector)
    {
        nint text = 0;
        var size = (uint)sizeof(nint);
        if (CoreAudioNative.AudioObjectGetPropertyData(objectId, Address(selector), 0, 0, ref size, &text) != 0 || text == 0)
        {
            return null;
        }

        try
        {
            var length = CoreAudioNative.CFStringGetLength(text);
            var characters = new char[length];
            fixed (char* buffer = characters)
            {
                CoreAudioNative.CFStringGetCharacters(text, new CoreAudioNative.CFRange(0, length), buffer);
            }

            return new string(characters);
        }
        finally
        {
            CoreAudioNative.CFRelease(text);
        }
    }

    public static bool ReadFlag(uint objectId, uint selector, uint scope)
    {
        uint value = 0;
        var size = (uint)sizeof(uint);
        return CoreAudioNative.AudioObjectGetPropertyData(objectId, Address(selector, scope), 0, 0, ref size, &value) == 0
            && value != 0;
    }

    public static bool HasData(uint objectId, uint selector, uint scope) =>
        CoreAudioNative.AudioObjectGetPropertyDataSize(objectId, Address(selector, scope), 0, 0, out var size) == 0
        && size > 0;

    public static AudioObjectPropertyAddress Address(uint selector, uint scope = CoreAudioNative.ScopeGlobal) =>
        new(selector, scope, CoreAudioNative.ElementMain);

    public static void ThrowIfFailed(int status, uint selector)
    {
        if (status != 0)
        {
            throw new AudioEndpointException(
                $"CoreAudio property '{FourCharCode(selector)}' failed with OSStatus {status} ('{FourCharCode(unchecked((uint)status))}').");
        }
    }

    private static string FourCharCode(uint code)
    {
        Span<byte> bytes = stackalloc byte[sizeof(uint)];
        BinaryPrimitives.WriteUInt32BigEndian(bytes, code);
        return Encoding.ASCII.GetString(bytes);
    }
}
