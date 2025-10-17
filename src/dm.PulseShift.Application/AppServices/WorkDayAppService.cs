using AutoMapper;
using dm.PulseShift.Application.Interfaces;
using dm.PulseShift.Application.ViewModels.Responses;
using dm.PulseShift.Application.ViewModels.Responses.Base;
using dm.PulseShift.Domain.Entities;
using dm.PulseShift.Domain.Interfaces.Repositories;
using dm.PulseShift.Domain.Interfaces.Services;
using dm.PulseShift.Domain.Value_Object;
using System.Net;

namespace dm.PulseShift.Application.AppServices;
public class WorkDayAppService(
    IWorkDayRepository repository,
    IWorkDayService service,
    IDayOffRepository nonWorkingDayRepository,
    IMapper mapper) : IWorkDayAppService
{
    public async Task<Response<WorkDayResponseViewModel>> RegisterPunchAsync() => await RegisterPunchAsync(DateTime.Now);

    public async Task<Response<WorkDayResponseViewModel>> RegisterPunchAsync(DateTime date)
    {
        var currentDateOnly = DateOnly.FromDateTime(date);
        var workDate = await repository.GetByDateAsync(currentDateOnly);

        if (workDate is not null)
        {
            try
            {
                workDate.RegisterNextPunch(date);
                await service.UpdateAsync(workDate, workDate.Id);
            }
            catch (InvalidOperationException ex)
            {
                return new()
                {
                    Code = HttpStatusCode.BadRequest,
                    Message = ex.Message
                };
            }
        }
        else
        {
            workDate = new WorkDay(currentDateOnly, date);
            await service.AddAsync(workDate);
        }
        await repository.SaveChangesAsync();

        if (workDate is null)
            return new()
            {
                Code = HttpStatusCode.InternalServerError,
                Message = "An error occurred while creating the time entry."
            };
        var response = mapper.Map<WorkDayResponseViewModel>(workDate);
        return new()
        {
            Code = HttpStatusCode.Created,
            Data = response
        };
    }

    public async Task<Response<GetDurationResponseViewModel>> GetDurationAsync(DateOnly date)
    {
        var workDay = await repository.GetByDateAsync(date);
        if (workDay is null)
            return new()
            {
                Code = HttpStatusCode.BadRequest,
                Message = "No time workDay found for the specified date."
            };

        var totalDurationTimeSpan = TimeSpan.FromSeconds(workDay.CalcTotalWorkedSeconds());
        var totalDurationFormatted =
            $"{totalDurationTimeSpan.Hours:D2}:" +
            $"{totalDurationTimeSpan.Minutes:D2}:" +
            $"{totalDurationTimeSpan.Seconds:D2}";
        var remainingWorkTimeFormatted = TimeSpan.FromSeconds(workDay.TotalInSecondsRemaining).ToString(@"hh\:mm\:ss");
        var completedWorkTimeAtFormatted = workDay.CalcCompletedWorkTimeAt().ToString(@"hh\:mm\:ss");

        var clockInFormatted = workDay.ClockIn.ToString("HH:mm:ss") ?? "00:00:00";
        var clockOutFormatted = workDay.ClockOut?.ToString("HH:mm:ss") ?? "00:00:00";
        var breakStartFormatted = workDay.BreakStart?.ToString("HH:mm:ss") ?? "00:00:00";
        var breakEndFormatted = workDay.BreakEnd?.ToString("HH:mm:ss") ?? "00:00:00";

        var response = new GetDurationResponseViewModel(clockInFormatted,
            breakStartFormatted, breakEndFormatted, clockOutFormatted,
            totalDurationFormatted, remainingWorkTimeFormatted, completedWorkTimeAtFormatted);

        return new()
        {
            Code = HttpStatusCode.OK,
            Data = response
        };
    }

    public async Task<Response<GetPeriodDurationResponseViewModel>> GetPeriodDurationAsync(DateOnly startDate, DateOnly endDate)
    {
        var entries = await repository.GetByDateRangeAsync(startDate, endDate);
        if (entries is null || !entries.Any())
            return new()
            {
                Code = HttpStatusCode.BadRequest,
                Message = "No time workDay found for the period."
            };

        double totalWorkedTimeHours = entries.Sum(e => e.CalcTotalWorkedSeconds()) / 3600.0;

        var startDateTime = startDate.ToDateTime(new TimeOnly(0, 0, 0));
        var endDateTime = endDate.ToDateTime(new TimeOnly(23, 59, 59));

        var expectedWorkTimeTimeSpan = TimeSpan.FromHours((endDateTime - startDateTime).TotalDays * 8);
        var nonWorkingDays = await nonWorkingDayRepository.GetByDateRangeAsync(startDate, endDate);
        expectedWorkTimeTimeSpan -= TimeSpan.FromHours(nonWorkingDays.Count() * 8);

        var expectedWorkTimelHours = expectedWorkTimeTimeSpan.TotalHours;

        return new()
        {
            Code = HttpStatusCode.OK,
            Data = new(totalWorkedTimeHours, expectedWorkTimelHours)
        };
    }

    public async Task<Response<GetTodaysDurationResponseViewModel>> GetTodaysDurationAsync()
    {
        var currentDate = DateOnly.FromDateTime(DateTime.Now);
        var workDay = await repository.GetByDateAsync(currentDate);
        if (workDay is null)
            return new()
            {
                Code = HttpStatusCode.OK,
                Data = new(0, 0, 0, "00:00:00")
            };

        var totalDurationTimeSpan = TimeSpan.FromSeconds(workDay.CalcTotalWorkedSeconds());
        var totalDurationFormatted =
            $"{totalDurationTimeSpan.Hours:D2}:" +
            $"{totalDurationTimeSpan.Minutes:D2}:" +
            $"{totalDurationTimeSpan.Seconds:D2}";

        var response = new GetTodaysDurationResponseViewModel(totalDurationTimeSpan.Hours,
            totalDurationTimeSpan.Minutes,
            totalDurationTimeSpan.Seconds,
            totalDurationFormatted);

        return new() { Code = HttpStatusCode.OK, Data = response };
    }

    public async Task<Response<GetWorkScheduleResponseViewModel>> GetWorkScheduleByDateAsync(DateOnly date)
    {
        var workDay = await repository.GetByDateAsync(date);
        var currentDate = DateTime.Now;

        var schedule = new WorkScheduleProjection("09:00", "12:00", "13:00", "18:00");

        if (workDay is not null)
            schedule = workDay.ProjectSchedule(currentDate);

        return new()
        {
            Code = HttpStatusCode.OK,
            Data = new GetWorkScheduleResponseViewModel(
                schedule.ClockIn,
                schedule.BreakStart,
                schedule.BreakEnd,
                schedule.ClockOut)
        };
    }

    public async Task<Response<WorkDayResponseViewModel>> GetByDayAsync(DateOnly date)
    {
        var workDay = await repository.GetByDateAsync(date);
        if (workDay is null)
            return new()
            {
                Code = HttpStatusCode.BadRequest,
                Message = "No time workDay found for the specified date."
            };

        var workDayResponseViewModel = new WorkDayResponseViewModel(workDay.Id, workDay.Date,
            workDay.ClockIn, workDay.BreakStart, workDay.BreakEnd, workDay.ClockOut);
        return new()
        {
            Code = HttpStatusCode.OK,
            Data = workDayResponseViewModel
        };
    }

    private static DateTime AdjustSeconds(DateTime time)
    {
        if (time.Second > 30)
            return time.AddSeconds(60 - time.Second);
        return time.AddSeconds(-1 * time.Second);
    }
}
