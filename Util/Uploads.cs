using System.Security.Cryptography;
using System.Text.RegularExpressions;
using MySqlConnector;
using PassItOn.Data;

namespace PassItOn.Util;

/// <summary>Checks and stores uploaded images (IFormFile, Lecture 11). The bytes go to the photo_files table.</summary>
public sealed partial class Uploads(PhotoDao photos)
{
    public const long MaxBytes = 2L * 1024 * 1024;
    public const int MaxFiles = 4;

    [GeneratedRegex("^[a-f0-9]{32}\\.(jpg|png|webp)$")]
    private static partial Regex OurName();

    public static bool IsOurName(string? name) => name != null && OurName().IsMatch(name);

    public static string ContentType(string name) =>
        name.EndsWith(".png") ? "image/png" : name.EndsWith(".webp") ? "image/webp" : "image/jpeg";

    /// <summary>Null when the file is fine, otherwise a sentence about what is wrong.</summary>
    public static string? Check(IFormFile file)
    {
        string name = string.IsNullOrEmpty(file.FileName) ? "A photo" : "“" + Path.GetFileName(file.FileName) + "”";
        if (file.Length > MaxBytes)
        {
            return name + " is larger than 2 MB.";
        }
        string? detected = DetectType(file);
        if (detected == null || detected != file.ContentType)
        {
            return name + " is not a JPEG, PNG or WebP image.";
        }
        return null;
    }

    /// <summary>Stores the bytes under a new random name (ours, never theirs) and returns that name.</summary>
    public async Task<string> SaveAsync(IFormFile file)
    {
        string ext = DetectType(file) switch
        {
            "image/png" => "png",
            "image/webp" => "webp",
            _ => "jpg",
        };
        string fileName = Convert.ToHexStringLower(RandomNumberGenerator.GetBytes(16)) + "." + ext;
        using var buffer = new MemoryStream();
        await file.CopyToAsync(buffer);
        await photos.SaveFileAsync(fileName, buffer.ToArray());
        return fileName;
    }

    public async Task DeleteAsync(string? fileName)
    {
        if (!IsOurName(fileName)) return;
        try
        {
            await photos.DeleteFileAsync(fileName!);
        }
        catch (MySqlException)
        {
            // best effort: a leftover photo row wastes space but breaks nothing
        }
    }

    // trust the file's first bytes, not its name or the browser's content type
    private static string? DetectType(IFormFile file)
    {
        byte[] head = new byte[12];
        int n;
        using (var stream = file.OpenReadStream())
        {
            n = stream.ReadAtLeast(head, head.Length, throwOnEndOfStream: false);
        }
        if (n >= 3 && head[0] == 0xFF && head[1] == 0xD8 && head[2] == 0xFF)
        {
            return "image/jpeg";
        }
        if (n >= 8 && head.AsSpan(0, 8).SequenceEqual(new byte[] { 0x89, (byte)'P', (byte)'N', (byte)'G', 0x0D, 0x0A, 0x1A, 0x0A }))
        {
            return "image/png";
        }
        if (n >= 12 && head[0] == 'R' && head[1] == 'I' && head[2] == 'F' && head[3] == 'F'
            && head[8] == 'W' && head[9] == 'E' && head[10] == 'B' && head[11] == 'P')
        {
            return "image/webp";
        }
        return null;
    }
}
