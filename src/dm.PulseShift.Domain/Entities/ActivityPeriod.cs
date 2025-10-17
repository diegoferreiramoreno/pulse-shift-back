using dm.PulseShift.Domain.Entities.Base;
using dm.PulseShift.Domain.Enums;

namespace dm.PulseShift.Domain.Entities;

public class ActivityPeriod : Entity
{
    public Guid ActivityId { get; set; }
    public virtual Activity Activity { get; set; } = null!;
    public DateTime StartDate { get; set; }
    public DateTime? EndDate { get; set; }
    public bool IsActive { get; set; } = true;
    public Guid AssociatedStartTimeEntryId { get; set; }
    public virtual WorkDay StartTimeEntry { get; set; } = null!;
    public Guid? AssociatedEndTimeEntryId { get; set; }
    public virtual WorkDay? EndTimeEntry { get; set; }
    public TimeEntryType StartEntryType { get; set; } = default!; 
    public TimeEntryType? EndEntryType { get; set; }

    public void FinishPeriod(DateTime endDate, Guid endAssociatedTimeEntryId, TimeEntryType timeEntryType)
    {
        if (EndDate.HasValue)
            throw new InvalidOperationException("This activity period has already been finished.");
        if (endDate == default)
            throw new ArgumentException("End date must be provided.", nameof(endDate));
        if (endDate < StartDate)
            throw new ArgumentException("End date cannot be earlier than start date for the period.", nameof(endDate));
        if (endAssociatedTimeEntryId == Guid.Empty)
            throw new ArgumentException("EndAssociatedTimeEntryId must be provided for finishing the period.", nameof(endAssociatedTimeEntryId));

        EndDate = endDate;
        AssociatedEndTimeEntryId = endAssociatedTimeEntryId;
        UpdatedAt = DateTime.Now;
        EndEntryType = timeEntryType;
    }

    public double CalcTotalDurationInMinutes()
    {
        var endDate = EndDate ?? DateTime.Now;
        var duration = endDate - StartDate;
        return duration.TotalMinutes;
    }
}
