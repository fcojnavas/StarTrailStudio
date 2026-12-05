using System.IO;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Threading;
using StarTrailStudio.App;
using StarTrailStudio.App.Services;
using StarTrailStudio.App.ViewModels;
using StarTrailStudio.Core.Models;
using StarTrailStudio.Imaging;
using StarTrailStudio.Processing;

namespace StarTrailStudio.Tests;

internal static partial class Program
{
    private static Task RunUndoTestsAsync()
    {
        var completion = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var thread = new Thread(() =>
        {
            string directory = Path.Combine(Path.GetTempPath(), "StarTrailStudio-undo-" + Guid.NewGuid().ToString("N"));
            try
            {
                SynchronizationContext.SetSynchronizationContext(new DispatcherSynchronizationContext());
                var app = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
                LoadTestResources(app);
                Directory.CreateDirectory(directory);
                TestUndoEdits(directory);
                TestAutoToneUndo(directory);
                TestUndoMenuAndMasks(directory);
                TestUndoSelectionAndProject(directory);
                app.Shutdown();
                completion.SetResult();
            }
            catch (Exception ex) { completion.SetException(ex); }
            finally { if (Directory.Exists(directory)) { Directory.Delete(directory, true); } }
        });
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        return completion.Task;
    }

    private static MainWindowViewModel UndoModel(string directory)
    {
        var codec = new WpfImageCodec();
        var model = new MainWindowViewModel(codec, new StackPreviewDialogs(), new ProjectSessionService(Path.Combine(directory, "recovery.stproj")), new ThemeService(), new LanguageService());
        for (int i = 0; i < 3; i++)
        {
            string path = Path.Combine(directory, i + ".png");
            codec.Encode(new PixelBuffer(2, 1, [30, 40, 50, 255, 60, 70, 80, 255]), path);
            model.Frames.Add(new FrameItemViewModel(new ImageFrame { FilePath = path, PixelWidth = 2, PixelHeight = 1,
                Trails = [new TrailCandidate { Kind = TrailKind.Satellite, IsEnabled = true }] }));
        }
        model.SelectedFrame = model.Frames[0];
        model.ResetUndoHistory();
        return model;
    }

    private static void TestUndoEdits(string directory)
    {
        var model = UndoModel(directory);
        var frames = model.Frames.ToArray();
        var files = frames.Select(f => File.ReadAllBytes(f.FilePath)).ToArray();
        var source = new LinearImage(2, 1);
        new float[] { .05f, .1f, .15f, .2f, .25f, .3f }.CopyTo(source.Data, 0);
        var before = RegionalDevelop.Apply(source, model.ActiveDevelopment, model.Sky, CancellationToken.None).Data.ToArray();
        Assert(!model.UndoCommand.CanExecute(null), "Empty undo history is enabled.");
        model.Develop.Exposure = 1;
        model.DevelopChanged();
        model.UndoCommand.Execute(null);
        var restored = RegionalDevelop.Apply(source, model.ActiveDevelopment, model.Sky, CancellationToken.None).Data;
        Assert(before.SequenceEqual(restored) && model.Develop.Exposure == 0, "Undo did not restore exact developed samples.");
        Assert(!model.UndoCommand.CanExecute(null), "Undo recorded its own changes.");
        model.Develop.Exposure = 2;
        model.DevelopChanged();
        model.RecordUndoCheckpoint();
        model.ResetDevelop();
        model.UndoCommand.Execute(null);
        Assert(Math.Abs(model.Develop.Exposure - 2) < 1e-12, "Reset development could not be undone.");
        model.ResetUndoHistory();
        model.SynchronizeDevelop();
        Assert(Math.Abs(frames[1].Model.Development.Full.Exposure - 2) < 1e-12, "Synchronization setup failed.");
        model.UndoCommand.Execute(null);
        Assert(Math.Abs(frames[0].Model.Development.Full.Exposure - 2) < 1e-12 && frames.Skip(1).All(f => f.Model.Development.Full.Exposure == 0), "Synchronization was not undone as one edit.");
        model.ResetUndoHistory();
        model.SelectedTrails[0].Kind = TrailKind.Aircraft;
        model.UndoCommand.Execute(null);
        Assert(frames[0].Model.Trails[0].Kind == TrailKind.Satellite, "Undo did not restore trail classification.");
        model.SelectNoTrailsCommand.Execute(null);
        model.UndoCommand.Execute(null);
        Assert(frames.All(f => f.Model.Trails[0].IsEnabled), "Bulk trail selection was not restored.");
        frames[1].IsIncluded = false;
        model.UndoCommand.Execute(null);
        Assert(frames[1].IsIncluded && frames[1].Model.State == FrameState.Ready, "Frame inclusion was not restored.");
        model.RemoveFramesFromStack([frames[0], frames[2]]);
        model.UndoCommand.Execute(null);
        Assert(model.Frames.SequenceEqual(frames) && model.DisplayFrames.SequenceEqual(frames) && model.SelectedFrame == frames[0], "Undo did not restore removed rows in their original order.");
        model.ResetUndoHistory();
        model.AlignFrames = true;
        model.CropToCommonArea = true;
        model.RecordUndoCheckpoint();
        model.AlignFrames = false;
        model.UndoCommand.Execute(null);
        Assert(model.AlignFrames && model.CropToCommonArea, "Dependent stacking settings were not restored together.");
        model.ResetUndoHistory();
        model.Timelapse.Fps = 30;
        model.StudioChanged("Timelapse.Fps");
        model.RecordUndoCheckpoint();
        model.IsBusy = true;
        model.UndoCommand.Execute(null);
        Assert(!model.UndoCommand.CanExecute(null) && model.Timelapse.Fps == 30, "Undo was allowed during processing.");
        model.IsBusy = false;
        model.UndoCommand.Execute(null);
        Assert(model.Timelapse.Fps == 25, "Timelapse settings were not restored.");
        Assert(frames.Select((f, i) => File.ReadAllBytes(f.FilePath).SequenceEqual(files[i])).All(equal => equal), "Undo changed source files.");
        // Starting an empty project also establishes a new undo boundary.
        model.Frames.Clear();
        model.NewProjectCommand.Execute(null);
        Assert(!model.UndoCommand.CanExecute(null), "New project retained old history.");
        WaitDevelopPreview(model);
    }

    private static void TestUndoMenuAndMasks(string directory)
    {
        var model = UndoModel(directory);
        var window = new MainWindow { DataContext = model };
        try
        {
            var key = window.InputBindings.OfType<KeyBinding>().Single(k => k.Key == Key.Z && k.Modifiers == ModifierKeys.Control);
            Assert(key.Command == ApplicationCommands.Undo, "Ctrl+Z is not bound to Undo.");
            Assert(!ApplicationCommands.Undo.CanExecute(null, window), "Window undo enabled without edits.");
            model.CometEnabled = true;
            Assert(ApplicationCommands.Undo.CanExecute(null, window), "Window undo did not become available.");
            ApplicationCommands.Undo.Execute(null, window);
            Assert(!model.CometEnabled, "Routed Undo did not restore the option.");
            foreach (string language in new[] { "es", "en" })
            {
                new LanguageService().Apply(language);
                Assert(window.TryFindResource("Undo") as string == (language == "es" ? "_Deshacer" : "_Undo"), "Undo localization is missing.");
            }
            new LanguageService().Apply("es");
            var codec = new WpfImageCodec();
            var mask = new SkyMask { Polygon = [new(0, 0), new(1, 0), new(1, .5), new(0, .5)] };
            var pixels = SkyMaskRasterizer.Rasterize(mask, 8, 8);
            var editor = new MaskEditorWindow(codec.ToBitmapSource(new PixelBuffer(2, 1, [0, 0, 0, 255, 0, 0, 0, 255])), mask);
            try
            {
                var root = (DockPanel)editor.Content;
                var tools = root.Children.OfType<WrapPanel>().Single();
                tools.Children.OfType<Button>().Single(b => (string)b.Content == "Invertir").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                tools.Children.OfType<Button>().Single(b => (string)b.Content == "Vaciar").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                ApplicationCommands.Undo.Execute(null, editor);
                Assert(editor.Result.Inverted && editor.Result.Polygon.Count == 4, "Undo clear did not restore the complete mask.");
                ApplicationCommands.Undo.Execute(null, editor);
                Assert(pixels.SequenceEqual(SkyMaskRasterizer.Rasterize(editor.Result, 8, 8)), "Mask undo did not restore coverage exactly.");
                Assert(!ApplicationCommands.Undo.CanExecute(null, editor), "Mask history did not become empty.");
                Assert(!mask.Inverted && mask.Polygon.Count == 4, "Mask editor altered its input.");
            }
            finally { editor.Close(); }
            model.ResetUndoHistory();
            WaitDevelopPreview(model);
        }
        finally { window.Close(); }
    }

    private static void TestUndoSelectionAndProject(string directory)
    {
        var model = UndoModel(directory);
        var mask = new SkyMask { Polygon = [new(0, 0), new(1, 0), new(1, .5), new(0, .5)] };
        model.Frames[0].Model.DevelopMask = mask;
        model.Frames[0].Model.Development.Sky.Exposure = .75;
        model.ResetUndoHistory();
        var window = new MainWindow { DataContext = model };
        try
        {
            model.SelectDevelopTarget(DevelopTarget.Sky);
            PumpSelectionTask(model.BeginDevelopSelectionAsync());
            model.RecordUndoCheckpoint();
            var original = SkyMaskRasterizer.Rasterize(mask, 8, 8);
            var host = (Grid)window.FindName("SelectionToolbarHost");
            var tools = host.Children.OfType<WrapPanel>().Single();
            var invert = tools.Children.OfType<StackPanel>().SelectMany(p => p.Children.OfType<Button>()).Single(b => System.Windows.Automation.AutomationProperties.GetAutomationId(b) == "DevelopSelectionInvert");
            invert.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Assert(ApplicationCommands.Undo.CanExecute(null, window), "Local mask undo was not enabled.");
            ApplicationCommands.Undo.Execute(null, window);
            Assert(original.SequenceEqual(SkyMaskRasterizer.Rasterize(model.EditingDevelopMask!, 8, 8)), "Window undo did not target the mask being edited.");
            Assert(model.DevelopTarget == DevelopTarget.Sky && Math.Abs(model.Develop.Exposure - .75) < 1e-12, "Local mask undo changed project development.");
            invert.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            model.ApplyDevelopMaskToAll = true;
            PumpSelectionTask(model.AcceptDevelopSelectionAsync());
            Assert(model.Frames.All(f => f.Model.DevelopMask?.Inverted == true), "Mask propagation setup failed.");
            model.UndoCommand.Execute(null);
            Assert(original.SequenceEqual(SkyMaskRasterizer.Rasterize(model.Frames[0].Model.DevelopMask!, 8, 8)) &&
                model.Frames.Skip(1).All(f => f.Model.DevelopMask is null), "Accepted mask propagation was not undone as one action.");
            Assert(model.DevelopTarget == DevelopTarget.Sky, "Undo lost the active development region.");
            string projectPath = Path.Combine(directory, "boundary.stproj");
            PumpSelectionTask(new ProjectSessionService().SaveAsync(model.CreateDocument(), projectPath, CancellationToken.None));
            model.CometEnabled = true;
            model.RecordUndoCheckpoint();
            PumpSelectionTask(model.OpenProjectFileAsync(projectPath));
            Assert(!model.UndoCommand.CanExecute(null) && !model.CometEnabled, "Opening a project retained the previous undo history.");
            model.Frames.Clear();
            model.NewProjectCommand.Execute(null);
            var paths = Enumerable.Range(0, 3).Select(i => Path.Combine(directory, i + ".png")).ToArray();
            PumpSelectionTask(model.ImportDroppedPathsAsync(paths));
            Assert(model.Frames.Count == 3, "Batch import setup failed.");
            model.UndoCommand.Execute(null);
            Assert(model.Frames.Count == 0 && paths.All(File.Exists), "Batch import was not undone atomically or altered files.");
        }
        finally
        {
            WaitDevelopPreview(model);
            window.Close();
        }
    }
}
