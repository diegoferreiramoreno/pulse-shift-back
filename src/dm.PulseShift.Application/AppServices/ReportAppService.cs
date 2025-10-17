using dm.PulseShift.Application.Interfaces;
using dm.PulseShift.Application.ViewModels.Requests;
using dm.PulseShift.Application.ViewModels.Responses.Base;
using dm.PulseShift.Application.ViewModels.Responses.Reports;
using dm.PulseShift.Domain.Entities;
using dm.PulseShift.Domain.Enums;
using dm.PulseShift.Domain.Interfaces.Repositories;
using dm.PulseShift.Domain.Interfaces.Services;
using System.Net;

namespace dm.PulseShift.Application.AppServices;

public class ReportAppService(
    IActivityRepository activityRepository,
    IWorkDayRepository timeEntryRepository,
    IActivityWorkCalculatorService activityCalculatorService) : IReportAppService
{
    private const string TimeFormat = "HH:mm";

    public async Task<Response<PeriodReportResponseViewModel>> GetPeriodReportAsync(PeriodReportRequestViewModel request)
    {
        try
        {
            var startDate = request.StartDate.ToDateTime(TimeOnly.MinValue);
            var endDate = request.EndDate.ToDateTime(TimeOnly.MaxValue);

            if (startDate >= endDate)
            {
                return new Response<PeriodReportResponseViewModel> { Code = HttpStatusCode.BadRequest, Message = "Start date must be before end date." };
            }

            // Garante que a data final da consulta não ultrapasse o momento atual.
            var effectiveRangeEnd = Min(endDate, DateTime.UtcNow.AddMinutes(1));

            // 2. Usamos o serviço para obter os totais GERAIS do período de forma correta e eficiente.
            var overallResult = await activityCalculatorService.CalculateTotalEffectiveActivityTimeInRangeAsync(startDate, effectiveRangeEnd);
            var overallWorked = overallResult.TotalWorkHoursFromEntries;
            var overallCovered = overallResult.TotalWorkCoveredByActivities;

            // Buscamos os dados brutos para a montagem detalhada do relatório.
            var allActivitiesInRange = (await activityRepository.GetActivitiesIntersectingDateRangeAsync(startDate, effectiveRangeEnd)).ToList();
            var activitiesById = allActivitiesInRange.ToDictionary(a => a.Id); // Otimização para busca rápida

            var allTimeEntriesInRange = (await timeEntryRepository.GetEntriesByDateRangeOrderedAsync(startDate, effectiveRangeEnd)).ToList();
            var timeEntriesByWorkDate = allTimeEntriesInRange.GroupBy(te => te.WorkDate).ToDictionary(g => g.Key, g => g.ToList());

            var dailyReportViewModels = new List<DailyTimeEntryReportViewModel>();

            // 3. Iteramos dia a dia apenas para MONTAR a estrutura do ViewModel, não para calcular totais.
            for (var currentDate = request.StartDate; currentDate <= request.EndDate; currentDate = currentDate.AddDays(1))
            {
                if (!timeEntriesByWorkDate.TryGetValue(currentDate, out var dailyTimeEntries))
                {
                    continue; // Pula dias sem registros de ponto.
                }

                // Usamos o serviço novamente para obter os totais PRECISOS para este dia específico.
                var dayStart = currentDate.ToDateTime(TimeOnly.MinValue);
                var dayEnd = Min(currentDate.ToDateTime(TimeOnly.MaxValue), effectiveRangeEnd);
                var dailyResult = await activityCalculatorService.CalculateTotalEffectiveActivityTimeInRangeAsync(dayStart, dayEnd);

                var dailyWorked = dailyResult.TotalWorkHoursFromEntries;
                var dailyCovered = dailyResult.TotalWorkCoveredByActivities;

                if (dailyWorked == TimeSpan.Zero) continue;

                var workSegments = GetWorkSegmentsForDay(dailyTimeEntries, now: effectiveRangeEnd);
                var workPeriodReports = BuildWorkSegmentViewModels(workSegments, dailyTimeEntries, activitiesById, effectiveRangeEnd);

                var clockInTime = dailyTimeEntries.FirstOrDefault(te => te.EntryType == TimeEntryType.ClockIn)?.EntryDate;
                var clockOutTime = dailyTimeEntries.LastOrDefault(te => te.EntryType == TimeEntryType.ClockOut)?.EntryDate;

                dailyReportViewModels.Add(new DailyTimeEntryReportViewModel(
                    currentDate,
                    ToDecimalHours(dailyWorked),
                    ToDecimalHours(dailyCovered),
                    ToDecimalHours(dailyResult.UnaccountedWorkDuration),
                    CalculateEfficiency(dailyCovered, dailyWorked),
                    clockInTime?.ToString(TimeFormat),
                    clockOutTime?.ToString(TimeFormat),
                    workPeriodReports
                ));
            }

            var responseData = new PeriodReportResponseViewModel(
                ToDecimalHours(overallWorked),
                ToDecimalHours(overallCovered),
                ToDecimalHours(overallResult.UnaccountedWorkDuration),
                CalculateEfficiency(overallCovered, overallWorked),
                request.StartDate,
                request.EndDate,
                dailyReportViewModels.OrderBy(d => d.WorkingDay).ToList()
            );

            return new Response<PeriodReportResponseViewModel> { Code = HttpStatusCode.OK, Data = responseData };
        }
        catch (Exception ex)
        {
            // TODO: Log the exception ex
            return new Response<PeriodReportResponseViewModel> { Code = HttpStatusCode.InternalServerError, Message = $"An error occurred: {ex.Message}" };
        }
    }

    private List<WorkSegmentReportViewModel> BuildWorkSegmentViewModels(
        List<(DateTime Start, DateTime End)> workSegments,
        List<TimeEntry> dailyTimeEntries,
        IReadOnlyDictionary<Guid, Activity> activitiesById,
        DateTime now)
    {
        var reports = new List<WorkSegmentReportViewModel>();
        foreach (var (start, end) in workSegments)
        {
            var segmentDuration = end - start;
            if (segmentDuration <= TimeSpan.Zero) continue;

            // Para o tempo coberto, chamamos um helper que replica a lógica de interseção do serviço.
            var activityCoverageInSegment = CalculateActivityCoverageForSegment(start, end, activitiesById.Values, now);
            var activitiesInSegment = GetActivitiesForSegment(start, end, activitiesById, now);
            var entryType = dailyTimeEntries.FirstOrDefault(e => e.EntryDate == start)?.EntryType.ToString() ?? "Unknown";

            reports.Add(new WorkSegmentReportViewModel(
                start.ToString(TimeFormat),
                end.ToString(TimeFormat),
                ToDecimalHours(segmentDuration),
                ToDecimalHours(activityCoverageInSegment),
                CalculateEfficiency(activityCoverageInSegment, segmentDuration),
                entryType,
                activitiesInSegment
            ));
        }
        return reports;
    }

    // 4. A lógica de cálculo de segmentos de trabalho foi substituída pela versão mais robusta do serviço.
    private List<(DateTime Start, DateTime End)> GetWorkSegmentsForDay(List<TimeEntry> dailyTimeEntries, DateTime now)
    {
        var intervals = new List<(DateTime Start, DateTime End)>();
        var entries = dailyTimeEntries.ToDictionary(te => te.EntryType, te => te.EntryDate);

        entries.TryGetValue(TimeEntryType.ClockIn, out var clockIn);
        entries.TryGetValue(TimeEntryType.BreakStart, out var breakStart);
        entries.TryGetValue(TimeEntryType.BreakEnd, out var breakEnd);
        entries.TryGetValue(TimeEntryType.ClockOut, out var clockOut);

        var dayEnd = clockOut != default ? clockOut : now;

        if (clockIn != default)
        {
            var firstIntervalEnd = breakStart != default ? breakStart : dayEnd;
            if (clockIn < firstIntervalEnd) intervals.Add((clockIn, firstIntervalEnd));

            if (breakEnd != default)
            {
                var secondIntervalEnd = clockOut != default ? clockOut : dayEnd;
                if (breakEnd < secondIntervalEnd) intervals.Add((breakEnd, secondIntervalEnd));
            }
        }
        return intervals;
    }

    private IEnumerable<ActivityEventViewModel> GetActivitiesForSegment(DateTime segmentStart, DateTime segmentEnd, IReadOnlyDictionary<Guid, Activity> activitiesById, DateTime now)
    {
        return activitiesById.Values
            .SelectMany(activity => activity.ActivityPeriods.Where(p => !p.IsDeleted))
            .Select(period => new { period, parentActivity = activitiesById[period.ActivityId] })
            .Where(x =>
            {
                var periodStart = x.period.StartDate;
                var periodEnd = x.period.EndDate ?? now;
                return periodStart < segmentEnd && periodEnd > segmentStart;
            })
            .Select(x => new ActivityEventViewModel(
                x.parentActivity.Id,
                x.parentActivity.CardCode,
                $"{x.parentActivity.CardCode} - {x.parentActivity.Description}".TrimEnd([' ', '-']),
                FormatActivityWorkingPeriod(x.period, segmentStart, segmentEnd)
            ))
            .ToList();
    }

    // Este método é mantido pois é específico para a montagem do relatório detalhado.
    private TimeSpan CalculateActivityCoverageForSegment(DateTime segmentStart, DateTime segmentEnd, IEnumerable<Activity> allActivities, DateTime now)
    {
        var totalCoverage = TimeSpan.Zero;
        var activityPeriodsInSegment = allActivities
            .SelectMany(a => a.ActivityPeriods)
            .Where(p => !p.IsDeleted)
            .Select(p => new { Start = p.StartDate, End = p.EndDate ?? now })
            .Where(p => p.Start < segmentEnd && p.End > segmentStart)
            .ToList();

        // Esta é uma simplificação. A lógica de merge seria mais precisa se atividades pudessem sobrepor.
        foreach (var period in activityPeriodsInSegment)
        {
            var overlapStart = Max(segmentStart, period.Start);
            var overlapEnd = Min(segmentEnd, period.End);
            if (overlapStart < overlapEnd)
            {
                totalCoverage += overlapEnd - overlapStart;
            }
        }
        return totalCoverage;
    }

    // Funções utilitárias (inalteradas)
    private static DateTime Max(DateTime d1, DateTime d2) => d1 > d2 ? d1 : d2;
    private static DateTime Min(DateTime d1, DateTime d2) => d1 < d2 ? d1 : d2;
    private decimal ToDecimalHours(TimeSpan timeSpan) => Math.Round((decimal)timeSpan.TotalHours, 2);
    private decimal CalculateEfficiency(TimeSpan coveredTime, TimeSpan totalTime) => totalTime.TotalSeconds > 0 ? Math.Round(((decimal)coveredTime.TotalSeconds / (decimal)totalTime.TotalSeconds) * 100, 2) : 0;
    private static string FormatActivityWorkingPeriod(ActivityPeriod activityPeriod, DateTime workSegmentStart, DateTime workSegmentEnd)
    {
        // A lógica original de formatação pode ser mantida ou ajustada conforme necessidade.
        var activityStart = activityPeriod.StartDate;
        var activityEnd = activityPeriod.EndDate;
        bool startedInSegment = activityStart >= workSegmentStart && activityStart < workSegmentEnd;
        bool endedInSegment = activityEnd.HasValue && activityEnd.Value > workSegmentStart && activityEnd.Value <= workSegmentEnd;
        if (!startedInSegment && !endedInSegment && !(activityStart < workSegmentStart && (activityEnd ?? DateTime.MaxValue) > workSegmentEnd)) return "";

        string startTimeString = activityStart.ToString(TimeFormat);
        string? endTimeString = activityEnd?.ToString(TimeFormat);

        if (startedInSegment && endedInSegment) return $"{startTimeString} - {endTimeString}";
        if (startedInSegment) return startTimeString;
        if (endedInSegment) return endTimeString!;
        return "";
    }
}