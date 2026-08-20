using CommunityToolkit.Mvvm.ComponentModel;
using SetSnatcher.Core.Models;

namespace SetSnatcher_App.ViewModels;

public partial class TrackRowViewModel : ObservableObject
{
    public TrackRowViewModel(TrackItem track)
    {
        Track = track;
        Title = DisplayTitle(track);
        Metadata = DisplayMetadata(track);
        Format = track.Format.DisplayName();
        State = StateLabel(track.State);
        Progress = track.Progress ?? 0;
    }

    public TrackItem Track { get; private set; }
    [ObservableProperty]
    public partial string Title { get; set; }

    [ObservableProperty]
    public partial string Metadata { get; set; }

    [ObservableProperty]
    public partial string Format { get; set; }

    [ObservableProperty]
    public partial string State { get; set; }

    [ObservableProperty]
    public partial double Progress { get; set; }

    [ObservableProperty]
    public partial string ProgressDetail { get; set; } = string.Empty;

    [ObservableProperty]
    public partial bool IsResolutionRetryable { get; set; }

    public void Apply(DownloadProgress progress)
    {
        if (progress.IdentifiedTrack is { } identifiedTrack)
        {
            UpdateTrack(identifiedTrack);
        }
        State = StateLabel(progress.State);
        if (progress.Percentage is { } percentage)
        {
            Progress = percentage;
        }
        ProgressDetail = string.Join(" · ", new[] { progress.Detail, progress.Speed, progress.Eta is null ? null : $"ETA {progress.Eta}" }.Where(value => !string.IsNullOrWhiteSpace(value)));
    }

    public void SetFormat(AudioFormat format)
    {
        Track = Track with { Format = format };
        Format = format.DisplayName();
    }

    public void UpdateTrack(TrackItem track)
    {
        Track = track;
        Title = DisplayTitle(track);
        Metadata = DisplayMetadata(track);
        Format = track.Format.DisplayName();
        State = StateLabel(track.State);
        ProgressDetail = track.StatusDetail ?? string.Empty;
        IsResolutionRetryable = false;
    }

    public void ApplyResolution(SoundCloudTrackResolution resolution)
    {
        UpdateTrack(resolution.Track);
        IsResolutionRetryable = resolution.IsRetryable;
    }

    private static string DisplayTitle(TrackItem track) =>
        string.IsNullOrWhiteSpace(track.Artist) ? track.Title : $"{track.Artist} — {track.Title}";

    private static string DisplayMetadata(TrackItem track) =>
        $"{track.Source} · {(track.Duration is null ? "—" : $"{(int)track.Duration.Value.TotalMinutes}:{track.Duration.Value.Seconds:00}")}";

    private static string StateLabel(TrackState state) => state switch
    {
        TrackState.Queued => "En cola",
        TrackState.Resolving => "Analizando",
        TrackState.Downloading => "Descargando",
        TrackState.Converting => "Convirtiendo",
        TrackState.Completed => "Completado",
        TrackState.Warning => "Con avisos",
        TrackState.Failed => "Error",
        TrackState.Cancelled => "Cancelada",
        _ => state.ToString()
    };
}
