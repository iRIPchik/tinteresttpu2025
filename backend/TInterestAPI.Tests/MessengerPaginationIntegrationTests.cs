using System.Security.Claims;
using System.Globalization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging.Abstractions;
using MessengerService.Controllers;
using MessengerService.Data;
using MessengerService.Dtos;
using MessengerService.Models;
using Testcontainers.PostgreSql;
using Xunit;

namespace TInterestAPI.Tests;

public sealed class MessengerPaginationIntegrationTests : IAsyncLifetime
{
    private readonly PostgreSqlContainer _postgres = new PostgreSqlBuilder()
        .WithImage("postgres:16-alpine")
        .Build();

    public async Task InitializeAsync()
    {
        await _postgres.StartAsync();
        await using var db = CreateDb();
        await db.Database.MigrateAsync();
    }

    public async Task DisposeAsync() => await _postgres.DisposeAsync();

    [Fact]
    public async Task GetMessages_IsBoundedAndContinuesWithStableCursor()
    {
        var conversationId = Guid.NewGuid();
        var userId = "user-1";
        var now = DateTime.UtcNow;

        await using (var db = CreateDb())
        {
            db.Conversations.Add(new Conversation
            {
                Id = conversationId,
                Members =
                [
                    new ConversationMember { UserId = userId }
                ]
            });

            for (var index = 0; index < 5; index++)
            {
                db.Messages.Add(new Message
                {
                    Id = Guid.NewGuid(),
                    ConversationId = conversationId,
                    SenderId = index % 2 == 0 ? userId : "user-2",
                    Text = $"message-{index}",
                    CreatedAt = now.AddMinutes(index)
                });
            }

            await db.SaveChangesAsync();
        }

        await using var readDb = CreateDb();
        var firstContext = CreateHttpContext(userId);
        var controller = new MessagesController(
            readDb,
            hub: null!,
            httpClientFactory: null!,
            configuration: new ConfigurationBuilder().Build(),
            logger: NullLogger<MessagesController>.Instance,
            environment: null!)
        {
            ControllerContext = new ControllerContext { HttpContext = firstContext }
        };

        var firstAction = await controller.GetMessages(conversationId, limit: 2);
        var firstResult = Assert.IsType<OkObjectResult>(firstAction.Result);
        var firstPage = Assert.IsType<List<MessageDto>>(firstResult.Value);

        Assert.Equal(2, firstPage.Count);
        Assert.Equal(["message-3", "message-4"], firstPage.Select(message => message.Text));
        Assert.Equal("true", firstContext.Response.Headers["X-Has-More"].ToString());

        var beforeCreatedAt = DateTime.Parse(
            firstContext.Response.Headers["X-Next-Before-CreatedAt"].ToString(),
            CultureInfo.InvariantCulture,
            DateTimeStyles.RoundtripKind);
        var beforeId = Guid.Parse(firstContext.Response.Headers["X-Next-Before-Id"].ToString());

        var secondContext = CreateHttpContext(userId);
        controller.ControllerContext = new ControllerContext { HttpContext = secondContext };
        var secondAction = await controller.GetMessages(conversationId, limit: 2, beforeCreatedAt, beforeId);
        var secondResult = Assert.IsType<OkObjectResult>(secondAction.Result);
        var secondPage = Assert.IsType<List<MessageDto>>(secondResult.Value);

        Assert.Equal(["message-1", "message-2"], secondPage.Select(message => message.Text));
        Assert.Equal("true", secondContext.Response.Headers["X-Has-More"].ToString());
    }

    [Fact]
    public async Task MarkMessagesAsRead_UsesSetBasedUpdate()
    {
        var conversationId = Guid.NewGuid();
        var userId = "user-1";

        await using (var db = CreateDb())
        {
            db.Conversations.Add(new Conversation
            {
                Id = conversationId,
                Members =
                [
                    new ConversationMember { UserId = userId },
                    new ConversationMember { UserId = "user-2" }
                ]
            });
            db.Messages.AddRange(
                new Message { ConversationId = conversationId, SenderId = "user-2", Text = "unread" },
                new Message { ConversationId = conversationId, SenderId = userId, Text = "outgoing" },
                new Message { ConversationId = conversationId, SenderId = "user-2", Text = "already-read", IsRead = true });
            await db.SaveChangesAsync();
        }

        await using var readDb = CreateDb();
        var controller = new MessagesController(
            readDb,
            hub: null!,
            httpClientFactory: null!,
            configuration: new ConfigurationBuilder().Build(),
            logger: NullLogger<MessagesController>.Instance,
            environment: null!)
        {
            ControllerContext = new ControllerContext
            {
                HttpContext = CreateHttpContext(userId)
            }
        };

        Assert.IsType<NoContentResult>(await controller.MarkMessagesAsRead(conversationId));

        await using var verifyDb = CreateDb();
        var messages = await verifyDb.Messages
            .Where(message => message.ConversationId == conversationId)
            .ToListAsync();

        Assert.All(messages.Where(message => message.SenderId == "user-2"), message => Assert.True(message.IsRead));
        Assert.False(messages.Single(message => message.SenderId == userId).IsRead);
    }

    [Fact]
    public async Task GetMyConversations_IsBoundedAndContinuesByActivityCursor()
    {
        var userId = "user-1";
        var conversations = Enumerable.Range(0, 5)
            .Select(index => new Conversation
            {
                CreatedAt = DateTime.UtcNow.AddMinutes(index),
                Members = [new ConversationMember { UserId = userId }],
                Messages =
                [
                    new Message
                    {
                        SenderId = "user-2",
                        Text = $"last-{index}",
                        CreatedAt = DateTime.UtcNow.AddMinutes(index + 10)
                    }
                ]
            })
            .ToArray();

        await using (var db = CreateDb())
        {
            db.Conversations.AddRange(conversations);
            await db.SaveChangesAsync();
        }

        await using var readDb = CreateDb();
        var firstContext = CreateHttpContext(userId);
        var controller = new ConversationsController(readDb, environment: null!)
        {
            ControllerContext = new ControllerContext { HttpContext = firstContext }
        };

        var firstAction = await controller.GetMyConversations(limit: 2);
        var firstResult = Assert.IsType<OkObjectResult>(firstAction.Result);
        var firstPage = Assert.IsType<List<ConversationsController.ConversationDto>>(firstResult.Value);
        Assert.Equal(2, firstPage.Count);
        Assert.Equal("true", firstContext.Response.Headers["X-Has-More"].ToString());

        var beforeActivityAt = DateTime.Parse(
            firstContext.Response.Headers["X-Next-Before-ActivityAt"].ToString(),
            CultureInfo.InvariantCulture,
            DateTimeStyles.RoundtripKind);
        var beforeId = Guid.Parse(firstContext.Response.Headers["X-Next-Before-Id"].ToString());

        var secondContext = CreateHttpContext(userId);
        controller.ControllerContext = new ControllerContext { HttpContext = secondContext };
        var secondAction = await controller.GetMyConversations(2, beforeActivityAt, beforeId);
        var secondResult = Assert.IsType<OkObjectResult>(secondAction.Result);
        var secondPage = Assert.IsType<List<ConversationsController.ConversationDto>>(secondResult.Value);

        Assert.Equal(2, secondPage.Count);
        Assert.Empty(firstPage.Select(item => item.Id).Intersect(secondPage.Select(item => item.Id)));
        Assert.Equal("true", secondContext.Response.Headers["X-Has-More"].ToString());
    }

    private MessengerDbContext CreateDb()
        => new(new DbContextOptionsBuilder<MessengerDbContext>()
            .UseNpgsql(_postgres.GetConnectionString())
            .Options);

    private static DefaultHttpContext CreateHttpContext(string userId)
        => new()
        {
            User = new ClaimsPrincipal(new ClaimsIdentity(
                [new Claim(ClaimTypes.NameIdentifier, userId)],
                "integration-test"))
        };
}
