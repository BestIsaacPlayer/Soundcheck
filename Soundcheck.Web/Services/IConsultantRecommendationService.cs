namespace Soundcheck.Web.Services;

public interface IConsultantRecommendationService
{
    Task<IReadOnlyList<ConsultantRecommendation>> RecommendAsync(int equipmentCategoryId, decimal? maximumHourlyRate, int maximumResults);
}
