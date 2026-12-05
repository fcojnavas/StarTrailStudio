using System.Diagnostics;
using System.IO;
using StarTrailStudio.App.Services;
using StarTrailStudio.App.ViewModels;
using StarTrailStudio.Core.Models;
using StarTrailStudio.Imaging;
using StarTrailStudio.Infrastructure;

namespace StarTrailStudio.Tests;

internal static partial class Program
{
    private static void TestGlobalStarSelectionOnUiThread()
    {
        string directory = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "../../../../../artifacts/global-star-selection"));
        Directory.CreateDirectory(directory);
        var codec = new WpfImageCodec();
        string imagePath = Path.Combine(directory, "dense-stars.png");
        var pixels = new byte[1024 * 1024 * 4];
        for (int p = 0; p < 1024 * 1024; p++) { pixels[p * 4 + 3] = 255; }
        var image = new PixelBuffer(1024, 1024, pixels);
        var stars = Enumerable.Range(0, 10_000).Select(i => new TrailCandidate
        {
            Kind = TrailKind.Star, X1 = (10 + i % 100 * 10) / 1024d, X2 = (10 + i % 100 * 10) / 1024d,
            Y1 = (10 + i / 100 * 10) / 1024d, Y2 = (10 + i / 100 * 10) / 1024d,
            Radius = 1.5 / 1024, IsEnabled = false
        }).ToList();
        foreach (var star in stars) { SetPixel(image, (int)(star.X1 * 1024), (int)(star.Y1 * 1024), 180); }
        codec.Encode(image, imagePath);
        var aircraft = new TrailCandidate { Kind = TrailKind.Aircraft, X1 = .1, X2 = .9, Y1 = .5, Y2 = .5, Radius = .002 };
        var model = new ImageFrame { FilePath = imagePath, PixelWidth = 1024, PixelHeight = 1024, TrailsAnalyzed = true, StarsAnalyzed = true, Trails = stars.Append(aircraft).ToList() };
        var vm = new MainWindowViewModel(codec, new DialogService(), new ProjectSessionService(), new ThemeService(), new LanguageService());
        vm.ShowTrailMask = false;
        var item = new FrameItemViewModel(model);
        vm.Frames.Add(item);
        var timer = Stopwatch.StartNew();
        vm.SelectedFrame = item;
        Assert(vm.SelectedTrails.Count == 1 && vm.SelectedTrails[0].Kind == TrailKind.Aircraft, "10,000 stars created individual review controls.");
        Assert(!vm.SelectedTrails[0].KindOptions.Any(k => k.Kind == TrailKind.Star), "Individual trail classification offers the global star category.");
        AssertGlobalStarToggles(vm, stars, aircraft);
        Console.WriteLine($"10,000 stars: one review row; selection and toggles {timer.ElapsedMilliseconds} ms.");
        SaveDenseStarUiProject(directory, imagePath, model);
        vm.SelectedFrame = null;
    }

    private static void AssertGlobalStarToggles(MainWindowViewModel vm, List<TrailCandidate> stars, TrailCandidate aircraft)
    {
        vm.StarSelection = true;
        Assert(vm.RemoveStars && stars.All(t => t.IsEnabled) && vm.SelectedTrails.Count == 1, "Global star selection did not enable all masks without adding controls.");
        vm.StarSelection = false;
        Assert(!vm.RemoveStars && stars.All(t => !t.IsEnabled) && aircraft.IsEnabled, "Global star deselection changed another trail type.");
        vm.SelectAllTrailsCommand.Execute(null);
        Assert(vm.StarSelection && stars.All(t => t.IsEnabled), "Select-all omitted the global stars option.");
        vm.SelectNoTrailsCommand.Execute(null);
        Assert(!vm.StarSelection && stars.All(t => !t.IsEnabled) && !aircraft.IsEnabled, "Select-none retained stars.");
    }

    private static void SaveDenseStarUiProject(string directory, string imagePath, ImageFrame model)
    {
        var paths = Enumerable.Range(0, 3).Select(i => Path.Combine(directory, $"frame-{i}.png")).ToArray();
        var frames = new List<ImageFrame>();
        for (int i = 0; i < paths.Length; i++)
        {
            File.Copy(imagePath, paths[i], true);
            frames.Add(new ImageFrame
            {
                FilePath = paths[i], PixelWidth = 1024, PixelHeight = 1024, TrailsAnalyzed = true, StarsAnalyzed = true,
                Trails = model.Trails.Select(t => t.Snapshot()).ToList(),
                TrailPreviousPath = i > 0 ? paths[i - 1] : null, TrailNextPath = i + 1 < paths.Length ? paths[i + 1] : null
            });
        }
        var document = new ProjectDocument { Name = "10,000 stars per frame", Frames = frames };
        document.Stacking.RemoveNonStellarTrails = true;
        document.Stacking.RemoveAircraft = false;
        document.Stacking.RemoveStars = false;
        // UI verification uses this synthetic project only; the original fixture stays untouched.
        Task.Run(() => new ProjectDocumentStore().SaveAsync(document, Path.Combine(directory, "dense-stars.stproj"))).GetAwaiter().GetResult();
    }
}
