using DiplomaFit.Model.Entities;
using DiplomaFit.Service.GymService;
using Microsoft.Extensions.Configuration;

namespace DiplomaFit.Tests;

public class GymTests : DatabaseTests
{
    private const string Places = """
        {"places":[
          {"id":"gym1","displayName":{"text":"Atlas"},"rating":4.5,"location":{"latitude":47.5,"longitude":19.1}},
          {"id":"gym2","displayName":{"text":"Missing location"}},
          {"location":{"latitude":47,"longitude":19}}
        ]}
        """;

    private GooglePlacesGymService Service(HttpClient client) =>
        new(client, Db, new ConfigurationManager { ["GooglePlaces:ApiKey"] = "test" });

    [Test]
    public async Task EmptyCache_SavesOnlyPlacesWithIdAndCoordinates()
    {
        using var client = new StubHandler("/v1/places:searchNearby", Places).CreateClient();
        var gyms = await Service(client).GetBudapestGymsAsync();
        Assert.That(gyms.Single().GymId, Is.EqualTo("gym1"));
        Db.ChangeTracker.Clear();
        var gym = Db.Gyms.Single();
        Assert.That((gym.Name, gym.Latitude, gym.Longitude), Is.EqualTo(("Atlas", 47.5, 19.1)));
    }

    [Test]
    public async Task ExistingGyms_ReturnInNameOrderWithoutHttpRequest()
    {
        Db.Gyms.AddRange(new Gym { Name = "Zen" }, new Gym { Name = "Atlas" });
        await Db.SaveChangesAsync();
        var handler = new StubHandler("/v1/places:searchNearby", Places);
        using var client = handler.CreateClient();
        var gyms = await Service(client).GetBudapestGymsAsync();
        Assert.That(handler.Calls, Is.Zero);
        Assert.That(gyms.Select(g => g.Name), Is.EqualTo(new[] { "Atlas", "Zen" }));
    }

    [Test]
    public async Task Refresh_UpdatesExistingGymWithoutDuplicatingIt()
    {
        Db.Gyms.Add(new Gym { GymId = "gym1", Name = "Old", Rating = 3 });
        await Db.SaveChangesAsync();
        using var client = new StubHandler("/v1/places:searchNearby", Places).CreateClient();
        await Service(client).RefreshBudapestGymsAsync();
        Db.ChangeTracker.Clear();
        var gym = Db.Gyms.Single();
        Assert.That(gym.Name, Is.EqualTo("Atlas"));
        Assert.That(gym.Rating, Is.EqualTo(4.5));
    }
}
