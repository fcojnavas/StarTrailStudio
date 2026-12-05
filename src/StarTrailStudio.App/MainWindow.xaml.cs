using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using StarTrailStudio.App.ViewModels;
using StarTrailStudio.App.Services;

namespace StarTrailStudio.App;

public partial class MainWindow : Window
{
    private bool _closeApproved;
    private bool _confirmingClose;

    public MainWindow()
    {
        InitializeComponent();
        PhotoViewport.AttachSelectionToolbar(SelectionToolbarHost);
        DataContextChanged += (_, e) =>
        {
            if (e.OldValue is MainWindowViewModel old)
            {
                old.PropertyChanged -= OnActiveFrameChanged;
                old.PropertyChanged -= OnOperationProgressChanged;
            }
            if (e.NewValue is MainWindowViewModel current)
            {
                current.PropertyChanged += OnActiveFrameChanged;
                current.PropertyChanged += OnOperationProgressChanged;
            }
            UpdateTaskbarProgress();
        };
        Closing += OnClosing;
        Closed += (_, _) =>
        {
            if (DataContext is MainWindowViewModel vm)
            {
                vm.PropertyChanged -= OnActiveFrameChanged;
                vm.PropertyChanged -= OnOperationProgressChanged;
                vm.ClearVideoPreview();
                vm.ClearStillStackCache();
            }
        };
    }

    private async void OnClosing(object? sender, System.ComponentModel.CancelEventArgs e)
    {
        if (_closeApproved || DataContext is not MainWindowViewModel model) { return; }
        e.Cancel = true;
        if (_confirmingClose) { return; }
        _confirmingClose = true;
        try
        {
            if (await model.RequestCloseAsync())
            {
                _closeApproved = true;
                _ = Dispatcher.BeginInvoke(Close);
            }
        }
        finally { _confirmingClose = false; }
    }

    private void OnOperationProgressChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs e)
    {
        if (e.PropertyName is nameof(MainWindowViewModel.IsBusy) or nameof(MainWindowViewModel.ProgressValue) or nameof(MainWindowViewModel.IsProgressIndeterminate))
        {
            UpdateTaskbarProgress();
        }
    }

    private void UpdateTaskbarProgress()
    {
        if (DataContext is not MainWindowViewModel { IsBusy: true } model)
        {
            TaskbarItemInfo.ProgressState = System.Windows.Shell.TaskbarItemProgressState.None;
            TaskbarItemInfo.ProgressValue = 0;
            return;
        }

        double progress = double.IsFinite(model.ProgressValue) ? Math.Clamp(model.ProgressValue / 100, 0, 1) : 0;
        TaskbarItemInfo.ProgressValue = progress;
        TaskbarItemInfo.ProgressState = model.IsProgressIndeterminate || progress <= 0
            ? System.Windows.Shell.TaskbarItemProgressState.Indeterminate
            : System.Windows.Shell.TaskbarItemProgressState.Normal;
    }

    private void OnTrailsModule(object sender, RoutedEventArgs e)
    {
        if (DataContext is MainWindowViewModel vm)
        {
            vm.IsTimelapse = false;
        }
    }

    private void OnCanUndo(object sender, System.Windows.Input.CanExecuteRoutedEventArgs e)
    {
        e.CanExecute = DataContext is MainWindowViewModel model && !model.IsBusy &&
            (model.EditingDevelopMask is not null ? PhotoViewport.CanUndoMaskSelection : model.UndoCommand.CanExecute(null));
        e.Handled = true;
    }

    private void OnUndo(object sender, System.Windows.Input.ExecutedRoutedEventArgs e)
    {
        if (DataContext is MainWindowViewModel { IsBusy: false } model)
        {
            if (model.EditingDevelopMask is not null) { PhotoViewport.UndoMaskSelection(); }
            else { model.UndoCommand.Execute(null); }
        }
        e.Handled = true;
    }

    private void OnHelp(object sender, System.Windows.Input.ExecutedRoutedEventArgs e)
    {
        UserGuideService.Open(this);
        e.Handled = true;
    }

    private void OnExit(object sender, RoutedEventArgs e) => Close();

    private void OnMinimize(object sender, RoutedEventArgs e) => SystemCommands.MinimizeWindow(this);

    private void OnMaximizeRestore(object sender, RoutedEventArgs e)
    {
        if (WindowState == WindowState.Maximized) { SystemCommands.RestoreWindow(this); }
        else { SystemCommands.MaximizeWindow(this); }
    }

    private void OnAbout(object sender, RoutedEventArgs e) => new AboutWindow { Owner = this }.ShowDialog();

    private void OnTimelapseModule(object sender, RoutedEventArgs e)
    {
        if (DataContext is MainWindowViewModel vm)
        {
            vm.IsTimelapse = true;
        }
    }

    private void OnDragOver(object sender, DragEventArgs e)
    {
        e.Effects = DataContext is MainWindowViewModel { IsBusy: false } && e.Data.GetDataPresent(DataFormats.FileDrop) ? DragDropEffects.Copy : DragDropEffects.None;
        e.Handled = true;
    }

    private async void OnDrop(object sender, DragEventArgs e)
    {
        e.Handled = true;
        if (DataContext is MainWindowViewModel { IsBusy: false } viewModel && e.Data.GetData(DataFormats.FileDrop) is string[] paths)
        {
            await viewModel.ImportDroppedPathsAsync(paths);
        }
    }

    private void OnZoomIn(object sender, RoutedEventArgs e) => PhotoViewport.ZoomIn();
    private void OnZoomOut(object sender, RoutedEventArgs e) => PhotoViewport.ZoomOut();
    private void OnActualSize(object sender, RoutedEventArgs e) => PhotoViewport.ShowActualSize();
    private void OnFitToWindow(object sender, RoutedEventArgs e) => PhotoViewport.FitToWindow();
    private void OnFrameRightButtonDown(object sender, System.Windows.Input.MouseButtonEventArgs e)
    {
        if (sender is ListBoxItem item)
        {
            if (!item.IsSelected)
            {
                FrameList.SelectedItem = item.DataContext;
            }
            item.Focus();
            e.Handled = true;
        }
    }

    private void OnFrameContextMenuOpening(object sender, ContextMenuEventArgs e)
    {
        if (DataContext is not MainWindowViewModel { IsBusy: false }
            || sender is not ListBoxItem { DataContext: FrameItemViewModel { IsFinalImage: false } })
        {
            e.Handled = true;
        }
    }

    private void OnRemoveFromStack(object sender, RoutedEventArgs e)
    {
        if (DataContext is MainWindowViewModel model)
        {
            model.RemoveFramesFromStack(FrameList.SelectedItems.OfType<FrameItemViewModel>());
        }
    }

    private void OnFrameSelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (DataContext is MainWindowViewModel model)
        {
            model.SelectedPhotos.Clear();
            model.SelectedPhotos.AddRange(FrameList.SelectedItems.OfType<FrameItemViewModel>().Where(f => !f.IsFinalImage));
            model.SelectedFrame = e.AddedItems.OfType<FrameItemViewModel>().LastOrDefault() ?? FrameList.SelectedItems.OfType<FrameItemViewModel>().LastOrDefault();
            model.NotifyDevelopSelection();
        }
        if (FrameList.SelectedItem is null)
        {
            return;
        }

        Dispatcher.BeginInvoke(() =>
        {
            // Keep the next row reachable when reviewing down through the list.
            var active = (DataContext as MainWindowViewModel)?.SelectedFrame;
            int index = FrameList.Items.IndexOf(active);
            if (index < 0)
            {
                return;
            }

            FrameList.ScrollIntoView(FrameList.Items[Math.Min(index + 1, FrameList.Items.Count - 1)]);
            FrameList.ScrollIntoView(active);
        }, DispatcherPriority.Background);
    }

    private void OnActiveFrameChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(MainWindowViewModel.SelectedFrame) && sender is MainWindowViewModel model && !FrameList.SelectedItems.Contains(model.SelectedFrame))
        {
            FrameList.SelectedItem = model.SelectedFrame;
        }
    }
}
