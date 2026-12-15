using DiplomaFit.Service.Dto;
using DiplomaFit.Service.ExerciseService;
using DiplomaFit.Service.FoodService;
using DiplomaFit.Service.UserService;

namespace DiplomaFit.Tests;

public class CatalogAndProfileTests : DatabaseTests
{
    private readonly DtoProvider mapper = new();
    private UserService Users => new(new(Db), mapper);
    private ExerciseService Exercises => new(new(Db), mapper);
    private FoodService Foods => new(new(Db), mapper);

    [Test]
    public async Task CreateUser_CanFindProfileByEmail()
    {
        var user = await Users.CreateAsync(new() { Name = "Anna", Email = "anna@example.org", Age = 24 });
        Db.ChangeTracker.Clear();
        var found = await Users.FindByEmailAsync("anna@example.org");
        Assert.That(found.Id, Is.EqualTo(user.Id));
        Assert.That(found.Age, Is.EqualTo(24));
    }

    [Test]
    public async Task UpdateProfile_PreservesLoginData()
    {
        AddUsers("Anna");
        Db.Users.Single().PasswordHash = "existing-hash";
        await Db.SaveChangesAsync();
        await Users.UpdateAsync("Anna", new() { Name = "Ani", Email = "anna@example.org", WeightKg = 62.5 });
        Db.ChangeTracker.Clear();
        Assert.That(Users.GetById("Anna")!.WeightKg, Is.EqualTo(62.5));
        Assert.That(Db.Users.Single().PasswordHash, Is.EqualTo("existing-hash"));
    }

    [Test]
    public async Task DeleteUser_RemovesOnlySelectedProfile()
    {
        AddUsers("Anna", "Bela");
        Assert.That(await Users.DeleteAsync("Anna"), Is.True);
        Assert.That(await Users.DeleteAsync("Anna"), Is.False);
        Assert.That(Users.GetAll().Single().Id, Is.EqualTo("Bela"));
    }

    [Test]
    public async Task BulkCreateFoods_AssignsDistinctIdsAndStoresBothNames()
    {
        var created = await Foods.CreateManyAsync([
            new() { FoodNameHu = "Alma", FoodNameEn = "Apple" },
            new() { FoodNameHu = "Körte", FoodNameEn = "Pear" }
        ]);
        Assert.That(created.Select(f => f.FoodId).Distinct().Count(), Is.EqualTo(2));
        Assert.That(Foods.GetAll().Select(f => f.FoodNameHu), Is.EquivalentTo(new[] { "Alma", "Körte" }));
    }

    [Test]
    public async Task UpdateFood_PersistsNutrientsUnderOriginalId()
    {
        var item = await Foods.CreateAsync(new() { FoodNameHu = "Zab", KcalPer100 = 350 });
        await Foods.UpdateAsync(item.FoodId, new() { FoodNameHu = "Zab", KcalPer100 = 370, ProteinGPer100 = 13 });
        Db.ChangeTracker.Clear();
        var saved = Foods.GetById(item.FoodId)!;
        Assert.That((saved.KcalPer100, saved.ProteinGPer100), Is.EqualTo((370d, 13d)));
    }

    [Test]
    public async Task DeleteFood_MissingItemCannotBeUpdated()
    {
        var item = await Foods.CreateAsync(new() { FoodNameHu = "Zab" });
        Assert.That(await Foods.DeleteAsync(item.FoodId), Is.True);
        Assert.That(await Foods.UpdateAsync(item.FoodId, new()), Is.Null);
        Assert.That(Foods.GetById(item.FoodId), Is.Null);
    }

    [Test]
    public async Task UpdateExercise_PreservesVideoAndUpdatesDisplayName()
    {
        var exercise = await Exercises.CreateAsync(new() { NameHu = "Guggolás", VideoUrl = "/squat.mp4" });
        await Exercises.UpdateAsync(exercise.ExerciseId, new() { NameHu = "Mély guggolás", DefaultSets = 3 });
        Db.ChangeTracker.Clear();
        var video = Exercises.GetVideoById(exercise.ExerciseId)!;
        Assert.That(video.VideoUrl, Is.EqualTo("/squat.mp4"));
        Assert.That(video.NameHu, Is.EqualTo("Mély guggolás"));
        Assert.That(Exercises.GetById(exercise.ExerciseId)!.DefaultSets, Is.EqualTo(3));
    }

    [Test]
    public async Task DeleteExercise_RemovesVideoLookupButKeepsOtherExercises()
    {
        var items = await Exercises.CreateManyAsync([new() { NameEn = "Squat" }, new() { NameEn = "Curl" }]);
        var id = items.Single(e => e.NameEn == "Curl").ExerciseId;
        Assert.That(await Exercises.DeleteAsync(id), Is.True);
        Assert.That(Exercises.GetVideoById(id), Is.Null);
        Assert.That(Exercises.GetAll().Single().NameEn, Is.EqualTo("Squat"));
    }
}
