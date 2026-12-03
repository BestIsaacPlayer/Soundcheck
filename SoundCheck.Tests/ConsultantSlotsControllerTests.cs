using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Soundcheck.Web.Controllers;
using Soundcheck.Web.Data;
using Soundcheck.Web.ViewModels;

namespace Soundcheck.Tests;

public class ConsultantSlotsControllerTests
{
    [Fact]
    public async Task Create_WithValidSlot_AddsSlotAndRedirectsToIndex()
    {
        await using var databaseContext = TestDatabase.CreateContext();
        var consultant = TestData.AddConsultantProfile(databaseContext);
        var controller = CreateController(databaseContext, consultant.UserId);
        var startTime = DateTime.Now.AddDays(1);

        var result = await controller.Create(new SlotCreateModel { StartTime = startTime, EndTime = startTime.AddHours(1) });

        var redirectResult = Assert.IsType<RedirectToActionResult>(result);
        Assert.Equal(nameof(ConsultantSlotsController.Index), redirectResult.ActionName);
        var slot = await databaseContext.AvailabilitySlots.SingleAsync();
        Assert.Equal(consultant.Id, slot.ConsultantProfileId);
        Assert.False(slot.IsBooked);
    }

    [Fact]
    public async Task Create_WithStartTimeInThePast_ReturnsViewWithModelError()
    {
        await using var databaseContext = TestDatabase.CreateContext();
        var consultant = TestData.AddConsultantProfile(databaseContext);
        var controller = CreateController(databaseContext, consultant.UserId);
        var startTime = DateTime.Now.AddHours(-2);

        var result = await controller.Create(new SlotCreateModel { StartTime = startTime, EndTime = startTime.AddHours(1) });

        Assert.IsType<ViewResult>(result);
        Assert.True(controller.ModelState.ContainsKey(nameof(SlotCreateModel.StartTime)));
        Assert.Empty(databaseContext.AvailabilitySlots);
    }

    [Fact]
    public async Task Create_WithEndTimeBeforeStartTime_ReturnsViewWithModelError()
    {
        await using var databaseContext = TestDatabase.CreateContext();
        var consultant = TestData.AddConsultantProfile(databaseContext);
        var controller = CreateController(databaseContext, consultant.UserId);
        var startTime = DateTime.Now.AddDays(1);

        var result = await controller.Create(new SlotCreateModel { StartTime = startTime, EndTime = startTime.AddHours(-1) });

        Assert.IsType<ViewResult>(result);
        Assert.True(controller.ModelState.ContainsKey(nameof(SlotCreateModel.EndTime)));
        Assert.Empty(databaseContext.AvailabilitySlots);
    }

    [Fact]
    public async Task Create_OverlappingExistingSlot_ReturnsViewWithModelError()
    {
        await using var databaseContext = TestDatabase.CreateContext();
        var consultant = TestData.AddConsultantProfile(databaseContext);
        var existingStart = DateTime.Today.AddDays(1).AddHours(10);
        TestData.AddSlot(databaseContext, consultant, existingStart, existingStart.AddHours(1));
        var controller = CreateController(databaseContext, consultant.UserId);

        var result = await controller.Create(new SlotCreateModel
        {
            StartTime = existingStart.AddMinutes(30),
            EndTime = existingStart.AddMinutes(90)
        });

        Assert.IsType<ViewResult>(result);
        Assert.True(controller.ModelState.ContainsKey(string.Empty));
        Assert.Equal(1, await databaseContext.AvailabilitySlots.CountAsync());
    }

    [Fact]
    public async Task Create_WithSlotStartingWhenPreviousEnds_IsAccepted()
    {
        await using var databaseContext = TestDatabase.CreateContext();
        var consultant = TestData.AddConsultantProfile(databaseContext);
        var existingStart = DateTime.Today.AddDays(1).AddHours(10);
        TestData.AddSlot(databaseContext, consultant, existingStart, existingStart.AddHours(1));
        var controller = CreateController(databaseContext, consultant.UserId);

        var result = await controller.Create(new SlotCreateModel
        {
            StartTime = existingStart.AddHours(1),
            EndTime = existingStart.AddHours(2)
        });

        Assert.IsType<RedirectToActionResult>(result);
        Assert.Equal(2, await databaseContext.AvailabilitySlots.CountAsync());
    }

    [Fact]
    public async Task Delete_FreeSlot_RemovesSlot()
    {
        await using var databaseContext = TestDatabase.CreateContext();
        var consultant = TestData.AddConsultantProfile(databaseContext);
        var slot = TestData.AddSlot(databaseContext, consultant, DateTime.Now.AddDays(1), DateTime.Now.AddDays(1).AddHours(1));
        var controller = CreateController(databaseContext, consultant.UserId);

        var result = await controller.Delete(slot.Id);

        Assert.IsType<RedirectToActionResult>(result);
        Assert.Empty(databaseContext.AvailabilitySlots);
    }

    [Fact]
    public async Task Delete_BookedSlot_KeepsSlotAndSetsErrorMessage()
    {
        await using var databaseContext = TestDatabase.CreateContext();
        var consultant = TestData.AddConsultantProfile(databaseContext);
        var slot = TestData.AddSlot(databaseContext, consultant, DateTime.Now.AddDays(1), DateTime.Now.AddDays(1).AddHours(1), isBooked: true);
        var controller = CreateController(databaseContext, consultant.UserId);

        var result = await controller.Delete(slot.Id);

        Assert.IsType<RedirectToActionResult>(result);
        Assert.Equal(1, await databaseContext.AvailabilitySlots.CountAsync());
        Assert.True(controller.TempData.ContainsKey("ErrorMessage"));
    }

    [Fact]
    public async Task Delete_SlotOfAnotherConsultant_ReturnsForbid()
    {
        await using var databaseContext = TestDatabase.CreateContext();
        var slotOwner = TestData.AddConsultantProfile(databaseContext, "Anna Nowak");
        var otherConsultant = TestData.AddConsultantProfile(databaseContext, "Tomasz Wrobel");
        var slot = TestData.AddSlot(databaseContext, slotOwner, DateTime.Now.AddDays(1), DateTime.Now.AddDays(1).AddHours(1));
        var controller = CreateController(databaseContext, otherConsultant.UserId);

        var result = await controller.Delete(slot.Id);

        Assert.IsType<ForbidResult>(result);
        Assert.Equal(1, await databaseContext.AvailabilitySlots.CountAsync());
    }

    private static ConsultantSlotsController CreateController(ApplicationDbContext databaseContext, string currentUserId)
    {
        var controller = new ConsultantSlotsController(databaseContext, NullLogger<ConsultantSlotsController>.Instance);
        ControllerTestHelper.SetCurrentUser(controller, currentUserId);

        return controller;
    }
}
