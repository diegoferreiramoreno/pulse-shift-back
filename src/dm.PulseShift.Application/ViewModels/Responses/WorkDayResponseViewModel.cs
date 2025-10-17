namespace dm.PulseShift.Application.ViewModels.Responses;
public record WorkDayResponseViewModel(
    Guid Id,
    DateOnly Date,
    DateTime ClockIn,
    DateTime? BreakStart = null,
    DateTime? BreakEnd = null,
    DateTime? ClockOut = null);