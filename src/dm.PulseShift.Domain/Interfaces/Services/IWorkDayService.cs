using dm.PulseShift.Domain.Entities;

namespace dm.PulseShift.Domain.Interfaces.Services;
public interface IWorkDayService
{
    Task<WorkDay> AddAsync(WorkDay workDay);
    Task<WorkDay?> UpdateAsync(WorkDay updated, Guid key);
}