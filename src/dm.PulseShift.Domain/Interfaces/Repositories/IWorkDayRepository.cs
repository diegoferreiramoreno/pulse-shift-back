using dm.PulseShift.Domain.Entities;
using dm.PulseShift.Domain.Interfaces.Repositories.Base;

namespace dm.PulseShift.Domain.Interfaces.Repositories;
public interface IWorkDayRepository : IBaseRepository<WorkDay>
{
    Task<WorkDay?> GetByDateAsync(DateOnly date);
    Task<IEnumerable<WorkDay>> GetByDateRangeAsync(DateOnly startDate, DateOnly endDate);
}