using System.Security.Cryptography;
using System.Text;

namespace CodeSmellAuditor.Fix;

/// <summary>
/// A file read from disk with the encoding and content hash needed to write it back unchanged
/// apart from the fix.
/// </summary>
public sealed record LoadedSource(string Path, string Content, Encoding Encoding, string Hash)
{
    /// <exception cref="InvalidDataException">The text cannot be written back byte for byte.</exception>
    public static LoadedSource Load(string path)
    {
        byte[] bytes = File.ReadAllBytes(path);
        using var reader = new StreamReader(new MemoryStream(bytes), new UTF8Encoding(false), detectEncodingFromByteOrderMarks: true);
        string content = reader.ReadToEnd();
        Encoding encoding = reader.CurrentEncoding;

        // Bytes that are invalid in the detected encoding decode to replacement characters, so saving would lose them.
        if (!bytes.AsSpan().SequenceEqual([.. encoding.GetPreamble(), .. encoding.GetBytes(content)]))
        {
            throw new InvalidDataException("unsupported encoding: the file is not valid UTF-8 and has no matching byte order mark");
        }

        return new LoadedSource(path, content, encoding, Convert.ToHexString(SHA256.HashData(bytes)));
    }

    public static string HashOf(string path) => Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(path)));
}
