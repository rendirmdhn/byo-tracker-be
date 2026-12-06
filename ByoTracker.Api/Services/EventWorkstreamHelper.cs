using ByoTracker.Api.Entities;

namespace ByoTracker.Api.Services;

public static class EventWorkstreamHelper
{
    public static readonly string[] DefaultWorkstreams =
    [
        "Concept & Program",
        "Participants & Partners",
        "Finance & Budget",
        "Travel & Logistics",
        "Creative & Publication",
        "Documentation",
        "Event Operations",
        "Reporting & Evaluation",
    ];

    public static string ComputeActiveWorkstreams(ICollection<EventTask> tasks)
    {
        var active = new List<string>();
        foreach (var ws in DefaultWorkstreams)
        {
            var wsTasks = tasks.Where(t => t.Workstream == ws).ToList();
            if (wsTasks.Count == 0)
                continue;

            if (wsTasks.All(t => t.Status == "Completed"))
                continue;

            var isInProgress = wsTasks.Any(t =>
                t.Status == "Completed" ||
                t.Status == "In Progress" ||
                t.Status == "In Review");

            if (isInProgress)
                active.Add(ws);
        }

        return active.Count > 0 ? string.Join(", ", active) : "Not Started";
    }
}
