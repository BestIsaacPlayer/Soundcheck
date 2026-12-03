namespace Soundcheck.Web.Services;

public class ConsultantRecommendation
{
    public int ConsultantProfileId { get; init; }

    public string ConsultantName { get; init; } = string.Empty;

    public string? Bio { get; init; }

    public decimal HourlyRate { get; init; }

    public decimal? AverageRating { get; init; }

    public int YearsOfExperience { get; init; }

    public DateTime NextAvailableSlotStart { get; init; }

    public decimal Score { get; init; }
}
