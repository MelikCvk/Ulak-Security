using IdentityMail.Web.Helpers;
using Microsoft.AspNetCore.Http;
using Xunit;

namespace IdentityMail.Web.Tests;

public class FileUploadValidatorTests
{
    [Fact]
    public async Task ValidPdfSignatureIsAccepted()
    {
        var file = CreateFile("document.pdf", "%PDF-1.7\ncontent"u8.ToArray(), "application/pdf");

        Assert.True(await FileUploadValidator.IsAllowedAttachmentAsync(file));
    }

    [Fact]
    public async Task ExecutableRenamedAsPdfIsRejected()
    {
        var file = CreateFile("document.pdf", new byte[] { 0x4D, 0x5A, 0x90, 0x00 }, "application/pdf");

        Assert.False(await FileUploadValidator.IsAllowedAttachmentAsync(file));
    }

    [Fact]
    public async Task UnsupportedExtensionIsRejected()
    {
        var file = CreateFile("payload.exe", new byte[] { 0x4D, 0x5A }, "application/octet-stream");

        Assert.False(await FileUploadValidator.IsAllowedAttachmentAsync(file));
    }

    [Fact]
    public async Task PngWithValidSignatureIsAccepted()
    {
        var file = CreateFile(
            "image.png",
            new byte[] { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A },
            "image/png");

        Assert.True(await FileUploadValidator.IsAllowedAttachmentAsync(file));
    }

    [Fact]
    public async Task EmptyAttachmentIsRejected()
    {
        var file = CreateFile("empty.pdf", Array.Empty<byte>(), "application/pdf");

        Assert.False(await FileUploadValidator.IsAllowedAttachmentAsync(file));
    }

    private static FormFile CreateFile(string fileName, byte[] content, string contentType)
    {
        var stream = new MemoryStream(content);
        return new FormFile(stream, 0, stream.Length, "file", fileName)
        {
            Headers = new HeaderDictionary(),
            ContentType = contentType
        };
    }
}
