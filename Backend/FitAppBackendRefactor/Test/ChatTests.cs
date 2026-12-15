using DiplomaFit.Model.Entities;
using DiplomaFit.Model.Enums;
using DiplomaFit.Service.ChatService;

namespace DiplomaFit.Tests;

public class ChatTests : DatabaseTests
{
    private ChatService chat = null!;

    [SetUp]
    public void PrepareFriends()
    {
        AddUsers("Anna", "Bela", "Cili");
        Db.Friendships.Add(new Friendship
        {
            RequesterId = "Anna", AddresseeId = "Bela", Status = FriendshipStatus.Accepted
        });
        Db.SaveChanges();
        chat = new ChatService(Db);
    }

    [Test]
    public async Task PrivateMessage_RequiresFriendship()
    {
        Assert.That(await chat.SendMessageAsync("Anna", "Cili", "Hello"), Is.Null);
        Assert.That(Db.ChatConversations.Any(), Is.False);
    }

    [Test]
    public async Task Reply_ReusesPrivateConversationAndTrimsText()
    {
        var first = await chat.SendMessageAsync("Anna", "Bela", " Hello ");
        var reply = await chat.SendMessageAsync("Bela", "Anna", "Hi");
        Assert.That(first!.Text, Is.EqualTo("Hello"));
        Assert.That(reply!.ConversationId, Is.EqualTo(first.ConversationId));
        Assert.That(reply.ReceiverId, Is.EqualTo("Anna"));
        Assert.That(Db.ChatConversations.Count(), Is.EqualTo(1));
    }

    [Test]
    public async Task Send_RejectsWhitespaceAndLimitsStoredLength()
    {
        Assert.That(await chat.SendMessageAsync("Anna", "Bela", "  "), Is.Null);
        var text = new string('a', 2000);
        await chat.SendMessageAsync("Anna", "Bela", text + "extra");
        Assert.That(Db.ChatMessages.Single().Text, Is.EqualTo(text));
    }

    [Test]
    public async Task ReadHistory_ClearsUnreadCountWithoutDuplicateReceipts()
    {
        await chat.SendMessageAsync("Anna", "Bela", "Hello");
        Assert.That((await chat.GetConversationsAsync("Bela")).Single().UnreadCount, Is.EqualTo(1));
        var history = await chat.GetHistoryAsync("Bela", "Anna");
        Assert.That(history!.Single().Text, Is.EqualTo("Hello"));
        await chat.GetHistoryAsync("Bela", "Anna");
        Assert.That((await chat.GetConversationsAsync("Bela")).Single().UnreadCount, Is.Zero);
        Assert.That(Db.ChatMessageReads.Select(r => r.UserId), Is.EquivalentTo(new[] { "Anna", "Bela" }));
    }

    [Test]
    public async Task NonMember_CannotReadWriteOrChangeSettings()
    {
        var message = await chat.SendMessageAsync("Anna", "Bela", "Hello");
        var id = message!.ConversationId;
        Assert.That(await chat.GetConversationMessagesAsync("Cili", id), Is.Null);
        Assert.That(await chat.SendConversationMessageAsync("Cili", id, "Hi"), Is.Null);
        Assert.That(await chat.UpdateMyConversationSettingsAsync("Cili", id, new()), Is.Null);
        Assert.That(Db.ChatMessages.Count(), Is.EqualTo(1));
    }

    [Test]
    public async Task Group_OnlyIncludesCreatorAndDistinctFriends()
    {
        var group = await chat.CreateGroupConversationAsync("Anna", new()
        {
            Title = " Team ", MemberIds = ["Anna", "Bela", "Cili", "Bela"]
        });
        Assert.That(group!.Title, Is.EqualTo("Team"));
        Assert.That(group.Members.Single(m => m.IsAdmin).UserId, Is.EqualTo("Anna"));
        Assert.That(await chat.GetConversationMemberIdsAsync(group.ConversationId),
            Is.EquivalentTo(new[] { "Anna", "Bela" }));
    }

    [Test]
    public async Task Settings_NormalizeNicknameAndDefaultBlankEmoji()
    {
        var message = await chat.SendMessageAsync("Anna", "Bela", "Hello");
        var settings = await chat.UpdateMyConversationSettingsAsync("Anna", message!.ConversationId,
            new() { Nickname = " Ani ", QuickEmoji = " " });
        Assert.That(settings!.CurrentUserNickname, Is.EqualTo("Ani"));
        Assert.That(settings.CurrentUserQuickEmoji, Is.EqualTo("👍"));
    }
}
