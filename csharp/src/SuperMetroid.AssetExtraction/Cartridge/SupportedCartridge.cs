using SuperMetroid.Core;

namespace SuperMetroid.AssetExtraction.Cartridge;

/// <summary>The supported Japan/USA NTSC v1.0 cartridge identity, independent of a user's filename.</summary>
public static partial class SupportedCartridge
{
    /// <summary>Unheadered retail image: 96 physical LoROM banks, 3 MiB total.</summary>
    internal const int RomByteCount = CartridgeAddressSpace.RetailRomByteCount;
    /// <summary>Optional copier metadata preceding the first physical ROM bank.</summary>
    internal const int CopierHeaderByteCount = 512;
    /// <summary>SHA-256 of the verified unmodified Japan/USA NTSC v1.0 image.</summary>
    public const string Sha256 = "12b77c4bc9c1832cee8881244659065ee1d84c70c3d29e6eaf92e6798cc2ca72";
    /// <summary>
    /// SHA-256 of the Korean fan translation of the same v1.0 image (unheadered). It keeps every address the extractor
    /// reads where the retail image has it, and makes all of the game's assets; its translated pictures come with it.
    /// </summary>
    public const string KoreanSha256 = "e6958cc2bc140fb751b9b581cf3b98af2ae549332fe4cbbc2ac24cd9fa402834";
    /// <summary>Every image the installer accepts.</summary>
    private static readonly string[] Accepted = [Sha256, KoreanSha256];
    /// <summary>Human-readable revision accepted by the installer.</summary>
    public const string Description = "Super Metroid (Japan/USA, NTSC v1.0)";

    /// <summary>Reads bounded input, strips an optional copier header, and rejects other revisions or modifications.</summary>
    public static byte[] Read(Stream source, CancellationToken cancellationToken = default)
    {
        Ensure.NotNull(source);
        byte[] buffer = new byte[RomByteCount + CopierHeaderByteCount + 1];
        int length = 0;
        while (length < buffer.Length)
        {
            cancellationToken.ThrowIfCancellationRequested();
            int read = source.Read(buffer, length, buffer.Length - length);
            if (read == 0) break;
            length += read;
        }
        cancellationToken.ThrowIfCancellationRequested();
        int offset = length switch
        {
            RomByteCount => 0,
            RomByteCount + CopierHeaderByteCount => CopierHeaderByteCount,
            _ => throw new UnsupportedCartridgeException("Choose a 3 MiB Super Metroid ROM (.smc or .sfc), optionally with a 512-byte copier header. ZIP files are not supported."),
        };
        ReadOnlySpan<byte> rom = buffer.AsSpan(offset, RomByteCount);
        string hash = Convert.ToHexString(Sha256Hash.HashData(rom));
        if (!Array.Exists(Accepted, accepted => accepted.Equals(hash, StringComparison.OrdinalIgnoreCase)))
            throw new UnsupportedCartridgeException($"This file is not the supported {Description} ROM. Other revisions, PAL images, and modified ROMs are not supported.");
        return rom.ToArray();
    }
}
