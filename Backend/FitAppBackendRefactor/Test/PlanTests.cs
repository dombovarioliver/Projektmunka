using DiplomaFit.Model.Entities;
using DiplomaFit.Model.Enums;
using DiplomaFit.Service.DietService;
using DiplomaFit.Service.ExerciseService;
using DiplomaFit.Service.WorkoutService;
using Microsoft.Extensions.Logging.Abstractions;

namespace DiplomaFit.Tests;

public class PlanTests : DatabaseTests
{
    private WorkoutPlanService Workout(HttpClient client) =>
        new(new(Db), new(client), NullLogger<WorkoutPlanService>.Instance);

    [Test]
    public async Task ZeroDays_ReturnsRestWeekWithoutPrediction()
    {
        var handler = new StubHandler("/workout-split/predict", "null");
        using var client = handler.CreateClient();
        var week = await Workout(client).GenerateWeeklyPlanAsync(new() { DaysPerWeek = 0 });
        Assert.That(handler.Calls, Is.Zero);
        Assert.That(week.Days, Has.Count.EqualTo(7));
        Assert.That(week.Days.Select(d => d.DayType), Is.All.EqualTo("Rest"));
    }

    [TestCase("PushPullLegs", "Push,Pull,Legs,Rest,Rest,Rest,Rest")]
    [TestCase("UpperLower", "Upper,Lower,Rest,Upper,Rest,Rest,Rest")]
    [TestCase("FullBody", "FullBody,Rest,FullBody,Rest,FullBody,Rest,Rest")]
    public async Task ThreeDays_FollowsPredictedSplitAndTrainingLimit(string split, string expected)
    {
        using var client = new StubHandler("/workout-split/predict", $$"""{"split_name":"{{split}}"}""").CreateClient();
        var week = await Workout(client).GenerateWeeklyPlanAsync(new() { DaysPerWeek = 3 });
        Assert.That(week.Days.Select(d => d.DayIndex), Is.EqualTo(Enumerable.Range(1, 7)));
        Assert.That(week.Days.Select(d => d.DayType), Is.EqualTo(expected.Split(',')));
    }

    [Test]
    public async Task BeginnerAtHome_ExcludesAdvancedAndGymExercises()
    {
        var exercises = new ExerciseService(new(Db), new());
        await exercises.CreateManyAsync([
            new() { NameHu = "Guggolás", MinExperienceLevel = 1, IsHomeFriendly = true, DefaultSets = 3 },
            new() { NameHu = "Lábtoló", MinExperienceLevel = 1, IsHomeFriendly = false },
            new() { NameHu = "Egylábas guggolás", MinExperienceLevel = 3, IsHomeFriendly = true }
        ]);
        using var client = new StubHandler("/workout-split/predict", """{"split_name":"FullBody"}""").CreateClient();
        var week = await Workout(client).GenerateWeeklyPlanAsync(new() { DaysPerWeek = 1, Experience = 0, EquipmentLevel = 0 });
        var exercise = week.Days[0].Exercises.Single();
        Assert.That((exercise.NameHu, exercise.Sets), Is.EqualTo(("Guggolás", 3)));
    }

    private const string Prediction = """{"calories_kcal":2000,"protein_g":120,"carbs_g":245,"fat_g":60}""";

    [Test]
    public void Diet_EmptyCatalogReportsMissingFood()
    {
        using var client = new StubHandler("/predict", Prediction).CreateClient();
        var service = new DietPlanService(new(Db), new(client));
        Assert.ThrowsAsync<InvalidOperationException>(() => service.GenerateWeeklyPlanAsync(new()));
    }

    [Test]
    public async Task Diet_DistributesDailyTargetsAcrossSevenDays()
    {
        Db.Foods.Add(new Food
        {
            FoodNameHu = "Zab", FoodNameEn = "Oats", MealType = MealType.Breakfast,
            FoodCategory = FoodCategory.BreakfastBase, KcalPer100 = 370
        });
        await Db.SaveChangesAsync();
        using var client = new StubHandler("/predict", Prediction).CreateClient();
        var service = new DietPlanService(new(Db), new(client));
        var plan = await service.GenerateWeeklyPlanAsync(new() { Id = "Anna" });
        Assert.That(plan.UserId, Is.EqualTo("Anna"));
        Assert.That(plan.Days, Has.Count.EqualTo(7));
        foreach (var day in plan.Days)
        {
            Assert.That(day.Meals.Select(m => m.TargetCalories), Is.EqualTo(new[] { 500d, 700, 500, 150, 150 }));
            Assert.That(day.Meals.Sum(m => m.TargetProtein), Is.EqualTo(120));
            Assert.That(day.Meals.Single(m => m.MealType == MealType.Breakfast).Items, Is.Not.Empty);
        }
    }
}
