using Microsoft.EntityFrameworkCore;
using Soundcheck.Web.Data;

namespace Soundcheck.Web.Services;

public class ConsultantRecommendationService : IConsultantRecommendationService
{
    private const decimal NeutralRating = 3.0m;
    private const decimal RatingWeight = 10m;
    private const int MaximumCountedYearsOfExperience = 20;
    private const decimal SoonAvailableBonus = 5m;
    private static readonly TimeSpan SoonAvailableThreshold = TimeSpan.FromDays(3);

    private readonly ApplicationDbContext databaseContext;
    private readonly IConsultantRatingService consultantRatingService;

    public ConsultantRecommendationService(ApplicationDbContext databaseContext, IConsultantRatingService consultantRatingService)
    {
        this.databaseContext = databaseContext;
        this.consultantRatingService = consultantRatingService;
    }

    public static decimal CalculateScore(decimal? averageRating, int yearsOfExperience, TimeSpan timeUntilNextSlot)
    {
        var ratingPoints = (averageRating ?? NeutralRating) * RatingWeight;
        var experiencePoints = Math.Min(yearsOfExperience, MaximumCountedYearsOfExperience);
        var availabilityPoints = timeUntilNextSlot <= SoonAvailableThreshold ? SoonAvailableBonus : 0m;

        return ratingPoints + experiencePoints + availabilityPoints;
    }

    public async Task<IReadOnlyList<ConsultantRecommendation>> RecommendAsync(int equipmentCategoryId, decimal? maximumHourlyRate, int maximumResults)
    {
        var currentTime = DateTime.Now;

        var candidatesQuery = databaseContext.ConsultantProfiles
            .AsNoTracking()
            .Where(profile => profile.IsActive
                && profile.ConsultantCategories.Any(consultantCategory => consultantCategory.EquipmentCategoryId == equipmentCategoryId)
                && profile.AvailabilitySlots.Any(slot => !slot.IsBooked && slot.StartTime > currentTime));

        if (maximumHourlyRate.HasValue)
        {
            candidatesQuery = candidatesQuery.Where(profile => profile.HourlyRate <= maximumHourlyRate.Value);
        }

        var candidates = await candidatesQuery
            .Select(profile => new
            {
                ConsultantProfileId = profile.Id,
                ConsultantName = profile.User.FullName,
                profile.Bio,
                profile.HourlyRate,
                YearsOfExperience = profile.ConsultantCategories
                    .Where(consultantCategory => consultantCategory.EquipmentCategoryId == equipmentCategoryId)
                    .Select(consultantCategory => consultantCategory.YearsOfExperience)
                    .FirstOrDefault(),
                NextSlotStart = profile.AvailabilitySlots
                    .Where(slot => !slot.IsBooked && slot.StartTime > currentTime)
                    .Min(slot => (DateTime?)slot.StartTime)
            })
            .ToListAsync();

        var averageRatings = await consultantRatingService.GetAverageRatingsAsync(
            candidates.Select(candidate => candidate.ConsultantProfileId));

        return candidates
            .Where(candidate => candidate.NextSlotStart.HasValue)
            .Select(candidate =>
            {
                decimal? averageRating = averageRatings.TryGetValue(candidate.ConsultantProfileId, out var rating) ? rating : null;
                var nextSlotStart = candidate.NextSlotStart!.Value;

                return new ConsultantRecommendation
                {
                    ConsultantProfileId = candidate.ConsultantProfileId,
                    ConsultantName = candidate.ConsultantName,
                    Bio = candidate.Bio,
                    HourlyRate = candidate.HourlyRate,
                    AverageRating = averageRating,
                    YearsOfExperience = candidate.YearsOfExperience,
                    NextAvailableSlotStart = nextSlotStart,
                    Score = CalculateScore(averageRating, candidate.YearsOfExperience, nextSlotStart - currentTime)
                };
            })
            .OrderByDescending(recommendation => recommendation.Score)
            .ThenBy(recommendation => recommendation.HourlyRate)
            .ThenBy(recommendation => recommendation.ConsultantName)
            .Take(maximumResults)
            .ToList();
    }
}
