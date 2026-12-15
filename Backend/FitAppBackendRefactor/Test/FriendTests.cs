using DiplomaFit.Service.FriendService;

namespace DiplomaFit.Tests;

public class FriendTests : DatabaseTests
{
    private FriendService friends = null!;

    [SetUp]
    public void PrepareUsers()
    {
        AddUsers("Anna", "Bela", "Cili");
        friends = new FriendService(Db);
    }

    private async Task<string> Request()
    {
        Assert.That((await friends.SendRequestAsync("Anna", "Bela")).Success, Is.True);
        return Db.Friendships.Single().Id;
    }

    [TestCase("Anna")]
    [TestCase("Missing")]
    public async Task Send_RejectsSelfOrUnknownRecipient(string recipient)
    {
        Assert.That((await friends.SendRequestAsync("Anna", recipient)).Success, Is.False);
        Assert.That(Db.Friendships.Any(), Is.False);
    }

    [Test]
    public async Task PendingRequest_AppearsInBothInboxesWithCorrectDirection()
    {
        var id = await Request();
        var incoming = (await friends.GetIncomingRequestsAsync("Bela")).Single();
        var outgoing = (await friends.GetOutgoingRequestsAsync("Anna")).Single();
        Assert.That((incoming.FriendshipId, incoming.UserId), Is.EqualTo((id, "Anna")));
        Assert.That((outgoing.FriendshipId, outgoing.UserId), Is.EqualTo((id, "Bela")));
        Assert.That(await friends.GetFriendsAsync("Anna"), Is.Empty);
    }

    [Test]
    public async Task Send_RejectsReverseDuplicate()
    {
        await Request();
        Assert.That((await friends.SendRequestAsync("Bela", "Anna")).Success, Is.False);
        Assert.That(Db.Friendships.Count(), Is.EqualTo(1));
    }

    [Test]
    public async Task Accept_OnlyRecipientCanMakeFriendshipMutual()
    {
        var id = await Request();
        Assert.That((await friends.AcceptRequestAsync("Anna", id)).Success, Is.False);
        Assert.That((await friends.AcceptRequestAsync("Bela", id)).Success, Is.True);
        Assert.That((await friends.GetFriendsAsync("Bela")).Single().UserId, Is.EqualTo("Anna"));
        Assert.That(await friends.AreFriendsAsync("Anna", "Bela"), Is.True);
    }

    [Test]
    public async Task Reject_AllowsNewRequestInReverseDirection()
    {
        var id = await Request();
        Assert.That((await friends.RejectRequestAsync("Bela", id)).Success, Is.True);
        Assert.That(await friends.GetIncomingRequestsAsync("Bela"), Is.Empty);
        Assert.That((await friends.SendRequestAsync("Bela", "Anna")).Success, Is.True);
        Assert.That((await friends.GetIncomingRequestsAsync("Anna")).Single().UserId, Is.EqualTo("Bela"));
        Assert.That(Db.Friendships.Count(), Is.EqualTo(1));
    }

    [Test]
    public async Task Remove_RecipientCanEndFriendship()
    {
        await friends.AcceptRequestAsync("Bela", await Request());
        Assert.That((await friends.RemoveFriendAsync("Bela", "Anna")).Success, Is.True);
        Assert.That(await friends.AreFriendsAsync("Anna", "Bela"), Is.False);
    }

    [Test]
    public async Task Search_ExcludesSelfAndReportsPendingStatus()
    {
        await Request();
        var results = await friends.SearchUsersAsync("Bela", " EXAMPLE ");
        Assert.That(results.Select(x => (x.Name, x.RelationshipStatus)),
            Is.EqualTo(new[] { ("Anna", "pending_received"), ("Cili", "none") }));
    }
}
