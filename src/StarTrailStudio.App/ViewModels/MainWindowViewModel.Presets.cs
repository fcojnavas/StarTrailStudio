using System.Collections.ObjectModel;
using System.Text.Json;
using System.Windows;
using StarTrailStudio.App.Services;
using StarTrailStudio.Core.Models;

namespace StarTrailStudio.App.ViewModels;

public sealed partial class MainWindowViewModel
{
    private AdjustmentPresetStore _presetStore = new();
    private bool _presetsAvailable = true;
    public ObservableCollection<AdjustmentPreset> DevelopPresets { get; } = [];
    public ObservableCollection<AdjustmentPreset> PollutionPresets { get; } = [];
    private AdjustmentPreset? _selectedDevelopPreset, _selectedPollutionPreset;
    public AdjustmentPreset? SelectedDevelopPreset
    {
        get => _selectedDevelopPreset;
        set { if (SetProperty(ref _selectedDevelopPreset, value)) { NotifyPresetActions(); } }
    }
    public AdjustmentPreset? SelectedPollutionPreset
    {
        get => _selectedPollutionPreset;
        set { if (SetProperty(ref _selectedPollutionPreset, value)) { NotifyPresetActions(); } }
    }
    public bool CanSaveDevelopPreset => _presetsAvailable && !IsBusy && SelectedFrame is not null && CanAdjustDevelop;
    public bool CanSavePollutionPreset => _presetsAvailable && CanEditPhotoSettings;
    public bool CanApplyDevelopPreset => CanSaveDevelopPreset && SelectedDevelopPreset is not null;
    public bool CanApplyPollutionPreset => CanSavePollutionPreset && SelectedPollutionPreset is not null;
    public bool CanDeleteDevelopPreset => _presetsAvailable && !IsBusy && SelectedDevelopPreset is not null;
    public bool CanDeletePollutionPreset => _presetsAvailable && !IsBusy && SelectedPollutionPreset is not null;

    private void InitializePresets(AdjustmentPresetStore? store)
    {
        _presetStore = store ?? new();
        try
        {
            foreach (var preset in _presetStore.Load()) { (preset.Pollution is null ? DevelopPresets : PollutionPresets).Add(preset); }
        }
        catch (Exception ex)
        {
            _presetsAvailable = false;
            _dialogs.ShowError(GetResourceText("PresetLoadFailed", "Could not load presets.") + "\n" + ex.Message);
        }
    }

    private void NotifyPresetActions()
    {
        foreach (string property in new[] { nameof(CanSaveDevelopPreset), nameof(CanSavePollutionPreset), nameof(CanApplyDevelopPreset), nameof(CanApplyPollutionPreset), nameof(CanDeleteDevelopPreset), nameof(CanDeletePollutionPreset) }) { OnPropertyChanged(property); }
    }

    private AdjustmentPreset CapturePreset(bool pollution, string name)
    {
        var preset = new AdjustmentPreset { Name = name.Trim() };
        if (pollution)
        {
            var current = ActiveLightPollution;
            preset.Pollution = new() { Enabled = current.Enabled, Strength = current.Strength, SkyExposure = current.SkyExposure, Feather = current.Mask.Feather };
        }
        else
        {
            var copy = JsonSerializer.Deserialize<DevelopSettings>(JsonSerializer.Serialize(Develop))!;
            copy.CaptureTemperature = null;
            copy.TemperatureOrigin = TemperatureOrigin.Relative;
            copy.ReferenceTemperature = ColorTemperature.Reference;
            preset.Development = copy;
        }
        return preset;
    }

    internal bool SavePreset(bool pollution, string name, bool overwrite = false)
    {
        if (!(pollution ? CanSavePollutionPreset : CanSaveDevelopPreset)) { return false; }
        var presets = pollution ? PollutionPresets : DevelopPresets;
        var preset = CapturePreset(pollution, name);
        var previous = presets.FirstOrDefault(p => p.Name.Equals(preset.Name, StringComparison.OrdinalIgnoreCase));
        if (previous is not null && !overwrite) { return false; }
        _presetStore.Save(DevelopPresets.Concat(PollutionPresets).Where(p => p != previous).Append(preset).ToArray());
        if (previous is not null) { presets.Remove(previous); }
        int index = presets.TakeWhile(p => StringComparer.CurrentCultureIgnoreCase.Compare(p.Name, preset.Name) < 0).Count();
        presets.Insert(index, preset);
        if (pollution) { SelectedPollutionPreset = preset; }
        else { SelectedDevelopPreset = preset; }
        StatusText = string.Format(System.Globalization.CultureInfo.CurrentCulture, GetResourceText("PresetSaved", "Preset saved: {0}"), preset.Name);
        return true;
    }

    public void SavePresetWithName(bool pollution)
    {
        if (!(pollution ? CanSavePollutionPreset : CanSaveDevelopPreset)) { return; }
        var selected = pollution ? SelectedPollutionPreset : SelectedDevelopPreset;
        var prompt = new PresetNameWindow(selected?.Name ?? "") { Owner = Application.Current.MainWindow };
        if (prompt.ShowDialog() != true) { return; }
        var presets = pollution ? PollutionPresets : DevelopPresets;
        bool exists = presets.Any(p => p.Name.Equals(prompt.PresetName, StringComparison.OrdinalIgnoreCase));
        if (exists && !ConfirmPreset("PresetReplaceConfirm", prompt.PresetName)) { return; }
        try { SavePreset(pollution, prompt.PresetName, exists); }
        catch (Exception ex) { _dialogs.ShowError(ex.Message); }
    }

    public void ApplyPreset(bool pollution)
    {
        if (!(pollution ? CanApplyPollutionPreset : CanApplyDevelopPreset)) { return; }
        var preset = (pollution ? SelectedPollutionPreset : SelectedDevelopPreset)!;
        RecordUndoCheckpoint();
        if (pollution)
        {
            var values = preset.Pollution!;
            var current = ActiveLightPollution;
            current.Enabled = values.Enabled;
            current.Strength = values.Strength;
            current.SkyExposure = values.SkyExposure;
            current.Mask.Feather = values.Feather;
            LightPollutionChanged(false);
            OnPropertyChanged(nameof(ActiveLightPollution));
        }
        else
        {
            var copy = JsonSerializer.Deserialize<DevelopSettings>(JsonSerializer.Serialize(preset.Development))!;
            copy.CaptureTemperature = Develop.CaptureTemperature;
            copy.TemperatureOrigin = Develop.TemperatureOrigin;
            copy.ReferenceTemperature = copy.CaptureTemperature ?? ColorTemperature.Reference;
            ActiveDevelopment.Set(DevelopTarget, copy);
            OnPropertyChanged(nameof(Develop));
            DevelopChanged();
        }
        RecordUndoCheckpoint();
        StatusText = string.Format(System.Globalization.CultureInfo.CurrentCulture, GetResourceText("PresetApplied", "Preset applied: {0}"), preset.Name);
    }

    internal void RemovePreset(bool pollution)
    {
        var preset = pollution ? SelectedPollutionPreset : SelectedDevelopPreset;
        if (preset is null || IsBusy || !_presetsAvailable) { return; }
        _presetStore.Save(DevelopPresets.Concat(PollutionPresets).Where(p => p != preset).ToArray());
        (pollution ? PollutionPresets : DevelopPresets).Remove(preset);
        if (pollution) { SelectedPollutionPreset = null; }
        else { SelectedDevelopPreset = null; }
    }

    public void DeletePreset(bool pollution)
    {
        if (!(pollution ? CanDeletePollutionPreset : CanDeleteDevelopPreset)) { return; }
        var selected = (pollution ? SelectedPollutionPreset : SelectedDevelopPreset)!;
        if (!ConfirmPreset("PresetDeleteConfirm", selected.Name)) { return; }
        try { RemovePreset(pollution); }
        catch (Exception ex) { _dialogs.ShowError(ex.Message); }
    }

    private static bool ConfirmPreset(string key, string name) => MessageBox.Show(Application.Current.MainWindow, string.Format(System.Globalization.CultureInfo.CurrentCulture, GetResourceText(key, key), name), GetResourceText("Presets", "Presets"), MessageBoxButton.YesNo, MessageBoxImage.Question, MessageBoxResult.No) == MessageBoxResult.Yes;
}
