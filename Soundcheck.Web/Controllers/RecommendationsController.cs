using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Soundcheck.Web.Data;
using Soundcheck.Web.Services;
using Soundcheck.Web.ViewModels;

namespace Soundcheck.Web.Controllers;

public class RecommendationsController(
    ApplicationDbContext databaseContext,
    IConsultantRecommendationService recommendationService)
    : Controller
{
    private const int MaximumResults = 3;

    public async Task<IActionResult> Index(int? categoryId, decimal? maximumHourlyRate)
    {
        if (maximumHourlyRate is < 0)
        {
            ModelState.AddModelError(nameof(maximumHourlyRate), "The budget cannot be negative.");
        }

        var viewModel = new RecommendationSearchViewModel
        {
            Categories = await databaseContext.EquipmentCategories.AsNoTracking().OrderBy(category => category.Name).ToListAsync(),
            SelectedCategoryId = categoryId,
            MaximumHourlyRate = maximumHourlyRate
        };

        if (categoryId.HasValue && ModelState.IsValid)
        {
            viewModel.Recommendations = await recommendationService.RecommendAsync(categoryId.Value, maximumHourlyRate, MaximumResults);
        }

        return View(viewModel);
    }
}
