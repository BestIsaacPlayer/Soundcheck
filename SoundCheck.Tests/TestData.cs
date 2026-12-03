using Soundcheck.Web.Data;
using Soundcheck.Web.Models;

namespace Soundcheck.Tests;

public static class TestData
{
    public static ConsultantProfile AddConsultantProfile(
        ApplicationDbContext databaseContext,
        string fullName = "Anna Nowak",
        bool isActive = true)
    {
        var user = new ApplicationUser
        {
            Id = Guid.NewGuid().ToString(),
            UserName = fullName,
            FullName = fullName
        };

        var profile = new ConsultantProfile
        {
            User = user,
            HourlyRate = 100m,
            IsActive = isActive
        };

        databaseContext.ConsultantProfiles.Add(profile);
        databaseContext.SaveChanges();

        return profile;
    }

    public static AvailabilitySlot AddSlot(
        ApplicationDbContext databaseContext,
        ConsultantProfile profile,
        DateTime startTime,
        DateTime endTime,
        bool isBooked = false)
    {
        var slot = new AvailabilitySlot
        {
            ConsultantProfile = profile,
            StartTime = startTime,
            EndTime = endTime,
            IsBooked = isBooked
        };

        databaseContext.AvailabilitySlots.Add(slot);
        databaseContext.SaveChanges();

        return slot;
    }

    public static Booking AddBooking(ApplicationDbContext databaseContext, BookingStatus status)
    {
        var consultantProfile = AddConsultantProfile(databaseContext);
        var slotStart = DateTime.Now.AddDays(1);
        var availabilitySlot = AddSlot(databaseContext, consultantProfile, slotStart, slotStart.AddHours(1), isBooked: true);

        var client = new ApplicationUser
        {
            Id = Guid.NewGuid().ToString(),
            UserName = "client",
            FullName = "Jan Kowalski"
        };

        var booking = new Booking
        {
            Client = client,
            AvailabilitySlot = availabilitySlot,
            EquipmentCategory = new EquipmentCategory { Name = "Guitars" },
            Topic = "First guitar",
            Status = status,
            Price = 100m
        };

        databaseContext.Bookings.Add(booking);
        databaseContext.SaveChanges();

        return booking;
    }
}
