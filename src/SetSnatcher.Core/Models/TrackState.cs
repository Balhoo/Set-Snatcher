namespace SetSnatcher.Core.Models;

public enum TrackState
{
    Queued,
    Resolving,
    Downloading,
    Converting,
    Completed,
    Warning,
    Failed,
    Cancelled
}

public enum SessionState
{
    Empty,
    Analyzing,
    Ready,
    Running,
    Pausing,
    Paused,
    Completed,
    Failed,
    Cancelled
}
