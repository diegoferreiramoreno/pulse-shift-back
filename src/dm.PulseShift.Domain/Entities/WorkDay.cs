using dm.PulseShift.Domain.Entities.Base;
using dm.PulseShift.Domain.Enums;
using dm.PulseShift.Domain.Value_Object;

namespace dm.PulseShift.Domain.Entities;

public class WorkDay(DateOnly date, DateTime clockInTime) : Entity
{
    public DateOnly Date { get; set; } = date;
    public DateTime ClockIn { get; set; } = clockInTime;
    public DateTime? BreakStart { get; set; }
    public DateTime? BreakEnd { get; set; }
    public DateTime? ClockOut { get; set; }
    public double TotalInSecondsRemaining => StandardWorkDayDuration.TotalSeconds - CalcTotalWorkedSeconds();

    public IReadOnlyCollection<ActivityPeriod> StartActivityPeriods => _startActivityPeriods.AsReadOnly();
    public IReadOnlyCollection<ActivityPeriod> EndActivityPeriods => _endActivityPeriods.AsReadOnly();

    private readonly List<ActivityPeriod> _startActivityPeriods = [];
    private readonly List<ActivityPeriod> _endActivityPeriods = [];

    private static readonly TimeSpan StandardWorkDayDuration = TimeSpan.FromHours(8);
    private static readonly TimeSpan StandardBreakDuration = TimeSpan.FromHours(1);
    private static readonly TimeSpan DefaultTimeUntilBreak = TimeSpan.FromHours(4);

    public void RegisterNextPunch(DateTime punchTime)
    {
        if (BreakStart is null)
        {
            if (punchTime <= ClockIn) throw new InvalidOperationException("Break start time must be after clock-in time.");
            BreakStart = punchTime;
            return;
        }

        if (BreakEnd is null)
        {
            if (punchTime <= BreakStart) throw new InvalidOperationException("Break end time must be after break start time.");
            BreakEnd = punchTime;
            return;
        }

        if (ClockOut is null)
        {
            if (punchTime <= BreakEnd) throw new InvalidOperationException("Clock-out time must be after break end time.");
            ClockOut = punchTime;
            return;
        }

        throw new InvalidOperationException("Workday is already complete. No more punches can be registered.");
    }

    public double CalcTotalWorkedSeconds()
    {
        var firstHalf = CalcTotalFirstHalfWorkedSeconds();
        var secondHalf = CalcTotalSecondHalfWorkedSeconds();
        return firstHalf + secondHalf;
    }

    private double CalcTotalFirstHalfWorkedSeconds()
    {
        var breakStart = BreakStart ?? DateTime.Now;
        var totalWorked = (breakStart - ClockIn).TotalMinutes;
        return totalWorked;
    }

    private double CalcTotalSecondHalfWorkedSeconds()
    {
        if (BreakEnd is null)
            return 0;
        var clockOut = ClockOut ?? DateTime.Now;
        var totalWorked = (clockOut - BreakEnd.Value).TotalMinutes;
        return totalWorked;
    }

    public TimeSpan CalcCompletedWorkTimeAt()
    {
        return DateTime.Now.AddSeconds(TotalInSecondsRemaining).TimeOfDay;
    }
    public WorkScheduleProjection ProjectSchedule(DateTime currentTime)
    {
        const string clockFormat = "HH:mm";

        if (ClockOut is not null)
        {
            return new WorkScheduleProjection(
                ClockIn.ToString(clockFormat),
                BreakStart!.Value.ToString(clockFormat),
                BreakEnd!.Value.ToString(clockFormat),
                ClockOut!.Value.ToString(clockFormat)
            );
        }

        DateTime predictedBreakEnd;
        DateTime predictedClockOut;

        if (BreakStart is not null && BreakEnd is null)
        {
            // A previsão se ajusta para o futuro, caso o horário ideal já tenha passado.
            predictedBreakEnd = RoundUpToNextMinuteInterval(BreakStart.Value.Add(StandardBreakDuration), 5);
            if (predictedBreakEnd < currentTime) predictedBreakEnd = RoundUpToNextMinuteInterval(currentTime, 5);

            var workedBeforeBreak = BreakStart.Value - ClockIn;
            var remainingWork = StandardWorkDayDuration - workedBeforeBreak;
            predictedClockOut = predictedBreakEnd.Add(remainingWork);

            return new WorkScheduleProjection(
                 ClockIn.ToString(clockFormat),
                 BreakStart!.Value.ToString(clockFormat),
                 predictedBreakEnd.ToString(clockFormat),
                 predictedClockOut.ToString(clockFormat)
            );
        }

        if (BreakEnd is not null)
        {
            var workedBeforeBreak = BreakStart!.Value - ClockIn;
            var workedAfterBreak = DateTime.Now - BreakEnd.Value;
            var totalWorked = workedBeforeBreak + workedAfterBreak;
            var remainingWork = StandardWorkDayDuration - totalWorked;
            predictedClockOut = DateTime.Now.Add(remainingWork);
            return new WorkScheduleProjection(
                ClockIn.ToString(clockFormat),
                BreakStart!.Value.ToString(clockFormat),
                BreakEnd!.Value.ToString(clockFormat),
                predictedClockOut.ToString(clockFormat)
            );
        }

        var idealBreakStart = ClockIn.Add(DefaultTimeUntilBreak);

        var predictedBreakStart = idealBreakStart;
        if (predictedBreakStart < currentTime)
        {
            predictedBreakStart = RoundUpToNextMinuteInterval(currentTime, 5);
        }

        predictedBreakEnd = predictedBreakStart.Add(StandardBreakDuration);
        var totalShiftDuration = StandardWorkDayDuration + StandardBreakDuration;
        predictedClockOut = ClockIn.Add(totalShiftDuration);

        return new WorkScheduleProjection(
            ClockIn.ToString(clockFormat),
            predictedBreakStart.ToString(clockFormat),
            predictedBreakEnd.ToString(clockFormat),
            predictedClockOut.ToString(clockFormat)
        );
    }
    private static DateTime RoundUpToNextMinuteInterval(DateTime dt, int intervalMinutes)
    {
        dt = dt.AddSeconds(-dt.Second).AddMilliseconds(-dt.Millisecond);

        var remainder = dt.Minute % intervalMinutes;
        if (remainder != 0)
        {
            dt = dt.AddMinutes(intervalMinutes - remainder);
        }
        return dt;
    }

    public TimeEntryType GetCorrespondingTimeEntry(DateTime activityTime) => 
        (activityTime < BreakStart) ? TimeEntryType.ClockIn : TimeEntryType.BreakEnd;
}