using dm.PulseShift.Domain.Dtos;
using dm.PulseShift.Domain.Entities;
using dm.PulseShift.Domain.Interfaces.Repositories;
using dm.PulseShift.Domain.Interfaces.Services;

namespace dm.PulseShift.Domain.Services;

public class ActivityService(
    IActivityRepository activityRepository, 
    IWorkDayRepository workDayRepository,
    IActivityPeriodRepository activityPeriodRepository) : IActivityService
{
    public async Task<(Activity Activity, ActivityPeriod InitialPeriod)> CreateActivityAsync(ActivityDto activityDto)
    {
        if (await activityRepository.DoesCardCodeExistAsync(activityDto.CardCode))
        {
            var existingActivity = await activityRepository.GetByCardCodeWithPeriodsAsync(activityDto.CardCode);
            return (existingActivity!, await StartActivityAsync(existingActivity!.Id, activityDto.StartDate));
        }
        var activity = new Activity
        {
            CardCode = activityDto.CardCode,
            Description = activityDto.Description,
            CardLink = activityDto.CardLink
        };
        var associatedTimeEntry = await GetAssociatedTimeEntryAsync(activityDto.StartDate);

        await FinishCurrentPeriod(activityDto.StartDate, associatedTimeEntry);
        var initialPeriod = activity.StartInitialPeriod(activityDto.StartDate, associatedTimeEntry);
        await activityRepository.AddAsync(activity);
        return (activity, initialPeriod);
    }

    public async Task<ActivityPeriod> StartActivityAsync(Guid activityId, DateTime startDate)
    {
        var activity = await activityRepository.GetByIdWithPeriodsAsync(activityId);

        if (activity == null || activity.IsDeleted)
        {
            throw new KeyNotFoundException($"Activity with Id '{activityId}' not found or is deleted.");
        }

        if (activity.GetCurrentOpenPeriod() != null)
        {
            throw new InvalidOperationException($"Activity with CardCode '{activity.CardCode}' already has an active period. Finish it before starting a new one.");
        }

        var startAssociatedTimeEntry = await GetAssociatedTimeEntryAsync(startDate);
        await FinishCurrentPeriod(startDate, startAssociatedTimeEntry!);

        var newPeriod = activity.StartNewPeriod(startDate, startAssociatedTimeEntry);

        await activityRepository.UpdateAsync(activity, activity.Id);
        await UpsertPeriodsAsync(activity);
        return newPeriod;
    }

    public async Task<ActivityPeriod> FinishCurrentActivityPeriodAsync(Guid activityId, DateTime endDate)
    {
        var activity = await activityRepository.GetByIdWithPeriodsAsync(activityId);
        if (activity == null || activity.IsDeleted)
        {
            throw new KeyNotFoundException($"Activity with Id '{activityId}' not found or is deleted.");
        }

        var endAssociatedTimeEntry = await GetAssociatedTimeEntryAsync(endDate);
        var finishedPeriod = activity.FinishCurrentPeriod(endDate, endAssociatedTimeEntry!);

        await activityRepository.UpdateAsync(activity, activity.Id);
        await UpsertPeriodsAsync(activity);
        return finishedPeriod;
    }

    private async Task<WorkDay?> GetAssociatedTimeEntryAsync(DateTime dateTime)
    {
        var dateOnly = DateOnly.FromDateTime(dateTime);

        var workDay = await workDayRepository.GetByDateAsync(dateOnly);
        return workDay;
    }

    private async Task FinishCurrentPeriod(DateTime date, WorkDay endAssociatedTimeEntry)
    {
        var activeActivitiesToClose = await activityRepository.GetCurrentlyActiveActivitiesAsync(date);
        foreach (var activityToClose in activeActivitiesToClose)
        {
            activityToClose.FinishCurrentPeriod(date, endAssociatedTimeEntry);
            await UpsertPeriodsAsync(activityToClose);
        }
    }

    private async Task UpsertPeriodsAsync(Activity activity)
    {
        foreach (var item in activity.ActivityPeriods)
        {
            await UpsertPeriodAsync(item);
        }

        var activityWithPeriodDb = await activityRepository.GetByIdWithPeriodsAsync(activity.Id);

        if (activityWithPeriodDb is null) return;

        var periodToDelete = activityWithPeriodDb.ActivityPeriods.Where(ap => activity.ActivityPeriods.All(p => p.Id != ap.Id) && !ap.IsDeleted).ToList();

        foreach (var period in periodToDelete)
        {
            await activityPeriodRepository.DeleteAsync(period.Id);
        }
    }

    private async Task UpsertPeriodAsync(ActivityPeriod activityPeriod)
    {
        if (activityPeriod == null) return;
        var existentPeriod = await activityPeriodRepository.GetByIdAsync(activityPeriod.Id);
        if (existentPeriod != null)
            await activityPeriodRepository.UpdateAsync(activityPeriod, activityPeriod.Id);
        else
            await activityPeriodRepository.AddAsync(activityPeriod);
    }
}
