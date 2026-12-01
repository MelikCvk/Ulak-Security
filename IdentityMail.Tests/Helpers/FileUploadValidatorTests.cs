using IdentityMail.Web.Helpers;
using System.IO.Compression;
using Microsoft.AspNetCore.Http;
using Xunit;

namespace IdentityMail.Tests.Helpers;

public class FileUploadValidatorTests
{
    [Fact]
    public void IsAllowedImage_AcceptsPngWithValidHeaderAndDimensions()
    {
        var bytes = new byte[33];
        new byte[] { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A }.CopyTo(bytes, 0);
        bytes[11] = 13;
        "IHDR"u8.CopyTo(bytes.AsSpan(12, 4));
        bytes[19] = 64;
        bytes[23] = 64;

        using var stream = new MemoryStream(bytes);
        var file = new FormFile(stream, 0, stream.Length, "file", "profile.png");

        Assert.True(FileUploadValidator.IsAllowedImage(file));
    }

    [Fact]
    public void IsAllowedImage_RejectsDimensionsAboveConfiguredLimit()
    {
        var bytes = new byte[33];
        new byte[] { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A }.CopyTo(bytes, 0);
        bytes[11] = 13;
        "IHDR"u8.CopyTo(bytes.AsSpan(12, 4));
        bytes[16] = 0x20;
        bytes[17] = 0x00;
        bytes[19] = 0x01;
        bytes[23] = 0x01;

        using var stream = new MemoryStream(bytes);
        var file = new FormFile(stream, 0, stream.Length, "file", "oversized.png");

        Assert.False(FileUploadValidator.IsAllowedImage(file));
    }

    [Theory]
    [InlineData("payload.exe")]
    [InlineData("script.html")]
    [InlineData("archive.js")]
    public void IsAllowedAttachment_RejectsUnsupportedExtensions(string fileName)
    {
        using var stream = new MemoryStream(new byte[] { 1, 2, 3 });
        var file = new FormFile(stream, 0, stream.Length, "file", fileName);

        Assert.False(FileUploadValidator.IsAllowedAttachment(file));
    }
    [Fact]
    public void IsAllowedAttachment_AcceptsSafeZipArchive()
    {
        using var stream = new MemoryStream();
        using (var archive = new ZipArchive(stream, ZipArchiveMode.Create, leaveOpen: true))
        {
            using var writer = new StreamWriter(archive.CreateEntry("readme.txt").Open());
            writer.Write("safe content");
        }

        stream.Position = 0;
        var file = new FormFile(stream, 0, stream.Length, "file", "archive.zip");

        Assert.True(FileUploadValidator.IsAllowedAttachment(file));
    }

    [Fact]
    public void IsAllowedAttachment_RejectsZipSlipPaths()
    {
        using var stream = new MemoryStream();
        using (var archive = new ZipArchive(stream, ZipArchiveMode.Create, leaveOpen: true))
        {
            using var writer = new StreamWriter(archive.CreateEntry("../outside.txt").Open());
            writer.Write("unsafe path");
        }

        stream.Position = 0;
        var file = new FormFile(stream, 0, stream.Length, "file", "archive.zip");

        Assert.False(FileUploadValidator.IsAllowedAttachment(file));
    }

}
