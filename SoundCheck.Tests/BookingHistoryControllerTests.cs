using Microsoft.AspNetCore.Mvc;
using Soundcheck.Web.Controllers;
using Soundcheck.Web.Data;
using Soundcheck.Web.Models;

namespace Soundcheck.Tests;

public class BookingHistoryControllerTests
{
    [Fact]
    public async Task Index_ForClientOfBooking_ReturnsViewWithBooking()
    {
        await using var databaseContext = TestDatabase.CreateContext();
        var booking = TestData.AddBooking(databaseContext, BookingStatus.Completed);
        var controller = CreateController(databaseContext, booking.ClientId);

        var result = await controller.Index(booking.Id);

        var viewResult = Assert.IsType<ViewResult>(result);
        var model = Assert.IsType<Booking>(viewResult.Model);
        Assert.Equal(booking.Id, model.Id);
    }

    [Fact]
    public async Task Index_ForAssignedConsultant_ReturnsViewWithBooking()
    {
        await using var databaseContext = TestDatabase.CreateContext();
        var booking = TestData.AddBooking(databaseContext, BookingStatus.Confirmed);
        var consultantUserId = booking.AvailabilitySlot.ConsultantProfile.UserId;
        var controller = CreateController(databaseContext, consultantUserId);

        var result = await controller.Index(booking.Id);

        var viewResult = Assert.IsType<ViewResult>(result);
        Assert.IsType<Booking>(viewResult.Model);
    }

    [Fact]
    public async Task Index_ForUnrelatedUser_ReturnsForbid()
    {
        await using var databaseContext = TestDatabase.CreateContext();
        var booking = TestData.AddBooking(databaseContext, BookingStatus.Pending);
        var controller = CreateController(databaseContext, "unrelated-user-id");

        var result = await controller.Index(booking.Id);

        Assert.IsType<ForbidResult>(result);
    }

    [Fact]
    public async Task Index_ForUnknownBooking_ReturnsNotFound()
    {
        await using var databaseContext = TestDatabase.CreateContext();
        var controller = CreateController(databaseContext, "any-user-id");

        var result = await controller.Index(9999);

        Assert.IsType<NotFoundResult>(result);
    }

    private static BookingHistoryController CreateController(ApplicationDbContext databaseContext, string currentUserId)
    {
        var controller = new BookingHistoryController(databaseContext);
        ControllerTestHelper.SetCurrentUser(controller, currentUserId);

        return controller;
    }
}
