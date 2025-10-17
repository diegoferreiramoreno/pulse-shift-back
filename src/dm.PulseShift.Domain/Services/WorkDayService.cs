using dm.PulseShift.Domain.Entities;
using dm.PulseShift.Domain.Interfaces.Repositories;
using dm.PulseShift.Domain.Interfaces.Services;

namespace dm.PulseShift.Domain.Services;
public class WorkDayService(IWorkDayRepository repository) : IWorkDayService
{
    public async Task<WorkDay> AddAsync(WorkDay workDay) => await repository.AddAsync(workDay);

    public async Task<WorkDay?> UpdateAsync(WorkDay updated, Guid key) => await repository.UpdateAsync(updated, key);
}