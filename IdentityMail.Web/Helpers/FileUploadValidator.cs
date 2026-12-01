using System.Buffers.Binary;
using System.IO.Compression;
using System.Text;

namespace IdentityMail.Web.Helpers;

public static class FileUploadValidator
{
    public static readonly string[] AllowedImageExtensions = { ".jpg", ".jpeg", ".png", ".gif" };
    public const long MaxImageSizeBytes = 5 * 1024 * 1024;
    public const int MaxImageWidth = 4096;
    public const int MaxImageHeight = 4096;
    public const long MaxImagePixels = 16_000_000;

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
            if (!TryGetImageDimensions(stream, extension, out var width, out var height))
                return false;

            return width > 0 && height > 0 &&
                   width <= MaxImageWidth && height <= MaxImageHeight &&
                   (long)width * height <= MaxImagePixels;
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
                ".jpg" or ".jpeg" or ".png" or ".gif" => HasValidImageSignature(stream, extension),
                ".webp" => HasWebpSignature(stream),
                ".pdf" => StartsWith(stream, "%PDF-"u8),
                ".doc" or ".xls" => StartsWith(stream, OleSignature),
                ".docx" => IsValidOfficeArchive(stream, "word/document.xml"),
                ".xlsx" => IsValidOfficeArchive(stream, "xl/workbook.xml"),
                ".zip" => IsSafeZipArchive(stream, requiredEntry: null),
                ".txt" => IsUtf8Text(stream),
                _ => false
            };
        }
        catch (Exception ex) when (ex is IOException or InvalidDataException or ArgumentException)
        {
            return false;
        }
    }

    private static bool HasValidImageSignature(Stream stream, string extension) =>
        TryGetImageDimensions(stream, extension, out _, out _);

    private static bool TryGetImageDimensions(Stream stream, string extension, out int width, out int height)
    {
        width = 0;
        height = 0;
        if (!stream.CanSeek)
            return false;

        stream.Position = 0;
        return extension switch
        {
            ".png" => TryReadPngDimensions(stream, out width, out height),
            ".gif" => TryReadGifDimensions(stream, out width, out height),
            ".jpg" or ".jpeg" => TryReadJpegDimensions(stream, out width, out height),
            _ => false
        };
    }

    private static bool TryReadPngDimensions(Stream stream, out int width, out int height)
    {
        width = height = 0;
        Span<byte> header = stackalloc byte[24];
        if (!stream.CanSeek || stream.Length < 33 || !ReadExactly(stream, header) ||
            !header[..8].SequenceEqual(PngSignature) ||
            BinaryPrimitives.ReadUInt32BigEndian(header[8..12]) != 13 ||
            !header[12..16].SequenceEqual("IHDR"u8))
            return false;

        var parsedWidth = BinaryPrimitives.ReadUInt32BigEndian(header[16..20]);
        var parsedHeight = BinaryPrimitives.ReadUInt32BigEndian(header[20..24]);
        if (parsedWidth > int.MaxValue || parsedHeight > int.MaxValue)
            return false;

        width = (int)parsedWidth;
        height = (int)parsedHeight;
        return width > 0 && height > 0;
    }

    private static bool TryReadGifDimensions(Stream stream, out int width, out int height)
    {
        width = height = 0;
        Span<byte> header = stackalloc byte[10];
        if (!stream.CanSeek || stream.Length < 13 || !ReadExactly(stream, header) ||
            !(header[..6].SequenceEqual("GIF87a"u8) || header[..6].SequenceEqual("GIF89a"u8)))
            return false;

        width = BinaryPrimitives.ReadUInt16LittleEndian(header[6..8]);
        height = BinaryPrimitives.ReadUInt16LittleEndian(header[8..10]);
        return width > 0 && height > 0;
    }

    private static bool TryReadJpegDimensions(Stream stream, out int width, out int height)
    {
        width = height = 0;
        Span<byte> signature = stackalloc byte[3];
        if (!ReadExactly(stream, signature) || signature[0] != 0xFF || signature[1] != 0xD8 || signature[2] != 0xFF)
            return false;

        stream.Position = 2;
        for (var markerCount = 0; markerCount < 1024; markerCount++)
        {
            int prefix;
            do
            {
                prefix = stream.ReadByte();
                if (prefix < 0) return false;
            } while (prefix != 0xFF);

            int marker;
            do
            {
                marker = stream.ReadByte();
                if (marker < 0) return false;
            } while (marker == 0xFF);

            if (marker == 0x00)
                continue;
            if (marker is 0xD9 or 0xDA)
                return false;
            if (marker is 0xD8 or 0x01 or >= 0xD0 and <= 0xD7)
                continue;

            var high = stream.ReadByte();
            var low = stream.ReadByte();
            if (high < 0 || low < 0)
                return false;

            var segmentLength = (high << 8) | low;
            if (segmentLength < 2)
                return false;

            if (marker is 0xC0 or 0xC1 or 0xC2 or 0xC3 or 0xC5 or 0xC6 or 0xC7 or
                0xC9 or 0xCA or 0xCB or 0xCD or 0xCE or 0xCF)
            {
                if (segmentLength < 11)
                    return false;

                var precision = stream.ReadByte();
                var heightHigh = stream.ReadByte();
                var heightLow = stream.ReadByte();
                var widthHigh = stream.ReadByte();
                var widthLow = stream.ReadByte();
                var componentCount = stream.ReadByte();
                if (precision < 0 || heightHigh < 0 || heightLow < 0 ||
                    widthHigh < 0 || widthLow < 0 || componentCount is < 1 or > 4 ||
                    segmentLength < 8 + 3 * componentCount)
                    return false;

                height = (heightHigh << 8) | heightLow;
                width = (widthHigh << 8) | widthLow;
                return width > 0 && height > 0;
            }

            if (!SkipBytes(stream, segmentLength - 2))
                return false;
        }

        return false;
    }

    private static bool SkipBytes(Stream stream, int count)
    {
        Span<byte> buffer = stackalloc byte[256];
        while (count > 0)
        {
            var read = stream.Read(buffer[..Math.Min(buffer.Length, count)]);
            if (read <= 0) return false;
            count -= read;
        }

        return true;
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

            if (entry.Length > 100L * 1024 * 1024 - totalUncompressedSize)
                return false;
            totalUncompressedSize += entry.Length;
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

            const long maxUncompressedSize = 100L * 1024 * 1024;
            if (entry.Length > maxUncompressedSize - totalUncompressedSize)
                return false;

            totalUncompressedSize += entry.Length;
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
