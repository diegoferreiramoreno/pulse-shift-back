using dm.PulseShift.Domain.Entities;
using dm.PulseShift.Domain.Interfaces.Repositories;
using dm.PulseShift.Infra.Data.Context;
using dm.PulseShift.Infra.Data.Repositories.Base;
using Microsoft.EntityFrameworkCore;

namespace dm.PulseShift.Infra.Data.Repositories;
public class WorkDayRepository(PulseShiftDbContext db) : BaseRepository<WorkDay>(db), IWorkDayRepository
{
    public async Task<WorkDay?> GetByDateAsync(DateOnly date) =>
        await _dbSet.AsNoTracking()
            .FirstOrDefaultAsync(te => te.Date == date);

    public async Task<IEnumerable<WorkDay>> GetByDateRangeAsync(DateOnly startDate, DateOnly endDate) =>
        await _dbSet.AsNoTracking()
            .Where(te => !te.IsDeleted && te.Date >= startDate && te.Date <= endDate)
            .OrderBy(te => te.Date)
            .ToListAsync();

    public override async Task DeleteAsync(Guid id)
    {
        var entity = await _dbSet.FindAsync(id);
        if (entity != null)
        {
            entity.MarkAsDeleted();
            _dbSet.Update(entity);
        }
    }
}
