namespace CallCenterPlus.Models;

public class AgentResolutionTimeViewModel
{
    public int TotalResolved { get; set; }
    public double OverallAverageMinutes { get; set; }
    public List<AgentResolutionTime> ByAgent { get; set; } = new();

    // Minutes as "45 min", "3 h 20 min" or "2 d 5 h".
    public static string FormatDuration(double minutes)
    {
        var total = (int)Math.Round(minutes);
        if (total < 60)
        {
            return $"{total} min";
        }

        if (total < 1440)
        {
            var rest = total % 60;
            return rest == 0 ? $"{total / 60} h" : $"{total / 60} h {rest} min";
        }

        var hours = total % 1440 / 60;
        return hours == 0 ? $"{total / 1440} d" : $"{total / 1440} d {hours} h";
    }
}

public class AgentResolutionTime
{
    public string AgentName { get; set; } = string.Empty;
    public int ResolvedCount { get; set; }
    public int AverageMinutes { get; set; }
    public int MinMinutes { get; set; }
    public int MaxMinutes { get; set; }
}
