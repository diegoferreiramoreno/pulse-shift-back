namespace dm.PulseShift.Infra.CrossCutting.Shared.Helpers;

public static class WorkTimeCalculator
{
    public static double RoundToNearestHalf(this double totalHours) => 
        Math.Round(totalHours * 2, MidpointRounding.AwayFromZero) / 2.0;
}