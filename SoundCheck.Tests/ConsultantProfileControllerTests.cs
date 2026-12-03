using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Soundcheck.Web.Controllers;
using Soundcheck.Web.Data;
using Soundcheck.Web.Models;
using Soundcheck.Web.ViewModels;

namespace Soundcheck.Tests;

public class ConsultantProfileControllerTests
{
    [Fact]
    public async Task Edit_ActivatingWithoutSelectedCategory_ReturnsViewWithModelError()
    {
        await using var databaseContext = TestDatabase.CreateContext();
        var guitars = AddCategory(databaseContext, "Guitars");
        var consultant = TestData.AddConsultantProfile(databaseContext, isActive: false);
        var controller = CreateController(databaseContext, consultant.UserId);
        var input = CreateInput(isActive: true, hourlyRate: 100m, new ConsultantCategoryInputModel
        {
            EquipmentCategoryId = guitars.Id,
            CategoryName = guitars.Name,
            IsSelected = false
        });

        var result = await controller.Edit(input);

        Assert.IsType<ViewResult>(result);
        Assert.True(controller.ModelState.ContainsKey(string.Empty));
        var savedProfile = await databaseContext.ConsultantProfiles.SingleAsync();
        Assert.False(savedProfile.IsActive);
    }

    [Fact]
    public async Task Edit_ActivatingWithZeroHourlyRate_ReturnsViewWithModelError()
    {
        await using var databaseContext = TestDatabase.CreateContext();
        var guitars = AddCategory(databaseContext, "Guitars");
        var consultant = TestData.AddConsultantProfile(databaseContext, isActive: false);
        var controller = CreateController(databaseContext, consultant.UserId);
        var input = CreateInput(isActive: true, hourlyRate: 0m, new ConsultantCategoryInputModel
        {
            EquipmentCategoryId = guitars.Id,
            CategoryName = guitars.Name,
            IsSelected = true,
            YearsOfExperience = 3
        });

        var result = await controller.Edit(input);

        Assert.IsType<ViewResult>(result);
        Assert.True(controller.ModelState.ContainsKey(nameof(ConsultantProfileEditModel.HourlyRate)));
    }

    [Fact]
    public async Task Edit_WithValidInput_UpdatesProfileAndSelectedCategories()
    {
        await using var databaseContext = TestDatabase.CreateContext();
        var guitars = AddCategory(databaseContext, "Guitars");
        var keyboards = AddCategory(databaseContext, "Keyboards");
        var consultant = TestData.AddConsultantProfile(databaseContext, isActive: false);
        var controller = CreateController(databaseContext, consultant.UserId);
        var input = CreateInput(
            isActive: true,
            hourlyRate: 150m,
            new ConsultantCategoryInputModel
            {
                EquipmentCategoryId = guitars.Id,
                CategoryName = guitars.Name,
                IsSelected = true,
                YearsOfExperience = 7
            },
            new ConsultantCategoryInputModel
            {
                EquipmentCategoryId = keyboards.Id,
                CategoryName = keyboards.Name,
                IsSelected = false
            });
        input.Bio = "  Session guitarist  ";

        var result = await controller.Edit(input);

        Assert.IsType<RedirectToActionResult>(result);
        var savedProfile = await databaseContext.ConsultantProfiles
            .Include(consultantProfile => consultantProfile.ConsultantCategories)
            .SingleAsync();
        Assert.True(savedProfile.IsActive);
        Assert.Equal(150m, savedProfile.HourlyRate);
        Assert.Equal("Session guitarist", savedProfile.Bio);
        var savedCategory = Assert.Single(savedProfile.ConsultantCategories);
        Assert.Equal(guitars.Id, savedCategory.EquipmentCategoryId);
        Assert.Equal(7, savedCategory.YearsOfExperience);
    }

    [Fact]
    public async Task Edit_DeselectingCategory_RemovesItFromProfile()
    {
        await using var databaseContext = TestDatabase.CreateContext();
        var guitars = AddCategory(databaseContext, "Guitars");
        var consultant = TestData.AddConsultantProfile(databaseContext, isActive: false);
        consultant.ConsultantCategories.Add(new ConsultantCategory { EquipmentCategoryId = guitars.Id, YearsOfExperience = 5 });
        await databaseContext.SaveChangesAsync();
        var controller = CreateController(databaseContext, consultant.UserId);
        var input = CreateInput(isActive: false, hourlyRate: 100m, new ConsultantCategoryInputModel
        {
            EquipmentCategoryId = guitars.Id,
            CategoryName = guitars.Name,
            IsSelected = false
        });

        var result = await controller.Edit(input);

        Assert.IsType<RedirectToActionResult>(result);
        Assert.Empty(databaseContext.ConsultantCategories);
    }

    private static ConsultantProfileController CreateController(ApplicationDbContext databaseContext, string currentUserId)
    {
        var controller = new ConsultantProfileController(databaseContext, NullLogger<ConsultantProfileController>.Instance);
        ControllerTestHelper.SetCurrentUser(controller, currentUserId);

        return controller;
    }

    private static EquipmentCategory AddCategory(ApplicationDbContext databaseContext, string name)
    {
        var category = new EquipmentCategory { Name = name };
        databaseContext.EquipmentCategories.Add(category);
        databaseContext.SaveChanges();

        return category;
    }

    private static ConsultantProfileEditModel CreateInput(
        bool isActive,
        decimal hourlyRate,
        params ConsultantCategoryInputModel[] categories)
    {
        return new ConsultantProfileEditModel
        {
            FullName = "Anna Nowak",
            HourlyRate = hourlyRate,
            IsActive = isActive,
            Categories = [.. categories]
        };
    }
}
