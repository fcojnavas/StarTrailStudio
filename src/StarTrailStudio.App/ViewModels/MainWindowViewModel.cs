using System.Text.Json;
using System.ComponentModel;
using System.Collections.Specialized;
using System.Collections.ObjectModel;
using System.Diagnostics;
using System.Windows.Threading;
using System.IO;
using System.Windows.Media.Imaging;
using StarTrailStudio.App.Services;
using StarTrailStudio.Core.Models;
using StarTrailStudio.Imaging;
using StarTrailStudio.Processing;

namespace StarTrailStudio.App.ViewModels;

public sealed partial class MainWindowViewModel : ObservableObject
{
    private static readonly HashSet<string> SupportedExtensions = new(StringComparer.OrdinalIgnoreCase)
    {
        ".jpg",
        ".jpeg",
        ".png",
        ".tif",
        ".tiff", ".nef", ".raf", ".arw", ".srf", ".sr2", ".crw", ".cr2", ".cr3"
    };
    private readonly IImageCodec _codec;
    private readonly IDialogService _dialogs;
    private readonly ProjectSessionService _projectSession;
    private readonly ThemeService _themeService;
    private readonly LanguageService _languageService;
    private CancellationTokenSource? _operationCancellation;
    private string? _projectPath;
    private string? _projectName;
    private FrameItemViewModel? _selectedFrame;
    private BitmapSource? _previewImage;
    private int _previewPixelWidth;
    public int PreviewPixelWidth { get => _previewPixelWidth; private set => SetProperty(ref _previewPixelWidth, value); }

    private bool _isBusy;
    private double _progressValue;
    private bool _isProgressIndeterminate;
    public bool IsProgressIndeterminate { get => _isProgressIndeterminate; private set => SetProperty(ref _isProgressIndeterminate, value); }

    private string _statusText = "Preparado";
    private bool _alignFrames;
    private bool _cropToCommonArea;
    private bool _fillGaps;
    private bool _removeNonStellarTrails;
    private bool _showTrailMask = true;
    private bool _showCorrectedPreview;
    private int _previewRequest;
    private bool _isActualSize;
    private bool _showingStackPreview;
    private readonly StackingSettings _trailSelection = new();
    private BitmapSource? _nativePreviewCache;
    private string? _nativePreviewPath;
    private readonly SemaphoreSlim _previewDecodeGate = new(1);
    private readonly PreviewFrameCache _previewFrames;
    private bool _isImporting;
    private bool _isAnalyzingTrails;
    public bool CanBrowse => !IsBusy || _isImporting || _isAnalyzingTrails;

    private readonly Stopwatch _operationClock = new();
    private readonly DispatcherTimer _operationTimer;
    public MainWindowViewModel(IImageCodec codec, IDialogService dialogs, ProjectSessionService projectSession, ThemeService themeService, LanguageService languageService, AdjustmentPresetStore? presetStore = null)
    {
        _codec = codec;
        _previewFrames = new PreviewFrameCache(codec);
        _dialogs = dialogs;
        _projectSession = projectSession;
        _themeService = themeService;
        _languageService = languageService;
        PropertyChanged += OnSharedSettingsChanged;
        _operationTimer = new DispatcherTimer
        {
            Interval = TimeSpan.FromSeconds(1)
        };
        _operationTimer.Tick += (_, _) => OnPropertyChanged(nameof(OperationElapsedText));
        NewProjectCommand = new AsyncRelayCommand(NewProjectAsync, () => !IsBusy);
        OpenProjectCommand = new AsyncRelayCommand(OpenProjectAsync, () => !IsBusy);
        SaveProjectCommand = new AsyncRelayCommand(SaveProjectAsync, () => !IsBusy);
        AddImagesCommand = new AsyncRelayCommand(AddImagesAsync, () => !IsBusy);
        AddFolderCommand = new AsyncRelayCommand(AddFolderAsync, () => !IsBusy);
        SelectCumulativeFolderCommand = new RelayCommand(() =>
        {
            string? folder = _dialogs.SelectFolder();
            if (folder is not null)
            {
                CumulativeDirectory = folder;
            }
        }, () => CanEdit);
        EditStackingMaskCommand = new RelayCommand(async () => await BeginStackingSelectionAsync(), () => CanDefineStackingMask);
        StackCommand = new AsyncRelayCommand(StackWithProgressAsync, CanStackRegions);
        DetectTrailsCommand = new AsyncRelayCommand(DetectTrailsAsync, () => !IsBusy && !HasMixedIncludedDimensions && GetAvailableFrames().Skip(2).Any());
        StackCommand.CanExecuteChanged += (_, _) => OnPropertyChanged(nameof(CanProcessTrails));
        DetectTrailsCommand.CanExecuteChanged += (_, _) => OnPropertyChanged(nameof(CanProcessTrails));
        GenerateTimelapsePreviewCommand = CreateTimelapseCommand("preview");
        ExportTimelapseMp4Command = CreateTimelapseCommand("mp4");
        ExportTimelapsePngCommand = CreateTimelapseCommand("png");
        ExportTimelapseJpegCommand = CreateTimelapseCommand("jpg");
        ExportTimelapseTiffCommand = CreateTimelapseCommand("tiff");
        ExportCommand = new AsyncRelayCommand(ExportAsync, () => !IsBusy && (SelectedStackVersion is not null || GetIncludedPaths().Length > 0 && !HasMixedIncludedDimensions));
        CancelCommand = new RelayCommand(Cancel, () => IsBusy && _operationCancellation is { IsCancellationRequested: false });
        SelectAllTrailsCommand = new RelayCommand(() => SelectTrailTypes(true), () => CanEdit);
        SelectNoTrailsCommand = new RelayCommand(() => SelectTrailTypes(false), () => CanEdit);
        SystemThemeCommand = new RelayCommand(() => _themeService.Apply(ThemePreference.System));
        LightThemeCommand = new RelayCommand(() => _themeService.Apply(ThemePreference.Light));
        DarkThemeCommand = new RelayCommand(() => _themeService.Apply(ThemePreference.Dark));
        SpanishCommand = new RelayCommand(() => ApplyLanguage("es"));
        EnglishCommand = new RelayCommand(() => ApplyLanguage("en"));
        Frames.CollectionChanged += OnFramesChanged;
        UndoCommand = new RelayCommand(Undo, CanUndo);
        _undoGestureTimer.Tick += (_, _) => FinishUndoGesture();
        _recoveryTimer.Tick += async (_, _) => await SaveRecoveryNowAsync();
        ResetUndoHistory();
        MarkProjectSaved();
        InitializePresets(presetStore);
    }

    public ObservableCollection<FrameItemViewModel> Frames { get; } = [];
    public long SettingsRevision { get; private set; }
    private void NotifySettingsIndicators()
    {
        SettingsRevision++;
        OnPropertyChanged(nameof(SettingsRevision));
    }
    public ObservableCollection<FrameItemViewModel> DisplayFrames { get; } = [];

    private BitmapSource? _finalImage;
    private FrameItemViewModel? _finalFrame;
    private void ShowFinalImage()
    {
        ++_previewRequest;
        _nativePreviewCache = null;
        _showingStackPreview = true;
        SelectedTrails.Clear();
        _finalFrame = SelectedFrame?.IsFinalImage == true ? SelectedFrame : _finalFrame;
        if (_finalFrame?.StackVersion is not null)
        {
            _finalImage = _codec.ToBitmapSource(RenderSelectedStack(CancellationToken.None));
            _pollutionStackPreview = null;
        }
        PreviewPixelWidth = _finalFrame?.Model.PixelWidth ?? 0;
        PreviewImage = _finalImage;
    }

    internal void SetFinalImage(PixelBuffer result)
    {
        var version = CaptureStackVersion(result);
        var frame = new FrameItemViewModel(new ImageFrame { FilePath = "", IsIncluded = false, PixelWidth = result.Width, PixelHeight = result.Height }, true) { StackVersion = version };
        _stackVersions.Add(frame);
        DisplayFrames.Add(frame);
        SelectedFrame = frame;
        RefreshProjectState(CaptureUndoState().Json);
    }

    public ObservableCollection<TrailCandidateViewModel> SelectedTrails { get; } = [];
    public string ProjectName { get => _projectName ?? GetResourceText("UntitledProject", "Untitled project"); private set => SetProperty(ref _projectName, value); }

    public FrameItemViewModel? SelectedFrame
    {
        get => _selectedFrame;
        set
        {
            FlushPendingUndo();
            var photoTarget = PhotoDevelopTargetForNavigation();
            if (!SetProperty(ref _selectedFrame, value))
            {
                return;
            }

            RememberRegionalReference(value);
            // Keep the approved photo region when returning from a stack or browsing photos.
            // An unfinished selection is still discarded when leaving its photo.
            _photoDevelopTarget = photoTarget;
            var target = value is { IsFinalImage: false } ? _photoDevelopTarget : DevelopTarget.Full;
            UpdateUndoContext(value, target);
            CancelDevelopSelection();
            DevelopTarget = target;
            OnPropertyChanged(nameof(DevelopTarget));
            OnPropertyChanged(nameof(CanAdjustDevelop));
            OnPropertyChanged(nameof(Develop));
            NotifyTrailSelections();
            ExportCommand.NotifyCanExecuteChanged();
            OnPropertyChanged(nameof(CanShowCorrectedPreview));
            OnPropertyChanged(nameof(ShowCorrectedPreview));
            _photoExif = "";
            OnPropertyChanged(nameof(PhotoExifSummary));
            if (value?.IsFinalImage == true)
            {
                ShowFinalImage();
                return;
            }

            if (value is not null)
            {
                _ = LoadPhotoExifAsync(value);
            }

            if (value is not null && CanBrowse)
            {
                _showingStackPreview = false;
                _nativePreviewCache = null;
                RefreshTrailList();
                _ = LoadSelectedPreviewAsync(value);
            }
        }
    }

    private double _viewerBackgroundLevel;
    private System.Windows.Media.SolidColorBrush _viewerBackground = System.Windows.Media.Brushes.Black;
    public double ViewerBackgroundLevel
    {
        get => _viewerBackgroundLevel;
        set
        {
            if (!SetProperty(ref _viewerBackgroundLevel, double.IsFinite(value) ? Math.Clamp(value, 0, 255) : 0))
            {
                return;
            }

            byte shade = (byte)Math.Round(_viewerBackgroundLevel);
            _viewerBackground = new System.Windows.Media.SolidColorBrush(System.Windows.Media.Color.FromRgb(shade, shade, shade));
            _viewerBackground.Freeze();
            OnPropertyChanged(nameof(ViewerBackground));
        }
    }

    public System.Windows.Media.SolidColorBrush ViewerBackground => _viewerBackground;

    public BitmapSource? PreviewImage
    {
        get => _previewImage;
        private set
        {
            SetProperty(ref _previewImage, value);
            OnPropertyChanged(nameof(PhotoExifSummary));
        }
    }

    private string _photoExif = "";
    public string PhotoExifSummary => _showingStackPreview ? "" : _photoExif;

    private async Task LoadPhotoExifAsync(FrameItemViewModel frame)
    {
        string summary;
        try
        {
            var exif = await Task.Run(() => PhotoExif.Read(frame.FilePath), CancellationToken.None);
            exif.WhiteBalanceReference?.Attach(frame.Model.Development);
            summary = exif.Summary;
        }
        catch (Exception e) when (e is IOException or NotSupportedException or ArgumentException or System.Runtime.InteropServices.COMException)
        {
            summary = "—";
        }

        if (!ReferenceEquals(SelectedFrame, frame))
        {
            return;
        }

        _photoExif = summary;
        OnPropertyChanged(nameof(Develop));
        OnPropertyChanged(nameof(PhotoExifSummary));
    }

    public bool HasFrames => Frames.Count > 0;
    public bool HasMixedIncludedDimensions => Frames.Where(f => f.IsIncluded && f.Model.PixelWidth > 0).Select(f => (f.Model.PixelWidth, f.Model.PixelHeight)).Distinct().Take(2).Count() > 1;

    public string DimensionsSummary
    {
        get
        {
            var sizes = Frames.Where(f => f.Model.PixelWidth > 0).Select(f => (f.Model.PixelWidth, f.Model.PixelHeight)).Distinct().ToArray();
            return sizes.Length switch
            {
                0 => "",
                1 => $"{sizes[0].PixelWidth:N0} × {sizes[0].PixelHeight:N0} px",
                _ => GetResourceText("MixedDimensions", "Different image sizes")
            };
        }
    }

    private void RefreshDimensions()
    {
        InvalidateVideoPreview();
        RefreshReferenceOption();
        NotifyTrailSelections();
        OnPropertyChanged(nameof(CanShowCorrectedPreview));
        OnPropertyChanged(nameof(ShowCorrectedPreview));
        _nativePreviewCache = null;
        OnPropertyChanged(nameof(DimensionsSummary));
        OnPropertyChanged(nameof(HasMixedIncludedDimensions));
        NotifyCommandStates();
    }

    public bool IsBusy
    {
        get => _isBusy;
        internal set
        {
            if (value && !IsBusy) { RecordUndoCheckpoint(); }
            if (SetProperty(ref _isBusy, value))
            {
                if (value)
                {
                    ProgressValue = 0;
                    _previewRequest++;
                    _operationClock.Restart();
                    _operationTimer.Start();
                }
                else
                {
                    _operationTimer.Stop();
                    _operationClock.Stop();
                    RefreshTrailList();
                    RecordUndoCheckpoint();
                }

                OnPropertyChanged(nameof(OperationElapsedText));
                NotifyCommandStates();
                OnPropertyChanged(nameof(CanEdit));
                OnPropertyChanged(nameof(CanPlayVideo));
                NotifyDevelopSelection();
                OnPropertyChanged(nameof(CanAdjustDevelop));
                OnPropertyChanged(nameof(CanBrowse));
            }
        }
    }

    public bool CanEdit => !IsBusy;

    public bool IsActualSize
    {
        get => _isActualSize;
        set
        {
            if (SetProperty(ref _isActualSize, value) && SelectedFrame is not null && CanBrowse)
            {
                _ = LoadSelectedPreviewAsync(SelectedFrame);
            }
        }
    }

    public string OperationElapsedText => $"{(int)_operationClock.Elapsed.TotalHours:00}:{_operationClock.Elapsed.Minutes:00}:{_operationClock.Elapsed.Seconds:00}";

    public bool RemoveNonStellarTrails
    {
        get => _removeNonStellarTrails;
        set
        {
            if (SetProperty(ref _removeNonStellarTrails, value))
            {
                RefreshReferenceOption();
            }
        }
    }

    private bool _useEndpointsAsReferences = true;
    public bool CanUseEndpointsAsReferences => RemoveNonStellarTrails && GetAvailableFrames().Skip(2).Any();

    public bool UseEndpointsAsReferences
    {
        get => _useEndpointsAsReferences;
        set
        {
            if (SetProperty(ref _useEndpointsAsReferences, value) && _showingStackPreview)
            {
                StatusText = GetResourceText("StackOptionsChanged", "Stack again to apply the changed options.");
            }
        }
    }

    private void RefreshReferenceOption()
    {
        OnPropertyChanged(nameof(CanUseEndpointsAsReferences));
    }

    // Defaults for future detections; the nullable UI properties also summarize individual choices.
    public bool RemoveStars { get => _trailSelection.RemoveStars; set => SetTrailType(TrailKind.Star, value); }
    public bool StarSelection { get => RemoveStars; set => RemoveStars = value; }
    public bool RemoveAircraft { get => _trailSelection.RemoveAircraft; set => SetTrailType(TrailKind.Aircraft, value); }
    public bool RemoveSatellites { get => _trailSelection.RemoveSatellites; set => SetTrailType(TrailKind.Satellite, value); }
    public bool RemoveAsteroids { get => _trailSelection.RemoveAsteroids; set => SetTrailType(TrailKind.Asteroid, value); }
    public bool RemoveUnknownTrails { get => _trailSelection.RemoveUnknownTrails; set => SetTrailType(TrailKind.Unknown, value); }
    public bool? AircraftSelection { get => TypeSelection(TrailKind.Aircraft); set => SetTrailType(TrailKind.Aircraft, value ?? true); }
    public bool? SatelliteSelection { get => TypeSelection(TrailKind.Satellite); set => SetTrailType(TrailKind.Satellite, value ?? true); }
    public bool? AsteroidSelection { get => TypeSelection(TrailKind.Asteroid); set => SetTrailType(TrailKind.Asteroid, value ?? true); }
    public bool? UnknownSelection { get => TypeSelection(TrailKind.Unknown); set => SetTrailType(TrailKind.Unknown, value ?? true); }

    private bool? TypeSelection(TrailKind kind)
    {
        var trails = Frames.SelectMany(f => f.Model.Trails).Where(t => t.Kind == kind).ToArray();
        if (trails.Length == 0)
        {
            return IsKindAllowed(kind);
        }

        if (trails.All(t => t.IsEnabled))
        {
            return true;
        }

        return trails.Any(t => t.IsEnabled) ? null : false;
    }

    private void SetTrailType(TrailKind kind, bool selected)
    {
        if (!CanEdit)
        {
            return;
        }

        switch (kind)
        {
            case TrailKind.Star:
                _trailSelection.RemoveStars = selected;
                break;
            case TrailKind.Aircraft:
                _trailSelection.RemoveAircraft = selected;
                break;
            case TrailKind.Satellite:
                _trailSelection.RemoveSatellites = selected;
                break;
            case TrailKind.Asteroid:
                _trailSelection.RemoveAsteroids = selected;
                break;
            default:
                _trailSelection.RemoveUnknownTrails = selected;
                break;
        }

        foreach (var trail in Frames.SelectMany(f => f.Model.Trails).Where(t => t.Kind == kind))
        {
            trail.IsEnabled = selected;
        }

        RefreshTrailTypeSelection();
    }

    private void NotifyTrailSelections()
    {
        foreach (string property in new[]
        {
            nameof(RemoveStars),
            nameof(StarSelection),
            nameof(RemoveAircraft),
            nameof(RemoveSatellites),
            nameof(RemoveAsteroids),
            nameof(RemoveUnknownTrails),
            nameof(AircraftSelection),
            nameof(SatelliteSelection),
            nameof(AsteroidSelection),
            nameof(UnknownSelection)
        }

        )
        {
            OnPropertyChanged(property);
        }
    }

    private void RefreshTrailTypeSelection()
    {
        QueueUndoCheckpoint();
        InvalidateVideoPreview();
        NotifyTrailSelections();
        foreach (var trail in SelectedTrails)
        {
            trail.RefreshTypeFilter();
        }

        RefreshSelectedPreview();
    }

    private void SelectTrailTypes(bool selectAll)
    {
        if (!CanEdit)
        {
            return;
        }

        _trailSelection.RemoveStars = _trailSelection.RemoveAircraft = _trailSelection.RemoveSatellites = _trailSelection.RemoveAsteroids = _trailSelection.RemoveUnknownTrails = selectAll;
        foreach (var trail in Frames.SelectMany(f => f.Model.Trails))
        {
            trail.IsEnabled = selectAll;
        }

        RefreshTrailTypeSelection();
    }

    private bool IsKindAllowed(TrailKind kind) => kind switch
    {
        TrailKind.Star => RemoveStars,
        TrailKind.Aircraft => RemoveAircraft,
        TrailKind.Satellite => RemoveSatellites,
        TrailKind.Asteroid => RemoveAsteroids,
        _ => RemoveUnknownTrails
    };
    internal static List<TrailCandidate> EffectiveTrails(ImageFrame frame) => frame.Trails.ToList();
    public bool ShowTrailMask
    {
        get => _showTrailMask;
        set
        {
            if (SetProperty(ref _showTrailMask, value))
            {
                RefreshSelectedPreview();
            }
        }
    }

    public bool CanShowCorrectedPreview
    {
        get
        {
            if (SelectedFrame is not { IsFinalImage: false } selected || !selected.Model.TrailsAnalyzed)
            {
                return false;
            }

            string[] paths = GetIncludedPaths();
            int index = Array.FindIndex(paths, p => string.Equals(p, selected.FilePath, StringComparison.OrdinalIgnoreCase));
            if (CanPreviewEndpointStars(selected.Model, paths, index)) { return true; }
            return index > 0 && index < paths.Length - 1 && string.Equals(selected.Model.TrailPreviousPath, paths[index - 1], StringComparison.OrdinalIgnoreCase) && string.Equals(selected.Model.TrailNextPath, paths[index + 1], StringComparison.OrdinalIgnoreCase);
        }
    }

    private static bool CanPreviewEndpointStars(ImageFrame frame, string[] paths, int index)
    {
        if (paths.Length < 3 || !frame.StarsAnalyzed || !frame.Trails.Any(t => t.Kind == TrailKind.Star)) { return false; }
        return (index == 0 && frame.TrailPreviousPath is null && string.Equals(frame.TrailNextPath, paths[1], StringComparison.OrdinalIgnoreCase))
            || (index == paths.Length - 1 && frame.TrailNextPath is null && string.Equals(frame.TrailPreviousPath, paths[^2], StringComparison.OrdinalIgnoreCase));
    }

    public bool ShowCorrectedPreview
    {
        get => _showCorrectedPreview && CanShowCorrectedPreview;
        set
        {
            if (SetProperty(ref _showCorrectedPreview, value))
            {
                RefreshSelectedPreview();
            }
        }
    }

    public double ProgressValue { get => _progressValue; private set => SetProperty(ref _progressValue, value); }
    public string StatusText { get => _statusText; private set => SetProperty(ref _statusText, value); }

    public bool AlignFrames
    {
        get => _alignFrames;
        set
        {
            if (!SetProperty(ref _alignFrames, value))
            {
                return;
            }

            if (!value)
            {
                CropToCommonArea = false;
            }

            if (_showingStackPreview)
            {
                StatusText = GetResourceText("StackOptionsChanged", "Stack again to apply the changed options.");
            }
        }
    }

    private GroundStackingMethod _groundMethod;
    public GroundStackingMethod GroundMethod
    {
        get => _groundMethod;
        set
        {
            if (!Enum.IsDefined(value)) { throw new ArgumentOutOfRangeException(nameof(value)); }
            if (!SetProperty(ref _groundMethod, value)) { return; }
            ++_developRequest;
            _linearFinal = null;
            _linearBefore = null;
            _reconstructed = null;
            _pollutionStackPreview = null;
            _pollutionPreviewCancellation?.Cancel();
            NotifyRegionalStacking();
            if (_showingStackPreview) { StatusText = GetResourceText("StackOptionsChanged", "Stack again to apply the changed options."); }
        }
    }

    private bool _reverseOrder;
    public bool ReverseOrder
    {
        get => _reverseOrder;
        set
        {
            if (SetProperty(ref _reverseOrder, value) && _showingStackPreview)
            {
                StatusText = GetResourceText("StackOptionsChanged", "Stack again to apply the changed options.");
            }
        }
    }

    private bool _cumulativeEnabled;
    public bool CumulativeEnabled { get => _cumulativeEnabled; set => SetProperty(ref _cumulativeEnabled, value); }

    private string _cumulativeDirectory = "";
    public string CumulativeDirectory { get => _cumulativeDirectory; set => SetProperty(ref _cumulativeDirectory, value); }

    private string _cumulativeFormat = "png";
    public string CumulativeFormat { get => _cumulativeFormat; set => SetProperty(ref _cumulativeFormat, value is "jpg" ? "jpg" : "png"); }
    public string[] CumulativeFormats { get; } = ["png", "jpg"];

    private int _cumulativeEvery = 1;
    public int CumulativeEvery { get => _cumulativeEvery; set => SetProperty(ref _cumulativeEvery, Math.Clamp(value, 1, 1000)); }
    public RelayCommand SelectCumulativeFolderCommand { get; }

    public bool CropToCommonArea
    {
        get => _cropToCommonArea;
        set
        {
            if (SetProperty(ref _cropToCommonArea, value && AlignFrames) && _showingStackPreview)
            {
                StatusText = GetResourceText("StackOptionsChanged", "Stack again to apply the changed options.");
            }
        }
    }

    private bool _cometEnabled = false;
    public bool CometEnabled
    {
        get => _cometEnabled;
        set
        {
            if (SetProperty(ref _cometEnabled, value) && _showingStackPreview)
            {
                StatusText = GetResourceText("CometRestack", "Stack again to apply comet settings.");
            }
        }
    }

    private bool _cometBothEnds = false;
    public bool CometBothEnds
    {
        get => _cometBothEnds;
        set
        {
            if (SetProperty(ref _cometBothEnds, value) && _showingStackPreview)
            {
                StatusText = GetResourceText("CometRestack", "Stack again to apply comet settings.");
            }
        }
    }

    private double _cometLength = 70;
    public double CometLength
    {
        get => _cometLength;
        set
        {
            if (SetProperty(ref _cometLength, double.IsFinite(value) ? Math.Clamp(value, 1, 100) : 70) && _showingStackPreview)
            {
                StatusText = GetResourceText("CometRestack", "Stack again to apply comet settings.");
            }
        }
    }

    public bool FillGaps
    {
        get => _fillGaps;
        set
        {
            if (SetProperty(ref _fillGaps, value) && _showingStackPreview)
            {
                StatusText = GetResourceText("StackOptionsChanged", "Stack again to apply the changed options.");
            }
        }
    }

    public AsyncRelayCommand NewProjectCommand { get; }
    public AsyncRelayCommand OpenProjectCommand { get; }
    public AsyncRelayCommand SaveProjectCommand { get; }
    public AsyncRelayCommand AddImagesCommand { get; }
    public AsyncRelayCommand AddFolderCommand { get; }
    public AsyncRelayCommand StackCommand { get; }
    public bool CanProcessTrails => !IsTimelapse && (DetectTrailsCommand.CanExecute(null) || StackCommand.CanExecute(null));
    public AsyncRelayCommand DetectTrailsCommand { get; }
    public AsyncRelayCommand ExportCommand { get; }
    public RelayCommand CancelCommand { get; }
    public RelayCommand SelectAllTrailsCommand { get; }
    public RelayCommand SelectNoTrailsCommand { get; }
    public RelayCommand SystemThemeCommand { get; }
    public RelayCommand LightThemeCommand { get; }
    public RelayCommand DarkThemeCommand { get; }
    public RelayCommand SpanishCommand { get; }
    public RelayCommand EnglishCommand { get; }

    public async Task ImportDroppedPathsAsync(IEnumerable<string> paths) => await ImportPathsAsync(paths);

    public void RemoveFramesFromStack(IEnumerable<FrameItemViewModel> selection)
    {
        if (IsBusy) { return; }
        var removed = selection.Where(frame => !frame.IsFinalImage && Frames.Contains(frame)).Distinct().ToArray();
        if (removed.Length == 0) { return; }

        RecordUndoCheckpoint();
        var beforeRemoval = _undoState;
        int nextIndex = Frames.IndexOf(removed[0]);
        var active = SelectedFrame;
        ++_previewRequest;
        ++_developRequest;
        InvalidatePhotoDevelopment();
        // Completed versions remain available when source frames are removed.
        // Only remove in-memory project entries; source files are never touched.
        foreach (var frame in removed) { Frames.Remove(frame); }
        SelectedPhotos.RemoveAll(frame => removed.Contains(frame));
        var previousSelection = SelectedFrame;
        SelectedFrame = active is not null && Frames.Contains(active)
            ? active
            : Frames.ElementAtOrDefault(Math.Min(nextIndex, Frames.Count - 1)) ?? _stackVersions.LastOrDefault();
        if (SelectedFrame is null)
        {
            PreviewImage = null;
            PreviewPixelWidth = 0;
            _nativePreviewCache = null;
            _showingStackPreview = false;
            SelectedTrails.Clear();
        }
        else if (ReferenceEquals(previousSelection, SelectedFrame))
        {
            RefreshTrailList();
            _ = LoadSelectedPreviewAsync(SelectedFrame);
        }
        NotifyDevelopSelection();
        OnPropertyChanged(nameof(HasFrames));
        NotifyCommandStates();
        StatusText = GetResourceText("FramesRemovedFromStack", "Frames removed from the stack. Original files unchanged.");
        _undoState = beforeRemoval;
        RecordUndoCheckpoint();
    }

    private async Task NewProjectAsync()
    {
        if (!await ConfirmProjectReplacementAsync())
        {
            return;
        }

        _recoveryTimer.Stop();
        await _projectSession.ClearRecoveryAsync();
        _lastRecoveryState = null;
        _restoringUndo = true;
        Frames.Clear();
        SelectedTrails.Clear();
        ResetStudio();
        GroundMethod = GroundStackingMethod.Lighten;
        RestoreRegionalStacking(new());
        ReverseOrder = false;
        CumulativeEnabled = false;
        CumulativeDirectory = "";
        CumulativeFormat = "png";
        CumulativeEvery = 1;
        AlignFrames = false;
        CropToCommonArea = false;
        FillGaps = false;
        CometEnabled = false;
        CometBothEnds = false;
        CometLength = 70;
        RemoveNonStellarTrails = false;
        _previewRequest++;
        SelectedFrame = null;
        PreviewImage = null;
        _nativePreviewCache = null;
        _showingStackPreview = false;
        _trailSelection.RemoveAircraft = _trailSelection.RemoveSatellites = _trailSelection.RemoveAsteroids = _trailSelection.RemoveUnknownTrails = true;
        _trailSelection.RemoveStars = false;
        foreach (string property in new[]
        {
            nameof(RemoveStars),
            nameof(StarSelection),
            nameof(RemoveAircraft),
            nameof(RemoveSatellites),
            nameof(RemoveAsteroids),
            nameof(RemoveUnknownTrails)
        }

        )
        {
            OnPropertyChanged(property);
        }

        _projectPath = null;
        _projectName = null;
        OnPropertyChanged(nameof(ProjectName));
        ProgressValue = 0;
        StatusText = GetResourceText("Ready", "Ready");
        _restoringUndo = false;
        ResetUndoHistory();
        MarkProjectSaved();
        OnPropertyChanged(nameof(HasFrames));
        NotifyCommandStates();
    }

    private async Task AddImagesAsync()
    {
        string[] selected = _dialogs.SelectImages();
        await ImportPathsAsync(selected);
    }

    private async Task AddFolderAsync()
    {
        string? folder = _dialogs.SelectFolder();
        if (folder is not null)
        {
            await ImportPathsAsync([folder]);
        }
    }

    private async Task ImportPathsAsync(IEnumerable<string> paths)
    {
        if (IsBusy)
        {
            return;
        }

        _operationCancellation = new CancellationTokenSource();
        CancellationToken token = _operationCancellation.Token;
        _isImporting = true;
        IsBusy = true;
        ProgressValue = 0;
        IsProgressIndeterminate = true;
        StatusText = GetResourceText("FindingImages", "Finding images…");
        try
        {
            HashSet<string> existing = Frames.Select(frame => frame.FilePath).ToHashSet(StringComparer.OrdinalIgnoreCase);
            string[] files = await Task.Run(() => ExpandPaths(paths).Select(path =>
            {
                token.ThrowIfCancellationRequested();
                return path;
            }).Where(path => existing.Add(path)).OrderBy(path => path, StringComparer.CurrentCultureIgnoreCase).ToArray(), token);
            token.ThrowIfCancellationRequested();
            IsProgressIndeterminate = false;
            int completed = 0;
            foreach (string file in files)
            {
                token.ThrowIfCancellationRequested();
                StatusText = $"{GetResourceText("ImportingImages", "Importing images")} {completed}/{files.Length} · {Path.GetFileName(file)}";
                await ImportFrameAsync(token, file);
                completed++;
                ProgressValue = completed * 100d / files.Length;
                StatusText = $"{GetResourceText("ImportingImages", "Importing images")} {completed}/{files.Length} · {Path.GetFileName(file)}";
            }

            if (SelectedFrame is null)
            {
                SelectedFrame = Frames.FirstOrDefault(frame => frame.Model.State != FrameState.Error);
            }

            OnPropertyChanged(nameof(HasFrames));
            NotifyCommandStates();
            token.ThrowIfCancellationRequested();
            StatusText = GetResourceText("SavingRecovery", "Saving recovery…");
            IsProgressIndeterminate = true;
            await _projectSession.SaveRecoveryAsync(CreateDocument(), token);
            ProgressValue = 100;
            StatusText = $"{Frames.Count:N0} {(Frames.Count == 1 ? GetResourceText("ImportedFrame", "frame loaded") : GetResourceText("ImportedFrames", "frames loaded"))}";
        }
        catch (OperationCanceledException)
        {
            StatusText = GetResourceText("Cancelled", "Cancelled");
        }
        catch (Exception ex)
        {
            _dialogs.ShowError(ex.Message);
            StatusText = "Error al importar";
        }
        finally
        {
            IsProgressIndeterminate = false;
            _operationCancellation.Dispose();
            _operationCancellation = null;
            _isImporting = false;
            IsBusy = false;
            OnPropertyChanged(nameof(HasFrames));
            RefreshSelectedPreview();
        }
    }

    internal async Task LoadSelectedPreviewAsync(FrameItemViewModel selected, bool duringImport = false)
    {
        if (selected.IsFinalImage)
        {
            ShowFinalImage();
            return;
        }

        int request = ++_previewRequest;
        if (TryShowCachedPreview(selected))
        {
            return;
        }
        bool corrected = ShowCorrectedPreview, overlay = ShowTrailMask;
        var trails = EffectiveTrails(selected.Model);
        int? maxDimension = IsActualSize && !duringImport ? null : 2200;
        try
        {
            // Collapse rapid keyboard navigation into the newest requested frame.
            if (!duringImport)
            {
                await Task.Delay(40, CancellationToken.None);
            }

            if (request != _previewRequest)
            {
                return;
            }

            await _previewDecodeGate.WaitAsync(CancellationToken.None);
            BitmapSource bitmap;
            try
            {
                if (request != _previewRequest)
                {
                    return;
                }

                bitmap = await Task.Run(() => RenderSelectedPreview(selected, request, maxDimension, corrected, overlay, trails), CancellationToken.None);
            }
            finally
            {
                _previewDecodeGate.Release();
            }

            PublishSelectedPreview(selected, duringImport, request, maxDimension, bitmap);
        }
        catch (Exception ex)
        {
            if (request == _previewRequest && !IsBusy)
            {
                StatusText = ex.Message;
            }
        }
    }

    private void RefreshSelectedPreview()
    {
        _nativePreviewCache = null;
        if (_showingStackPreview)
        {
            StatusText = GetResourceText("RestackToApply", "Stack again to apply the changed cleaning options.");
            return;
        }

        if (SelectedFrame is not null && !IsBusy)
        {
            _ = LoadSelectedPreviewAsync(SelectedFrame);
        }
    }

    private void RefreshTrailList()
    {
        NotifyTrailSelections();
        OnPropertyChanged(nameof(CanShowCorrectedPreview));
        OnPropertyChanged(nameof(ShowCorrectedPreview));
        SelectedTrails.Clear();
        if (SelectedFrame is null)
        {
            return;
        }

        int index = 0;
        foreach (TrailCandidate trail in SelectedFrame.Model.Trails.Where(t => t.Kind != TrailKind.Star))
        {
            SelectedTrails.Add(new TrailCandidateViewModel(trail, ++index, () =>
            {
                QueueUndoCheckpoint();
                InvalidateVideoPreview();
                SelectedFrame?.RefreshAnalysis();
                NotifyTrailSelections();
                RefreshSelectedPreview();
            }));
        }
    }

    private async Task DetectTrailsAsync()
    {
        string[] paths = GetIncludedPaths();
        if (paths.Length < 3)
        {
            StatusText = GetResourceText("TrailsNeedFrames", "Include at least three consecutive frames.");
            return;
        }

        _operationCancellation = new CancellationTokenSource();
        _previewRequest++;
        IsBusy = true;
        try
        {
            await AnalyzeTrailsCoreAsync(paths, _operationCancellation.Token);
        }
        catch (OperationCanceledException)
        {
            StatusText = GetResourceText("Cancelled", "Cancelled");
        }
        catch (Exception ex)
        {
            StatusText = GetResourceText("TrailAnalysisFailed", "Trail analysis could not be completed.");
            _dialogs.ShowError(ex.Message);
        }
        finally
        {
            _operationCancellation.Dispose();
            _operationCancellation = null;
            IsBusy = false;
            RefreshTrailList();
            _showingStackPreview = false;
            RefreshSelectedPreview();
        }
    }

    private async Task AnalyzeTrailsCoreAsync(string[] paths, CancellationToken token)
    {
        _isAnalyzingTrails = true;
        OnPropertyChanged(nameof(CanBrowse));
        try
        {
            await RunTrailAnalysisAsync(paths, token);
        }
        finally
        {
            _isAnalyzingTrails = false;
            // A late photo decode must not replace the following stack preview.
            ++_previewRequest;
            _nativePreviewCache = null;
            OnPropertyChanged(nameof(CanBrowse));
        }
    }

    private async Task RunTrailAnalysisAsync(string[] paths, CancellationToken token)
    {
        ProgressValue = 0;
        StatusText = TrailAnalysisStatusText(GetResourceText("DetectingTrails", "Detecting trails…"));
        bool includeStars = RemoveStars;
        bool reportAnalysisProgress = true;
        var framesByPath = Frames.ToDictionary(f => f.FilePath, StringComparer.OrdinalIgnoreCase);
        var progress = new Progress<TrailAnalysisProgress>(p =>
        {
            if (!reportAnalysisProgress || token.IsCancellationRequested || !IsBusy)
            {
                return;
            }

            PublishTrailAnalysisProgress(framesByPath, p);
        });
        List<List<TrailCandidate>> results;
        try
        {
            results = await new TrailAnalysisService(_codec).AnalyzeAsync(paths, progress, token, includeStars);
        }
        finally
        {
            reportAnalysisProgress = false;
            foreach (var item in framesByPath.Values)
            {
                item.PendingTrails = null;
            }
        }

        token.ThrowIfCancellationRequested();
        ApplyTrailAnalysis(paths, framesByPath, results, includeStars);
        if (_videoPhaseTotal > 0) { ProgressValue = 100d / _videoPhaseTotal; }
        else { ProgressValue = _stackProgressActive ? 10 : 100; }
        SelectedFrame ??= Frames.FirstOrDefault(f => f.Model.Trails.Count > 0);
        await _projectSession.SaveRecoveryAsync(CreateDocument(), token);
        StatusText = TrailAnalysisStatusText($"{GetResourceText("DetectedTrails", "Candidates detected")}: {results.Sum(r => r.Count)}");
    }

    private bool NeedsTrailAnalysis(string[] paths, ImageFrame[]? corrections)
        => corrections is not null && (StackingCoordinator.GetAnalysisState(paths, corrections) != TrailAnalysisState.Current ||
            (RemoveStars && corrections.Any(f => !f.StarsAnalyzed || f.StarAnalysisVersion != TemporalTrailCleaner.StellarRemovalVersion)));
    internal async Task<ImageFrame[]?> PrepareCorrectionsAsync(string[] paths, CancellationToken token)
    {
        ImageFrame[]? corrections = GetCorrections(paths);
        if (corrections is null)
        {
            return null;
        }

        if (NeedsTrailAnalysis(paths, corrections))
        {
            if (paths.Length < 3)
            {
                throw new InvalidOperationException(GetResourceText("CorrectionNeedsFrames", "Include at least three frames or disable trail correction."));
            }

            await AnalyzeTrailsCoreAsync(paths, token);
        }

        token.ThrowIfCancellationRequested();
        return corrections.Select(f => new ImageFrame { FilePath = f.FilePath, TrailsAnalyzed = f.TrailsAnalyzed, StarsAnalyzed = f.StarsAnalyzed, StarAnalysisVersion = f.StarAnalysisVersion, TrailPreviousPath = f.TrailPreviousPath, TrailNextPath = f.TrailNextPath, Trails = EffectiveTrails(f).Select(t => t.Snapshot()).ToList() }).ToArray();
    }

    internal Task<PixelBuffer> GetStackResultAsync(string[] paths, ImageFrame[]? corrections, IProgress<StackProgress> progress, CancellationToken token) => GetStackResultWithOutputAsync(paths, corrections, progress, token, null);
    private Task<PixelBuffer> GetStackResultWithOutputAsync(string[] paths, ImageFrame[]? corrections, IProgress<StackProgress> progress, CancellationToken token, CumulativeOutput? output)
        => RenderAdvancedStillAsync(paths, corrections, progress, token, output);

    private Task StackWithProgressAsync()
    {
        if (GetIncludedPaths().Length < 1) { return Task.CompletedTask; }
        _linearSignature = null;
        return StackFullResolutionAsync();
    }

    internal async Task StackFullResolutionAsync()
    {
        if (IsTimelapse)
        {
            await GenerateVideoAsync("preview");
            return;
        }

        string[] paths = GetIncludedPaths();
        if (paths.Length == 0)
        {
            return;
        }

        if (CumulativeEnabled && string.IsNullOrWhiteSpace(CumulativeDirectory))
        {
            SelectCumulativeFolderCommand.Execute(null);
            if (string.IsNullOrWhiteSpace(CumulativeDirectory))
            {
                return;
            }
        }

        CaptureRegionalReference();
        _operationCancellation = new CancellationTokenSource();
        IsBusy = true;
        ProgressValue = 0;
        _stackProgressActive = true;
        bool reportStackProgress = true;
        var progress = new Progress<StackProgress>(update =>
        {
            ReportStackProgress(reportStackProgress, update);
        });
        try
        {
            _stackPhasePlan = InitialStackPhasePlan(paths);
            ImageFrame[]? corrections = await PrepareCorrectionsAsync(paths, _operationCancellation.Token);
            ProgressValue = 10;
            StatusText = PreparingStackStatusText();
            var output = CumulativeEnabled ? new CumulativeOutput(_codec, new CumulativeOptions(CumulativeDirectory, CumulativeFormat, CumulativeEvery)) : null;
            PixelBuffer result = await GetStackResultWithOutputAsync(paths, corrections, progress, _operationCancellation.Token, output);
            _operationCancellation.Token.ThrowIfCancellationRequested();
            reportStackProgress = false;
            SetFinalImage(result);
            ProgressValue = 100;
            StatusText = StackCompletionText(paths.Length - (UseEndpointsAsReferences && CanUseEndpointsAsReferences ? 2 : 0));
            if (output is not null)
            {
                StatusText += $" · {output.DirectoryPath}";
            }
        }
        catch (OperationCanceledException)
        {
            StatusText = GetResourceText("Cancelled", "Operation cancelled");
        }
        catch (Exception ex)
        {
            _dialogs.ShowError(ex.Message);
            StatusText = GetResourceText("StackFailed", "Stacking could not be completed");
        }
        finally
        {
            reportStackProgress = false;
            _stackProgressActive = false;
            _stackPhasePlan = null;
            _operationCancellation.Dispose();
            _operationCancellation = null;
            IsBusy = false;
        }
    }

    private async Task ExportAsync()
    {
        string[] paths = GetIncludedPaths();
        if (IsTimelapse && paths.Length > 1)
        {
            await GenerateVideoAsync("mp4");
            return;
        }

        ExportOptions? options = _dialogs.SelectExportOptions(paths);
        if (options is null)
        {
            return;
        }

        if (Frames.Any(f => string.Equals(Path.GetFullPath(f.FilePath), Path.GetFullPath(options.FilePath), StringComparison.OrdinalIgnoreCase)))
        {
            _dialogs.ShowError(GetResourceText("ProtectOriginal", "Choose an output file different from the original images."));
            return;
        }

        if (ShouldExportSinglePhoto(paths)) { await ExportSinglePhotoAsync(paths[0], options); return; }

        CaptureRegionalReference();
        _operationCancellation = new CancellationTokenSource();
        IsBusy = true;
        ProgressValue = 0;
        _stackProgressActive = true;
        bool reportStackProgress = true;
        var progress = new Progress<StackProgress>(update =>
        {
            if (!reportStackProgress)
            {
                return;
            }

            ProgressValue = StackProgressPercent(update);
            StatusText = StillProgressText(update);
        });
        try
        {
            PixelBuffer result = await GetExportStackAsync(paths, progress, _operationCancellation.Token);
            reportStackProgress = false;
            ProgressValue = 99;
            StatusText = GetResourceText("SavingImage", "Saving image…");
            await Task.Run(() =>
            {
                if (SelectedStackSource is { } source)
                {
                    _codec.EncodeLinear(RegionalDevelop.Apply(source, FinalDevelopment, FinalMask, _operationCancellation.Token, FinalRegion), options.FilePath, options.JpegQuality);
                }
                else if (options.Format == ImageExportFormat.Tiff)
                {
                    _codec.EncodeLinear(LinearImage.FromPixels(result), options.FilePath);
                }
                else
                {
                    _codec.Encode(result, options.FilePath, options.JpegQuality);
                }
            }, _operationCancellation.Token);
            ProgressValue = 100;
            StatusText = $"Exportado: {Path.GetFileName(options.FilePath)}";
        }
        catch (OperationCanceledException)
        {
            StatusText = "Operación cancelada";
        }
        catch (Exception ex)
        {
            _dialogs.ShowError(ex.Message);
            StatusText = "No se pudo exportar";
        }
        finally
        {
            reportStackProgress = false;
            _stackProgressActive = false;
            _stackPhasePlan = null;
            _operationCancellation.Dispose();
            _operationCancellation = null;
            IsBusy = false;
        }
    }

    private void Cancel()
    {
        _operationCancellation?.Cancel();
        StatusText = GetResourceText("CancellingOperation", "Cancelling… Waiting for the current image read to finish.");
        CancelCommand.NotifyCanExecuteChanged();
        SelectAllTrailsCommand.NotifyCanExecuteChanged();
        SelectNoTrailsCommand.NotifyCanExecuteChanged();
    }

    private async Task SaveProjectAsync()
    {
        string? path = _projectPath ?? _dialogs.SelectProjectToSave(ProjectName);
        if (path is null)
        {
            return;
        }

        try
        {
            FlushPendingUndo();
            string savedState = CaptureUndoState().Json;
            var document = CreateSavedDocument();
            document.Name = Path.GetFileNameWithoutExtension(path);
            await _projectSession.SaveAsync(document, path, CancellationToken.None);
            ProjectName = document.Name;
            _projectPath = path;
            MarkProjectSaved(savedState);
            if (!HasUnsavedChanges) { await _projectSession.ClearRecoveryAsync(); _lastRecoveryState = null; }
            StatusText = GetResourceText("ProjectSaved", "Project saved") + " · " + Path.GetFileName(path);
        }
        catch (Exception ex)
        {
            _dialogs.ShowError(ex.Message);
        }
    }

    private async Task OpenProjectAsync()
    {
        string? path = _dialogs.SelectProjectToOpen();
        if (path is null)
        {
            return;
        }

        await OpenProjectFileAsync(path);
    }

    public async Task OpenProjectFileAsync(string path)
    {
        if (IsBusy || !await ConfirmProjectReplacementAsync())
        {
            return;
        }

        IsBusy = true;
        try
        {
            ProjectDocument document = await _projectSession.LoadAsync(path, CancellationToken.None);
            Frames.Clear();
            foreach (ImageFrame frame in document.Frames)
            {
                Frames.Add(new FrameItemViewModel(frame));
            }

            _projectPath = string.Equals(path, _projectSession.RecoveryPath, StringComparison.OrdinalIgnoreCase) ? null : path;
            ProjectName = document.Name;
            LoadStudio(document);
            GroundMethod = document.Stacking.GroundMethod ?? (document.Advanced.Improved ? GroundStackingMethod.RejectionMean : GroundStackingMethod.Lighten);
            RestoreRegionalStacking(document.Stacking);
            ReverseOrder = document.Stacking.ReverseOrder;
            CumulativeEnabled = document.Stacking.CumulativeEnabled;
            CumulativeDirectory = document.Stacking.CumulativeDirectory;
            CumulativeFormat = document.Stacking.CumulativeFormat;
            CumulativeEvery = document.Stacking.CumulativeEvery;
            AlignFrames = document.Stacking.AlignFrames;
            CropToCommonArea = document.Stacking.CropToCommonArea;
            CometEnabled = document.Stacking.CometEnabled;
            CometBothEnds = document.Stacking.CometBothEnds;
            CometLength = document.Stacking.CometLength;
            FillGaps = document.Stacking.FillGaps;
            RemoveNonStellarTrails = document.Stacking.RemoveNonStellarTrails;
            UseEndpointsAsReferences = document.Stacking.UseEndpointsAsReferences;
            _trailSelection.RemoveStars = document.Stacking.RemoveStars;
            foreach (var star in Frames.SelectMany(f => f.Model.Trails).Where(t => t.Kind == TrailKind.Star))
            {
                star.IsEnabled = _trailSelection.RemoveStars;
            }
            _trailSelection.RemoveAircraft = document.Stacking.RemoveAircraft;
            _trailSelection.RemoveSatellites = document.Stacking.RemoveSatellites;
            _trailSelection.RemoveAsteroids = document.Stacking.RemoveAsteroids;
            _trailSelection.RemoveUnknownTrails = document.Stacking.RemoveUnknownTrails;
            foreach (string property in new[]
            {
                nameof(RemoveStars),
                nameof(StarSelection),
                nameof(RemoveAircraft),
                nameof(RemoveSatellites),
                nameof(RemoveAsteroids),
                nameof(RemoveUnknownTrails)
            }

            )
            {
                OnPropertyChanged(property);
            }

            LoadStackVersions(document);
            _showingStackPreview = false;
            SelectOpenedProjectFrame();
            OnPropertyChanged(nameof(HasFrames));
            StatusText = $"Proyecto abierto · {Frames.Count:N0} fotogramas";
            ResetUndoHistory();
            MarkProjectSaved();
            _lastRecoveryState = null;
            if (_projectPath is null)
            {
                _savedProjectState = "";
                RefreshProjectState(CaptureUndoState().Json);
                StatusText = GetResourceText("ProjectRecovered", "Recovered project. Save it to keep your changes.");
            }
            else { await _projectSession.ClearRecoveryAsync(); }
        }
        catch (Exception ex)
        {
            _dialogs.ShowError(ex.Message);
        }
        finally
        {
            IsBusy = false;
            RefreshTrailList();
            RefreshSelectedPreview();
        }
    }

    internal ProjectDocument CreateDocument()
    {
        var document = new ProjectDocument
        {
            Name = ProjectName,
            Timelapse = Timelapse,
            Advanced = Advanced,
            Sky = Sky,
            Develop = _finalDevelopment.Full,
            StackVersions = _stackVersions.Select(f => f.StackVersion!).ToList(),
            Development = _finalDevelopment
        };
        document.Frames.AddRange(Frames.Select(frame => frame.Model));
        document.Stacking.GroundMethod = GroundMethod;
        document.Stacking.SkyMethod = SkyMethod;
        document.Stacking.ReferenceFramePath = UsesReferenceFrame ? ReferenceFramePath : "";
        document.Stacking.ReverseOrder = ReverseOrder;
        document.Stacking.CumulativeEnabled = CumulativeEnabled;
        document.Stacking.CumulativeDirectory = CumulativeDirectory;
        document.Stacking.CumulativeFormat = CumulativeFormat;
        document.Stacking.CumulativeEvery = CumulativeEvery;
        document.Stacking.AlignFrames = AlignFrames;
        document.Stacking.CropToCommonArea = CropToCommonArea;
        document.Stacking.CometEnabled = CometEnabled;
        document.Stacking.CometBothEnds = CometBothEnds;
        document.Stacking.CometLength = CometLength;
        document.Stacking.FillGaps = FillGaps;
        document.Stacking.RemoveNonStellarTrails = RemoveNonStellarTrails;
        document.Stacking.UseEndpointsAsReferences = UseEndpointsAsReferences;
        document.Stacking.RemoveStars = RemoveStars;
        document.Stacking.RemoveAircraft = RemoveAircraft;
        document.Stacking.RemoveSatellites = RemoveSatellites;
        document.Stacking.RemoveAsteroids = RemoveAsteroids;
        document.Stacking.RemoveUnknownTrails = RemoveUnknownTrails;
        return document;
    }

    private IEnumerable<FrameItemViewModel> GetAvailableFrames() => Frames.Where(frame => frame.IsIncluded && frame.Model.State != FrameState.Error && File.Exists(frame.FilePath));
    private string[] GetIncludedPaths() => GetAvailableFrames().Select(frame => frame.FilePath).ToArray();
    private ImageFrame[]? GetCorrections(string[] paths) => RemoveNonStellarTrails ? paths.Select(p => Frames.First(f => f.FilePath == p).Model).ToArray() : null;
    private void SelectProcessingFrame(string path)
    {
        FrameItemViewModel? frame = Frames.FirstOrDefault(candidate => string.Equals(candidate.FilePath, path, StringComparison.OrdinalIgnoreCase));
        if (frame is not null)
        {
            SelectedFrame = frame;
        }
    }

    internal static IEnumerable<string> ExpandPaths(IEnumerable<string> paths)
    {
        foreach (string rawPath in paths)
        {
            string path = Path.GetFullPath(rawPath);
            if (File.Exists(path) && SupportedExtensions.Contains(Path.GetExtension(path)))
            {
                yield return path;
            }
            else if (Directory.Exists(path))
            {
                foreach (string file in Directory.EnumerateFiles(path, "*", SearchOption.AllDirectories).Where(file => SupportedExtensions.Contains(Path.GetExtension(file))))
                {
                    yield return Path.GetFullPath(file);
                }
            }
        }
    }

    private void ApplyLanguage(string language)
    {
        _languageService.Apply(language);
        OnPropertyChanged(nameof(ProjectName));
        OnPropertyChanged(nameof(StudioLanguage));
        NotifySkyNoiseReport();
        NotifyRegionalStacking();
        if (SelectedFrame is not null)
        {
            _ = LoadPhotoExifAsync(SelectedFrame);
        }

        RefreshDimensions();
        foreach (var frame in Frames)
        {
            frame.RefreshAnalysis();
        }

        foreach (var version in _stackVersions) { version.RefreshName(); }
        StatusText = GetResourceText("Ready", "Ready");
    }

    private static string GetResourceText(string key, string fallback) => System.Windows.Application.Current.TryFindResource(key) as string ?? fallback;
    private void NotifyCommandStates()
    {
        OnPropertyChanged(nameof(CanGenerateVideo));
        NotifyTimelapseCommands();
        UndoCommand?.NotifyCanExecuteChanged();
        System.Windows.Input.CommandManager.InvalidateRequerySuggested();
        NewProjectCommand.NotifyCanExecuteChanged();
        DetectTrailsCommand.NotifyCanExecuteChanged();
        OpenProjectCommand.NotifyCanExecuteChanged();
        SaveProjectCommand.NotifyCanExecuteChanged();
        AddImagesCommand.NotifyCanExecuteChanged();
        AddFolderCommand.NotifyCanExecuteChanged();
        SelectCumulativeFolderCommand.NotifyCanExecuteChanged();
        EditStackingMaskCommand.NotifyCanExecuteChanged();
        StackCommand.NotifyCanExecuteChanged();
        ExportCommand.NotifyCanExecuteChanged();
        CancelCommand.NotifyCanExecuteChanged();
        SelectAllTrailsCommand.NotifyCanExecuteChanged();
        SelectNoTrailsCommand.NotifyCanExecuteChanged();
    }

    private void OnFramesChanged(object? sender, System.Collections.Specialized.NotifyCollectionChangedEventArgs e)
    {
        UpdateFrameNumbers(e);
        SubscribeFrameChanges(e);
        if (e.Action == System.Collections.Specialized.NotifyCollectionChangedAction.Reset)
        {
            ClearStillStackCache();
            DisplayFrames.Clear();
            _stackVersions.Clear();
            ReferenceFramePath = "";
            _finalImage = null;
            _finalFrame = null;
        }
        else if (e.Action == System.Collections.Specialized.NotifyCollectionChangedAction.Add && e.NewItems is not null)
        {
            int index = e.NewStartingIndex;
            foreach (FrameItemViewModel frame in e.NewItems)
            {
                DisplayFrames.Insert(index++, frame);
            }
        }
        else if (e.Action == System.Collections.Specialized.NotifyCollectionChangedAction.Remove && e.OldItems is not null)
        {
            foreach (FrameItemViewModel frame in e.OldItems) { DisplayFrames.Remove(frame); }
        }
        else
        {
            DisplayFrames.Clear();
            foreach (var frame in Frames)
            {
                DisplayFrames.Add(frame);
            }

            foreach (var version in _stackVersions) { DisplayFrames.Add(version); }
        }

        RefreshDimensions();
    }

    private readonly HashSet<FrameItemViewModel> _observedFrames = [];

    private void UpdateFrameNumbers(NotifyCollectionChangedEventArgs e)
    {
        int firstIndex = e.Action == NotifyCollectionChangedAction.Add ? e.NewStartingIndex : 0;
        for (int i = Math.Max(0, firstIndex); i < Frames.Count; i++)
        {
            Frames[i].FrameNumber = i + 1;
        }
    }

    private void SubscribeFrameChanges(NotifyCollectionChangedEventArgs e)
    {
        IEnumerable<FrameItemViewModel> removed = e.OldItems?.Cast<FrameItemViewModel>() ?? [];
        if (e.Action == NotifyCollectionChangedAction.Reset) { removed = _observedFrames.ToArray(); }
        foreach (var frame in removed)
        {
            frame.PropertyChanged -= OnFrameEditChanged;
            _observedFrames.Remove(frame);
        }
        if (e.NewItems is null) { return; }
        foreach (FrameItemViewModel frame in e.NewItems)
        {
            if (_observedFrames.Add(frame)) { frame.PropertyChanged += OnFrameEditChanged; }
        }
    }

    private void OnFrameEditChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName != nameof(FrameItemViewModel.IsIncluded)) { return; }
        QueueUndoCheckpoint();
        RefreshDimensions();
        NotifyDevelopSelection();
    }

    private void ReportStackProgress(bool reportStackProgress, StackProgress update)
    {
        if (!reportStackProgress || !IsBusy || _operationCancellation?.IsCancellationRequested != false)
        {
            return;
        }

        ProgressValue = StackProgressPercent(update);
        StatusText = StillProgressText(update);
        if (update.PreparingAlignment && update.Details is null)
        {
            StatusText = $"{GetResourceText("PreparingSequenceCrop", "Preparing common crop")} · {update.Completed}/{update.Total}";
        }

        SelectProcessingFrame(update.CurrentPath);
        if (update.Preview is not null)
        {
            ++_previewRequest;
            _showingStackPreview = true;
            PreviewPixelWidth = update.NativePixelWidth > 0 ? update.NativePixelWidth : update.Preview.Width;
            PreviewImage = _codec.ToBitmapSource(update.Preview);
        }
    }

    private void ApplyTrailAnalysis(string[] paths, Dictionary<string, FrameItemViewModel> framesByPath, List<List<TrailCandidate>> results, bool includeStars)
    {
        for (int i = 0; i < paths.Length; i++)
        {
            FrameItemViewModel item = framesByPath[paths[i]];
            ImageFrame frame = item.Model;
            frame.Trails = results[i];
            foreach (var trail in frame.Trails)
            {
                trail.IsEnabled = IsKindAllowed(trail.Kind);
            }

            frame.TrailsAnalyzed = true;
            frame.StarsAnalyzed = includeStars;
            frame.StarAnalysisVersion = includeStars ? TemporalTrailCleaner.StellarRemovalVersion : 0;
            frame.TrailPreviousPath = i > 0 ? paths[i - 1] : null;
            frame.TrailNextPath = i + 1 < paths.Length ? paths[i + 1] : null;
            item.RefreshAnalysis();
        }
    }

    private void PublishSelectedPreview(FrameItemViewModel selected, bool duringImport, int request, int? maxDimension, BitmapSource bitmap)
    {
        if (request == _previewRequest && ReferenceEquals(SelectedFrame, selected) && (CanBrowse || duringImport))
        {
            PreviewPixelWidth = selected.Model.PixelWidth > 0 ? selected.Model.PixelWidth : bitmap.PixelWidth;
            PreviewImage = bitmap;
            if (maxDimension is null)
            {
                _nativePreviewCache = bitmap;
                _nativePreviewPath = selected.FilePath;
            }

            _showingStackPreview = false;
        }
    }

    private BitmapSource RenderSelectedPreview(FrameItemViewModel selected, int request, int? maxDimension, bool corrected, bool overlay, IReadOnlyList<TrailCandidate> trails)
    {
        if (RenderDevelopedPhotoPreview(selected, maxDimension, corrected, overlay, trails) is { } developedPreview)
        {
            return developedPreview;
        }
        PixelBuffer ReadPreview(string path) => maxDimension is null ? _codec.Decode(path) : _previewFrames.Get(path);
        PixelBuffer image = ReadPreview(selected.FilePath);
        if (request != _previewRequest)
        {
            return _codec.ToBitmapSource(image);
        }

        if (corrected) { image = CorrectPhotoPreview(selected.Model, image, trails, ReadPreview); }

        if (!selected.Model.Development.IsNeutral || PollutionSettings(IsTimelapse).Enabled)
        {
            var source = RegionalDevelop.Apply(LinearImage.FromPixels(image), selected.Model.Development, PhotoDevelopMask(selected), CancellationToken.None);
            ApplyPhotoLightPollution(source, selected);
            image = source.ToPixels();
        }
        return _codec.ToBitmapSource(overlay ? TemporalTrailCleaner.Overlay(image, trails) : image);
    }

    private static PixelBuffer CorrectPhotoPreview(ImageFrame frame, PixelBuffer image, IReadOnlyList<TrailCandidate> trails, Func<string, PixelBuffer> read)
    {
        if (frame.TrailsAnalyzed && frame.TrailPreviousPath is string previous && frame.TrailNextPath is string next)
        {
            return TemporalTrailCleaner.Correct(read(previous), image, read(next), trails, CancellationToken.None);
        }
        string? referencePath = frame.TrailPreviousPath ?? frame.TrailNextPath;
        var reference = referencePath is null ? image : read(referencePath);
        return frame.StarsAnalyzed ? TemporalTrailCleaner.CorrectStars(image, trails, CancellationToken.None, reference) : image;
    }

    private async Task ImportFrameAsync(CancellationToken token, string file)
    {
        try
        {
            var (metadata, balance) = await Task.Run(() => (_codec.ReadMetadata(file), PhotoExif.ReadWhiteBalance(file)), token);
            token.ThrowIfCancellationRequested();
            var model = new ImageFrame
            {
                FilePath = file,
                PixelWidth = metadata.Width,
                PixelHeight = metadata.Height,
                ColorProfile = metadata.ColorProfile,
                CapturedAt = metadata.LastModified
            };
            balance?.Attach(model.Development);
            var item = new FrameItemViewModel(model);
            Frames.Add(item);
            if (SelectedFrame is null)
            {
                SelectedFrame = item;
                await LoadSelectedPreviewAsync(item, duringImport: true);
            }
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception)
        {
            var model = new ImageFrame
            {
                FilePath = file,
                State = FrameState.Error
            };
            Frames.Add(new FrameItemViewModel(model));
        }
    }

    private void PublishTrailAnalysisProgress(Dictionary<string, FrameItemViewModel> framesByPath, TrailAnalysisProgress p)
    {
        if (_videoPhaseTotal > 0) { ProgressValue = Math.Max(ProgressValue, p.Completed * 100d / p.Total / _videoPhaseTotal); }
        else { ProgressValue = _stackProgressActive ? Math.Max(ProgressValue, p.Completed * 10d / p.Total) : p.Completed * 100d / p.Total; }
        if (p.FrameTrails is not null && framesByPath.TryGetValue(p.CurrentPath, out var updated))
        {
            updated.PendingTrails = p.FrameTrails;
        }

        string phaseKey = p.Phase switch
        {
            TrailAnalysisPhase.Reading => "ReadingTrailFrame",
            TrailAnalysisPhase.RecoveringGaps => "RecoveringTrailGaps",
            TrailAnalysisPhase.CheckingContinuity => "CheckingTrailContinuity",
            TrailAnalysisPhase.Completed => "FinishingTrailAnalysis",
            _ => "DetectingTrails"
        };
        StatusText = TrailAnalysisStatusText($"{GetResourceText(phaseKey, phaseKey)} · {p.Completed}/{p.Total} · {Path.GetFileName(p.CurrentPath)} · {GetResourceText("DetectedTrails", "Candidates")}: {p.Candidates}");
    }

    private bool TryShowCachedPreview(FrameItemViewModel selected)
    {
        if (_nativePreviewCache is not null && _nativePreviewPath == selected.FilePath)
        {
            PreviewPixelWidth = _nativePreviewCache.PixelWidth;
            PreviewImage = _nativePreviewCache;
            return true;
        }
        return false;
    }

    private static readonly HashSet<string> UndoSettingsProperties = [nameof(SkyMethod), nameof(GroundMethod), nameof(AlignFrames), nameof(CropToCommonArea), nameof(RemoveNonStellarTrails), nameof(UseEndpointsAsReferences), nameof(ReverseOrder), nameof(FillGaps), nameof(CometEnabled), nameof(CometBothEnds), nameof(CometLength), nameof(CumulativeEnabled), nameof(CumulativeDirectory), nameof(CumulativeFormat), nameof(CumulativeEvery)];

    private void OnSharedSettingsChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(ProjectName)) { OnPropertyChanged(nameof(WindowTitle)); }
        if (e.PropertyName is not null && UndoSettingsProperties.Contains(e.PropertyName)) { QueueUndoCheckpoint(); }
        if (e.PropertyName is nameof(AlignFrames) or nameof(CropToCommonArea) or nameof(RemoveNonStellarTrails) or nameof(UseEndpointsAsReferences))
        {
            InvalidateVideoPreview();
        }
    }
}




