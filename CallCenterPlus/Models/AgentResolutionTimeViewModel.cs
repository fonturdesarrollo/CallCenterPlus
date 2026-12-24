namespace CallCenterPlus.Models;

public class AgentResolutionTimeViewModel
{
    public int TotalResolved { get; set; }
    public double OverallAverageMinutes { get; set; }
    public List<AgentResolutionTime> ByAgent { get; set; } = new();

    // Working minutes as "45 min" or "12 h 20 min". No days: a working day
    // is shorter than 24 hours, so "1 d" would be ambiguous.
    public static string FormatDuration(double minutes)
    {
        var total = (int)Math.Round(minutes);
        if (total < 60)
        {
            return $"{total} min";
        }

        var rest = total % 60;
        return rest == 0 ? $"{total / 60} h" : $"{total / 60} h {rest} min";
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
