using System;
using System.IO;
using System.IO.Compression;
using System.Security.Cryptography;
using System.Text;

/// <summary>Options for writing a save file.</summary>
public class SaveCodecOptions
{
    /// Built into the game. This is light protection against casual editing,
    /// not real security: anyone with the game's code can read the key.
    public const string DefaultPassphrase = "Tribe/save/v1 — the fire must not go out";

    public bool   Compress   = true;
    public bool   Encrypt    = true;
    public string Passphrase = DefaultPassphrase;

    /// Plain, readable JSON (no compression, encryption or integrity check). For debugging and modding.
    public static SaveCodecOptions ReadableJson() { return new SaveCodecOptions { Compress = false, Encrypt = false }; }
}

/// <summary>
/// Turns save JSON into file bytes and back.
///
///   [ "TRSV" | version | flags | IV (16, if encrypted) | payload | HMAC-SHA256 (32) ]
///
/// payload = UTF-8 JSON, gzip-compressed (flag 1), then AES-256-CBC encrypted
/// (flag 2). The HMAC covers everything before it, so a damaged or edited
/// file is rejected instead of loading garbage. With Compress and Encrypt
/// both off, the file is just the JSON text (Decode accepts that too).
/// </summary>
public static class SaveCodec
{
    static readonly byte[] Magic = { (byte)'T', (byte)'R', (byte)'S', (byte)'V' };
    const byte Version        = 1;
    const byte FlagCompressed = 1;
    const byte FlagEncrypted  = 2;
    const int  IvLength       = 16;
    const int  MacLength      = 32;

    public static byte[] Encode(string json, SaveCodecOptions options)
    {
        options = options ?? new SaveCodecOptions();
        byte[] payload = Encoding.UTF8.GetBytes(json);
        if (!options.Compress && !options.Encrypt) return payload;

        byte flags = 0;
        if (options.Compress) { payload = Gzip(payload); flags |= FlagCompressed; }

        byte[] iv = new byte[0];
        if (options.Encrypt)
        {
            iv = RandomBytes(IvLength);
            payload = Aes(payload, AesKey(options.Passphrase), iv, encrypt: true);
            flags |= FlagEncrypted;
        }

        using (var ms = new MemoryStream())
        {
            ms.Write(Magic, 0, Magic.Length);
            ms.WriteByte(Version);
            ms.WriteByte(flags);
            ms.Write(iv, 0, iv.Length);
            ms.Write(payload, 0, payload.Length);
            byte[] body = ms.ToArray();
            byte[] mac  = Hmac(body, options.Passphrase);
            ms.Write(mac, 0, mac.Length);
            return ms.ToArray();
        }
    }

    public static string Decode(byte[] data, string passphrase = SaveCodecOptions.DefaultPassphrase)
    {
        if (data == null || data.Length == 0) throw new SaveFormatException("The save file is empty.");
        if (!HasMagic(data)) return DecodePlainJson(data);

        int headerLength = Magic.Length + 2;
        if (data.Length < headerLength + MacLength) throw new SaveFormatException("The save file is truncated.");
        if (data[Magic.Length] > Version)
            throw new SaveFormatException("This save file uses a newer file format (" + data[Magic.Length] + ").");

        byte flags = data[Magic.Length + 1];
        int bodyLength = data.Length - MacLength;

        byte[] expected = Hmac(Slice(data, 0, bodyLength), passphrase);
        if (!FixedTimeEquals(expected, Slice(data, bodyLength, MacLength)))
            throw new SaveFormatException("The save file is damaged or has been edited.");

        int offset = headerLength;
        byte[] iv = new byte[0];
        if ((flags & FlagEncrypted) != 0)
        {
            iv = Slice(data, offset, IvLength);
            offset += IvLength;
        }

        byte[] payload = Slice(data, offset, bodyLength - offset);
        try
        {
            if ((flags & FlagEncrypted)  != 0) payload = Aes(payload, AesKey(passphrase), iv, encrypt: false);
            if ((flags & FlagCompressed) != 0) payload = Gunzip(payload);
        }
        catch (Exception e)
        {
            throw new SaveFormatException("The save file could not be decoded.", e);
        }
        return Encoding.UTF8.GetString(payload);
    }

    // ── Helpers ──────────────────────────────────────────────────────────────

    static bool HasMagic(byte[] data)
    {
        if (data.Length < Magic.Length) return false;
        for (int i = 0; i < Magic.Length; i++) if (data[i] != Magic[i]) return false;
        return true;
    }

    static string DecodePlainJson(byte[] data)
    {
        string text = Encoding.UTF8.GetString(data).TrimStart('﻿', ' ', '\t', '\r', '\n');
        if (!text.StartsWith("{")) throw new SaveFormatException("This is not a Tribe save file.");
        return text;
    }

    static byte[] Gzip(byte[] data)
    {
        using (var output = new MemoryStream())
        {
            using (var gz = new GZipStream(output, CompressionMode.Compress)) gz.Write(data, 0, data.Length);
            return output.ToArray();
        }
    }

    static byte[] Gunzip(byte[] data)
    {
        using (var input = new GZipStream(new MemoryStream(data), CompressionMode.Decompress))
        using (var output = new MemoryStream())
        {
            input.CopyTo(output);
            return output.ToArray();
        }
    }

    static byte[] Aes(byte[] data, byte[] key, byte[] iv, bool encrypt)
    {
        using (var aes = System.Security.Cryptography.Aes.Create())
        {
            aes.KeySize = 256;
            aes.Mode    = CipherMode.CBC;
            aes.Padding = PaddingMode.PKCS7;
            aes.Key = key;
            aes.IV  = iv;
            using (var transform = encrypt ? aes.CreateEncryptor() : aes.CreateDecryptor())
                return transform.TransformFinalBlock(data, 0, data.Length);
        }
    }

    static byte[] AesKey(string passphrase) { return Sha256("aes|" + passphrase); }

    static byte[] Hmac(byte[] data, string passphrase)
    {
        using (var h = new HMACSHA256(Sha256("mac|" + passphrase))) return h.ComputeHash(data);
    }

    static byte[] Sha256(string text)
    {
        using (var sha = SHA256.Create()) return sha.ComputeHash(Encoding.UTF8.GetBytes(text));
    }

    static byte[] RandomBytes(int count)
    {
        var bytes = new byte[count];
        using (var rng = RandomNumberGenerator.Create()) rng.GetBytes(bytes);
        return bytes;
    }

    static byte[] Slice(byte[] data, int offset, int count)
    {
        var result = new byte[count];
        Buffer.BlockCopy(data, offset, result, 0, count);
        return result;
    }

    static bool FixedTimeEquals(byte[] a, byte[] b)
    {
        if (a.Length != b.Length) return false;
        int diff = 0;
        for (int i = 0; i < a.Length; i++) diff |= a[i] ^ b[i];
        return diff == 0;
    }
}
