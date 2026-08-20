using CommunityToolkit.Mvvm.ComponentModel;
using SetSnatcher.Core.Models;

namespace SetSnatcher_App.ViewModels;

public partial class CsvRowViewModel : ObservableObject
{
    public CsvRowViewModel(CsvImportRow row)
    {
        Row = row;
        Artist = row.Artist ?? "—";
        Title = row.Title ?? "—";
        Reference = row.IsExportify ? "Spotify" : row.Url ?? "Se buscará";
        Status = row.StatusMessage;
    }

    public CsvImportRow Row { get; }
    public string Artist { get; }
    public string Title { get; }
    public string Reference { get; }
    public string Url => Reference;

    [ObservableProperty]
    public partial string Status { get; set; }
}
