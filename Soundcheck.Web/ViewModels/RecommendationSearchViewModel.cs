using Soundcheck.Web.Models;
using Soundcheck.Web.Services;

namespace Soundcheck.Web.ViewModels;

public class RecommendationSearchViewModel
{
    public IReadOnlyList<EquipmentCategory> Categories { get; set; } = new List<EquipmentCategory>();

    public int? SelectedCategoryId { get; set; }

    public decimal? MaximumHourlyRate { get; set; }

    public IReadOnlyList<ConsultantRecommendation>? Recommendations { get; set; }
}
