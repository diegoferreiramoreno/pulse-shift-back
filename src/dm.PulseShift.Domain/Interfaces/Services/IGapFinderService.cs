using dm.PulseShift.Domain.Entities;

namespace dm.PulseShift.Domain.Interfaces.Services;

public interface IGapFinderService
{
    Task<List<(DateTime Start, DateTime End)>> FindGapsAsync(IEnumerable<(DateTime Start, DateTime End)> workIntervals, IEnumerable<Activity> existingActivities);
}