using CommunityToolkit.Mvvm.ComponentModel;
using SetSnatcher.Core.Models;

namespace SetSnatcher_App.ViewModels;

public partial class PendingPlaylistViewModel(MediaInputProbe probe, string sourceUrl) : ObservableObject
{
    public MediaInputProbe Probe { get; } = probe;
    public string SourceUrl { get; } = sourceUrl;
    public string Name => Probe.Summary.Title;
    public string Source => Probe.Summary.Source;
    public string Detail => $"{Source} · {Probe.Summary.ItemCount} canciones detectadas";

    [ObservableProperty]
    public partial bool IsSelected { get; set; } = true;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CanIdentify))]
    [NotifyPropertyChangedFor(nameof(ActionText))]
    public partial bool IsBusy { get; set; }

    public bool CanIdentify => !IsBusy;
    public string ActionText => IsBusy ? "Identificando y descargando…" : "Identificar y descargar";
}
