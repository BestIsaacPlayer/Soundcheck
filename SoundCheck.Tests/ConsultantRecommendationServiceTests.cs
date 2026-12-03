using Soundcheck.Web.Data;
using Soundcheck.Web.Models;
using Soundcheck.Web.Services;

namespace Soundcheck.Tests;

public class ConsultantRecommendationServiceTests
{
    [Fact]
    public void CalculateScore_WithoutRating_UsesNeutralRating()
    {
        var score = ConsultantRecommendationService.CalculateScore(null, 0, TimeSpan.FromDays(10));

        Assert.Equal(30m, score);
    }

    [Fact]
    public void CalculateScore_CapsExperienceAtTwentyYears()
    {
        var score = ConsultantRecommendationService.CalculateScore(5m, 40, TimeSpan.FromDays(10));

        Assert.Equal(70m, score);
    }

    [Fact]
    public void CalculateScore_AddsBonusOnlyWhenSlotIsWithinThreeDays()
    {
        var scoreAtThreeDays = ConsultantRecommendationService.CalculateScore(4m, 5, TimeSpan.FromDays(3));
        var scoreAfterThreeDays = ConsultantRecommendationService.CalculateScore(4m, 5, TimeSpan.FromDays(3.5));

        Assert.Equal(50m, scoreAtThreeDays);
        Assert.Equal(45m, scoreAfterThreeDays);
    }

    [Fact]
    public async Task RecommendAsync_ReturnsOnlyActiveConsultantsOfRequestedCategoryWithFreeSlots()
    {
        await using var databaseContext = TestDatabase.CreateContext();
        var guitars = AddCategory(databaseContext, "Guitars");
        var keyboards = AddCategory(databaseContext, "Keyboards");
        var matchingConsultant = AddConsultant(databaseContext, "Matching Consultant", guitars, 5, 100m);
        AddConsultant(databaseContext, "Inactive Consultant", guitars, 5, 100m, isActive: false);
        AddConsultant(databaseContext, "Consultant Without Slots", guitars, 5, 100m, hasFreeSlot: false);
        AddConsultant(databaseContext, "Keyboard Consultant", keyboards, 5, 100m);
        var service = CreateService(databaseContext);

        var recommendations = await service.RecommendAsync(guitars.Id, null, 10);

        var recommendation = Assert.Single(recommendations);
        Assert.Equal(matchingConsultant.Id, recommendation.ConsultantProfileId);
    }

    [Fact]
    public async Task RecommendAsync_WithMaximumHourlyRate_ExcludesMoreExpensiveConsultants()
    {
        await using var databaseContext = TestDatabase.CreateContext();
        var guitars = AddCategory(databaseContext, "Guitars");
        var cheapConsultant = AddConsultant(databaseContext, "Cheap Consultant", guitars, 5, 100m);
        AddConsultant(databaseContext, "Expensive Consultant", guitars, 5, 200m);
        var service = CreateService(databaseContext);

        var recommendations = await service.RecommendAsync(guitars.Id, 150m, 10);

        var recommendation = Assert.Single(recommendations);
        Assert.Equal(cheapConsultant.Id, recommendation.ConsultantProfileId);
    }

    [Fact]
    public async Task RecommendAsync_OrdersConsultantsByScore()
    {
        await using var databaseContext = TestDatabase.CreateContext();
        var guitars = AddCategory(databaseContext, "Guitars");
        var highlyRatedConsultant = AddConsultant(databaseContext, "Highly Rated", guitars, 2, 100m);
        var experiencedConsultant = AddConsultant(databaseContext, "Experienced", guitars, 10, 100m);
        var averageRatings = new Dictionary<int, decimal>
        {
            { highlyRatedConsultant.Id, 4.5m },
            { experiencedConsultant.Id, 3.0m }
        };
        var service = CreateService(databaseContext, averageRatings);

        var recommendations = await service.RecommendAsync(guitars.Id, null, 10);

        Assert.Equal(2, recommendations.Count);
        Assert.Equal(highlyRatedConsultant.Id, recommendations[0].ConsultantProfileId);
        Assert.Equal(experiencedConsultant.Id, recommendations[1].ConsultantProfileId);
        Assert.True(recommendations[0].Score > recommendations[1].Score);
    }

    [Fact]
    public async Task RecommendAsync_WithMaximumResults_ReturnsAtMostThatManyConsultants()
    {
        await using var databaseContext = TestDatabase.CreateContext();
        var guitars = AddCategory(databaseContext, "Guitars");
        AddConsultant(databaseContext, "First Consultant", guitars, 5, 100m);
        AddConsultant(databaseContext, "Second Consultant", guitars, 5, 100m);
        AddConsultant(databaseContext, "Third Consultant", guitars, 5, 100m);
        var service = CreateService(databaseContext);

        var recommendations = await service.RecommendAsync(guitars.Id, null, 2);

        Assert.Equal(2, recommendations.Count);
    }

    [Fact]
    public async Task RecommendAsync_ForCategoryWithoutConsultants_ReturnsEmptyList()
    {
        await using var databaseContext = TestDatabase.CreateContext();
        var drums = AddCategory(databaseContext, "Drums");
        var service = CreateService(databaseContext);

        var recommendations = await service.RecommendAsync(drums.Id, null, 10);

        Assert.Empty(recommendations);
    }

    [Fact]
    public async Task RecommendAsync_UsesExperienceFromRequestedCategory()
    {
        await using var databaseContext = TestDatabase.CreateContext();
        var guitars = AddCategory(databaseContext, "Guitars");
        var keyboards = AddCategory(databaseContext, "Keyboards");
        var consultant = AddConsultant(databaseContext, "Versatile Consultant", guitars, 3, 100m);
        consultant.ConsultantCategories.Add(new ConsultantCategory { EquipmentCategoryId = keyboards.Id, YearsOfExperience = 15 });
        await databaseContext.SaveChangesAsync();
        var service = CreateService(databaseContext);

        var recommendations = await service.RecommendAsync(guitars.Id, null, 10);

        var recommendation = Assert.Single(recommendations);
        Assert.Equal(3, recommendation.YearsOfExperience);
    }

    private static ConsultantRecommendationService CreateService(
        ApplicationDbContext databaseContext,
        IReadOnlyDictionary<int, decimal>? averageRatings = null)
    {
        var ratingService = new FakeConsultantRatingService(averageRatings ?? new Dictionary<int, decimal>());

        return new ConsultantRecommendationService(databaseContext, ratingService);
    }

    private static EquipmentCategory AddCategory(ApplicationDbContext databaseContext, string name)
    {
        var category = new EquipmentCategory { Name = name };
        databaseContext.EquipmentCategories.Add(category);
        databaseContext.SaveChanges();

        return category;
    }

    private static ConsultantProfile AddConsultant(
        ApplicationDbContext databaseContext,
        string fullName,
        EquipmentCategory category,
        int yearsOfExperience,
        decimal hourlyRate,
        bool isActive = true,
        bool hasFreeSlot = true)
    {
        var profile = TestData.AddConsultantProfile(databaseContext, fullName, isActive);
        profile.HourlyRate = hourlyRate;
        profile.ConsultantCategories.Add(new ConsultantCategory
        {
            EquipmentCategoryId = category.Id,
            YearsOfExperience = yearsOfExperience
        });
        databaseContext.SaveChanges();

        if (hasFreeSlot)
        {
            var slotStart = DateTime.Now.AddDays(1);
            TestData.AddSlot(databaseContext, profile, slotStart, slotStart.AddHours(1));
        }

        return profile;
    }
}
