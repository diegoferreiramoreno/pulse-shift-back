using dm.PulseShift.Domain.Entities;
using dm.PulseShift.Domain.Interfaces.Repositories;
using dm.PulseShift.Infra.Data.Context;
using dm.PulseShift.Infra.Data.Repositories.Base;
using Microsoft.EntityFrameworkCore;

namespace dm.PulseShift.Infra.Data.Repositories;

public class ActivityPeriodRepository(PulseShiftDbContext db) : BaseRepository<ActivityPeriod>(db), IActivityPeriodRepository
{
    public async Task<List<ActivityPeriod>> GetByDateAsync(DateTime date)
    {
        return await _dbSet
            .Where(ap => ap.StartDate.Date == date.Date || ap.EndDate == null )//|| ap.EndDate.Date == date.Date)
            .ToListAsync();
    }
}