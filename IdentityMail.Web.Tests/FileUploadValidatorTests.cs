using Xunit;
using System.IO.Compression;
using IdentityMail.Web.Helpers;
using Microsoft.AspNetCore.Http;

namespace IdentityMail.Web.Tests;

public class FileUploadValidatorTests
{
    [Fact]
    public void RejectsExecutableRenamedAsPdf()
    {
        var file = CreateFile("payload.pdf", new byte[] { 0x4D, 0x5A, 0x90, 0x00 });
        Assert.False(FileUploadValidator.IsAllowedAttachment(file));
    }

    [Fact]
    public void AcceptsPdfWithPdfSignature()
    {
        var file = CreateFile("document.pdf", System.Text.Encoding.ASCII.GetBytes("%PDF-1.7\n"));
        Assert.True(FileUploadValidator.IsAllowedAttachment(file));
    }

    [Fact]
    public void RejectsPdfWithoutPdfSignature()
    {
        var file = CreateFile("document.pdf", System.Text.Encoding.UTF8.GetBytes("not a pdf"));
        Assert.False(FileUploadValidator.IsAllowedAttachment(file));
    }

    [Fact]
    public void RejectsUnsupportedExtension()
    {
        var file = CreateFile("payload.exe", new byte[] { 0x4D, 0x5A, 0x90, 0x00 });
        Assert.False(FileUploadValidator.IsAllowedAttachment(file));
    }

    [Fact]
    public void RejectsZipArchiveWithPathTraversalEntry()
    {
        using var stream = new MemoryStream();
        using (var archive = new ZipArchive(stream, ZipArchiveMode.Create, leaveOpen: true))
        {
            var entry = archive.CreateEntry("../outside.txt");
            using var writer = new StreamWriter(entry.Open());
            writer.Write("unsafe");
        }

        var file = CreateFile("archive.zip", stream.ToArray());
        Assert.False(FileUploadValidator.IsAllowedAttachment(file));
    }

    [Fact]
    public void AcceptsSafeZipArchive()
    {
        using var stream = new MemoryStream();
        using (var archive = new ZipArchive(stream, ZipArchiveMode.Create, leaveOpen: true))
        {
            var entry = archive.CreateEntry("readme.txt");
            using var writer = new StreamWriter(entry.Open());
            writer.Write("safe");
        }

        var file = CreateFile("archive.zip", stream.ToArray());
        Assert.True(FileUploadValidator.IsAllowedAttachment(file));
    }

    [Fact]
    public void RejectsTextContainingNullBytes()
    {
        var file = CreateFile("notes.txt", new byte[] { 0x41, 0x00, 0x42 });
        Assert.False(FileUploadValidator.IsAllowedAttachment(file));
    }

    [Fact]
    public void RejectsFilesLargerThanConfiguredLimit()
    {
        var file = CreateFile("document.pdf", new byte[(int)FileUploadValidator.MaxAttachmentSizeBytes + 1]);
        Assert.False(FileUploadValidator.IsAllowedAttachment(file));
    }

    [Fact]
    public void AcceptsPngWithValidDimensions()
    {
        var bytes = CreatePngHeader(1, 1);
        var file = CreateFile("avatar.png", bytes);
        Assert.True(FileUploadValidator.IsAllowedImage(file));
    }

    [Fact]
    public void RejectsPngWithExcessiveDimensions()
    {
        var bytes = CreatePngHeader(5000, 1);
        var file = CreateFile("avatar.png", bytes);
        Assert.False(FileUploadValidator.IsAllowedImage(file));
    }

    [Fact]
    public void RejectsImageWithMismatchedExtension()
    {
        var file = CreateFile("avatar.png", System.Text.Encoding.ASCII.GetBytes("GIF89a"));
        Assert.False(FileUploadValidator.IsAllowedImage(file));
    }

    private static byte[] CreatePngHeader(uint width, uint height)
    {
        var bytes = new byte[33];
        byte[] signature = { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A };
        signature.CopyTo(bytes, 0);
        bytes[11] = 13;
        System.Text.Encoding.ASCII.GetBytes("IHDR").CopyTo(bytes, 12);
        System.Buffers.Binary.BinaryPrimitives.WriteUInt32BigEndian(bytes.AsSpan(16, 4), width);
        System.Buffers.Binary.BinaryPrimitives.WriteUInt32BigEndian(bytes.AsSpan(20, 4), height);
        return bytes;
    }

    private static IFormFile CreateFile(string name, byte[] content)
    {
        var stream = new MemoryStream(content);
        return new FormFile(stream, 0, stream.Length, "upload", name)
        {
            Headers = new HeaderDictionary(),
            ContentType = "application/octet-stream"
        };
    }
}
