namespace TheFit.Api.Domain;

public enum OccurrenceStatus { Scheduled, Changed, Cancelled }

/// <summary>One actual class on one date, after applying the weekly slot, its exceptions and closures.</summary>
public sealed record ClassOccurrence(
    int SlotId,
    DateOnly Date,
    TimeOnly Start,
    TimeOnly End,
    int ClassTypeId,
    int? CoachId,
    int Capacity,
    OccurrenceStatus Status,
    LocalizedText? Note);

public static class Schedule
{
    /// <summary>
    /// Expands weekly slots into dated occurrences for [from, from + days).
    /// Closed days cancel every class; a per-date exception cancels or changes one class.
    /// </summary>
    public static List<ClassOccurrence> Expand(
        DateOnly from,
        int days,
        IReadOnlyList<ClassSlot> slots,
        IEnumerable<ClassException> exceptions,
        IEnumerable<SpecialHours> specialHours)
    {
        var exceptionByKey = exceptions.ToDictionary(e => (e.ClassSlotId, e.Date));
        var closures = specialHours.Where(s => s.IsClosed).ToDictionary(s => s.Date, s => s.Note);
        var result = new List<ClassOccurrence>();

        for (var i = 0; i < days; i++)
        {
            var date = from.AddDays(i);
            foreach (var slot in slots)
            {
                if (slot.Day != date.DayOfWeek) continue;
                if (slot.ValidFrom is { } start && date < start) continue;
                if (slot.ValidUntil is { } end && date > end) continue;

                var startTime = slot.StartTime;
                var coachId = slot.CoachId;
                var status = OccurrenceStatus.Scheduled;
                LocalizedText? note = null;

                if (closures.TryGetValue(date, out var closureNote))
                {
                    status = OccurrenceStatus.Cancelled;
                    note = closureNote;
                }
                else if (exceptionByKey.TryGetValue((slot.Id, date), out var ex))
                {
                    note = ex.Note;
                    if (ex.Kind == ExceptionKind.Cancelled)
                    {
                        status = OccurrenceStatus.Cancelled;
                    }
                    else
                    {
                        status = OccurrenceStatus.Changed;
                        startTime = ex.NewStartTime ?? startTime;
                        coachId = ex.NewCoachId ?? coachId;
                    }
                }

                result.Add(new ClassOccurrence(
                    slot.Id, date, startTime, startTime.AddMinutes(slot.DurationMinutes),
                    slot.ClassTypeId, coachId, slot.Capacity, status, note));
            }
        }

        return result.OrderBy(o => o.Date).ThenBy(o => o.Start).ToList();
    }
}
