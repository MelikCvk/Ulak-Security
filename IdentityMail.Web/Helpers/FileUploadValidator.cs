namespace IdentityMail.Web.Helpers;

public static class FileUploadValidator
{
    public static readonly string[] AllowedImageExtensions = { ".jpg", ".jpeg", ".png", ".gif", ".webp" };
    public static readonly string[] AllowedImageContentTypes = { "image/jpeg", "image/png", "image/gif", "image/webp" };
    public const long MaxImageSizeBytes = 5 * 1024 * 1024;

    public static readonly string[] AllowedAttachmentExtensions =
        { ".jpg", ".jpeg", ".png", ".gif", ".webp", ".pdf", ".doc", ".docx", ".xls", ".xlsx", ".txt", ".zip" };
    public const long MaxAttachmentSizeBytes = 10 * 1024 * 1024;
    public const int MaxAttachmentsPerMessage = 5;

    public static bool IsAllowedImage(IFormFile file)
    {
        if (file.Length <= 0 || file.Length > MaxImageSizeBytes) return false;
        var ext = Path.GetExtension(file.FileName).ToLowerInvariant();
        return AllowedImageExtensions.Contains(ext) &&
               AllowedImageContentTypes.Contains(file.ContentType.ToLowerInvariant());
    }

    public static bool IsAllowedAttachment(IFormFile file)
    {
        if (file.Length <= 0 || file.Length > MaxAttachmentSizeBytes) return false;
        var ext = Path.GetExtension(file.FileName).ToLowerInvariant();
        return AllowedAttachmentExtensions.Contains(ext);
    }

    public static async Task<bool> IsAllowedAttachmentAsync(IFormFile file)
    {
        if (!IsAllowedAttachment(file)) return false;

        var extension = Path.GetExtension(file.FileName).ToLowerInvariant();
        var header = new byte[12];
        await using var stream = file.OpenReadStream();
        var bytesRead = 0;
        while (bytesRead < header.Length)
        {
            var read = await stream.ReadAsync(header.AsMemory(bytesRead, header.Length - bytesRead));
            if (read == 0) break;
            bytesRead += read;
        }
        if (bytesRead == 0) return false;

        return extension switch
        {
            ".jpg" or ".jpeg" => bytesRead >= 3 && header[0] == 0xFF && header[1] == 0xD8 && header[2] == 0xFF,
            ".png" => bytesRead >= 8 && header.AsSpan(0, 8).SequenceEqual(new byte[] { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A }),
            ".gif" => bytesRead >= 6 && (header.AsSpan(0, 6).SequenceEqual("GIF87a"u8) || header.AsSpan(0, 6).SequenceEqual("GIF89a"u8)),
            ".webp" => bytesRead >= 12 && header.AsSpan(0, 4).SequenceEqual("RIFF"u8) && header.AsSpan(8, 4).SequenceEqual("WEBP"u8),
            ".pdf" => bytesRead >= 5 && header.AsSpan(0, 5).SequenceEqual("%PDF-"u8),
            ".zip" or ".docx" or ".xlsx" => bytesRead >= 4 && header[0] == 0x50 && header[1] == 0x4B &&
                                                   ((header[2] == 0x03 && header[3] == 0x04) ||
                                                    (header[2] == 0x05 && header[3] == 0x06) ||
                                                    (header[2] == 0x07 && header[3] == 0x08)),
            ".doc" or ".xls" => bytesRead >= 8 && header.AsSpan(0, 8).SequenceEqual(new byte[] { 0xD0, 0xCF, 0x11, 0xE0, 0xA1, 0xB1, 0x1A, 0xE1 }),
            ".txt" => !header.AsSpan(0, bytesRead).Contains((byte)0),
            _ => false
        };
    }
}
