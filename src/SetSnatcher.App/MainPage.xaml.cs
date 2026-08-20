using System.Collections.ObjectModel;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Windows.ApplicationModel.DataTransfer;
using Windows.Storage;
using Windows.Storage.Pickers;
using Windows.System;
using SetSnatcher.Core.Models;
using SetSnatcher.Core.Services;
using SetSnatcher.Infrastructure.Csv;
using SetSnatcher.Infrastructure.Media;
using SetSnatcher.Infrastructure.Persistence;
using SetSnatcher.Infrastructure.Security;
using SetSnatcher.Infrastructure.Tools;
using SetSnatcher.Infrastructure.Updates;
using SetSnatcher_App.ViewModels;

namespace SetSnatcher_App;

public sealed partial class MainPage : Page
{
    private readonly ToolLocator _toolLocator = new();
    private readonly MediaRequestCoordinator _requestCoordinator = new();
    private readonly YtDlpMediaAnalyzer _analyzer;
    private readonly YtDlpMediaDownloader _downloader;
    private readonly CsvImportParser _csvParser = new();
    private readonly ToolUpdateChecker _updateChecker;
    private readonly CookieTextStore _cookieTextStore = new(Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "SetSnatcher",
        "auth"));
    private readonly JsonSettingsStore _settingsStore = new(Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "SetSnatcher",
        "settings.v1.json"));
    private readonly SessionLogWriter _sessionLogWriter = new(Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "SetSnatcher",
        "logs"));
    private readonly SemaphoreSlim _downloadGate = new(
        AppSettings.DownloadConcurrency,
        AppSettings.DownloadConcurrency);
    private readonly SemaphoreSlim _trackPipelineGate = new(1, 1);
    private readonly SemaphoreSlim _settingsSaveGate = new(1, 1);
    private CancellationTokenSource? _analysisCancellation;
    private CancellationTokenSource? _operationCancellation;
    private SemaphoreSlim? _automaticDownloadGate;
    private DateTimeOffset _automaticSessionStartedAt;
    private int _activeAutomaticPlaylists;
    private bool _pauseRequested;
    private bool _settingsLoaded;
    private bool _applyingSettings;
    private AppSettings _settings = new();
    private CsvImportResult? _csvImport;
    private string? _selectedCookiesPath;
    private string? _sessionFolderName;

    public ObservableCollection<TrackRowViewModel> Tracks { get; } = [];
    public ObservableCollection<TrackRowViewModel> LooseTracks { get; } = [];
    public ObservableCollection<PlaylistGroupViewModel> PlaylistGroups { get; } = [];
    public ObservableCollection<PendingPlaylistViewModel> PendingPlaylists { get; } = [];
    public ObservableCollection<CsvRowViewModel> CsvRows { get; } = [];

    public MainPage()
    {
        _analyzer = new YtDlpMediaAnalyzer(_toolLocator, _requestCoordinator);
        _downloader = new YtDlpMediaDownloader(_toolLocator, _requestCoordinator);
        _updateChecker = new ToolUpdateChecker(_toolLocator);
        InitializeComponent();
        Loaded += MainPage_Loaded;
    }

    private async void MainPage_Loaded(object sender, RoutedEventArgs e)
    {
        Loaded -= MainPage_Loaded;
        try
        {
            _settings = await _settingsStore.LoadAsync();
        }
        catch
        {
            _settings = new AppSettings();
        }
        ApplySettingsToControls();
        _settingsLoaded = true;
        await RefreshCookiesStatusAsync();
        await RefreshToolStatusAsync();
    }

    private void ShellNavigation_SelectionChanged(NavigationView sender, NavigationViewSelectionChangedEventArgs args)
    {
        if (args.SelectedItemContainer?.Tag is string tag)
        {
            ShowView(tag);
        }
    }

    private void ShowView(string tag)
    {
        QueueView.Visibility = tag == "queue" ? Visibility.Visible : Visibility.Collapsed;
        CsvView.Visibility = tag == "csv" ? Visibility.Visible : Visibility.Collapsed;
        HistoryView.Visibility = tag == "history" ? Visibility.Visible : Visibility.Collapsed;
        SettingsView.Visibility = tag == "settings" ? Visibility.Visible : Visibility.Collapsed;
        HelpView.Visibility = tag == "help" ? Visibility.Visible : Visibility.Collapsed;
    }

    private void SetQueueState(UIElement state)
    {
        QueueEmptyState.Visibility = ReferenceEquals(state, QueueEmptyState) ? Visibility.Visible : Visibility.Collapsed;
        QueuePreparedState.Visibility = ReferenceEquals(state, QueuePreparedState) ? Visibility.Visible : Visibility.Collapsed;
        QueueRunningState.Visibility = ReferenceEquals(state, QueueRunningState) ? Visibility.Visible : Visibility.Collapsed;
        var hasActions = !ReferenceEquals(state, QueueEmptyState);
        QueueActionBar.Visibility = hasActions ? Visibility.Visible : Visibility.Collapsed;
        PreparedActions.Visibility = ReferenceEquals(state, QueuePreparedState) ? Visibility.Visible : Visibility.Collapsed;
        RunningActions.Visibility = ReferenceEquals(state, QueueRunningState) ? Visibility.Visible : Visibility.Collapsed;
    }

    private async void Analyze_Click(object sender, RoutedEventArgs e)
    {
        if (string.IsNullOrWhiteSpace(SourceInput.Text))
        {
            SourceInput.Focus(FocusState.Programmatic);
            return;
        }

        _analysisCancellation?.Cancel();
        _analysisCancellation = new CancellationTokenSource();
        AnalyzeButton.IsEnabled = false;
        AnalyzeButton.Content = "Agregando…";

        try
        {
            var rawInput = SourceInput.Text.Trim();
            var sourceUri = Uri.TryCreate(rawInput, UriKind.Absolute, out var parsedUri) ? parsedUri : null;
            var isSoundCloud = SoundCloudUrlNormalizer.IsSoundCloudUri(sourceUri);
            if (isSoundCloud && string.IsNullOrWhiteSpace(_settings.CookiesPath))
            {
                await ShowErrorAsync(
                    "SoundCloud necesita tus cookies",
                    "Configura o pega un archivo cookies.txt en Configuración. Se usará tanto para identificar la playlist como para descargar cada canción.");
                return;
            }

            var normalizedInput = await SoundCloudUrlNormalizer.NormalizeAsync(
                rawInput,
                _analysisCancellation.Token);
            sourceUri = Uri.TryCreate(normalizedInput, UriKind.Absolute, out parsedUri) ? parsedUri : null;

            if (sourceUri is not null)
            {
                var summary = await _analyzer.ProbeAsync(
                    normalizedInput,
                    SelectedSessionFormat(),
                    _settings.CookiesPath,
                    _analysisCancellation.Token);
                if (summary.Summary.IsCollection)
                {
                    if (PlaylistGroups.Any(group => string.Equals(group.SourceUrl, normalizedInput, StringComparison.OrdinalIgnoreCase))
                        || PendingPlaylists.Any(item => string.Equals(item.SourceUrl, normalizedInput, StringComparison.OrdinalIgnoreCase)))
                    {
                        await ShowInformationAsync("Playlist ya agregada", "Esta playlist ya forma parte de la sesión actual.");
                        return;
                    }
                    var pending = ShowCollectionSummary(summary, normalizedInput);
                    _ = PreparePendingPlaylistAsync(pending);
                    return;
                }
            }

            await IdentifyTracksAsync(normalizedInput, _analysisCancellation.Token);
        }
        catch (OperationCanceledException)
        {
            // A newer analysis superseded this one.
        }
        catch (Exception exception)
        {
            await ShowErrorAsync("No se pudo analizar el enlace", exception.Message);
        }
        finally
        {
            AnalyzeButton.IsEnabled = true;
            AnalyzeButton.Content = "Agregar";
        }
    }

    private PendingPlaylistViewModel ShowCollectionSummary(MediaInputProbe probe, string url)
    {
        var pending = new PendingPlaylistViewModel(probe, url);
        PendingPlaylists.Add(pending);
        PendingPlaylistsSection.Visibility = Visibility.Visible;
        DemoTrackList.Visibility = Visibility.Collapsed;
        QueuePlaceholderTitle.Text = $"{PendingPlaylists.Count} playlist{(PendingPlaylists.Count == 1 ? string.Empty : "s")} pendiente{(PendingPlaylists.Count == 1 ? string.Empty : "s")}";
        QueuePlaceholderDetail.Text = "Selecciona cuáles identificar o agrega todas a la cola de descarga.";
        SourceRoutingText.Text = probe.Summary.Source;
        QueueFooterStatusText.Text = $"{PendingPlaylists.Count} playlist{(PendingPlaylists.Count == 1 ? string.Empty : "s")} pendiente{(PendingPlaylists.Count == 1 ? string.Empty : "s")}";
        SourceInput.Text = string.Empty;
        SourceInput.Focus(FocusState.Programmatic);
        return pending;
    }

    private async void IdentifyPendingPlaylist_Click(object sender, RoutedEventArgs e)
    {
        if ((sender as FrameworkElement)?.DataContext is PendingPlaylistViewModel pending)
        {
            await PreparePendingPlaylistAsync(pending);
        }
    }

    private async void IdentifySelectedPlaylists_Click(object sender, RoutedEventArgs e)
    {
        var selected = PendingPlaylists.Where(item => item.IsSelected).ToArray();
        if (selected.Length == 0)
        {
            await ShowInformationAsync("Ninguna playlist seleccionada", "Selecciona al menos una playlist para identificar sus canciones.");
            return;
        }
        foreach (var pending in selected)
        {
            await PreparePendingPlaylistAsync(pending);
        }
    }

    private async void PrepareAllPlaylists_Click(object sender, RoutedEventArgs e)
    {
        foreach (var pending in PendingPlaylists.ToArray())
        {
            await PreparePendingPlaylistAsync(pending);
        }
    }

    private void RemovePendingPlaylist_Click(object sender, RoutedEventArgs e)
    {
        if ((sender as FrameworkElement)?.DataContext is not PendingPlaylistViewModel pending || pending.IsBusy)
        {
            return;
        }
        PendingPlaylists.Remove(pending);
        RefreshPendingPlaylistVisibility();
    }

    private async Task PreparePendingPlaylistAsync(PendingPlaylistViewModel pending)
    {
        if (pending.IsBusy || !PendingPlaylists.Contains(pending))
        {
            return;
        }

        pending.IsBusy = true;
        var cancellationToken = BeginAutomaticPlaylistDownload();

        try
        {
            var tracks = pending.Probe.FlatItems
                .Select(track => track with { Format = SelectedSessionFormat() })
                .ToArray();
            if (tracks.Length == 0)
            {
                await ShowErrorAsync("No se encontraron canciones", "SoundCloud devolvió la playlist, pero no proporcionó URLs de pistas disponibles.");
                return;
            }

            var group = new PlaylistGroupViewModel(pending.Name, pending.Source, pending.SourceUrl);
            PlaylistGroups.Add(group);
            AddTracksToPlaylistGroup(group, tracks);
            PendingPlaylists.Remove(pending);
            RefreshPendingPlaylistVisibility();
            PlaylistGroupsList.Visibility = Visibility.Visible;
            _sessionFolderName = PlaylistGroups.Count == 1
                ? WindowsNameSanitizer.Sanitize(group.Name, "Playlist SoundCloud")
                : $"Set {DateTime.Now:yyyy-MM-dd HHmm}";
            DemoTrackList.Visibility = Visibility.Collapsed;
            AnalyzedTrackList.Visibility = LooseTracks.Count > 0 ? Visibility.Visible : Visibility.Collapsed;

            var unresolved = group.Tracks
                .Select(row => row.Track)
                .Where(YtDlpMediaAnalyzer.IsUnresolvedSoundCloudReference)
                .ToArray();
            var alreadyIdentified = group.Tracks.Count - unresolved.Length;
            QueueFooterStatusText.Text = unresolved.Length == 0
                ? $"Playlist: {group.Name} · iniciando {tracks.Length} descargas"
                : $"Identificando y descargando {alreadyIdentified} de {tracks.Length} canciones…";
            group.Status = unresolved.Length == 0
                ? $"Descargando {tracks.Length} canciones"
                : $"Identificando {alreadyIdentified} de {tracks.Length}";

            await ProcessPlaylistRowsSequentiallyAsync(
                group,
                group.Tracks.ToArray(),
                alreadyProcessed: 0,
                cancellationToken);
        }
        catch (OperationCanceledException)
        {
            QueueFooterStatusText.Text = "Identificación y descargas canceladas";
        }
        catch (Exception exception)
        {
            await ShowErrorAsync("No se pudieron identificar las canciones", exception.Message);
        }
        finally
        {
            pending.IsBusy = false;
            await EndAutomaticPlaylistDownloadAsync();
        }
    }

    private CancellationToken BeginAutomaticPlaylistDownload()
    {
        if (_activeAutomaticPlaylists == 0)
        {
            _operationCancellation?.Dispose();
            _operationCancellation = new CancellationTokenSource();
            _automaticDownloadGate?.Dispose();
            _automaticDownloadGate = new SemaphoreSlim(
                AppSettings.DownloadConcurrency,
                AppSettings.DownloadConcurrency);
            _automaticSessionStartedAt = DateTimeOffset.Now;
            _pauseRequested = false;
            PauseButton.Content = "Pausar";
        }

        _activeAutomaticPlaylists++;
        QueueActionBar.Visibility = Visibility.Visible;
        PreparedActions.Visibility = Visibility.Collapsed;
        RunningActions.Visibility = Visibility.Visible;
        StartDownloadsButton.IsEnabled = false;
        QueueFooterStatusText.Text = "Identificando y descargando automáticamente…";
        return _operationCancellation!.Token;
    }

    private async Task EndAutomaticPlaylistDownloadAsync()
    {
        _activeAutomaticPlaylists = Math.Max(0, _activeAutomaticPlaylists - 1);
        if (_activeAutomaticPlaylists > 0)
        {
            return;
        }

        var wasCancelled = _operationCancellation?.IsCancellationRequested == true;
        await WriteSessionLogAsync(
            _automaticSessionStartedAt,
            wasCancelled ? SessionState.Cancelled : SessionState.Completed);

        RunningActions.Visibility = Visibility.Collapsed;
        PreparedActions.Visibility = Visibility.Visible;
        var pending = Tracks.Count(IsPendingDownload);
        StartDownloadsButton.Content = pending > 0
            ? $"Iniciar {pending} descarga{(pending == 1 ? string.Empty : "s")}"
            : "Descargas al día";
        StartDownloadsButton.IsEnabled = pending > 0;
        var completed = Tracks.Count(row => row.State is "Completado" or "Con avisos");
        QueueFooterStatusText.Text = wasCancelled
            ? "Proceso automático cancelado"
            : $"{completed} de {Tracks.Count} canciones procesadas";

        _automaticDownloadGate?.Dispose();
        _automaticDownloadGate = null;
        _operationCancellation?.Dispose();
        _operationCancellation = null;
    }

    private async Task DownloadTrackAutomaticallyAsync(
        TrackRowViewModel row,
        CancellationToken cancellationToken)
    {
        var gate = _automaticDownloadGate
            ?? throw new InvalidOperationException("La sesión automática no está disponible.");
        await gate.WaitAsync(cancellationToken);
        try
        {
            while (_pauseRequested)
            {
                await Task.Delay(150, cancellationToken);
            }

            var destination = AutomaticTrackDestination(row.Track);
            var progress = new Progress<DownloadProgress>(row.Apply);
            var request = new DownloadRequest(
                row.Track,
                destination,
                _settings.CookiesPath,
                SessionMetadataToggle.IsOn,
                _settings.KeepOriginal,
                SessionMetadataToggle.IsOn && _settings.EmbedArtwork,
                _settings.NormalizeVolume);
            await DownloadWithSourcePolicyAsync(row, request, progress, cancellationToken);
        }
        catch (OperationCanceledException)
        {
            row.Apply(new(TrackState.Cancelled, null, Detail: "Cancelada"));
            throw;
        }
        catch (Exception exception)
        {
            row.Apply(new(TrackState.Failed, null, Detail: exception.Message));
        }
        finally
        {
            gate.Release();
            var processed = Tracks.Count(track =>
                track.State is "Completado" or "Con avisos" or "Error" or "Cancelada");
            QueueFooterStatusText.Text = $"Identificando y descargando · {processed} de {Tracks.Count} procesadas";
        }
    }

    private string AutomaticTrackDestination(TrackItem track)
    {
        var baseDestination = string.IsNullOrWhiteSpace(_settings.DestinationFolder)
            ? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyMusic), "Set Snatcher")
            : _settings.DestinationFolder;
        if (!_settings.CreateSessionFolder)
        {
            return baseDestination;
        }

        var folderName = WindowsNameSanitizer.Sanitize(
            track.CollectionName ?? _sessionFolderName ?? $"Sesión {DateTime.Now:yyyy-MM-dd HHmm}",
            "Playlist");
        return Path.Combine(baseDestination, folderName);
    }

    private async void RetryPlaylistIdentification_Click(object sender, RoutedEventArgs e)
    {
        if ((sender as FrameworkElement)?.Tag is not PlaylistGroupViewModel group || group.IsBusy)
        {
            return;
        }

        var retryable = group.Tracks
            .Where(row => row.IsResolutionRetryable)
            .Select(row => row.Track)
            .ToArray();
        if (retryable.Length == 0)
        {
            return;
        }

        var cancellationToken = BeginAutomaticPlaylistDownload();

        try
        {
            var identified = group.Tracks.Count - retryable.Length;
            var retryRows = group.Tracks.Where(row => row.IsResolutionRetryable).ToArray();
            await ProcessPlaylistRowsSequentiallyAsync(group, retryRows, identified, cancellationToken);
        }
        catch (OperationCanceledException)
        {
            QueueFooterStatusText.Text = "Identificación cancelada";
        }
        catch (Exception exception)
        {
            await ShowErrorAsync("No se pudieron reintentar las canciones", exception.Message);
        }
        finally
        {
            await EndAutomaticPlaylistDownloadAsync();
        }
    }

    private async Task ProcessPlaylistRowsSequentiallyAsync(
        PlaylistGroupViewModel group,
        IReadOnlyList<TrackRowViewModel> rows,
        int alreadyProcessed,
        CancellationToken cancellationToken)
    {
        group.IsBusy = true;
        group.HasRetryableTracks = false;
        var total = alreadyProcessed + rows.Count;
        var processed = alreadyProcessed;

        try
        {
            foreach (var originalRow in rows)
            {
                await _trackPipelineGate.WaitAsync(cancellationToken);
                try
                {
                    while (_pauseRequested)
                    {
                        await Task.Delay(150, cancellationToken);
                    }

                    var row = originalRow;
                    var position = processed + 1;
                    SoundCloudTrackResolution? resolution = null;
                    if (row.Track.StatusDetail?.Contains("DRM", StringComparison.OrdinalIgnoreCase) == true)
                    {
                        var drm = new SoundCloudTrackResolution(
                            row.Track,
                            SoundCloudResolutionStatus.DrmProtected,
                            row.Track.StatusDetail);
                        group.Status = $"Buscando alternativa {position} de {total}";
                        QueueFooterStatusText.Text = $"{group.Name} · buscando alternativa para la canción {position}…";
                        resolution = await FindYouTubeMusicAlternativeAsync(drm, cancellationToken);

                        row = ApplyResolutionToPlaylistRow(group, row, resolution);
                        if (resolution.Status != SoundCloudResolutionStatus.Resolved)
                        {
                            processed++;
                            continue;
                        }
                    }

                    if (row.State != "Completado")
                    {
                        group.Status = $"Identificando y descargando {position} de {total}";
                        QueueFooterStatusText.Text = $"{group.Name} · identificando y descargando canción {position} de {total}…";
                        await DownloadTrackAutomaticallyAsync(row, cancellationToken);
                    }

                    processed++;
                }
                finally
                {
                    _trackPipelineGate.Release();
                }
            }

            UpdatePlaylistResolutionSummary(group);
        }
        finally
        {
            group.IsBusy = false;
        }
    }

    private TrackRowViewModel ApplyResolutionToPlaylistRow(
        PlaylistGroupViewModel group,
        TrackRowViewModel row,
        SoundCloudTrackResolution resolution)
    {
        row.ApplyResolution(resolution);
        if (resolution.Status != SoundCloudResolutionStatus.Resolved)
        {
            Tracks.Remove(row);
            return row;
        }

        var duplicate = Tracks.FirstOrDefault(other =>
            !ReferenceEquals(other, row)
            && ((!string.IsNullOrWhiteSpace(row.Track.WebUrl)
                    && string.Equals(other.Track.WebUrl?.TrimEnd('/'), row.Track.WebUrl.TrimEnd('/'), StringComparison.OrdinalIgnoreCase))
                || string.Equals(other.Track.Id, row.Track.Id, StringComparison.OrdinalIgnoreCase)));
        if (duplicate is not null)
        {
            var groupIndex = group.Tracks.IndexOf(row);
            group.Tracks[groupIndex] = duplicate;
            Tracks.Remove(row);
            row = duplicate;
        }
        if (!Tracks.Contains(row))
        {
            Tracks.Add(row);
        }
        return row;
    }

    private async Task<SoundCloudTrackResolution> FindYouTubeMusicAlternativeAsync(
        SoundCloudTrackResolution drmResult,
        CancellationToken cancellationToken)
    {
        var sourceTrack = drmResult.Track;
        if (string.IsNullOrWhiteSpace(sourceTrack.Title)
            || sourceTrack.Title.Equals("Pendiente de identificar", StringComparison.OrdinalIgnoreCase))
        {
            const string missingMetadata = "Protegida con DRM; no se recuperaron datos suficientes para buscar una alternativa segura.";
            return drmResult with
            {
                Track = sourceTrack with { State = TrackState.Warning, StatusDetail = missingMetadata },
                Detail = missingMetadata
            };
        }

        var source = new CsvImportRow(
            0,
            sourceTrack.Artist,
            sourceTrack.Title,
            sourceTrack.WebUrl,
            true,
            "SoundCloud DRM",
            Duration: sourceTrack.Duration,
            IsExportify: true);
        try
        {
            var candidates = new List<TrackItem>();
            Exception? searchError = null;
            var queries = new[]
            {
                $"ytsearch8:{ExportifyTrackMatcher.BuildQuery(source)}",
                $"ytsearch10:{sourceTrack.Title}"
            }.Distinct(StringComparer.OrdinalIgnoreCase);
            foreach (var query in queries)
            {
                try
                {
                    var found = await _analyzer.AnalyzeAsync(
                        query,
                        sourceTrack.Format,
                        null,
                        "YouTube Music",
                        cancellationToken);
                    foreach (var candidate in found.Where(candidate =>
                        candidates.All(existing => !string.Equals(existing.Id, candidate.Id, StringComparison.OrdinalIgnoreCase))))
                    {
                        candidates.Add(candidate);
                    }
                    var currentMatch = ExportifyTrackMatcher.FindBestSoundCloudFallback(sourceTrack, candidates);
                    if (currentMatch is { RequiresReview: false })
                    {
                        break;
                    }
                }
                catch (OperationCanceledException)
                {
                    throw;
                }
                catch (Exception exception)
                {
                    searchError = exception;
                }
            }

            var match = ExportifyTrackMatcher.FindBestSoundCloudFallback(sourceTrack, candidates);
            if (match is null && searchError is not null)
            {
                throw searchError;
            }
            if (match is null || match.RequiresReview)
            {
                var confidence = match is null ? string.Empty : $" ({match.Confidence:P0} de confianza)";
                var detail = $"Protegida con DRM; no se encontró una alternativa segura en YouTube Music{confidence}.";
                return drmResult with
                {
                    Track = sourceTrack with { State = TrackState.Warning, StatusDetail = detail },
                    Detail = detail
                };
            }

            var replacementDetail = $"Alternativa de YouTube Music · coincidencia {match.Confidence:P0}";
            var replacement = match.Track with
            {
                Source = "YouTube Music",
                Format = sourceTrack.Format,
                State = TrackState.Queued,
                StatusDetail = replacementDetail,
                CollectionName = sourceTrack.CollectionName
            };
            return new(replacement, SoundCloudResolutionStatus.Resolved, replacementDetail);
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch
        {
            const string detail = "Protegida con DRM; la búsqueda en YouTube Music falló y puede intentarse de nuevo.";
            return new(
                sourceTrack with { State = TrackState.Warning, StatusDetail = detail },
                SoundCloudResolutionStatus.Failed,
                detail);
        }
    }

    private void UpdatePlaylistResolutionSummary(PlaylistGroupViewModel group)
    {
        var ready = group.Tracks.Count(row => Tracks.Contains(row));
        var protectedCount = group.Tracks.Count(row =>
            row.Track.StatusDetail?.Contains("DRM", StringComparison.OrdinalIgnoreCase) == true);
        var regionalCount = group.Tracks.Count(row =>
            row.Track.StatusDetail?.Contains("región", StringComparison.OrdinalIgnoreCase) == true);
        var retryableCount = group.Tracks.Count(row => row.IsResolutionRetryable);

        group.HasRetryableTracks = retryableCount > 0;
        var details = new List<string> { $"{ready} listas" };
        if (protectedCount > 0)
        {
            details.Add($"{protectedCount} protegidas");
        }
        if (regionalCount > 0)
        {
            details.Add($"{regionalCount} restringidas");
        }
        if (retryableCount > 0)
        {
            details.Add($"{retryableCount} pendientes");
        }

        group.Status = string.Join(" · ", details);
        QueueFooterStatusText.Text = $"Playlist: {group.Name} · {string.Join(" · ", details)}";
    }

    private void RefreshPendingPlaylistVisibility()
    {
        PendingPlaylistsSection.Visibility = PendingPlaylists.Count > 0 ? Visibility.Visible : Visibility.Collapsed;
        if (PendingPlaylists.Count == 0)
        {
            DemoTrackList.Visibility = PlaylistGroups.Count == 0 && LooseTracks.Count == 0
                ? Visibility.Visible
                : Visibility.Collapsed;
            QueueFooterStatusText.Text = PlaylistGroups.Count > 0
                ? $"{PlaylistGroups.Count} playlist{(PlaylistGroups.Count == 1 ? string.Empty : "s")} · {Tracks.Count} canciones listas"
                : string.Empty;
        }
    }

    private async Task IdentifyTracksAsync(string input, CancellationToken cancellationToken)
    {
        var results = await _analyzer.AnalyzeAsync(
            input,
            SelectedSessionFormat(),
            _settings.CookiesPath,
            "YouTube",
            cancellationToken);
        var collectionName = results.Select(track => track.CollectionName).FirstOrDefault(name => !string.IsNullOrWhiteSpace(name));
        _sessionFolderName = string.IsNullOrWhiteSpace(collectionName)
            ? null
            : WindowsNameSanitizer.Sanitize(collectionName, "Playlist SoundCloud");
        AddUniqueTracks(results);
        SourceRoutingText.Text = results.Select(track => track.Source).Distinct(StringComparer.OrdinalIgnoreCase).ToArray() switch
        {
            [var source] => source,
            _ => "Origen mixto"
        };
        DemoTrackList.Visibility = Visibility.Collapsed;
        AnalyzedTrackList.Visibility = LooseTracks.Count > 0 ? Visibility.Visible : Visibility.Collapsed;
        StartDownloadsButton.Content = $"Iniciar {Tracks.Count} descarga{(Tracks.Count == 1 ? string.Empty : "s")}";
        StartDownloadsButton.IsEnabled = Tracks.Count > 0;
        QueueFooterStatusText.Text = results.FirstOrDefault()?.CollectionName is { Length: > 0 } playlistName
            ? $"Playlist: {playlistName} · {Tracks.Count} canciones identificadas"
            : $"{Tracks.Count} pista{(Tracks.Count == 1 ? string.Empty : "s")} preparada{(Tracks.Count == 1 ? string.Empty : "s")}";
        SourceInput.Text = string.Empty;
        SourceInput.Focus(FocusState.Programmatic);
    }

    private void ShowPrepared_Click(object sender, RoutedEventArgs e)
    {
        SetQueueState(QueuePreparedState);
        SourceInput.Focus(FocusState.Programmatic);
    }

    private async void StartDownloads_Click(object sender, RoutedEventArgs e)
    {
        var downloadableTracks = Tracks.Where(IsPendingDownload).ToArray();
        if (downloadableTracks.Length == 0)
        {
            await ShowInformationAsync("No hay descargas pendientes", "Las canciones procesadas no se volverán a descargar.");
            return;
        }

        var baseDestination = string.IsNullOrWhiteSpace(_settings.DestinationFolder)
            ? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyMusic), "Set Snatcher")
            : _settings.DestinationFolder;
        var destination = _settings.CreateSessionFolder
            ? Path.Combine(baseDestination, _sessionFolderName ?? $"Sesión {DateTime.Now:yyyy-MM-dd HHmm}")
            : baseDestination;
        QueueFooterStatusText.Text = destination;
        _operationCancellation = new CancellationTokenSource();
        _pauseRequested = false;
        var startedAt = DateTimeOffset.Now;
        RunningTitleText.Text = $"Descargando 0 de {downloadableTracks.Length}";
        SetQueueState(QueueRunningState);
        StartDownloadsButton.IsEnabled = false;

        try
        {
            var pending = new Queue<TrackRowViewModel>(downloadableTracks);
            var queueLock = new object();
            var workers = Enumerable.Range(0, AppSettings.DownloadConcurrency)
                .Select(_ => RunDownloadWorkerAsync(pending, queueLock, destination, _operationCancellation.Token));
            await Task.WhenAll(workers);

            await WriteSessionLogAsync(startedAt, SessionState.Completed);

            await ShowInformationAsync("Sesión terminada", $"Los archivos se guardaron en {destination}");
        }
        catch (OperationCanceledException)
        {
            await WriteSessionLogAsync(startedAt, SessionState.Cancelled);
            await ShowInformationAsync("Descargas canceladas", "Los archivos completados se conservaron.");
        }
        finally
        {
            var remaining = Tracks.Count(IsPendingDownload);
            StartDownloadsButton.Content = remaining > 0
                ? $"Iniciar {remaining} descarga{(remaining == 1 ? string.Empty : "s")}"
                : "Descargas al día";
            StartDownloadsButton.IsEnabled = remaining > 0;
            SetQueueState(QueuePreparedState);
        }
    }

    private static bool IsPendingDownload(TrackRowViewModel row) =>
        row.State is "En cola" or "Error";

    private async Task RunDownloadWorkerAsync(
        Queue<TrackRowViewModel> pending,
        object queueLock,
        string destination,
        CancellationToken cancellationToken)
    {
        while (true)
        {
            while (_pauseRequested)
            {
                await Task.Delay(150, cancellationToken);
            }

            TrackRowViewModel? row;
            lock (queueLock)
            {
                row = pending.Count > 0 ? pending.Dequeue() : null;
            }

            if (row is null)
            {
                return;
            }

            var progress = new Progress<DownloadProgress>(row.Apply);
            try
            {
                var trackDestination = PlaylistGroups.Count > 1 && !string.IsNullOrWhiteSpace(row.Track.CollectionName)
                    ? Path.Combine(destination, WindowsNameSanitizer.Sanitize(row.Track.CollectionName, "Playlist"))
                    : destination;
                var request = new DownloadRequest(
                        row.Track,
                        trackDestination,
                        _settings.CookiesPath,
                        SessionMetadataToggle.IsOn,
                        _settings.KeepOriginal,
                        SessionMetadataToggle.IsOn && _settings.EmbedArtwork,
                        _settings.NormalizeVolume);
                await DownloadWithSourcePolicyAsync(row, request, progress, cancellationToken);
                var processed = Tracks.Count(track => track.State is "Completado" or "Con avisos" or "Error" or "Cancelada");
                RunningTitleText.Text = $"Procesando {processed} de {Tracks.Count}";
            }
            catch (OperationCanceledException)
            {
                row.Apply(new(TrackState.Cancelled, null, Detail: "Cancelada"));
                throw;
            }
            catch (Exception exception)
            {
                row.Apply(new(TrackState.Failed, null, Detail: exception.Message));
            }

            bool hasPending;
            lock (queueLock)
            {
                hasPending = pending.Count > 0;
            }

            if (hasPending
                && !string.Equals(row.Track.Source, "SoundCloud", StringComparison.OrdinalIgnoreCase)
                && _settings.DelaySeconds > 0)
            {
                await Task.Delay(TimeSpan.FromSeconds(_settings.DelaySeconds), cancellationToken);
            }
        }
    }

    private async Task DownloadWithSourcePolicyAsync(
        TrackRowViewModel row,
        DownloadRequest request,
        IProgress<DownloadProgress> progress,
        CancellationToken cancellationToken)
    {
        await _downloadGate.WaitAsync(cancellationToken);
        try
        {
            var isSoundCloud = string.Equals(request.Track.Source, "SoundCloud", StringComparison.OrdinalIgnoreCase);
            if (!isSoundCloud)
            {
                await _downloader.DownloadAsync(request, progress, cancellationToken);
                return;
            }

            const int attempts = 3;
            for (var attempt = 1; attempt <= attempts; attempt++)
            {
                try
                {
                    await _downloader.DownloadAsync(request, progress, cancellationToken);
                    break;
                }
                catch (InvalidOperationException exception) when (IsDrmError(exception))
                {
                    row.Apply(new(TrackState.Resolving, null, Detail: "DRM detectado · buscando alternativa en YouTube Music"));
                    var inspected = await _analyzer.InspectSoundCloudTrackAsync(
                        row.Track,
                        _settings.CookiesPath,
                        cancellationToken);
                    var drmResult = inspected.Status == SoundCloudResolutionStatus.DrmProtected
                        ? inspected
                        : new SoundCloudTrackResolution(
                            inspected.Track with { State = TrackState.Warning, StatusDetail = exception.Message },
                            SoundCloudResolutionStatus.DrmProtected,
                            exception.Message);
                    var alternative = await FindYouTubeMusicAlternativeAsync(drmResult, cancellationToken);
                    if (alternative.Status != SoundCloudResolutionStatus.Resolved)
                    {
                        row.ApplyResolution(alternative);
                        return;
                    }

                    row.ApplyResolution(alternative);
                    var alternativeRequest = request with
                    {
                        Track = alternative.Track,
                        CookiesPath = null
                    };
                    await _downloader.DownloadAsync(alternativeRequest, progress, cancellationToken);
                    break;
                }
                catch (InvalidOperationException exception) when (IsRateLimitError(exception) && attempt < attempts)
                {
                    var waitSeconds = Math.Max(5, _settings.DelaySeconds) * attempt;
                    row.Apply(new(TrackState.Resolving, null, Detail: $"SoundCloud limitó solicitudes; reintento en {waitSeconds} s"));
                    await Task.Delay(TimeSpan.FromSeconds(waitSeconds), cancellationToken);
                }
            }

            if (_settings.DelaySeconds > 0)
            {
                row.Apply(new(TrackState.Completed, 100, Detail: "Completada · esperando antes de la siguiente petición"));
                await Task.Delay(TimeSpan.FromSeconds(_settings.DelaySeconds), cancellationToken);
                row.Apply(new(TrackState.Completed, 100, Detail: "Completado"));
            }
        }
        finally
        {
            _downloadGate.Release();
        }
    }

    private static bool IsRateLimitError(Exception exception) =>
        exception.Message.Contains("429", StringComparison.OrdinalIgnoreCase)
        || exception.Message.Contains("too many requests", StringComparison.OrdinalIgnoreCase)
        || exception.Message.Contains("rate limit", StringComparison.OrdinalIgnoreCase);

    private static bool IsDrmError(Exception exception) =>
        exception.Message.Contains("DRM protected", StringComparison.OrdinalIgnoreCase)
        || exception.Message.Contains("protegida con DRM", StringComparison.OrdinalIgnoreCase);

    private void Pause_Click(object sender, RoutedEventArgs e)
    {
        _pauseRequested = !_pauseRequested;
        PauseButton.Content = _pauseRequested ? "Reanudar" : "Pausar";
    }

    private async void SessionFormat_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        var format = SelectedSessionFormat();
        foreach (var track in Tracks)
        {
            track.SetFormat(format);
        }
        if (!_settingsLoaded || _applyingSettings)
        {
            return;
        }

        _applyingSettings = true;
        try
        {
            SelectFormat(DefaultFormatComboBox, format);
        }
        finally
        {
            _applyingSettings = false;
        }
        await PersistSettingsFromControlsAsync(format, SessionMetadataToggle.IsOn);
    }

    private async void SessionMetadataToggle_Toggled(object sender, RoutedEventArgs e)
    {
        if (!_settingsLoaded || _applyingSettings)
        {
            return;
        }

        _applyingSettings = true;
        try
        {
            EmbedMetadataToggle.IsOn = SessionMetadataToggle.IsOn;
        }
        finally
        {
            _applyingSettings = false;
        }
        await PersistSettingsFromControlsAsync(SelectedSessionFormat(), SessionMetadataToggle.IsOn);
    }

    private AudioFormat SelectedSessionFormat()
    {
        var selected = (SessionFormatComboBox?.SelectedItem as ComboBoxItem)?.Tag?.ToString();
        return Enum.TryParse<AudioFormat>(selected, out var format) ? format : _settings.Format;
    }

    private async void Cancel_Click(object sender, RoutedEventArgs e)
    {
        var dialog = new ContentDialog
        {
            XamlRoot = XamlRoot,
            Title = "¿Cancelar las descargas?",
            Content = "Se cancelarán las descargas en curso. Podrás conservar los archivos ya completados.",
            PrimaryButtonText = "Seguir descargando",
            CloseButtonText = "Cancelar descargas",
            DefaultButton = ContentDialogButton.Primary
        };

        if (await dialog.ShowAsync() == ContentDialogResult.None)
        {
            _operationCancellation?.Cancel();
        }
    }

    private void OpenCsv_Click(object sender, RoutedEventArgs e)
    {
        foreach (var item in ShellNavigation.MenuItems)
        {
            if (item is NavigationViewItem navigationItem && Equals(navigationItem.Tag, "csv"))
            {
                ShellNavigation.SelectedItem = navigationItem;
                break;
            }
        }
    }

    private async void BrowseCsv_Click(object sender, RoutedEventArgs e)
    {
        var picker = new FileOpenPicker();
        picker.FileTypeFilter.Add(".csv");
        WinRT.Interop.InitializeWithWindow.Initialize(picker, App.WindowHandle);
        var file = await picker.PickSingleFileAsync();
        if (file is null)
        {
            return;
        }

        await LoadCsvAsync(file);
    }

    private async void OpenExportify_Click(object sender, RoutedEventArgs e)
    {
        if (!await Launcher.LaunchUriAsync(new Uri("https://exportify.app/")))
        {
            await ShowErrorAsync("No se pudo abrir Exportify", "Abre https://exportify.app/ en tu navegador y exporta la playlist como CSV.");
        }
    }

    private void CsvDropZone_DragOver(object sender, DragEventArgs e)
    {
        if (e.DataView.Contains(StandardDataFormats.StorageItems))
        {
            e.AcceptedOperation = DataPackageOperation.Copy;
            e.DragUIOverride.Caption = "Importar CSV";
            e.DragUIOverride.IsCaptionVisible = true;
        }
    }

    private async void CsvDropZone_Drop(object sender, DragEventArgs e)
    {
        if (!e.DataView.Contains(StandardDataFormats.StorageItems))
        {
            return;
        }

        var items = await e.DataView.GetStorageItemsAsync();
        var file = items.OfType<StorageFile>().FirstOrDefault();
        if (file is null || !string.Equals(file.FileType, ".csv", StringComparison.OrdinalIgnoreCase))
        {
            await ShowErrorAsync("Archivo no compatible", "Arrastra un solo archivo con extensión .csv.");
            return;
        }

        await LoadCsvAsync(file);
    }

    private async Task LoadCsvAsync(StorageFile file)
    {
        try
        {
            _csvImport = await _csvParser.ParseAsync(file.Path);
            CsvRows.Clear();
            foreach (var row in _csvImport.Rows)
            {
                CsvRows.Add(new CsvRowViewModel(row));
            }

            CsvFileNameText.Text = _csvImport.IsExportify ? $"{file.Name} · Exportify" : file.Name;
            _sessionFolderName = WindowsNameSanitizer.Sanitize(_csvImport.SourceName, "Sesión importada");
            CsvValidText.Text = $"●  {_csvImport.ValidCount} filas válidas";
            CsvReviewText.Text = $"▲  {_csvImport.ReviewCount} requieren revisión";
            AddCsvTracksButton.Content = _csvImport.IsExportify
                ? $"Resolver {_csvImport.ValidCount} pistas"
                : $"Añadir {_csvImport.ValidCount} pistas";
            AddCsvTracksButton.IsEnabled = _csvImport.ValidCount > 0;
            CsvSummary.Visibility = Visibility.Visible;
            CsvPreviewList.Visibility = Visibility.Visible;
            CsvActions.Visibility = Visibility.Visible;
        }
        catch (Exception exception)
        {
            await ShowErrorAsync("No se pudo leer el CSV", exception.Message);
        }
    }

    private void ClearCsv_Click(object sender, RoutedEventArgs e)
    {
        _csvImport = null;
        _sessionFolderName = null;
        CsvRows.Clear();
        CsvFileNameText.Text = "Ningún archivo seleccionado";
        CsvSummary.Visibility = Visibility.Collapsed;
        CsvPreviewList.Visibility = Visibility.Collapsed;
        CsvActions.Visibility = Visibility.Collapsed;
    }

    private async void AddCsvTracks_Click(object sender, RoutedEventArgs e)
    {
        if (_csvImport is null)
        {
            return;
        }

        AddCsvTracksButton.IsEnabled = false;
        AddCsvTracksButton.Content = "Resolviendo 0…";
        try
        {
            var validRows = _csvImport.Rows.Where(row => row.IsValid).ToArray();
            var resolvedCount = 0;
            var skippedCount = 0;
            for (var index = 0; index < validRows.Length; index++)
            {
                var row = validRows[index];
                var rowViewModel = CsvRows.First(item => ReferenceEquals(item.Row, row));
                AddCsvTracksButton.Content = $"Resolviendo {index + 1} de {validRows.Length}…";
                rowViewModel.Status = "Buscando coincidencias…";

                if (!string.IsNullOrWhiteSpace(row.Url) && Uri.TryCreate(row.Url, UriKind.Absolute, out _))
                {
                    AddUniqueTrack(new TrackItem(
                        $"csv-{row.RowNumber}",
                        "CSV",
                        row.Title ?? "Pista sin título",
                        row.Artist,
                        null,
                        row.Url,
                        SelectedSessionFormat()));
                    rowViewModel.Status = "Lista para añadir";
                    resolvedCount++;
                }
                else
                {
                    try
                    {
                        var query = row.IsExportify
                            ? ExportifyTrackMatcher.BuildQuery(row)
                            : string.Join(" - ", new[] { row.Artist, row.Title }.Where(value => !string.IsNullOrWhiteSpace(value)));
                        var candidates = await _analyzer.AnalyzeAsync(
                            query,
                            SelectedSessionFormat(),
                            _settings.CookiesPath,
                            row.IsExportify ? "YouTube Music" : "YouTube");
                        var match = row.IsExportify
                            ? ExportifyTrackMatcher.FindBest(row, candidates)
                            : candidates.FirstOrDefault() is { } first ? new ExportifyMatch(first, 1, false) : null;

                        if (match is null)
                        {
                            rowViewModel.Status = "Sin coincidencia";
                            skippedCount++;
                            continue;
                        }

                        if (match.RequiresReview && !await ConfirmExportifyMatchAsync(row, match))
                        {
                            rowViewModel.Status = "Omitida por revisión";
                            skippedCount++;
                            continue;
                        }

                        AddUniqueTrack(match.Track);
                        rowViewModel.Status = match.RequiresReview
                            ? "Coincidencia aprobada"
                            : $"Coincidencia {match.Confidence:P0}";
                        resolvedCount++;
                    }
                    catch (Exception exception)
                    {
                        rowViewModel.Status = $"Error: {SanitizeCsvError(exception.Message)}";
                        skippedCount++;
                    }
                }
            }

            if (Tracks.Count == 0)
            {
                await ShowErrorAsync("No se encontraron coincidencias", "Revisa las filas del CSV e inténtalo de nuevo.");
                return;
            }

            DemoTrackList.Visibility = Visibility.Collapsed;
            AnalyzedTrackList.Visibility = Visibility.Visible;
            StartDownloadsButton.Content = $"Iniciar {Tracks.Count} descarga{(Tracks.Count == 1 ? string.Empty : "s")}";
            StartDownloadsButton.IsEnabled = Tracks.Count > 0;
            SourceRoutingText.Text = _csvImport.IsExportify ? "YouTube Music · Exportify" : "CSV";
            ShellNavigation.SelectedItem = QueueNavigationItem;
            SetQueueState(QueuePreparedState);
            await ShowInformationAsync("Exportify resuelto", $"{resolvedCount} pistas añadidas. {skippedCount} omitidas o pendientes de revisión.");
        }
        catch (Exception exception)
        {
            await ShowErrorAsync("No se pudieron añadir todas las pistas", exception.Message);
        }
        finally
        {
            AddCsvTracksButton.IsEnabled = true;
            AddCsvTracksButton.Content = _csvImport.IsExportify
                ? $"Resolver {_csvImport.ValidCount} pistas"
                : $"Añadir {_csvImport.ValidCount} pistas";
        }
    }

    private async Task<bool> ConfirmExportifyMatchAsync(CsvImportRow source, ExportifyMatch match)
    {
        var expectedDuration = FormatDuration(source.Duration);
        var actualDuration = FormatDuration(match.Track.Duration);
        var details = new StackPanel { Spacing = 8 };
        details.Children.Add(new TextBlock { Text = $"Exportify: {source.Artist} — {source.Title}", TextWrapping = TextWrapping.Wrap });
        details.Children.Add(new TextBlock { Text = $"Propuesta: {match.Track.Artist} — {match.Track.Title}", TextWrapping = TextWrapping.Wrap });
        details.Children.Add(new TextBlock
        {
            Text = $"Duración: {expectedDuration} → {actualDuration} · Confianza {match.Confidence:P0}",
            Foreground = (Microsoft.UI.Xaml.Media.Brush)Application.Current.Resources["PulseBrushTextSecondary"]
        });

        var dialog = new ContentDialog
        {
            XamlRoot = XamlRoot,
            Title = "Revisar coincidencia",
            Content = details,
            PrimaryButtonText = "Usar coincidencia",
            CloseButtonText = "Omitir",
            DefaultButton = ContentDialogButton.Primary
        };
        return await dialog.ShowAsync() == ContentDialogResult.Primary;
    }

    private static string FormatDuration(TimeSpan? duration) => duration is null
        ? "—"
        : $"{(int)duration.Value.TotalMinutes}:{duration.Value.Seconds:00}";

    private static string SanitizeCsvError(string message)
    {
        var firstLine = message.Split(['\r', '\n'], StringSplitOptions.RemoveEmptyEntries).FirstOrDefault();
        return string.IsNullOrWhiteSpace(firstLine) ? "No se pudo resolver" : firstLine;
    }

    private async void CheckTools_Click(object sender, RoutedEventArgs e)
    {
        _toolLocator.ClearCache();
        await RefreshToolStatusAsync();
    }

    private async void CheckUpdates_Click(object sender, RoutedEventArgs e)
    {
        CheckUpdatesButton.IsEnabled = false;
        CheckUpdatesButton.Content = "Comprobando…";
        YtDlpUpdateText.Text = "Consultando canal estable…";
        FfmpegUpdateText.Text = "Consultando Essentials…";

        try
        {
            var statuses = await _updateChecker.CheckAsync();
            ApplyUpdateStatus(YtDlpUpdateText, statuses.Single(status => status.ToolName == "yt-dlp"));
            ApplyUpdateStatus(FfmpegUpdateText, statuses.Single(status => status.ToolName == "FFmpeg"));
        }
        catch
        {
            YtDlpUpdateText.Text = "No se pudo comprobar ahora.";
            FfmpegUpdateText.Text = "No se pudo comprobar ahora.";
        }
        finally
        {
            CheckUpdatesButton.IsEnabled = true;
            CheckUpdatesButton.Content = "Buscar actualizaciones";
        }
    }

    private static void ApplyUpdateStatus(TextBlock target, ToolUpdateStatus status)
    {
        target.Text = status.Message;
        var brushKey = status.State switch
        {
            ToolUpdateState.Current => "PulseBrushStatusSuccess",
            ToolUpdateState.UpdateAvailable => "PulseBrushStatusWarning",
            ToolUpdateState.NotInstalled => "PulseBrushStatusError",
            _ => "PulseBrushTextSecondary"
        };
        target.Foreground = (Microsoft.UI.Xaml.Media.Brush)Application.Current.Resources[brushKey];
    }

    private async Task RefreshToolStatusAsync()
    {
        var ytDlp = await _toolLocator.FindYtDlpAsync();
        var ffmpeg = await _toolLocator.FindFfmpegAsync();
        YtDlpPathTextBox.Text = ytDlp.ExecutablePath ?? "No encontrado";
        FfmpegPathTextBox.Text = ffmpeg.ExecutablePath ?? "No encontrado";
        YtDlpStatusText.Text = ytDlp.IsAvailable ? $"●  Detectado · {ytDlp.Version}" : "No detectado";
        FfmpegStatusText.Text = ffmpeg.IsAvailable ? $"●  Detectado · {ffmpeg.Version}" : "No detectado";
        YtDlpStatusText.Foreground = (Microsoft.UI.Xaml.Media.Brush)Application.Current.Resources[ytDlp.IsAvailable ? "PulseBrushStatusSuccess" : "PulseBrushStatusError"];
        FfmpegStatusText.Foreground = (Microsoft.UI.Xaml.Media.Brush)Application.Current.Resources[ffmpeg.IsAvailable ? "PulseBrushStatusSuccess" : "PulseBrushStatusError"];
    }

    private async void DefaultFormatComboBox_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (!_settingsLoaded || _applyingSettings)
        {
            return;
        }

        var selected = (DefaultFormatComboBox.SelectedItem as ComboBoxItem)?.Tag?.ToString();
        if (!Enum.TryParse<AudioFormat>(selected, out var format))
        {
            return;
        }

        _applyingSettings = true;
        try
        {
            SelectFormat(SessionFormatComboBox, format);
            foreach (var track in Tracks)
            {
                track.SetFormat(format);
            }
        }
        finally
        {
            _applyingSettings = false;
        }
        await PersistSettingsFromControlsAsync(format, EmbedMetadataToggle.IsOn);
    }

    private async void PersistentToggle_Toggled(object sender, RoutedEventArgs e)
    {
        if (!_settingsLoaded || _applyingSettings)
        {
            return;
        }

        var embedMetadata = EmbedMetadataToggle.IsOn;
        if (ReferenceEquals(sender, EmbedMetadataToggle))
        {
            _applyingSettings = true;
            try
            {
                SessionMetadataToggle.IsOn = embedMetadata;
            }
            finally
            {
                _applyingSettings = false;
            }
        }
        await PersistSettingsFromControlsAsync(SelectedSessionFormat(), embedMetadata);
    }

    private async void DestinationFolderTextBox_LostFocus(object sender, RoutedEventArgs e)
    {
        await PersistSettingsFromControlsAsync(SelectedSessionFormat(), SessionMetadataToggle.IsOn);
    }

    private async void BrowseDestinationFolder_Click(object sender, RoutedEventArgs e)
    {
        var picker = new FolderPicker
        {
            SuggestedStartLocation = PickerLocationId.MusicLibrary
        };
        picker.FileTypeFilter.Add("*");
        WinRT.Interop.InitializeWithWindow.Initialize(picker, App.WindowHandle);
        var folder = await picker.PickSingleFolderAsync();
        if (folder is null || string.IsNullOrWhiteSpace(folder.Path))
        {
            return;
        }

        DestinationFolderTextBox.Text = folder.Path;
        await PersistSettingsFromControlsAsync(SelectedSessionFormat(), SessionMetadataToggle.IsOn);
    }

    private void ApplySettingsToControls()
    {
        _applyingSettings = true;
        try
        {
            DestinationFolderTextBox.Text = string.IsNullOrWhiteSpace(_settings.DestinationFolder)
                ? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyMusic), "Set Snatcher")
                : _settings.DestinationFolder;
            CreateSessionFolderToggle.IsOn = _settings.CreateSessionFolder;
            NormalizeVolumeToggle.IsOn = _settings.NormalizeVolume;
            KeepOriginalToggle.IsOn = _settings.KeepOriginal;
            EmbedMetadataToggle.IsOn = _settings.EmbedMetadata;
            EmbedArtworkToggle.IsOn = _settings.EmbedArtwork;
            SessionMetadataToggle.IsOn = _settings.EmbedMetadata;
            _selectedCookiesPath = _settings.CookiesPath;
            CookiesPathTextBox.Text = string.IsNullOrWhiteSpace(_selectedCookiesPath)
                ? string.Empty
                : Path.GetFileName(_selectedCookiesPath);
            ToolTipService.SetToolTip(CookiesPathTextBox, _selectedCookiesPath);
            ClearCookiesButton.IsEnabled = !string.IsNullOrWhiteSpace(_selectedCookiesPath);
            SelectFormat(DefaultFormatComboBox, _settings.Format);
            SelectFormat(SessionFormatComboBox, _settings.Format);
        }
        finally
        {
            _applyingSettings = false;
        }
    }

    private static void SelectFormat(ComboBox comboBox, AudioFormat format)
    {
        comboBox.SelectedItem = comboBox.Items
            .OfType<ComboBoxItem>()
            .FirstOrDefault(item => string.Equals(
                item.Tag?.ToString(),
                format.ToString(),
                StringComparison.OrdinalIgnoreCase));
    }

    private AppSettings CaptureSettings(AudioFormat format, bool embedMetadata) => new()
    {
        Format = format,
        DestinationFolder = DestinationFolderTextBox.Text.Trim(),
        CreateSessionFolder = CreateSessionFolderToggle.IsOn,
        NormalizeVolume = NormalizeVolumeToggle.IsOn,
        KeepOriginal = KeepOriginalToggle.IsOn,
        EmbedMetadata = embedMetadata,
        EmbedArtwork = EmbedArtworkToggle.IsOn,
        DelaySeconds = _settings.DelaySeconds,
        SearchSource = _settings.SearchSource,
        CookiesPath = _selectedCookiesPath
    };

    private async Task PersistSettingsFromControlsAsync(AudioFormat format, bool embedMetadata)
    {
        if (!_settingsLoaded || _applyingSettings)
        {
            return;
        }

        await _settingsSaveGate.WaitAsync();
        try
        {
            _settings = CaptureSettings(format, embedMetadata).Validate();
            await _settingsStore.SaveAsync(_settings);
            SettingsInfoBar.Severity = InfoBarSeverity.Success;
            SettingsInfoBar.Message = "Preferencias guardadas automáticamente.";
        }
        catch (Exception exception)
        {
            SettingsInfoBar.Severity = InfoBarSeverity.Error;
            SettingsInfoBar.Message = $"No se pudieron guardar las preferencias: {exception.Message}";
        }
        finally
        {
            _settingsSaveGate.Release();
        }
    }

    private async void SaveSettings_Click(object sender, RoutedEventArgs e)
    {
        var selectedFormat = (DefaultFormatComboBox.SelectedItem as ComboBoxItem)?.Tag?.ToString();
        var format = Enum.TryParse<AudioFormat>(selectedFormat, out var parsedFormat) ? parsedFormat : AudioFormat.Wav;
        _settings = CaptureSettings(format, EmbedMetadataToggle.IsOn).Validate();

        if (!string.IsNullOrWhiteSpace(_settings.CookiesPath))
        {
            var cookieValidation = await CookieFileValidator.ValidateAsync(_settings.CookiesPath);
            if (!cookieValidation.IsValid)
            {
                SettingsInfoBar.Severity = InfoBarSeverity.Error;
                SettingsInfoBar.Message = cookieValidation.Message;
                return;
            }
        }

        await _settingsSaveGate.WaitAsync();
        try
        {
            await _settingsStore.SaveAsync(_settings);
        }
        finally
        {
            _settingsSaveGate.Release();
        }
        SettingsInfoBar.Severity = InfoBarSeverity.Success;
        SettingsInfoBar.Message = "Configuración guardada. Los cambios se aplicarán a las próximas descargas.";
    }

    private async void ResetSettings_Click(object sender, RoutedEventArgs e)
    {
        _settings = new AppSettings();
        ApplySettingsToControls();
        await PersistSettingsFromControlsAsync(_settings.Format, _settings.EmbedMetadata);
        SettingsInfoBar.Severity = InfoBarSeverity.Success;
        SettingsInfoBar.Message = "Se restauraron y guardaron los valores predeterminados.";
    }

    private async void BrowseCookies_Click(object sender, RoutedEventArgs e)
    {
        var picker = new FileOpenPicker
        {
            SuggestedStartLocation = PickerLocationId.DocumentsLibrary
        };
        picker.FileTypeFilter.Add(".txt");
        picker.FileTypeFilter.Add(".cookies");
        WinRT.Interop.InitializeWithWindow.Initialize(picker, App.WindowHandle);

        var file = await picker.PickSingleFileAsync();
        if (file is null)
        {
            return;
        }

        var validation = await CookieFileValidator.ValidateAsync(file.Path);
        if (!validation.IsValid)
        {
            _selectedCookiesPath = null;
            CookiesPathTextBox.Text = string.Empty;
            ClearCookiesButton.IsEnabled = false;
            CookiesStatusText.Text = validation.Message;
            CookiesStatusText.Foreground = (Microsoft.UI.Xaml.Media.Brush)Application.Current.Resources["PulseBrushStatusError"];
            return;
        }

        if (_cookieTextStore.Owns(_selectedCookiesPath))
        {
            _cookieTextStore.Delete();
        }
        _selectedCookiesPath = file.Path;
        CookiesPathTextBox.Text = file.Name;
        ToolTipService.SetToolTip(CookiesPathTextBox, file.Path);
        ClearCookiesButton.IsEnabled = true;
        CookiesStatusText.Text = validation.Message;
        CookiesStatusText.Foreground = (Microsoft.UI.Xaml.Media.Brush)Application.Current.Resources["PulseBrushStatusSuccess"];
        await PersistSettingsFromControlsAsync(SelectedSessionFormat(), SessionMetadataToggle.IsOn);
    }

    private async void ClearCookies_Click(object sender, RoutedEventArgs e)
    {
        if (_cookieTextStore.Owns(_selectedCookiesPath))
        {
            _cookieTextStore.Delete();
        }
        _selectedCookiesPath = null;
        CookiesPathTextBox.Text = string.Empty;
        ToolTipService.SetToolTip(CookiesPathTextBox, null);
        ClearCookiesButton.IsEnabled = false;
        CookiesStatusText.Text = "No se usarán cookies.";
        CookiesStatusText.Foreground = (Microsoft.UI.Xaml.Media.Brush)Application.Current.Resources["PulseBrushTextSecondary"];
        await PersistSettingsFromControlsAsync(SelectedSessionFormat(), SessionMetadataToggle.IsOn);
    }

    private async void PasteCookies_Click(object sender, RoutedEventArgs e)
    {
        var cookiesInput = new TextBox
        {
            AcceptsReturn = true,
            Height = 180,
            MinWidth = 620,
            FontFamily = new Microsoft.UI.Xaml.Media.FontFamily("Cascadia Mono"),
            FontSize = 12,
            TextWrapping = TextWrapping.NoWrap,
            PlaceholderText = "# Netscape HTTP Cookie File\n.example.com\tTRUE\t/\tTRUE\t..."
        };
        ScrollViewer.SetHorizontalScrollBarVisibility(cookiesInput, ScrollBarVisibility.Auto);
        ScrollViewer.SetVerticalScrollBarVisibility(cookiesInput, ScrollBarVisibility.Auto);
        var content = new StackPanel { Spacing = 10 };
        content.Children.Add(new TextBlock
        {
            Text = "Pega el contenido completo en formato Netscape. Se guardará únicamente en este equipo y el cuadro se vaciará al continuar.",
            TextWrapping = TextWrapping.Wrap,
            Foreground = (Microsoft.UI.Xaml.Media.Brush)Application.Current.Resources["PulseBrushTextSecondary"]
        });
        var recommendation = new Border
        {
            Padding = new Thickness(12),
            CornerRadius = new CornerRadius(8),
            Background = (Microsoft.UI.Xaml.Media.Brush)Application.Current.Resources["PulseBrushSurface2"],
            BorderBrush = (Microsoft.UI.Xaml.Media.Brush)Application.Current.Resources["PulseBrushStroke"],
            BorderThickness = new Thickness(1)
        };
        var recommendationContent = new StackPanel { Spacing = 7 };
        recommendationContent.Children.Add(new TextBlock
        {
            Text = "Extensión recomendada: Get cookies.txt LOCALLY",
            FontWeight = Microsoft.UI.Text.FontWeights.SemiBold
        });
        recommendationContent.Children.Add(new TextBlock
        {
            Text = "Inicia sesión en SoundCloud, abre la extensión y exporta en formato Netscape. Es de código abierto y procesa la exportación localmente. Instálala únicamente desde la tienda oficial.",
            TextWrapping = TextWrapping.Wrap,
            Foreground = (Microsoft.UI.Xaml.Media.Brush)Application.Current.Resources["PulseBrushTextSecondary"]
        });
        var storeButtons = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8 };
        var chromiumButton = new Button
        {
            Content = "Chrome / Edge",
            Style = (Style)Application.Current.Resources["PulseSecondaryButtonStyle"]
        };
        chromiumButton.Click += OpenChromiumCookieExtension_Click;
        var firefoxButton = new Button
        {
            Content = "Firefox",
            Style = (Style)Application.Current.Resources["PulseSecondaryButtonStyle"]
        };
        firefoxButton.Click += OpenFirefoxCookieExtension_Click;
        storeButtons.Children.Add(chromiumButton);
        storeButtons.Children.Add(firefoxButton);
        recommendationContent.Children.Add(storeButtons);
        recommendationContent.Children.Add(new TextBlock
        {
            Text = "Las cookies permiten acceder a tu sesión. No compartas ni publiques el archivo exportado.",
            TextWrapping = TextWrapping.Wrap,
            Foreground = (Microsoft.UI.Xaml.Media.Brush)Application.Current.Resources["PulseBrushStatusWarning"]
        });
        recommendation.Child = recommendationContent;
        content.Children.Add(recommendation);
        content.Children.Add(cookiesInput);

        var dialog = new ContentDialog
        {
            XamlRoot = XamlRoot,
            Title = "Pegar cookies",
            Content = content,
            PrimaryButtonText = "Usar cookies",
            CloseButtonText = "Cancelar",
            DefaultButton = ContentDialogButton.Primary
        };

        if (await dialog.ShowAsync() != ContentDialogResult.Primary)
        {
            cookiesInput.Text = string.Empty;
            return;
        }

        var pastedContent = cookiesInput.Text;
        cookiesInput.Text = string.Empty;
        var validation = await _cookieTextStore.SaveAsync(pastedContent);
        pastedContent = string.Empty;
        if (!validation.IsValid)
        {
            CookiesStatusText.Text = validation.Message;
            CookiesStatusText.Foreground = (Microsoft.UI.Xaml.Media.Brush)Application.Current.Resources["PulseBrushStatusError"];
            return;
        }

        _selectedCookiesPath = _cookieTextStore.ManagedFilePath;
        CookiesPathTextBox.Text = "cookies.txt · administrado por Set Snatcher";
        ToolTipService.SetToolTip(CookiesPathTextBox, "Almacenamiento privado local de Set Snatcher");
        ClearCookiesButton.IsEnabled = true;
        CookiesStatusText.Text = $"Contenido válido · {validation.CookieCount} cookies detectadas";
        CookiesStatusText.Foreground = (Microsoft.UI.Xaml.Media.Brush)Application.Current.Resources["PulseBrushStatusSuccess"];
        await PersistSettingsFromControlsAsync(SelectedSessionFormat(), SessionMetadataToggle.IsOn);
    }

    private async void OpenChromiumCookieExtension_Click(object sender, RoutedEventArgs e) =>
        await Launcher.LaunchUriAsync(new Uri(
            "https://chromewebstore.google.com/detail/get-cookiestxt-locally/cclelndahbckbenkjhflpdbgdldlbecc"));

    private async void OpenFirefoxCookieExtension_Click(object sender, RoutedEventArgs e) =>
        await Launcher.LaunchUriAsync(new Uri(
            "https://addons.mozilla.org/firefox/addon/get-cookies-txt-locally/"));

    private void OpenSettings_Click(object sender, RoutedEventArgs e)
    {
        foreach (var item in ShellNavigation.FooterMenuItems)
        {
            if (item is NavigationViewItem navigationItem && Equals(navigationItem.Tag, "settings"))
            {
                ShellNavigation.SelectedItem = navigationItem;
                break;
            }
        }
    }

    private async void CopyDiagnostics_Click(object sender, RoutedEventArgs e)
    {
        var diagnostic = string.Join(Environment.NewLine,
        [
            "Set Snatcher 2.0",
            $"Windows: {Environment.OSVersion}",
            $"yt-dlp: {YtDlpStatusText.Text}",
            $"FFmpeg: {FfmpegStatusText.Text}",
            $"Formato: {_settings.Format.DisplayName()}",
            $"Cookies configuradas: {(!string.IsNullOrWhiteSpace(_settings.CookiesPath) ? "Sí" : "No")}",
            "Descargas: secuenciales (1 a la vez)"
        ]);
        var package = new DataPackage();
        package.SetText(diagnostic);
        Clipboard.SetContent(package);
        await ShowInformationAsync("Diagnóstico copiado", "No contiene rutas, URLs, cookies ni otros datos de sesión.");
    }

    private async Task RefreshCookiesStatusAsync()
    {
        if (string.IsNullOrWhiteSpace(_selectedCookiesPath))
        {
            ClearCookies_Click(this, new RoutedEventArgs());
            return;
        }

        var validation = await CookieFileValidator.ValidateAsync(_selectedCookiesPath);
        CookiesStatusText.Text = validation.Message;
        CookiesStatusText.Foreground = (Microsoft.UI.Xaml.Media.Brush)Application.Current.Resources[
            validation.IsValid ? "PulseBrushStatusSuccess" : "PulseBrushStatusError"];
    }

    private void AddUniqueTracks(IEnumerable<TrackItem> tracks)
    {
        foreach (var track in tracks)
        {
            AddUniqueTrack(track);
        }
    }

    private void AddUniqueTrack(TrackItem track)
    {
        var duplicate = Tracks.Any(existing =>
            (!string.IsNullOrWhiteSpace(track.WebUrl)
                && string.Equals(existing.Track.WebUrl?.TrimEnd('/'), track.WebUrl.TrimEnd('/'), StringComparison.OrdinalIgnoreCase))
            || string.Equals(existing.Track.Id, track.Id, StringComparison.OrdinalIgnoreCase));

        if (!duplicate)
        {
            var row = new TrackRowViewModel(track);
            Tracks.Add(row);
            LooseTracks.Add(row);
        }
    }

    private void AddTracksToPlaylistGroup(PlaylistGroupViewModel group, IEnumerable<TrackItem> tracks)
    {
        foreach (var track in tracks)
        {
            var row = Tracks.FirstOrDefault(existing =>
                (!string.IsNullOrWhiteSpace(track.WebUrl)
                    && string.Equals(existing.Track.WebUrl?.TrimEnd('/'), track.WebUrl.TrimEnd('/'), StringComparison.OrdinalIgnoreCase))
                || string.Equals(existing.Track.Id, track.Id, StringComparison.OrdinalIgnoreCase));
            if (row is null)
            {
                row = new TrackRowViewModel(track);
                Tracks.Add(row);
            }
            if (!group.Tracks.Contains(row))
            {
                group.Tracks.Add(row);
            }
        }
    }

    private Task WriteSessionLogAsync(DateTimeOffset startedAt, SessionState state)
    {
        var log = new SessionLog(
            startedAt,
            DateTimeOffset.Now,
            state,
            _settings.Format,
            Tracks.Select(row => new SessionLogEntry(
                row.Track.Id,
                row.Track.Title,
                row.Track.Artist,
                row.State,
                string.IsNullOrWhiteSpace(row.ProgressDetail) ? null : row.ProgressDetail)).ToArray());

        return _sessionLogWriter.WriteAsync(log);
    }

    private async Task ShowErrorAsync(string title, string message)
    {
        var dialog = new ContentDialog
        {
            XamlRoot = XamlRoot,
            Title = title,
            Content = message,
            PrimaryButtonText = "Reintentar",
            CloseButtonText = "Cerrar",
            DefaultButton = ContentDialogButton.Primary
        };
        await dialog.ShowAsync();
    }

    private async Task ShowInformationAsync(string title, string message)
    {
        var dialog = new ContentDialog
        {
            XamlRoot = XamlRoot,
            Title = title,
            Content = message,
            CloseButtonText = "Cerrar"
        };
        await dialog.ShowAsync();
    }
}
