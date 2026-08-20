using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;

namespace SetSnatcher_App.ViewModels;

public partial class PlaylistGroupViewModel(string name, string source, string sourceUrl) : ObservableObject
{
    public string Name { get; } = name;
    public string Source { get; } = source;
    public string SourceUrl { get; } = sourceUrl;
    public ObservableCollection<TrackRowViewModel> Tracks { get; } = [];

    [ObservableProperty]
    public partial string Status { get; set; } = "Esperando identificación";

    [ObservableProperty]
    public partial bool HasRetryableTracks { get; set; }

    [ObservableProperty]
    public partial bool IsBusy { get; set; }
}
