using dm.PulseShift.Domain.Dtos;
using dm.PulseShift.Domain.Entities;
using dm.PulseShift.Domain.Enums;
using dm.PulseShift.Domain.Interfaces.Repositories;
using dm.PulseShift.Domain.Interfaces.Services;

namespace dm.PulseShift.Domain.Services;

public class ActivityWorkCalculatorService(
    IActivityRepository activityRepository,
    IWorkDayRepository workDayRepository) : IActivityWorkCalculatorService
{
    public async Task<TimeSpan> CalculateEffectiveWorkTimeAsync(Activity activity)
    {
        if (activity.ActivityPeriods is null || !activity.ActivityPeriods.Any(p => !p.IsDeleted))
        {
            return TimeSpan.Zero;
        }

        var activityStartDate = activity.FirstOverallStartDate;
        if (!activityStartDate.HasValue)
        {
            return TimeSpan.Zero;
        }

        // Use the current time for open-ended activities.
        var lastDate = activity.LastOverallEndDate ?? DateTime.Now;
        var wrokDayFetchStart = activityStartDate.Value.Date;
        var workDays = await workDayRepository
            .GetByDateRangeAsync(DateOnly.FromDateTime(wrokDayFetchStart), DateOnly.FromDateTime(lastDate));
        if (!workDays.Any())
        {
            var simpleDuration = TimeSpan.Zero;
            foreach (var period in activity.ActivityPeriods.Where(p => !p.IsDeleted))
            {
                DateTime effectiveEndDate = period.EndDate ?? lastDate;
                simpleDuration += effectiveEndDate - period.StartDate;
            }
            return simpleDuration;
        }

        return await SumEffectivePeriodsDurationAsync(activity.ActivityPeriods, workDays);
    }

    public async Task<WorkTimeCalculationDto> CalculateTotalEffectiveActivityTimeInRangeAsync(DateTime rangeStart, DateTime rangeEnd)
    {
        var activities = await activityRepository.GetActivitiesIntersectingDateRangeAsync(rangeStart, rangeEnd, null);

        var workDays = await workDayRepository
            .GetByDateRangeAsync(DateOnly.FromDateTime(rangeStart), DateOnly.FromDateTime(rangeEnd));

        if (workDays is null || !workDays.Any())
        {
            return new(TimeSpan.Zero, TimeSpan.Zero, TimeSpan.Zero);
        }

        var durationWorkDays = TimeSpan.FromSeconds(workDays.Sum(wd => wd.CalcTotalWorkedSeconds()));

        var totalWorkCoveredByActivitiesDuration = TimeSpan.Zero;
        if (activities.Any())
        {
            foreach (var activity in activities)
            {
                totalWorkCoveredByActivitiesDuration += await SumEffectivePeriodsDurationAsync(activity.ActivityPeriods, workDays);
            }
        }

        var unaccountedWorkDuration = durationWorkDays - totalWorkCoveredByActivitiesDuration;

        if (unaccountedWorkDuration < TimeSpan.Zero) unaccountedWorkDuration = TimeSpan.Zero;

        // The conversion to .TotalHours is removed to return TimeSpan directly.
        return new(
            durationWorkDays,
            totalWorkCoveredByActivitiesDuration,
            unaccountedWorkDuration
        );
    }

    private async Task<TimeSpan> SumEffectivePeriodsDurationAsync(
    IEnumerable<ActivityPeriod> periods,
    IEnumerable<WorkDay> workDays)
    {
        var totalDuration = TimeSpan.Zero;
        foreach (var period in periods.Where(p => !p.IsDeleted))
        {
            totalDuration += await CalculateEffectivePeriodDurationAsync(period, workDays);
        }
        return totalDuration;
    }

    private async Task<TimeSpan> CalculateEffectivePeriodDurationAsync(
        ActivityPeriod period,
        IEnumerable<WorkDay> workDays)
    {
        var effectiveEnd = period.EndDate ?? DateTime.Now;
        var startDateOnly = DateOnly.FromDateTime(period.StartDate);
        var endDateOnly = DateOnly.FromDateTime(effectiveEnd);

        var totalIntermediateWorkSeconds = workDays
            .Where(wd => wd.Date > startDateOnly && wd.Date < endDateOnly)
            .Sum(wd => wd.CalcTotalWorkedSeconds());

        var durationSecondsStartWorkDay = period.StartTimeEntry.CalcTotalWorkedSeconds();
        var startTimeEntry = period.StartEntryType;
        var durationOfActivityInStartEntry = startTimeEntry switch
        {
            TimeEntryType.ClockIn => durationSecondsStartWorkDay - (period.StartDate - period.StartTimeEntry.ClockIn).TotalSeconds,
            TimeEntryType.BreakEnd => ((period.StartTimeEntry.ClockOut ?? DateTime.Now) - period.StartDate).TotalSeconds,
            _ => 0
        };

        var effectiveEndWorkDay = period.EndTimeEntry ?? await workDayRepository.GetByDateAsync(endDateOnly);
        var durationSecondsEndWorkDay = effectiveEndWorkDay!.CalcTotalWorkedSeconds();
        var endTimeEntry = period.EndEntryType;
        var durationOfActivityInEndEntry = endTimeEntry switch
        {
            TimeEntryType.ClockIn => (effectiveEnd - effectiveEndWorkDay.ClockIn).TotalSeconds,
            TimeEntryType.BreakEnd => durationSecondsStartWorkDay - ((effectiveEndWorkDay.BreakEnd ?? DateTime.Now) - effectiveEnd).TotalSeconds,
            _ => 0
        };

        var totalDurationSeconds = totalIntermediateWorkSeconds + durationOfActivityInStartEntry + durationOfActivityInEndEntry;
        return TimeSpan.FromSeconds(totalDurationSeconds);
    }
}