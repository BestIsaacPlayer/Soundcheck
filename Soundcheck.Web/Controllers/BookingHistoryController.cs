using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Soundcheck.Web.Data;

namespace Soundcheck.Web.Controllers;

[Authorize]
public class BookingHistoryController(ApplicationDbContext databaseContext) : Controller
{
    public async Task<IActionResult> Index(int id)
    {
        var booking = await databaseContext.Bookings
            .AsNoTracking()
            .Include(candidate => candidate.Client)
            .Include(candidate => candidate.EquipmentCategory)
            .Include(candidate => candidate.StatusHistory)
            .Include(candidate => candidate.AvailabilitySlot)
                .ThenInclude(slot => slot.ConsultantProfile)
                    .ThenInclude(profile => profile.User)
            .FirstOrDefaultAsync(candidate => candidate.Id == id);

        if (booking == null)
        {
            return NotFound();
        }

        var currentUserId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        var isParticipant = booking.ClientId == currentUserId
            || booking.AvailabilitySlot.ConsultantProfile.UserId == currentUserId;

        if (!isParticipant && !User.IsInRole("Admin"))
        {
            return Forbid();
        }

        return View(booking);
    }
}
