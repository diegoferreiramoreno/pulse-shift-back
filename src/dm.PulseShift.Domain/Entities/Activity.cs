using dm.PulseShift.Domain.Entities.Base;

namespace dm.PulseShift.Domain.Entities;

public class Activity : Entity
{
    public string? Description { get; set; }
    public string CardCode { get; set; } = default!;
    public string? CardLink { get; set; }
    public ActivityPeriod? FirstGeneralStartActivity =>
        _activityPeriods.Where(p => !p.IsDeleted).OrderBy(p => p.StartDate).FirstOrDefault();
    public ActivityPeriod? LastGeneralEndActivity =>
        _activityPeriods.Where(p => !p.IsDeleted && p.EndDate.HasValue).OrderByDescending(p => p.EndDate).FirstOrDefault();
    public DateTime? FirstOverallStartDate =>
    _activityPeriods.Where(p => !p.IsDeleted).Any()
        ? _activityPeriods.Where(p => !p.IsDeleted).Min(p => p.StartDate)
        : null;
    public DateTime? LastOverallEndDate =>
        _activityPeriods.Where(p => !p.IsDeleted && p.EndDate.HasValue).Any()
            ? _activityPeriods.Where(p => !p.IsDeleted && p.EndDate.HasValue).Max(p => p.EndDate)
            : null;

    private readonly List<ActivityPeriod> _activityPeriods = [];
    public IReadOnlyCollection<ActivityPeriod> ActivityPeriods => _activityPeriods.AsReadOnly();

    public ActivityPeriod? GetCurrentOpenPeriod() =>
        _activityPeriods.SingleOrDefault(p => !p.EndDate.HasValue);

    public bool IsFinished() => _activityPeriods.Count != 0 && _activityPeriods.All(p => p.EndDate.HasValue);
    public bool IsCurrentlyActive => GetCurrentOpenPeriod() != null;

    public ActivityPeriod StartInitialPeriod(DateTime startDate, WorkDay startAssociatedTimeEntry)
    {
        if (_activityPeriods.Count != 0)
            throw new InvalidOperationException("Initial period can only be started once.");

        return AddActivityPeriod(startDate, startAssociatedTimeEntry);
    }

    public ActivityPeriod StartNewPeriod(DateTime startDate, WorkDay startAssociatedTimeEntry)
    {
        var currentOpenPeriod = GetCurrentOpenPeriod();
        if (currentOpenPeriod != null)
            throw new InvalidOperationException("Cannot start a new period while another is currently open.");

        if (!_activityPeriods.Any())
            throw new InvalidOperationException("Cannot start a new period. The initial period must be created first (usually via activity creation).");

        return AddActivityPeriod(startDate, startAssociatedTimeEntry);
    }

    public ActivityPeriod AddActivityPeriod(DateTime startDate, WorkDay startAssociatedTimeEntry)
    {

        var newPeriod = new ActivityPeriod
        {
            ActivityId = Id,
            StartDate = startDate,
            AssociatedStartTimeEntryId = startAssociatedTimeEntry.Id,
            StartEntryType = startAssociatedTimeEntry.GetCorrespondingTimeEntry(startDate)
        };
        _activityPeriods.Add(newPeriod);
        UpdatedAt = DateTime.Now;
        return newPeriod;
    }

    public ActivityPeriod FinishCurrentPeriod(DateTime endDate, WorkDay endAssociatedTimeEntry)
    {
        var currentOpenPeriod = GetCurrentOpenPeriod();
        if (currentOpenPeriod == null)
            throw new InvalidOperationException("No open activity period to finish.");

        currentOpenPeriod.FinishPeriod(endDate, endAssociatedTimeEntry.Id, endAssociatedTimeEntry.GetCorrespondingTimeEntry(endDate));
        UpdatedAt = DateTime.Now;
        return currentOpenPeriod;
    }

    public ActivityPeriod AddHistoricalPeriod(DateTime startDate, WorkDay startAssociatedTimeEntry,
        DateTime endDate, WorkDay endAssociatedTimeEntry)
    {
        if (startDate >= endDate)
        {
            throw new ArgumentException("Start date must be before end date for a historical period.");
        }

        foreach (var existingPeriod in _activityPeriods.Where(p => !p.IsDeleted))
        {
            if ((existingPeriod.StartDate <= startDate && existingPeriod.EndDate > startDate) ||
                (existingPeriod.StartDate < endDate && existingPeriod.EndDate >= endDate))
            {
                throw new InvalidOperationException("The new historical period overlaps with an existing period for this activity.");
            }
        }

        var newPeriod = new ActivityPeriod
        {
            ActivityId = Id,
            StartDate = startDate,
            EndDate = endDate,
            AssociatedStartTimeEntryId = startAssociatedTimeEntry.Id,
            AssociatedEndTimeEntryId = endAssociatedTimeEntry.Id,
            StartEntryType = startAssociatedTimeEntry.GetCorrespondingTimeEntry(startDate),
            EndEntryType = endAssociatedTimeEntry.GetCorrespondingTimeEntry(endDate)
        };
        _activityPeriods.Add(newPeriod);
        UpdatedAt = DateTime.Now;
        return newPeriod;
    }
}