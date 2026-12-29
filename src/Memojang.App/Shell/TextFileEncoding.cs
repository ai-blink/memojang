using System.Globalization;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;

namespace Memojang.App.Shell;

public sealed record TextFileEncoding(string DisplayName, Encoding Encoding, bool EmitsPreamble)
{
    public static TextFileEncoding Utf8 { get; } = new("UTF-8", new UTF8Encoding(false), false);
    public static TextFileEncoding Utf8Bom { get; } = new("UTF-8 BOM", new UTF8Encoding(true), true);
    public static TextFileEncoding Utf16Le { get; } = new("UTF-16 LE", new UnicodeEncoding(false, true), true);
    public static TextFileEncoding Utf16Be { get; } = new("UTF-16 BE", new UnicodeEncoding(true, true), true);

    public bool IsUnicode => Encoding is UTF8Encoding or UnicodeEncoding;

    public string Key =>
        this == Utf8 ? "utf-8"
        : this == Utf8Bom ? "utf-8-bom"
        : this == Utf16Le ? "utf-16le"
        : this == Utf16Be ? "utf-16be"
        : $"ansi-{Encoding.CodePage}";

    public static TextFileEncoding FromKey(string? key) => key switch
    {
        "utf-8-bom" => Utf8Bom,
        "utf-16le" => Utf16Le,
        "utf-16be" => Utf16Be,
        string ansi when ansi.StartsWith("ansi-", StringComparison.Ordinal) && int.TryParse(ansi[5..], out int codePage) => Ansi(codePage),
        _ => Utf8
    };

    public static TextFileEncoding Ansi(int codePage)
    {
        TextFileCodec.EnsureCodePagesRegistered();
        return new($"ANSI ({codePage})", Encoding.GetEncoding(codePage), false);
    }
}

// HasUndecodedBytes: some bytes had no character and are shown as U+FFFD, so saving this text cannot give them back.
public sealed record DecodedText(string Text, TextFileEncoding Encoding, bool HasUndecodedBytes = false);

// Reads without trusting the platform default (UTF-8 on .NET) so legacy ANSI files such as CP949 are not
// silently decoded as U+FFFD and then overwritten. Detection order: BOM -> strict UTF-8 -> system ANSI code page.
public static class TextFileCodec
{
    private static readonly UTF8Encoding StrictUtf8 = new(false, throwOnInvalidBytes: true);
    private static bool _codePagesRegistered;

    public static int SystemAnsiCodePage => GetSystemAnsiCodePage();

    public static DecodedText Decode(byte[] bytes) => Decode(bytes, GetSystemAnsiCodePage());

    public static DecodedText Decode(byte[] bytes, int fallbackAnsiCodePage)
    {
        if (StartsWith(bytes, 0xEF, 0xBB, 0xBF))
        {
            return DecodeBody(bytes, 3, TextFileEncoding.Utf8Bom);
        }

        if (StartsWith(bytes, 0xFF, 0xFE))
        {
            return DecodeBody(bytes, 2, TextFileEncoding.Utf16Le);
        }

        if (StartsWith(bytes, 0xFE, 0xFF))
        {
            return DecodeBody(bytes, 2, TextFileEncoding.Utf16Be);
        }

        try
        {
            return new(StrictUtf8.GetString(bytes), TextFileEncoding.Utf8);
        }
        catch (DecoderFallbackException)
        {
            return DecodeBody(bytes, 0, TextFileEncoding.Ansi(fallbackAnsiCodePage));
        }
    }

    // Code pages quietly turn unreadable bytes into '?', which would then be saved as real question marks. Bytes that
    // neither decode strictly nor survive a round trip are made visible and flagged instead.
    private static DecodedText DecodeBody(byte[] bytes, int preambleLength, TextFileEncoding encoding)
    {
        ReadOnlySpan<byte> body = bytes.AsSpan(preambleLength);
        string text = encoding.Encoding.GetString(body);
        if (body.SequenceEqual(encoding.Encoding.GetBytes(text)))
        {
            return new(text, encoding);
        }

        try
        {
            WithDecoderFallback(encoding.Encoding, DecoderFallback.ExceptionFallback).GetString(body);
            return new(text, encoding);
        }
        catch (DecoderFallbackException)
        {
            string marked = WithDecoderFallback(encoding.Encoding, new DecoderReplacementFallback("\uFFFD")).GetString(body);
            return new(marked, encoding, HasUndecodedBytes: true);
        }
    }

    private static Encoding WithDecoderFallback(Encoding encoding, DecoderFallback fallback)
    {
        var copy = (Encoding)encoding.Clone();
        copy.DecoderFallback = fallback;
        return copy;
    }

    public static byte[] Encode(string text, TextFileEncoding encoding)
    {
        byte[] preamble = encoding.EmitsPreamble ? encoding.Encoding.GetPreamble() : [];
        byte[] body = encoding.Encoding.GetBytes(text);
        return [.. preamble, .. body];
    }

    public static bool CanEncodeLosslessly(string text, TextFileEncoding encoding)
    {
        if (encoding.IsUnicode)
        {
            return true;
        }

        Encoding strict = Encoding.GetEncoding(
            encoding.Encoding.CodePage,
            EncoderFallback.ExceptionFallback,
            DecoderFallback.ExceptionFallback);
        try
        {
            strict.GetBytes(text);
            return true;
        }
        catch (EncoderFallbackException)
        {
            return false;
        }
    }

    public static DecodedText Read(string path) => Decode(File.ReadAllBytes(path));

    public static async Task<DecodedText> ReadAsync(string path) => Decode(await File.ReadAllBytesAsync(path));

    public static void Write(string path, string text, TextFileEncoding encoding) =>
        AtomicFile.Write(path, Encode(text, encoding));

    internal static void EnsureCodePagesRegistered()
    {
        if (!_codePagesRegistered)
        {
            Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
            _codePagesRegistered = true;
        }
    }

    private static int GetSystemAnsiCodePage()
    {
        // GetACP returns 65001 when "Beta: Use Unicode UTF-8" is on; fall back to the culture's legacy page then.
        int codePage = GetACP();
        return codePage == 65001 ? CultureInfo.CurrentCulture.TextInfo.ANSICodePage : codePage;
    }

    private static bool StartsWith(byte[] bytes, params byte[] prefix) =>
        bytes.Length >= prefix.Length && bytes.AsSpan(0, prefix.Length).SequenceEqual(prefix);

    [DllImport("kernel32.dll")]
    private static extern int GetACP();
}
