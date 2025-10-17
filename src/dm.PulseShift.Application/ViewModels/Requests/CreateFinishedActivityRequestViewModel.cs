using System.ComponentModel.DataAnnotations;

namespace dm.PulseShift.Application.ViewModels.Requests;

public record CreateFinishedActivityRequestViewModel(
    [Required] string Description,
    [Required] string CardCode,
    string? CardLink,
    [Required] DateTime StartDate,
    [Required] DateTime EndDate
);