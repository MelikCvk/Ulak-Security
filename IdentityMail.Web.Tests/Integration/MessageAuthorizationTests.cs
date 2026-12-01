using System.Net;
using IdentityMail.Web.Context;
using IdentityMail.Web.Entities;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace IdentityMail.Web.Tests.Integration;

public sealed class MessageAuthorizationTests : IClassFixture<UlakWebApplicationFactory>
{
    private readonly UlakWebApplicationFactory _factory;

    public MessageAuthorizationTests(UlakWebApplicationFactory factory)
    {
        _factory = factory;
    }

    [Fact]
    public async Task OutsiderCannotReadAnotherUsersMessage()
    {
        var sender = await CreateUserAsync();
        var receiver = await CreateUserAsync();
        var outsider = await CreateUserAsync();
        var message = await CreateMessageAsync(sender, receiver, "Private message");

        using var client = CreateClientAs(outsider);
        var response = await client.GetAsync($"/Message/Detail/{message.Id}");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task ReceiverCanReadTheirMessage()
    {
        var sender = await CreateUserAsync();
        var receiver = await CreateUserAsync();
        var message = await CreateMessageAsync(sender, receiver, "Visible to receiver");

        using var client = CreateClientAs(receiver);
        var response = await client.GetAsync($"/Message/Detail/{message.Id}");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var html = await response.Content.ReadAsStringAsync();
        Assert.Contains("Visible to receiver", html);
    }

    [Fact]
    public async Task OutsiderCannotDownloadAnotherUsersAttachment()
    {
        var sender = await CreateUserAsync();
        var receiver = await CreateUserAsync();
        var outsider = await CreateUserAsync();
        var message = await CreateMessageAsync(sender, receiver, "Message with attachment");

        int attachmentId;
        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var attachment = new MessageAttachment
            {
                UserMessageId = message.Id,
                FileName = "private-document.pdf",
                StoredFileName = $"{Guid.NewGuid():N}.pdf",
                ContentType = "application/octet-stream",
                FileSizeBytes = 128
            };

            db.MessageAttachments.Add(attachment);
            await db.SaveChangesAsync();
            attachmentId = attachment.Id;
        }

        using var client = CreateClientAs(outsider);
        var response = await client.GetAsync($"/Message/DownloadAttachment?attachmentId={attachmentId}");

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async Task OutsiderCannotLoadAnotherUsersDraft()
    {
        var owner = await CreateUserAsync();
        var outsider = await CreateUserAsync();
        var draft = await CreateMessageAsync(owner, owner, "Secret draft subject", isDraft: true);

        using var client = CreateClientAs(outsider);
        var response = await client.GetAsync($"/Message/Compose?draftId={draft.Id}");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var html = await response.Content.ReadAsStringAsync();
        Assert.DoesNotContain("Secret draft subject", html);
    }

    [Fact]
    public async Task NonAdminCannotOpenAdminUserManagement()
    {
        var user = await CreateUserAsync();

        using var client = CreateClientAs(user, "User");
        var response = await client.GetAsync("/Admin/Users");

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    private HttpClient CreateClientAs(AppUser user, string role = "User")
    {
        var client = _factory.CreateClient();
        client.DefaultRequestHeaders.Add("X-Test-User", user.Id);
        client.DefaultRequestHeaders.Add("X-Test-Roles", role);
        return client;
    }

    private async Task<AppUser> CreateUserAsync()
    {
        using var scope = _factory.Services.CreateScope();
        var userManager = scope.ServiceProvider.GetRequiredService<UserManager<AppUser>>();
        var user = new AppUser
        {
            FirstName = "Integration",
            LastName = "User",
            Email = $"integration-{Guid.NewGuid():N}@example.invalid",
            UserName = $"integration-{Guid.NewGuid():N}@example.invalid",
            EmailConfirmed = true,
            IsActive = true
        };

        user.Email = user.UserName;
        var createResult = await userManager.CreateAsync(user, "ValidPass123");
        Assert.True(createResult.Succeeded, string.Join("; ", createResult.Errors.Select(error => error.Description)));

        var roleResult = await userManager.AddToRoleAsync(user, "User");
        Assert.True(roleResult.Succeeded, string.Join("; ", roleResult.Errors.Select(error => error.Description)));

        return user;
    }

    private async Task<UserMessage> CreateMessageAsync(
        AppUser sender,
        AppUser receiver,
        string subject,
        bool isDraft = false)
    {
        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var message = new UserMessage
        {
            SenderId = sender.Id,
            ReceiverId = receiver.Id,
            Subject = subject,
            Body = "<p>Integration test body</p>",
            SendDate = DateTime.UtcNow,
            IsDraft = isDraft
        };

        db.UserMessages.Add(message);
        await db.SaveChangesAsync();
        return message;
    }
}
