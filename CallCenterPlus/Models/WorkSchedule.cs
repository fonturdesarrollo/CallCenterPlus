namespace CallCenterPlus.Models;

// Working hours used by the resolution-time report. Edited in
// Ajustes > Horario laboral and stored in the WorkSchedule table.
public class WorkSchedule
{
    // Week order used in the settings form and in Describe().
    public static readonly DayOfWeek[] WeekOrder =
    {
        DayOfWeek.Monday, DayOfWeek.Tuesday, DayOfWeek.Wednesday, DayOfWeek.Thursday,
        DayOfWeek.Friday, DayOfWeek.Saturday, DayOfWeek.Sunday,
    };

    public TimeSpan StartTime { get; set; }
    public TimeSpan EndTime { get; set; }
    public List<DayOfWeek> WorkingDays { get; set; } = new();

    // Used until the WorkSchedule table exists and when it can't be read.
    public static WorkSchedule Default => new()
    {
        StartTime = TimeSpan.FromHours(8),
        EndTime = TimeSpan.FromHours(17),
        WorkingDays = new() { DayOfWeek.Monday, DayOfWeek.Tuesday, DayOfWeek.Wednesday, DayOfWeek.Thursday, DayOfWeek.Friday },
    };

    public bool IsWorkingDay(DayOfWeek day) => WorkingDays.Contains(day);

    public static string DayName(DayOfWeek day) => day switch
    {
        DayOfWeek.Monday => "lunes",
        DayOfWeek.Tuesday => "martes",
        DayOfWeek.Wednesday => "miércoles",
        DayOfWeek.Thursday => "jueves",
        DayOfWeek.Friday => "viernes",
        DayOfWeek.Saturday => "sábado",
        _ => "domingo",
    };

    // "lunes a viernes, 8:00 a 17:00" or "lunes, miércoles y viernes, 8:00 a 12:30".
    public string Describe()
    {
        var indexes = WeekOrder.Select((day, i) => (day, i)).Where(x => IsWorkingDay(x.day)).Select(x => x.i).ToList();
        string days;
        if (indexes.Count == 0)
        {
            days = "ningún día";
        }
        else if (indexes.Count == 1)
        {
            days = DayName(WeekOrder[indexes[0]]);
        }
        else if (indexes.Count > 2 && indexes[^1] - indexes[0] == indexes.Count - 1)
        {
            days = $"{DayName(WeekOrder[indexes[0]])} a {DayName(WeekOrder[indexes[^1]])}";
        }
        else
        {
            var names = indexes.Select(i => DayName(WeekOrder[i])).ToList();
            days = string.Join(", ", names.Take(names.Count - 1)) + " y " + names[^1];
        }

        return $"{days}, {StartTime:h\\:mm} a {EndTime:h\\:mm}";
    }
}
