namespace TripMateAI.Application.Services;

/// <summary>
/// What may be uploaded. The file name's extension picks the type, and the file's first bytes must agree with it, so a
/// renamed program or a web page cannot be stored as a "PDF". The content type served back is ours, never the client's.
/// </summary>
public static class DocumentFileRules
{
    private static readonly Dictionary<string, string> Types = new(StringComparer.OrdinalIgnoreCase)
    {
        [".pdf"] = "application/pdf",
        [".png"] = "image/png",
        [".jpg"] = "image/jpeg",
        [".jpeg"] = "image/jpeg",
        [".webp"] = "image/webp",
        [".docx"] = "application/vnd.openxmlformats-officedocument.wordprocessingml.document",
        [".txt"] = "text/plain",
    };

    public static IReadOnlyList<string> AllowedExtensions { get; } = Types.Keys.Order().ToList();

    public static string? ContentTypeFor(string extension) => Types.GetValueOrDefault(extension);

    public static bool LooksLike(string extension, ReadOnlySpan<byte> bytes)
    {
        static bool Starts(ReadOnlySpan<byte> b, params byte[] sig) => b.Length >= sig.Length && b[..sig.Length].SequenceEqual(sig);
        switch (extension.ToLowerInvariant())
        {
            case ".pdf": return Starts(bytes, 0x25, 0x50, 0x44, 0x46, 0x2D); // %PDF-
            case ".png": return Starts(bytes, 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A);
            case ".jpg" or ".jpeg": return Starts(bytes, 0xFF, 0xD8, 0xFF);
            case ".webp": return bytes.Length >= 12 && Starts(bytes, 0x52, 0x49, 0x46, 0x46) && bytes.Slice(8, 4).SequenceEqual("WEBP"u8);
            case ".docx": return Starts(bytes, 0x50, 0x4B, 0x03, 0x04); // a zip container
            case ".txt":
                // Plain text has no signature: refuse anything with NUL bytes or that is not valid UTF-8.
                if (bytes.Contains((byte)0)) return false;
                try { new System.Text.UTF8Encoding(false, true).GetCharCount(bytes); return true; }
                catch (System.Text.DecoderFallbackException) { return false; }
            default: return false;
        }
    }
}
