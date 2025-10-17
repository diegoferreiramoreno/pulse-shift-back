using dm.PulseShift.Application.ViewModels.Responses;
using dm.PulseShift.Application.ViewModels.Responses.Base;

namespace dm.PulseShift.Application.Interfaces;
public interface IWorkDayAppService
{
    Task<Response<WorkDayResponseViewModel>> RegisterPunchAsync();
    Task<Response<WorkDayResponseViewModel>> RegisterPunchAsync(DateTime date);
    Task<Response<GetTodaysDurationResponseViewModel>> GetTodaysDurationAsync();
    Task<Response<GetDurationResponseViewModel>> GetDurationAsync(DateOnly date);
    Task<Response<GetPeriodDurationResponseViewModel>> GetPeriodDurationAsync(DateOnly startDate, DateOnly endDate);
    Task<Response<GetWorkScheduleResponseViewModel>> GetWorkScheduleByDateAsync(DateOnly date);
    Task<Response<WorkDayResponseViewModel>> GetByDayAsync(DateOnly date);
}