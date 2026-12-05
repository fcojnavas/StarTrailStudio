using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using StarTrailStudio.App;
using StarTrailStudio.App.Services;
using StarTrailStudio.App.ViewModels;
using StarTrailStudio.Core.Models;
using StarTrailStudio.Imaging;

namespace StarTrailStudio.Tests;

internal static partial class Program
{
    private static void TestRemoveFramesFromStack()
    {
        string directory = Path.Combine(Path.GetTempPath(), "StarTrails-removal-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(directory);
        var codec = new WpfImageCodec();
        var model = new MainWindowViewModel(codec, new ReviewVersionDialogs(), new ProjectSessionService(Path.Combine(directory, "recovery.stproj")), new ThemeService(), new LanguageService());
        var window = new MainWindow { DataContext = model };
        try
        {
            var paths = Enumerable.Range(0, 3).Select(i => Path.Combine(directory, i + ".png")).ToArray();
            foreach (string path in paths)
            {
                codec.Encode(new PixelBuffer(1, 1, [10, 20, 30, 255]), path);
                model.Frames.Add(new FrameItemViewModel(new ImageFrame { FilePath = path, PixelWidth = 1, PixelHeight = 1 }));
            }
            var originals = paths.Select(File.ReadAllBytes).ToArray();
            var list = (ListBox)window.FindName("FrameList");
            var root = (FrameworkElement)window.Content;
            root.DataContext = model;
            root.Measure(new Size(1440, 790));
            root.Arrange(new Rect(0, 0, 1440, 790));
            root.UpdateLayout();
            var first = model.Frames[0];
            list.SelectedItems.Add(model.Frames[1]);
            list.SelectedItems.Add(model.Frames[2]);
            var row = (ListBoxItem)list.ItemContainerGenerator.ContainerFromIndex(1);
            row.RaiseEvent(new MouseButtonEventArgs(Mouse.PrimaryDevice, 0, MouseButton.Right) { RoutedEvent = UIElement.PreviewMouseRightButtonDownEvent });
            Assert(list.SelectedItems.Count == 2, "Right-click discarded the existing multiple selection.");
            model.IsBusy = true;
            model.RemoveFramesFromStack(model.SelectedPhotos);
            Assert(model.Frames.Count == 3, "Frames were removed during processing.");
            model.IsBusy = false;
            var menuItem = (MenuItem)row.ContextMenu.Items[0];
            AssertRemovalMenuThemes(row.ContextMenu, menuItem);
            menuItem.RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));
            Assert(model.Frames.SequenceEqual([first]) && model.DisplayFrames.SequenceEqual([first]), "Context action did not remove precisely the selected frames.");
            Assert(model.SelectedFrame == first && list.SelectedItem == first, "Selection did not move to a remaining frame.");
            AssertRemovalTranslations(window);
            model.SetFinalImage(new PixelBuffer(1, 1, [10, 20, 30, 255]));
            var final = model.SelectedFrame!;
            model.RemoveFramesFromStack([final]);
            Assert(model.Frames.Count == 1 && model.DisplayFrames.Contains(final), "Final image was treated as a source frame.");
            model.RemoveFramesFromStack([first]);
            WaitDevelopPreview(model);
            Assert(!model.HasFrames && model.DisplayFrames.Single() == final && model.SelectedFrame == final && model.PreviewImage is not null && !model.StackCommand.CanExecute(null), "Removing the final source must retain its completed version.");
            Assert(paths.Select((path, i) => File.ReadAllBytes(path).SequenceEqual(originals[i])).All(equal => equal), "Removal changed or deleted original files.");
        }
        finally
        {
            new LanguageService().Apply("es");
            window.Close();
            Directory.Delete(directory, true);
        }
    }

    private static void AssertRemovalTranslations(Window window)
    {
        foreach (string language in new[] { "es", "en" })
        {
            new LanguageService().Apply(language);
            Assert(window.TryFindResource("RemoveFromStack") as string == (language == "es" ? "Eliminar de la pila" : "Remove from stack"), "Missing localized removal action.");
        }
    }

    private static void AssertRemovalMenuThemes(ContextMenu menu, MenuItem item)
    {
        var resources = Application.Current.Resources.MergedDictionaries;
        var original = resources.First(dictionary => dictionary.Source?.OriginalString.EndsWith("/Dark.xaml", StringComparison.Ordinal) == true);
        int index = resources.IndexOf(original);
        try
        {
            foreach (string theme in new[] { "Light", "Dark" })
            {
                resources[index] = new ResourceDictionary { Source = ThemeUri(theme) };
                System.Windows.Threading.Dispatcher.CurrentDispatcher.Invoke(() => { }, System.Windows.Threading.DispatcherPriority.DataBind);
                // Render the actual menu styles without opening a native popup window.
                var themedItem = new MenuItem { Style = item.Style, Header = item.Header };
                var themedMenu = new ContextMenu { Style = menu.Style, Items = { themedItem } };
                themedMenu.ApplyTemplate();
                themedMenu.Measure(new Size(300, 100));
                themedMenu.Arrange(new Rect(themedMenu.DesiredSize));
                themedMenu.UpdateLayout();
                var border = (Border)System.Windows.Media.VisualTreeHelper.GetChild(themedMenu, 0);
                var background = (System.Windows.Media.SolidColorBrush)border.Background;
                var foreground = (System.Windows.Media.SolidColorBrush)themedItem.Foreground;
                Assert(background.Color == ((System.Windows.Media.SolidColorBrush)Application.Current.FindResource("PanelBackgroundBrush")).Color, $"{theme} context menu retained the system background.");
                Assert(foreground.Color == ((System.Windows.Media.SolidColorBrush)Application.Current.FindResource("PrimaryTextBrush")).Color, $"{theme} context menu lost themed text.");
                Assert(Math.Abs(background.Color.R - foreground.Color.R) > 150, $"{theme} context menu has unreadable contrast.");
            }
        }
        finally { resources[index] = original; }
    }
}
