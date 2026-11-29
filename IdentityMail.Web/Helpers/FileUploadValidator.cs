using System.IO.Compression;
using System.Text;

namespace IdentityMail.Web.Helpers;

public static class FileUploadValidator
{
    public static readonly string[] AllowedImageExtensions = { ".jpg", ".jpeg", ".png", ".gif", ".webp" };
    public const long MaxImageSizeBytes = 5 * 1024 * 1024;
    public static readonly string[] AllowedAttachmentExtensions =
        { ".jpg", ".jpeg", ".png", ".gif", ".webp", ".pdf", ".doc", ".docx", ".xls", ".xlsx", ".txt", ".zip" };
    public const long MaxAttachmentSizeBytes = 10 * 1024 * 1024;
    public const int MaxAttachmentsPerMessage = 5;

    private static readonly byte[] PngSignature = { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A };
    private static readonly byte[] OleSignature = { 0xD0, 0xCF, 0x11, 0xE0, 0xA1, 0xB1, 0x1A, 0xE1 };

    public static bool IsAllowedImage(IFormFile? file)
    {
        if (file is null || file.Length <= 0 || file.Length > MaxImageSizeBytes)
            return false;

        var extension = Path.GetExtension(file.FileName).ToLowerInvariant();
        if (!AllowedImageExtensions.Contains(extension, StringComparer.Ordinal))
            return false;

        try
        {
            using var stream = file.OpenReadStream();
            return HasValidImageSignature(stream, extension);
        }
        catch (IOException)
        {
            return false;
        }
    }

    public static bool IsAllowedAttachment(IFormFile? file)
    {
        if (file is null || file.Length <= 0 || file.Length > MaxAttachmentSizeBytes)
            return false;

        var extension = Path.GetExtension(file.FileName).ToLowerInvariant();
        if (!AllowedAttachmentExtensions.Contains(extension, StringComparer.Ordinal))
            return false;

        try
        {
            using var stream = file.OpenReadStream();
            return extension switch
            {
                ".jpg" or ".jpeg" or ".png" or ".gif" or ".webp" => HasValidImageSignature(stream, extension),
                ".pdf" => StartsWith(stream, "%PDF-"u8),
                ".doc" or ".xls" => StartsWith(stream, OleSignature),
                ".docx" => IsValidOfficeArchive(stream, "word/document.xml"),
                ".xlsx" => IsValidOfficeArchive(stream, "xl/workbook.xml"),
                ".zip" => IsSafeZipArchive(stream, requiredEntry: null),
                ".txt" => IsUtf8Text(stream),
                _ => false
            };
        }
        catch (Exception ex) when (ex is IOException or InvalidDataException or ArgumentException or DecoderFallbackException)
        {
            return false;
        }
    }

    private static bool HasValidImageSignature(Stream stream, string extension)
    {
        return extension switch
        {
            ".jpg" or ".jpeg" => StartsWith(stream, new byte[] { 0xFF, 0xD8, 0xFF }),
            ".png" => StartsWith(stream, PngSignature),
            ".gif" => StartsWith(stream, "GIF87a"u8) || StartsWith(stream, "GIF89a"u8),
            ".webp" => HasWebpSignature(stream),
            _ => false
        };
    }

    private static bool HasWebpSignature(Stream stream)
    {
        Span<byte> header = stackalloc byte[12];
        if (!ReadExactly(stream, header))
            return false;

        return header[..4].SequenceEqual("RIFF"u8) &&
               header[8..12].SequenceEqual("WEBP"u8);
    }

    private static bool StartsWith(Stream stream, ReadOnlySpan<byte> signature)
    {
        Span<byte> header = stackalloc byte[signature.Length];
        return ReadExactly(stream, header) && header.SequenceEqual(signature);
    }

    private static bool ReadExactly(Stream stream, Span<byte> buffer)
    {
        var totalRead = 0;
        while (totalRead < buffer.Length)
        {
            var read = stream.Read(buffer[totalRead..]);
            if (read == 0)
                return false;

            totalRead += read;
        }

        return true;
    }

    private static bool IsUtf8Text(Stream stream)
    {
        using var reader = new StreamReader(stream, new UTF8Encoding(false, true), detectEncodingFromByteOrderMarks: false, bufferSize: 1024, leaveOpen: true);
        var buffer = new char[4096];
        int read;
        while ((read = reader.Read(buffer, 0, buffer.Length)) > 0)
        {
            for (var i = 0; i < read; i++)
            {
                if (buffer[i] == '\0')
                    return false;
            }
        }

        return true;
    }

    private static bool IsValidOfficeArchive(Stream stream, string requiredDocumentEntry)
    {
        if (!stream.CanSeek)
            return false;

        stream.Position = 0;
        using var archive = new ZipArchive(stream, ZipArchiveMode.Read, leaveOpen: true);
        if (archive.Entries.Count > 500)
            return false;

        var totalUncompressedSize = 0L;
        foreach (var entry in archive.Entries)
        {
            if (IsUnsafeArchivePath(entry.FullName))
                return false;

            totalUncompressedSize += entry.Length;
            if (totalUncompressedSize > 100L * 1024 * 1024)
                return false;
        }

        return archive.GetEntry("[Content_Types].xml") is not null &&
               archive.GetEntry(requiredDocumentEntry) is not null;
    }

    private static bool IsSafeZipArchive(Stream stream, string? requiredEntry)
    {
        if (!stream.CanSeek)
            return false;

        stream.Position = 0;
        using var archive = new ZipArchive(stream, ZipArchiveMode.Read, leaveOpen: true);
        if (archive.Entries.Count is 0 or > 500)
            return false;

        var totalUncompressedSize = 0L;
        foreach (var entry in archive.Entries)
        {
            if (IsUnsafeArchivePath(entry.FullName))
                return false;

            totalUncompressedSize += entry.Length;
            if (totalUncompressedSize > 100L * 1024 * 1024)
                return false;
        }

        return requiredEntry is null || archive.GetEntry(requiredEntry) is not null;
    }

    private static bool IsUnsafeArchivePath(string entryName)
    {
        if (string.IsNullOrWhiteSpace(entryName) || entryName.StartsWith('/') || entryName.StartsWith('\\'))
            return true;

        var segments = entryName.Replace('\\', '/').Split('/');
        return segments.Any(segment => segment is "." or "..");
    }
}
