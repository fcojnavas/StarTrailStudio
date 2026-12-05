using System.Text.Json;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using StarTrailStudio.App;
using StarTrailStudio.App.ViewModels;
using StarTrailStudio.Processing;

namespace StarTrailStudio.Tests;

internal static partial class Program
{
    private static async Task CheckInlineStackingMaskAsync(MainWindowViewModel model)
    {
        CheckCompoundMaskContour();
        var previousOwner = Application.Current.MainWindow;
        var window = new MainWindow { DataContext = model, Width = 1250, Height = 850 };
        Application.Current.MainWindow = window;
        window.Show();
        try
        {
            int windows = Application.Current.Windows.Count;
            await model.BeginStackingSelectionAsync();
            await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
            Assert(model.IsEditingStackingMask && !model.Sky.IsDefined && Application.Current.Windows.Count == windows, "Stack mask opened a dialog or committed its draft.");
            var draft = model.EditingDevelopMask!;
            var coverage = SkyMaskRasterizer.Rasterize(draft, 192, 128);
            Assert(coverage[20 * 192 + 96] > .99f && coverage[110 * 192 + 96] < .001f, "Inline automatic draft missed the known sky/ground.");
            CheckInlineMaskControls(window, false);
            model.DiscardDevelopSelection();
            Assert(!model.IsEditingStackingMask && !model.Sky.IsDefined, "Discard committed the automatic proposal.");
            model.Frames[0].Model.DevelopMask = draft;
            draft.Feather = .027;
            string photoMask = JsonSerializer.Serialize(draft);
            await model.BeginStackingSelectionAsync();
            Assert(JsonSerializer.Serialize(model.EditingDevelopMask) == photoMask && !ReferenceEquals(draft, model.EditingDevelopMask), "Stack mask did not copy the basic-adjustment mask including feather.");
            model.EditingDevelopMask!.Inverted = true;
            await model.AcceptDevelopSelectionAsync();
            string applied = JsonSerializer.Serialize(model.Sky);
            Assert(model.Sky.Inverted && model.EditingDevelopMask is null && JsonSerializer.Serialize(draft) == photoMask, "Apply changed the photo mask or failed to save the stacking mask.");
            await model.BeginStackingSelectionAsync();
            Assert(JsonSerializer.Serialize(model.EditingDevelopMask) == applied, "Existing stacking mask was replaced by the basic mask.");
            model.EditingDevelopMask!.Polygon.Clear();
            model.DiscardDevelopSelection();
            Assert(JsonSerializer.Serialize(model.Sky) == applied, "Discard changed the saved stacking mask.");
            await model.BeginStackingSelectionAsync(true);
            Assert(!model.EditingDevelopMask.Inverted && JsonSerializer.Serialize(model.Sky) == applied, "Detect again overwrote the saved mask.");
            model.DiscardDevelopSelection();
            model.SelectDevelopTarget(StarTrailStudio.Core.Models.DevelopTarget.Sky);
            await model.BeginDevelopSelectionAsync();
            CheckInlineMaskControls(window, true);
            model.DiscardDevelopSelection();
            Assert(JsonSerializer.Serialize(model.Sky) == applied, "Basic editor changed the stacking mask.");
            model.Sky.Polygon.Clear(); model.Sky.Strokes.Clear(); model.Sky.Inverted = false;
            model.StudioChanged();
            await model.GetStackResultAsync(model.Frames.Where(f => f.IsIncluded).Select(f => f.FilePath).ToArray(), null, new Progress<StarTrailStudio.App.Services.StackProgress>(), CancellationToken.None);
            Assert(JsonSerializer.Serialize(model.Sky) == photoMask, "Automatic stacking did not reuse the basic-adjustment mask.");
            model.Frames[0].Model.DevelopMask = null;
            model.Sky.Polygon.Clear(); model.Sky.Strokes.Clear(); model.Sky.Inverted = false; model.Sky.Feather = .003;
            model.StudioChanged();
            Console.WriteLine("PASS: inline stacking mask, automatic preview, basic-mask default, isolated apply/discard/redetect, existing-mask precedence and basic-editor controls.");
        }
        finally { model.CancelDevelopSelection(); window.Close(); Application.Current.MainWindow = previousOwner; }
    }

    private static void CheckInlineMaskControls(Window window, bool photoScope)
    {
        var tools = Descendants(window).OfType<WrapPanel>().Single(p => AutomationProperties.GetAutomationId(p) == "DevelopSelectionTools");
        Assert(tools.Visibility == Visibility.Visible && Descendants(tools).OfType<CheckBox>().Any() == photoScope, "Inline mask toolbar visibility or scope is incorrect.");
        var overlay = Descendants(window).OfType<Image>().Single(i => AutomationProperties.GetAutomationId(i) == "DevelopSelectionOverlay");
        Assert(overlay.Source is BitmapSource, "Inline sky overlay is missing.");
        var tool = Descendants(tools).OfType<ComboBox>().Single(c => AutomationProperties.GetAutomationId(c) == "DevelopSelectionTool");
        Assert(tool.SelectedIndex == 1, "Inline mask is not ready for brush refinement.");
    }
}
