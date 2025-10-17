using System.ComponentModel.DataAnnotations;

namespace dm.PulseShift.Application.ViewModels.Requests;

public record FillDayGapRequestViewModel
{
    [Required]
    public string CardCode { get; init; } = string.Empty;

    [Required]
    public string Description { get; init; } = string.Empty;

    public string? CardLink { get; init; }

    [Required]
    public DateOnly Date { get; init; }
}