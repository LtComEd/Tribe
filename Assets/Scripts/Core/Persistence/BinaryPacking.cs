using System;
using System.IO;

/// <summary>
/// Packs large per-tile arrays into compact base64 strings for save files.
/// A 400×400 map has 160,000 tiles; as plain JSON numbers that would be tens
/// of megabytes. BinaryWriter/Reader are always little-endian, so files are
/// portable between platforms.
/// </summary>
public static class BinaryPacking
{
    public static string PackBytes(byte[] values) { return Convert.ToBase64String(values ?? new byte[0]); }

    public static byte[] UnpackBytes(string packed, int expectedCount)
    {
        var bytes = string.IsNullOrEmpty(packed) ? new byte[0] : Convert.FromBase64String(packed);
        if (bytes.Length != expectedCount)
            throw new SaveFormatException("Expected " + expectedCount + " bytes but found " + bytes.Length + ".");
        return bytes;
    }

    public static string PackFloats(float[] values)
    {
        using (var ms = new MemoryStream(values.Length * 4))
        using (var w = new BinaryWriter(ms))
        {
            foreach (var v in values) w.Write(v);
            w.Flush();
            return Convert.ToBase64String(ms.ToArray());
        }
    }

    public static float[] UnpackFloats(string packed, int expectedCount)
    {
        var bytes = string.IsNullOrEmpty(packed) ? new byte[0] : Convert.FromBase64String(packed);
        if (bytes.Length != expectedCount * 4)
            throw new SaveFormatException("Expected " + expectedCount + " floats but found " + (bytes.Length / 4) + ".");
        var result = new float[expectedCount];
        using (var r = new BinaryReader(new MemoryStream(bytes)))
            for (int i = 0; i < expectedCount; i++) result[i] = r.ReadSingle();
        return result;
    }
}
