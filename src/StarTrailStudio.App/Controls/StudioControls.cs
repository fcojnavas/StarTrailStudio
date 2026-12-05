using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Media;
using System.Windows.Shapes;
using System.Windows.Threading;
using StarTrailStudio.App.ViewModels;
using StarTrailStudio.Core.Models;

namespace StarTrailStudio.App.Controls;

public sealed class StudioControls : UserControl
{
    public bool Video { get; set; }
    public FrameworkElement? StackingOptions { get; set; }

    public static readonly DependencyProperty OptionsWidthProperty = DependencyProperty.Register(nameof(OptionsWidth), typeof(double), typeof(StudioControls), new PropertyMetadata(330d));
    public double OptionsWidth
    {
        get => (double)GetValue(OptionsWidthProperty);
        set => SetValue(OptionsWidthProperty, value);
    }

    private static readonly DependencyProperty IsPlayingProperty = DependencyProperty.Register(nameof(IsPlaying), typeof(bool), typeof(StudioControls), new PropertyMetadata(false));
    public bool IsPlaying
    {
        get => (bool)GetValue(IsPlayingProperty);
        private set => SetValue(IsPlayingProperty, value);
    }

    private void StopPlayback()
    {
        _timer.Stop();
        IsPlaying = false;
    }

    private MainWindowViewModel? _model;
    private readonly DispatcherTimer _timer = new();
    private readonly Dictionary<string, bool> _expandedSections = [];
    public StudioControls()
    {
        Loaded += (_, _) => Attach();
        DataContextChanged += (_, _) => Attach();
        Unloaded += (_, _) => StopPlayback();
        _timer.Tick += (_, _) =>
        {
            if (_model is null || _model.IsBusy || !_model.PreviewCurrent || !IsVisible)
            {
                StopPlayback();
                return;
            }

            _model.VideoPosition = _model.VideoPosition >= _model.VideoMaximum ? 0 : _model.VideoPosition + 1;
        };
    }

    private void Attach()
    {
        if (_model is not null)
        {
            _model.PropertyChanged -= Changed;
        }

        _model = DataContext as MainWindowViewModel;
        if (_model is not null)
        {
            _model.PropertyChanged += Changed;
        }

        Build();
    }

    private void Changed(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName is nameof(MainWindowViewModel.StudioLanguage) or nameof(MainWindowViewModel.Timelapse) or nameof(MainWindowViewModel.Develop) or nameof(MainWindowViewModel.ActiveLightPollution))
        {
            Build();
        }

        if (e.PropertyName is nameof(MainWindowViewModel.IsBusy) or nameof(MainWindowViewModel.IsTimelapse) || (e.PropertyName == nameof(MainWindowViewModel.CanPlayVideo) && _model?.CanPlayVideo != true))
        {
            StopPlayback();
        }
    }

    private void Build()
    {
        StopPlayback();
        if (_model is not null)
        {
            Content = new LayoutBuilder(this, _model).Build();
        }
    }

    private sealed class LayoutBuilder(StudioControls owner, MainWindowViewModel model)
    {
        private string R(string key) => (string)owner.FindResource(key);
        private static string T(string es, string en) => System.Globalization.CultureInfo.CurrentUICulture.TwoLetterISOLanguageName == "es" ? es : en;

        private readonly StackPanel sections = new();
        private StackPanel settings = new();
        private ComboBox? whiteBalanceSelection;
        private readonly StackPanel actions = new()
        {
            Margin = new Thickness(12, 4, 12, 10)
        };
        public FrameworkElement Build()
        {
            actions.SetBinding(IsEnabledProperty, new Binding(nameof(MainWindowViewModel.CanGenerateVideo)));
            sections.SetBinding(IsEnabledProperty, new Binding("CanEdit"));
            if (!owner.Video)
            {
                BuildStillQualityControls();
                return sections;
            }

            BuildVideoControls();
            return BuildWorkspace();
        }

        private void BuildStillQualityControls()
        {
            BuildDevelopControls();
            if (owner.StackingOptions is { } stacking)
            {
                if (stacking.Parent is Panel parent) { parent.Children.Remove(stacking); }
                sections.Children.Add(stacking);
            }
            Section("sky-noise", T("Reducción de ruido del cielo", "Sky noise reduction"));
            settings.SetBinding(IsEnabledProperty, new Binding("CanUseSkyTrailEffects"));
            settings.SetResourceReference(ToolTipProperty, "SkyEffectsHelp");
            BuildSkyNoiseControls();
            Section("light-pollution", T("Contaminación lumínica", "Light pollution"));
            BuildLightPollutionControls();
            Section("reconstruction", T("Relleno de trazas", "Trail gap filling"));
            settings.SetBinding(IsEnabledProperty, new Binding("CanUseSkyTrailEffects"));
            settings.SetResourceReference(ToolTipProperty, "SkyEffectsHelp");
            Options(T("Relleno del cielo", "Sky gap filling"), "Advanced.Gaps", (T("Desactivado", "Off"), GapMethod.Off), (T("Conservador", "Conservative"), GapMethod.Conservative), (T("Avanzado · experimental", "Advanced · experimental"), GapMethod.Advanced));
            Number(T("Hueco máximo (s)", "Maximum gap (s)"), "Advanced.MaximumGapSeconds", T("Intervalo máximo que el relleno avanzado intenta reconstruir con estrellas observadas. Aumentarlo no garantiza recuperar más detalle.", "Maximum interval advanced filling attempts to reconstruct from observed stars. Increasing it does not guarantee more detail."));
            Number(T("Cadencia sin EXIF (s)", "Cadence without EXIF (s)"), "Advanced.CadenceSeconds", T("Tiempo entre tomas cuando las fechas de captura no están disponibles o no son fiables.", "Time between frames when capture timestamps are missing or unreliable."));
            BuildReconstructionActions();
        }

        private void BuildReconstructionActions()
        {
            var parent = settings;
            settings = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 6, 0, 2) };
            DevelopIcon(T("Ver antes del relleno", "Before gap filling"), "M9,4 L3,10 9,16 M3,10 L14,10 C23,10 23,21 14,21", () => model.ShowReconstruction(true, false), "ReconstructionBefore");
            DevelopIcon(T("Ver resultado", "Show result"), "M2,2 L22,2 22,22 2,22 Z M4,18 L9,12 14,17 18,11 21,16 M7,6 L7,9 M5.5,7.5 L8.5,7.5", () => model.ShowReconstruction(false, false), "ReconstructionResult");
            DevelopIcon(T("Mostrar reconstrucción", "Show reconstructed regions"), "M8,2 L2,2 2,8 M16,2 L22,2 22,8 M2,16 L2,22 8,22 M22,16 L22,22 16,22 M7,12 L10,12 M14,12 L17,12 M12,7 L12,10 M12,14 L12,17", () => model.ShowReconstruction(false, true), "ReconstructionOverlay");
            foreach (var button in settings.Children.OfType<Button>()) { button.Margin = new Thickness(0, 1, 6, 1); }
            parent.Children.Add(settings);
            settings = parent;
        }

        private void BuildDevelopControls()
        {
            Section("histogram", T("Histograma RGB", "RGB histogram"), true);
            var histogram = new RgbHistogram();
            histogram.SetBinding(RgbHistogram.ImageProperty, new Binding("PreviewImage"));
            histogram.SetBinding(RgbHistogram.ClippingModeProperty, new Binding(nameof(MainWindowViewModel.HistogramClipping)) { Mode = BindingMode.TwoWay });
            settings.Children.Add(histogram);
            Section("develop", T("Revelado · Básicos", "Develop · Basic"), true);
            BuildDevelopTargets();
            var targets = settings;
            settings = new StackPanel();
            settings.SetBinding(IsEnabledProperty, new Binding("CanAdjustDevelop"));
            targets.Children.Add(settings);
            BuildPresetControls(false);
            Options(T("Perfil", "Profile"), "Develop.Profile", (T("StarTrails Neutro", "StarTrails Neutral"), DevelopProfile.Neutral), ("StarTrails Color", DevelopProfile.Color), (T("StarTrails Monocromo", "StarTrails Monochrome"), DevelopProfile.Monochrome));
            Check(T("Blanco y negro", "Black & white"), "Develop.BlackAndWhite");
            BuildWhiteBalanceControls();
            DevelopSeparator();
            DevelopIcon(T("Tono automático", "Auto tone"), "M4,20 L17,7 M14,4 L20,10 M5,2 L5,8 M2,5 L8,5 M20,15 L20,21 M17,18 L23,18", async () => await model.AutoDevelopAsync(false), "AutoToneButton");
            Range(T("Exposición (EV)", "Exposure (EV)"), "Develop.Exposure", -5, 5, .1, 5);
            DevelopRange("Contraste", "Contrast", "Contrast");
            DevelopSeparator();
            DevelopRange("Altas luces", "Highlights", "Highlights");
            DevelopRange("Sombras", "Shadows", "Shadows");
            DevelopRange("Blancos", "Whites", "Whites");
            DevelopRange("Negros", "Blacks", "Blacks");
            DevelopRange("Textura", "Texture", "Texture");
            DevelopRange("Claridad", "Clarity", "Clarity");
            DevelopRange("Borrar neblina", "Dehaze", "Dehaze");
            DevelopRange("Intensidad", "Vibrance", "Vibrance");
            DevelopRange("Saturación", "Saturation", "Saturation");
            Button(T("Restablecer revelado", "Reset development"), model.ResetDevelop, help: T("Restablece solo el revelado. Los originales y los ajustes de apilado se conservan.", "Resets development only. Originals and stacking settings are preserved."));
        }

        private void BuildPresetControls(bool pollution)
        {
            string kind = pollution ? "Pollution" : "Develop";
            string prefix = pollution && owner.Video ? "VideoPollution" : kind;
            var row = new Grid { Margin = new Thickness(0, 2, 0, 8) };
            row.ColumnDefinitions.Add(new ColumnDefinition());
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            var selection = new ComboBox { MinWidth = 80, DisplayMemberPath = "Name", VerticalAlignment = VerticalAlignment.Center };
            selection.SetResourceReference(StyleProperty, "CandidateComboBox");
            selection.SetBinding(ItemsControl.ItemsSourceProperty, new Binding(kind + "Presets"));
            selection.SetBinding(IsEnabledProperty, new Binding("HasItems") { Source = selection });
            selection.SetBinding(System.Windows.Controls.Primitives.Selector.SelectedItemProperty, new Binding("Selected" + kind + "Preset") { Mode = BindingMode.TwoWay });
            System.Windows.Automation.AutomationProperties.SetAutomationId(selection, prefix + "PresetSelector");
            selection.SetResourceReference(System.Windows.Automation.AutomationProperties.NameProperty, "Presets");
            Help(selection, (string)owner.FindResource(pollution ? "PollutionPresetHelp" : "DevelopPresetHelp"));
            row.Children.Add(selection);
            var placeholder = new TextBlock { IsHitTestVisible = false, Margin = new Thickness(8, 0, 22, 0), VerticalAlignment = VerticalAlignment.Center, TextTrimming = TextTrimming.CharacterEllipsis };
            placeholder.SetResourceReference(TextBlock.ForegroundProperty, "SecondaryTextBrush");
            var placeholderStyle = new Style(typeof(TextBlock));
            placeholderStyle.Setters.Add(new Setter(VisibilityProperty, Visibility.Collapsed));
            placeholderStyle.Setters.Add(new Setter(TextBlock.TextProperty, owner.FindResource("PresetChoose")));
            var unselected = new DataTrigger { Binding = new Binding("SelectedItem") { Source = selection }, Value = null };
            unselected.Setters.Add(new Setter(VisibilityProperty, Visibility.Visible));
            placeholderStyle.Triggers.Add(unselected);
            var empty = new DataTrigger { Binding = new Binding("HasItems") { Source = selection }, Value = false };
            empty.Setters.Add(new Setter(TextBlock.TextProperty, owner.FindResource("PresetEmpty")));
            placeholderStyle.Triggers.Add(empty);
            placeholder.Style = placeholderStyle;
            row.Children.Add(placeholder);
            var presetActions = new StackPanel { Orientation = Orientation.Horizontal };
            Grid.SetColumn(presetActions, 1);
            AddPresetAction(presetActions, prefix + "PresetApply", "PresetApply", "CanApply" + kind + "Preset", "M4,12 L19,12 M13,5 L20,12 13,19", () => model.ApplyPreset(pollution));
            AddPresetAction(presetActions, prefix + "PresetSave", "PresetSaveAs", "CanSave" + kind + "Preset", "M3,3 L18,3 22,7 22,22 3,22 Z M7,3 L7,10 17,10 17,3 M7,22 L7,15 18,15 18,22", () => model.SavePresetWithName(pollution));
            AddPresetAction(presetActions, prefix + "PresetDelete", "PresetDelete", "CanDelete" + kind + "Preset", "M3,6 L21,6 M8,6 L8,3 16,3 16,6 M6,6 L7,22 17,22 18,6 M10,10 L10,18 M14,10 L14,18", () => model.DeletePreset(pollution));
            row.Children.Add(presetActions);
            settings.Children.Add(row);
        }

        private void AddPresetAction(Panel row, string id, string textKey, string enabled, string geometry, Action action)
        {
            var button = new Button { Width = 28, Height = 28, Margin = new Thickness(4, 0, 0, 0), Padding = new Thickness(4) };
            var icon = new Path { Data = Geometry.Parse(geometry), StrokeThickness = 1.6, Width = 17, Height = 17, Stretch = Stretch.Uniform };
            icon.SetBinding(Shape.StrokeProperty, new Binding("Foreground") { Source = button });
            button.Content = icon;
            button.SetBinding(IsEnabledProperty, new Binding(enabled));
            button.SetResourceReference(System.Windows.Automation.AutomationProperties.NameProperty, textKey);
            System.Windows.Automation.AutomationProperties.SetAutomationId(button, id);
            Help(button, (string)owner.FindResource(textKey));
            button.Click += (_, _) => action();
            row.Children.Add(button);
        }

        private void DevelopRange(string es, string en, string property) => Range(T(es, en), "Develop." + property, -100, 100, 1, 100);

        private void DevelopSeparator()
        {
            var line = new Border { Height = 1, Margin = new Thickness(0, 5, 0, 5) };
            line.SetResourceReference(BackgroundProperty, "BorderBrush");
            settings.Children.Add(line);
        }

        private void DevelopIcon(string label, string geometry, Action action, string? automationId = null)
        {
            var button = Button(label, action, help: label);
            button.Width = 28;
            button.Height = 26;
            button.HorizontalAlignment = HorizontalAlignment.Right;
            button.Margin = new Thickness(0, 1, 0, 1);
            var icon = new Path { Data = Geometry.Parse(geometry), StrokeThickness = 1.6, Width = 17, Height = 17, Stretch = Stretch.Uniform };
            icon.SetBinding(Shape.StrokeProperty, new Binding("Foreground") { Source = button });
            button.Content = icon;
            System.Windows.Automation.AutomationProperties.SetName(button, label);
            if (automationId is not null) { System.Windows.Automation.AutomationProperties.SetAutomationId(button, automationId); }
        }

        private void BuildDevelopTargets()
        {
            var row = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 2, 0, 4) };
            AddDevelopTarget(row, DevelopTarget.Full, "M2,2 L22,2 22,22 2,22 Z M5,18 L10,12 14,16 18,10 21,18", T("Imagen completa", "Whole image"));
            AddDevelopTarget(row, DevelopTarget.Sky, "M2,18 L22,18 M12,2 L14,7 20,8 15,12 16,17 12,14 8,17 9,12 4,8 10,7 Z", T("Cielo", "Sky"));
            AddDevelopTarget(row, DevelopTarget.Ground, "M2,8 L22,8 M2,22 L8,12 13,18 17,13 22,22 Z", T("Suelo", "Ground"));
            settings.Children.Add(row);
            var region = new TextBlock { Margin = new Thickness(6, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center };
            region.SetResourceReference(TextBlock.TextProperty, "DevelopRegion" + model.DevelopTarget);
            System.Windows.Automation.AutomationProperties.SetAutomationId(region, "DevelopActiveRegion");
            row.Children.Add(region);
            AddSynchronizationToggle(row, "SynchronizeDevelopAutomatically", "CopyDevelopRegion", "DevelopSyncHelp");
        }

        private void AddSynchronizationToggle(Panel row, string binding, string automationId, string helpKey)
        {
            var toggle = new System.Windows.Controls.Primitives.ToggleButton
            {
                Width = 30, Height = 28, Margin = new Thickness(8, 0, 0, 0), Padding = new Thickness(4)
            };
            toggle.SetResourceReference(StyleProperty, "DevelopTargetButton");
            var icon = new Path { Data = Geometry.Parse("M9,15 L15,9 M8,12 L5,15 C1,19 5,23 9,19 L12,16 M12,8 L15,5 C19,1 23,5 19,9 L16,12"), StrokeThickness = 1.6, Width = 18, Height = 18, Stretch = Stretch.Uniform };
            icon.SetBinding(Shape.StrokeProperty, new Binding("Foreground") { Source = toggle });
            toggle.Content = icon;
            toggle.SetBinding(System.Windows.Controls.Primitives.ToggleButton.IsCheckedProperty, new Binding(binding) { Mode = BindingMode.TwoWay });
            toggle.SetBinding(IsEnabledProperty, new Binding("CanEditPhotoSettings"));
            var label = (string)owner.FindResource("PhotoSettingsSync");
            System.Windows.Automation.AutomationProperties.SetName(toggle, label);
            System.Windows.Automation.AutomationProperties.SetAutomationId(toggle, automationId);
            Help(toggle, (string)owner.FindResource(helpKey));
            row.Children.Add(toggle);
        }

        private void AddDevelopTarget(Panel row, DevelopTarget target, string geometry, string label)
        {
            var button = new System.Windows.Controls.Primitives.ToggleButton { IsChecked = model.DevelopTarget == target, Width = 30, Height = 28, Margin = new Thickness(0, 0, 5, 0), Padding = new Thickness(4), Content = new Path { Data = Geometry.Parse(geometry), StrokeThickness = 1.6, Width = 18, Height = 18, Stretch = Stretch.Uniform } };
            button.SetResourceReference(StyleProperty, "DevelopTargetButton");
            ((Path)button.Content).SetBinding(Shape.StrokeProperty, new Binding("Foreground") { Source = button });
            System.Windows.Automation.AutomationProperties.SetName(button, label);
            System.Windows.Automation.AutomationProperties.SetAutomationId(button, "DevelopTarget" + target);
            Help(button, label);
            button.Checked += (_, _) => model.SelectDevelopTarget(target);
            button.Unchecked += (_, _) =>
            {
                // These buttons select a region; the active region cannot be toggled off.
                if (model.DevelopTarget == target) { button.IsChecked = true; }
            };
            row.Children.Add(button);
        }

        private void BuildWhiteBalanceControls()
        {
            Options(T("Balance de blancos", "White balance"), "Develop.WhiteBalance",
                (T("Como se ha tomado", "As shot"), WhiteBalancePreset.AsShot), (T("Luz de día", "Daylight"), WhiteBalancePreset.Daylight),
                (T("Automático", "Auto"), WhiteBalancePreset.Auto),
                (T("Nublado", "Cloudy"), WhiteBalancePreset.Cloudy), (T("Sombra", "Shade"), WhiteBalancePreset.Shade),
                (T("Tungsteno", "Tungsten"), WhiteBalancePreset.Tungsten), (T("Fluorescente", "Fluorescent"), WhiteBalancePreset.Fluorescent),
                ("Flash", WhiteBalancePreset.Flash), (T("Personalizado", "Custom"), WhiteBalancePreset.Custom));
            DevelopIcon(T("Cuentagotas: selecciona una zona gris neutra", "White balance picker: select a neutral gray area"), "M14,3 L21,10 M16,1 L23,8 20,11 13,4 Z M14,7 L3,18 2,22 6,21 17,10", async () => await model.PickDevelopWhiteBalanceAsync());
            string label = model.Develop.TemperatureOrigin switch
            {
                TemperatureOrigin.Camera => T("Temp. cámara (K)", "Camera temp. (K)"),
                TemperatureOrigin.Estimated => T("Temp. estimada (K)", "Est. temp. (K)"),
                TemperatureOrigin.EmbeddedDevelopment => (string)owner.FindResource("EmbeddedTemperatureLabel"),
                _ => T("Temp. relativa (K)", "Relative temp. (K)")
            };
            string help = model.Develop.CaptureTemperature is { } capture
                ? T($"Balance de captura: {capture:0} K. Origen: {label}. «Como se ha tomado» conserva el aspecto inicial. Modificar Kelvin aplica una corrección relativa a este balance. En cielo y suelo se suma al revelado global. Los valores pueden diferir de otros reveladores.", $"Capture balance: {capture:0} K. Source: {label}. As shot preserves the initial appearance. Editing Kelvin applies a correction relative to this balance. Sky and ground adjustments are added to global development. Values may differ from other RAW converters.")
                : T("Sin temperatura de captura fiable: escala relativa con referencia de 6500 K. «Como se ha tomado» conserva el aspecto inicial; «Automático» analiza la imagen.", "No reliable capture temperature: relative scale referenced to 6500 K. As shot preserves the initial appearance; Auto analyzes the image.");
            if (model.Develop.TemperatureOrigin == TemperatureOrigin.EmbeddedDevelopment)
            {
                help = string.Format(System.Globalization.CultureInfo.CurrentCulture, (string)owner.FindResource("EmbeddedTemperatureHelp"), model.Develop.CaptureTemperature);
            }
            var temperature = Range(label, "Develop.TemperatureKelvin", 2000, 25000, 10, 25000, help);
            temperature.SetBinding(SliderReset.DefaultValueProperty, new Binding("Develop.CaptureTemperature") { TargetNullValue = ColorTemperature.Reference });
            temperature.ShowTemperatureGradient();
            Range(T("Matiz", "Tint"), "Develop.Tint", -100, 100, 1, 100).ShowTintGradient();
        }

        private void BuildVideoControls()
        {
            Section("sequence", T("Secuencia y animación", "Sequence and animation"), true);
            Help(Options(T("Animación", "Animation"), "Timelapse.Mode", (T("Normal", "Normal"), TimelapseMode.Normal), (T("Acumulativo", "Accumulative"), TimelapseMode.Accumulative), (T("Trazas móviles", "Moving trails"), TimelapseMode.Moving)), T("Normal muestra cada toma; Acumulativo combina tomas desde el inicio; Trazas móviles combina una ventana de tomas recientes.", "Normal shows each shot; Accumulative combines shots from the start; Moving trails combines a window of recent shots."));
            Number(T("Primera toma (1…)", "First frame (1…)"), "Timelapse.First", help: T("Primera toma del intervalo, contando desde 1 entre las fotos incluidas en la lista.", "First shot in the range, counting from 1 among the included photos in the list."));
            Number(T("Última (0 = final)", "Last (0 = end)"), "Timelapse.Last", help: T("Última toma del intervalo, incluida. Usa 0 para llegar hasta la última foto incluida.", "Last shot in the range, inclusive. Use 0 to include the last available photo."));
            Range(T("Salto entre tomas", "Frame step"), "Timelapse.Step", 1, 30, help: T("Usa una de cada N tomas del intervalo. Un salto mayor reduce los fotogramas de salida y puede separar más las trazas.", "Uses one in every N shots in the range. A larger step reduces output frames and may leave wider gaps in the trails."));
            Check(T("Orden inverso", "Reverse order"), "Timelapse.Reverse", help: T("Invierte el orden de las tomas seleccionadas antes de generar la animación.", "Reverses the selected shots before generating the animation."));
            var sequenceSettings = settings;
            settings = new StackPanel();
            settings.SetBinding(IsEnabledProperty, new Binding("TimelapseHasTrails"));
            sequenceSettings.Children.Add(settings);
            Number(R("VideoIntroSeconds"), "Timelapse.IntroSeconds", R("VideoIntroHelp")).SetBinding(IsEnabledProperty, new Binding("TimelapseIsAccumulative"));
            Number(R("VideoGrowthSeconds"), "Timelapse.GrowthSeconds", R("VideoGrowthHelp"));
            Number(R("VideoHoldSeconds"), "Timelapse.HoldSeconds", R("VideoHoldHelp"));
            settings = sequenceSettings;
            Section("output", T("Formato y encuadre", "Format and framing"), true);
            Help(Options("FPS", "Timelapse.Fps", new[] { 24, 25, 30, 50, 60 }.Select(i => (i.ToString(), (object)i)).ToArray()), T("Fotogramas por segundo de reproducción y del MP4. Con el mismo número de fotogramas, más FPS producen un vídeo más corto.", "Playback and MP4 frames per second. With the same number of frames, higher FPS produces a shorter video."));
            Help(Options(T("Resolución", "Resolution"), "Timelapse.Height", ("1080p", 1080), ("4K", 2160), (T("Original · secuencias", "Original · sequences"), 0)), T("Altura máxima de salida, sin ampliar la imagen y conservando la proporción. Original conserva la resolución del recorte para secuencias; MP4 requiere 1080p o 4K. La previsualización usa resolución reducida.", "Maximum output height, without enlarging the image and preserving proportions. Original retains crop resolution for image sequences; MP4 requires 1080p or 4K. Preview uses reduced resolution."));
            Button(T("Encuadre fijo…", "Fixed crop…"), () => model.EditStudioRegion("crop"), help: T("Dibuja un recorte que se aplicará a todos los fotogramas de salida. No modifica las fotos originales.", "Draws a crop applied to all output frames. Does not modify the original photos."));
            Section("trails", T("Trazas y reconstrucción", "Trails and reconstruction"));
            Range(T("Longitud (tomas)", "Length (frames)"), "Timelapse.Window", 1, 240, help: T("Número máximo de tomas combinadas en cada fotograma de Trazas móviles. No limita Acumulativo ni afecta a Normal.", "Maximum number of shots combined in each Moving trails frame. Does not limit Accumulative or affect Normal."));
            Check(T("Desvanecimiento cometa", "Comet fading"), "Timelapse.Comet", help: T("Atenúa las tomas más antiguas para dar un aspecto de cometa a las trazas. Se aplica en Acumulativo y Trazas móviles. Requiere una máscara de cielo para proteger el suelo.", "Fades older shots to give trails a comet appearance. Applies in Accumulative and Moving trails modes. Requires a sky mask to protect the foreground."));
            var trailSettings = settings;
            settings = new StackPanel();
            settings.SetBinding(IsEnabledProperty, new Binding("CanAdjustVideoComet"));
            trailSettings.Children.Add(settings);
            Help(Options(R("VideoCometTail"), "Timelapse.CometTail", (R("VideoCometProportional"), CometTailMode.Proportional), (R("VideoCometFixed"), CometTailMode.Fixed)), R("VideoCometTailHelp"));
            Range(R("VideoCometLength"), "Timelapse.CometLength", 1, 100, limit: 100, help: R("VideoCometLengthHelp")).SetBinding(IsEnabledProperty, new Binding("VideoCometProportional"));
            Range(R("VideoCometFrames"), "Timelapse.CometTailFrames", 1, 240, help: R("VideoCometFramesHelp")).SetBinding(IsEnabledProperty, new Binding("VideoCometFixed"));
            Range(R("VideoCometSoftness"), "Timelapse.CometSoftness", .1, 10, .1, 10, R("VideoCometSoftnessHelp"));
            Range(R("VideoCometMinimum"), "Timelapse.CometMinimum", 0, 100, limit: 100, help: R("VideoCometMinimumHelp"));
            settings = trailSettings;
            Button(T("Máscara de cielo…", "Sky mask…"), () => model.EditStudioRegion("sky"), help: T("Define cielo y suelo para el apilado, el efecto cometa y el relleno de trazas. Es independiente de la máscara de contaminación lumínica.", "Defines sky and foreground for stacking, comet fading and trail gap filling. Independent of the light pollution mask."));
            Check(T("Apilado mejorado", "Improved stacking"), "Timelapse.Processing.Improved", help: T("Mejora el apilado del cielo y combina el suelo con rechazo de valores atípicos. Requiere una máscara de cielo. Se aplica en Acumulativo y Trazas móviles.", "Improves sky stacking and combines the foreground with outlier rejection. Requires a sky mask. Applies in Accumulative and Moving trails modes."));
            Help(Options(T("Relleno del cielo", "Sky gap filling"), "Timelapse.Processing.Gaps", (T("Desactivado", "Off"), GapMethod.Off), (T("Conservador", "Conservative"), GapMethod.Conservative), (T("Avanzado · experimental", "Advanced · experimental"), GapMethod.Advanced)), T("Reconstruye huecos entre trazas en Acumulativo y Trazas móviles. Requiere una máscara de cielo. Conservador limita la reconstrucción; Avanzado es experimental.", "Reconstructs gaps between trails in Accumulative and Moving trails modes. Requires a sky mask. Conservative limits reconstruction; Advanced is experimental."));
            Number(T("Hueco máximo (s)", "Maximum gap (s)"), "Timelapse.Processing.MaximumGapSeconds", help: T("Duración máxima de un hueco que se intentará rellenar cuando esté activado el relleno del cielo. Los huecos mayores se conservan.", "Maximum gap duration to attempt to fill when sky gap filling is enabled. Larger gaps are preserved."));
            Number(T("Cadencia sin EXIF (s)", "Cadence without EXIF (s)"), "Timelapse.Processing.CadenceSeconds", help: T("Tiempo entre tomas usado cuando faltan fechas de captura EXIF fiables, para estimar la separación temporal entre las trazas.", "Time between shots used when reliable EXIF capture timestamps are missing, to estimate temporal spacing between trails."));
            BuildExposureControls();
            BuildLightPollutionControls();
            BuildVideoActions();
        }

        private void BuildVideoActions()
        {
            System.Windows.Automation.AutomationProperties.SetAutomationId(actions, "TimelapseActions");
            var divider = new Border { Height = 1, Margin = new Thickness(0, 4, 0, 8) };
            divider.SetResourceReference(BackgroundProperty, "BorderBrush");
            actions.Children.Add(divider);
            var main = new Grid();
            main.ColumnDefinitions.Add(new ColumnDefinition());
            main.ColumnDefinitions.Add(new ColumnDefinition());
            actions.Children.Add(main);
            var preview = VideoAction(T("Previsualizar", "Preview"), "M2,3 L22,3 22,18 2,18 Z M9,7 L15,10.5 9,14 Z M8,22 L16,22 M12,18 L12,22",
                "TimelapseGeneratePreview", help: T("Genera una previsualización de vídeo a resolución reducida con los ajustes actuales. Después pulsa Reproducir. Si cambias los ajustes, vuelve a previsualizar.", "Generates a reduced resolution video preview with the current settings. Then press Play. Generate a new preview after changing settings."));
            preview.Command = model.GenerateTimelapsePreviewCommand;
            preview.Margin = new Thickness(0, 0, 4, 0);
            main.Children.Add(preview);
            var mp4 = VideoAction(T("Exportar MP4…", "Export MP4…"), "M2,4 L16,4 16,20 2,20 Z M16,9 L22,6 22,18 16,15 M8,8 L8,16 M5,13 L8,16 11,13",
                "TimelapseExportMp4", help: T("Procesa las fotos incluidas y guarda el vídeo MP4 con los ajustes actuales. No requiere previsualizar antes. Selecciona 1080p o 4K.", "Processes the included photos and saves an MP4 video with the current settings. No prior preview is required. Select 1080p or 4K."));
            mp4.Command = model.ExportTimelapseMp4Command;
            mp4.SetResourceReference(StyleProperty, "PrimaryButton");
            mp4.Margin = new Thickness(4, 0, 0, 0);
            Grid.SetColumn(mp4, 1);
            main.Children.Add(mp4);
            var format = new ComboBox
            {
                ItemsSource = new[]
                {
                    "png",
                    "jpg",
                    "tiff"
                },
                SelectedIndex = 0,
                Width = 76,
                Margin = new Thickness(8, 0, 0, 0),
                VerticalAlignment = VerticalAlignment.Center
            };
            format.SetResourceReference(StyleProperty, "CandidateComboBox");
            System.Windows.Automation.AutomationProperties.SetAutomationId(format, "TimelapseSequenceFormat");
            System.Windows.Automation.AutomationProperties.SetName(format, T("Formato de la secuencia", "Sequence format"));
            Help(format, T("Formato de imagen para exportar la secuencia de fotogramas.", "Image format for exporting the frame sequence."));
            var sequence = new DockPanel { Margin = new Thickness(0, 8, 0, 0) };
            DockPanel.SetDock(format, Dock.Right);
            sequence.Children.Add(format);
            sequence.Children.Add(VideoAction(T("Exportar secuencia…", "Export sequence…"), "M6,2 L22,2 22,18 M2,6 L18,6 18,22 2,22 Z M4,19 L8,13 12,17 15,12 17,19",
                "TimelapseExportSequence", async () => await model.GenerateVideoAsync((string)format.SelectedItem), T("Genera los fotogramas procesados como imágenes en el formato elegido, dentro de una nueva carpeta. No requiere previsualizar ni exportar un MP4 antes.", "Generates processed frames as images in the selected format inside a new folder. No prior preview or MP4 export is required.")));
            actions.Children.Add(sequence);
        }

        private static Button VideoAction(string label, string geometry, string automationId, Action? action = null, string? help = null, bool iconOnly = false)
        {
            var button = new Button { MinHeight = 34, Padding = new Thickness(8, 5, 8, 5) };
            var icon = new Path { Data = Geometry.Parse(geometry), StrokeThickness = 1.6, Width = 18, Height = 18, Stretch = Stretch.Uniform };
            icon.SetBinding(Shape.StrokeProperty, new Binding("Foreground") { Source = button });
            var content = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            content.Children.Add(icon);
            if (!iconOnly) { content.Children.Add(new TextBlock { Text = label, Margin = new Thickness(6, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center }); }
            else { button.Width = 36; }
            button.Content = content;
            System.Windows.Automation.AutomationProperties.SetName(button, label);
            System.Windows.Automation.AutomationProperties.SetAutomationId(button, automationId);
            Help(button, help ?? label);
            if (action is not null) { button.Click += (_, _) => action(); }
            return button;
        }

        private Grid BuildWorkspace()
        {
            var root = new Grid();
            root.SetResourceReference(BackgroundProperty, "WindowBackgroundBrush");
            root.ColumnDefinitions.Add(new ColumnDefinition());
            root.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(5) });
            root.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            var divider = new Border();
            divider.SetResourceReference(BackgroundProperty, "BorderBrush");
            Grid.SetColumn(divider, 1);
            root.Children.Add(divider);
            var right = new DockPanel();
            var panel = new Border { Child = right, Name = "TimelapseOptionsPanel" };
            panel.SetResourceReference(StyleProperty, "OptionsPanel");
            panel.SetBinding(WidthProperty, new Binding(nameof(OptionsWidth)) { Source = owner });
            Grid.SetColumn(panel, 2);
            root.Children.Add(panel);
            DockPanel.SetDock(actions, Dock.Bottom);
            right.Children.Add(actions);
            var scroll = new ScrollViewer
            {
                Content = sections,
                VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
                HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled
            };
            right.Children.Add(scroll);
            BuildPlayback(root);
            return root;
        }

        private void Section(string key, string title, bool expanded = false)
        {
            settings = new StackPanel
            {
                Margin = new Thickness(14, 10, 14, 14)
            };
            var section = new Expander
            {
                Tag = owner.Video ? "video-" + key : key,
                Header = title,
                Content = settings,
                IsExpanded = owner._expandedSections.GetValueOrDefault(key, expanded)
            };
            section.SetResourceReference(StyleProperty, "ToolSection");
            section.Expanded += (_, _) => owner._expandedSections[key] = true;
            section.Collapsed += (_, _) => owner._expandedSections[key] = false;
            sections.Children.Add(section);
        }

        private void BuildSkyNoiseControls()
        {
            Check(T("Alinear estrellas para reducir ruido", "Align stars to reduce noise"), "Advanced.SkyNoise.Enabled", T("Para cámara fija, sin montura de seguimiento. Requiere máscara de cielo. Alinea las estrellas por software y conserva las trazas; omite alineaciones dudosas.", "For a fixed camera without a tracking mount. Requires a sky mask. Software aligns stars while preserving trails; uncertain alignments are skipped."));
            Range(T("Tomas vecinas por lado", "Neighboring frames per side"), "Advanced.SkyNoise.Radius", 1, 4, 1, 4, T("Combina la toma central con hasta 4 anteriores y 4 posteriores. Más tomas aumentan el tiempo de cálculo.", "Combines the central frame with up to 4 earlier and 4 later frames. More frames increase processing time."));
            Range(T("Intensidad (%)", "Strength (%)"), "Advanced.SkyNoise.Strength", 0, 100, 1, 100, T("Mezcla el promedio alineado con la toma original. Cero conserva la toma; 100 % utiliza el promedio de muestras válidas.", "Blends the aligned average with the original frame. Zero preserves the frame; 100% uses the average of valid samples."));
            var report = new TextBlock { TextWrapping = TextWrapping.Wrap, FontSize = 11, Margin = new Thickness(0, 8, 0, 0) };
            report.SetResourceReference(TextBlock.ForegroundProperty, "SecondaryTextBrush");
            report.SetBinding(TextBlock.TextProperty, new Binding("SkyNoiseReportText"));
            report.SetBinding(ToolTipProperty, new Binding("SkyNoiseReportDetails"));
            System.Windows.Automation.AutomationProperties.SetAutomationId(report, "SkyNoiseReductionReport");
            var style = new Style(typeof(TextBlock));
            var hidden = new DataTrigger { Binding = new Binding("HasSkyNoiseReport"), Value = false };
            hidden.Setters.Add(new Setter(VisibilityProperty, Visibility.Collapsed));
            style.Triggers.Add(hidden);
            report.Style = style;
            settings.Children.Add(report);
        }

        private void BuildLightPollutionControls()
        {
            const string path = "ActiveLightPollution";
            var scope = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 2, 0, 4) };
            var label = new TextBlock { VerticalAlignment = VerticalAlignment.Center };
            label.SetResourceReference(TextBlock.TextProperty, model.SelectedFrame is { IsFinalImage: false } ? "PhotoSettingsScope" : "PhotoSettingsSelect");
            scope.Children.Add(label);
            AddSynchronizationToggle(scope, "SynchronizePollutionAutomatically", owner.Video ? "SyncVideoPollution" : "SyncPhotoPollution", "PollutionSyncHelp");
            settings.Children.Add(scope);
            var container = settings;
            settings = new StackPanel();
            settings.SetBinding(IsEnabledProperty, new Binding("CanEditPhotoSettings"));
            container.Children.Add(settings);
            BuildPresetControls(true);
            if (owner.Video)
            {
                Label(T("Contaminación lumínica", "Light pollution"));
            }
            Check(T("Reducir fondo y dominante de color", "Reduce background and color cast"), path + ".Enabled", T("Resta un fondo suave del cielo. Los cambios se muestran automáticamente en el visor.", "Subtracts a smooth sky background. Changes appear automatically in the viewer."));
            Range(T("Intensidad (%)", "Strength (%)"), path + ".Strength", 0, 100, 1, 100);
            Range(T("Ganancia del cielo (EV)", "Sky gain (EV)"), path + ".SkyExposure", -5, 5, .1, 5, T("Ajusta el cielo después de reducir el fondo. +1 EV duplica la señal y −1 EV la divide por dos.", "Adjusts the sky after background reduction. +1 EV doubles the signal and −1 EV halves it."));
            Range(T("Transición del cielo", "Sky transition"), path + ".Mask.Feather", 0, .1, .01, .25, T("Suaviza la ganancia hacia el interior del cielo. La reducción del fondo se adapta al brillo local hasta el borde, sin modificar el suelo.", "Softens sky gain toward the inside of the sky. Background reduction follows local brightness up to the boundary, leaving ground unchanged."));
            Button(T("Revisar máscara…", "Review mask…"), async () => await model.ReviewLightPollutionAsync(owner.Video, false), help: T("Máscara automática editable, independiente de la máscara de apilado. Revisa los bordes del paisaje antes de aplicar la corrección.", "Editable automatic mask, independent of the stacking mask. Review landscape edges before applying correction."));
            Button(T("Volver a detectar cielo…", "Detect sky again…"), async () => await model.ReviewLightPollutionAsync(owner.Video, true), help: T("Genera una nueva propuesta de cielo. La máscara guardada solo se sustituye al aceptar.", "Generates a new sky proposal. The saved mask is replaced only when you apply it."));
            Button(T("Comparar antes / después…", "Compare before / after…"), async () => await model.PreviewLightPollutionAsync(owner.Video), help: T("Compara la foto activa con sus ajustes de revelado y contaminación lumínica. El visor principal se actualiza automáticamente.", "Compares the active photo with its development and light pollution settings. The main viewer updates automatically."));
        }

        private static void Help(FrameworkElement element, string? help)
        {
            if (help is null) { return; }
            element.ToolTip = help;
            ToolTipService.SetShowOnDisabled(element, true);
            ToolTipService.SetShowDuration(element, 30000);
            System.Windows.Automation.AutomationProperties.SetHelpText(element, help);
        }

        private void Label(string text, string? help = null)
        {
            var label = new TextBlock { Text = text, FontWeight = FontWeights.SemiBold, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 10, 0, 5) };
            Help(label, help);
            settings.Children.Add(label);
        }
        private System.Windows.Controls.Button Button(string text, Action action, bool footer = false, string? help = null)
        {
            var button = new Button
            {
                Content = text,
                Margin = new Thickness(0, 4, 0, 4),
                Padding = new Thickness(5)
            };
            button.Click += (_, _) => action();
            Help(button, help);
            (footer ? actions : settings).Children.Add(button);
            return button;
        }

        private FrameworkElement Number(string text, string path, string? help = null)
        {
            var row = new DockPanel
            {
                Margin = new Thickness(0, 3, 0, 3)
            };
            var box = new TextBox
            {
                Width = 76,
                Padding = new Thickness(4)
            };
            box.SetResourceReference(Control.BackgroundProperty, "ControlBackgroundBrush");
            System.Windows.Automation.AutomationProperties.SetAutomationId(box, path.Replace('.', '_'));
            System.Windows.Automation.AutomationProperties.SetName(box, text);
            box.SetResourceReference(Control.ForegroundProperty, "PrimaryTextBrush");
            box.SetResourceReference(Control.BorderBrushProperty, "BorderBrush");
            box.SetResourceReference(TextBox.CaretBrushProperty, "PrimaryTextBrush");
            box.SetBinding(TextBox.TextProperty, new Binding(path) { Mode = BindingMode.TwoWay, UpdateSourceTrigger = UpdateSourceTrigger.LostFocus, ValidatesOnExceptions = true, NotifyOnSourceUpdated = true });
            box.SourceUpdated += (_, e) => { if (ReferenceEquals(e.TargetObject, box)) { model.StudioChanged(path); } };
            DockPanel.SetDock(box, Dock.Right);
            row.Children.Add(box);
            row.Children.Add(new TextBlock { Text = text, VerticalAlignment = VerticalAlignment.Center, TextWrapping = TextWrapping.Wrap });
            Help(row, help);
            Help(box, help);
            settings.Children.Add(row);
            return row;
        }

        private NumericSlider Range(string text, string path, double minimum, double maximum, double increment = 1, double limit = int.MaxValue, string? help = null)
        {
            var control = new NumericSlider(text, minimum, maximum, increment, limit, compact: true, automationId: path.Replace('.', '_') + "Slider") { Margin = new Thickness(0, 1, 0, 1) };
            SliderReset.SetDefaultValue(control, RangeDefaultValue(path));
            Help(control, help);
            control.SetBinding(NumericSlider.ValueProperty, new Binding(path) { Mode = BindingMode.TwoWay, NotifyOnSourceUpdated = true });
            control.SourceUpdated += (_, e) =>
            {
                if (ReferenceEquals(e.TargetObject, control))
                {
                    model.StudioChanged(path);
                    if (path == "Develop.TemperatureKelvin") { RefreshWhiteBalanceSelection(); }
                }
            };
            settings.Children.Add(control);
            return control;
        }

        private static double RangeDefaultValue(string path) => path switch
        {
            "Timelapse.Step" => new TimelapseSettings().Step,
            "Timelapse.Window" => new TimelapseSettings().Window,
            "Timelapse.SmoothingRadius" => new TimelapseSettings().SmoothingRadius,
            "Advanced.SkyNoise.Radius" => new SkyNoiseSettings().Radius,
            "Advanced.SkyNoise.Strength" => new SkyNoiseSettings().Strength,
            "ActiveLightPollution.Strength" => new LightPollutionSettings().Strength,
            "ActiveLightPollution.Mask.Feather" => new LightPollutionSettings().Mask.Feather,
            _ => CometDefaultValue(path)
        };

        private static double CometDefaultValue(string path) => path switch
        {
            "Timelapse.CometLength" => new TimelapseSettings().CometLength,
            "Timelapse.CometTailFrames" => new TimelapseSettings().CometTailFrames,
            "Timelapse.CometSoftness" => new TimelapseSettings().CometSoftness,
            _ => 0
        };

        private void RefreshWhiteBalanceSelection()
        {
            // Update the preset label without rebuilding the panel during a drag.
            whiteBalanceSelection?.GetBindingExpression(System.Windows.Controls.Primitives.Selector.SelectedValueProperty)?.UpdateTarget();
        }

        private void Check(string text, string path, string? help = null)
        {
            var box = new CheckBox
            {
                Content = new TextBlock
                {
                    Text = text,
                    TextWrapping = TextWrapping.Wrap
                },
                Margin = new Thickness(0, 5, 0, 5)
            };
            System.Windows.Automation.AutomationProperties.SetAutomationId(box, path == "Timelapse.UsePhotoDevelopment" ? "VideoUsePhotoDevelopment" : path.Replace('.', '_'));
            bool livePollution = path.EndsWith(".LightPollution.Enabled", StringComparison.Ordinal) || path == "ActiveLightPollution.Enabled";
            box.SetBinding(System.Windows.Controls.Primitives.ToggleButton.IsCheckedProperty, new Binding(path) { Mode = BindingMode.TwoWay, NotifyOnSourceUpdated = livePollution });
            if (livePollution)
            {
                System.Windows.Automation.AutomationProperties.SetAutomationId(box, owner.Video ? "VideoPollutionEnabled" : "PhotoPollutionEnabled");
                box.SourceUpdated += (_, e) => { if (ReferenceEquals(e.TargetObject, box)) { model.StudioChanged(path); } };
            }
            else { box.Click += (_, _) => model.StudioChanged(path); }
            Help(box, help);
            settings.Children.Add(box);
        }

        private ComboBox Options(string text, string path, params (string Name, object Value)[] values)
        {
            var combo = new ComboBox
            {
                SelectedValuePath = "Tag",
                Margin = new Thickness(0, 2, 0, 5)
            };
            combo.SetResourceReference(StyleProperty, "CandidateComboBox");
            System.Windows.Automation.AutomationProperties.SetAutomationId(combo, path.Replace('.', '_'));
            System.Windows.Automation.AutomationProperties.SetName(combo, text);
            if (path == "Develop.WhiteBalance") { whiteBalanceSelection = combo; }
            foreach (var value in values)
            {
                combo.Items.Add(new ComboBoxItem { Content = value.Name, Tag = value.Value });
            }

            combo.SetBinding(System.Windows.Controls.Primitives.Selector.SelectedValueProperty, new Binding(path) { Mode = BindingMode.TwoWay, NotifyOnSourceUpdated = true });
            combo.SourceUpdated += (_, e) => { if (ReferenceEquals(e.TargetObject, combo)) { model.StudioChanged(path); } };
            settings.Children.Add(CompactSelectionRow.Create(text, combo));
            return combo;
        }

        private Slider CreatePlaybackSlider()
        {
            var slider = new Slider
            {
                Minimum = 0,
                TickFrequency = 1,
                IsSnapToTickEnabled = true,
                Margin = new Thickness(0, 6, 0, 12)
            };
            SliderReset.SetDefaultValue(slider, 0);
            slider.SetBinding(Slider.MaximumProperty, new Binding("VideoMaximum"));
            slider.SetBinding(Slider.ValueProperty, new Binding("VideoPosition") { Mode = BindingMode.TwoWay });
            slider.SetBinding(IsEnabledProperty, new Binding("CanPlayVideo"));
            Help(slider, T("Posición dentro de la previsualización generada, contando desde 0. Genera una previsualización para poder recorrerla.", "Position in the generated preview, counting from 0. Generate a preview to browse its frames."));
            System.Windows.Automation.AutomationProperties.SetAutomationId(slider, "TimelapseFramePosition");
            return slider;
        }

        private void BuildPlayback(Grid root)
        {
            var viewer = new DockPanel
            {
                Margin = new Thickness(12)
            };
            root.Children.Add(viewer);
            var transport = new StackPanel();
            DockPanel.SetDock(transport, Dock.Bottom);
            viewer.Children.Add(transport);
            var summary = new TextBlock
            {
                Margin = new Thickness(0, 8, 0, 8),
                TextWrapping = TextWrapping.Wrap
            };
            summary.SetBinding(TextBlock.TextProperty, new Binding("TimelapseSummary"));
            transport.Children.Add(summary);
            transport.Children.Add(CreatePreviewHint());
            var rowButtons = new WrapPanel();
            rowButtons.SetBinding(IsEnabledProperty, new Binding("CanPlayVideo"));
            Button Transport(string label, string geometry, string automationId, Action action, bool iconOnly = true)
            {
                var button = VideoAction(label, geometry, automationId, action, iconOnly: iconOnly);
                button.Margin = new Thickness(0, 0, 6, 0);
                rowButtons.Children.Add(button);
                return button;
            }

            Transport(T("Primer fotograma", "First frame"), "M3,3 L3,21 M20,3 L7,12 20,21 Z", "TimelapseFirstFrame", () =>
            {
                owner.StopPlayback();
                model.VideoPosition = 0;
            });
            Transport(T("Fotograma anterior", "Previous frame"), "M18,3 L5,12 18,21 Z", "TimelapsePreviousFrame", () =>
            {
                owner.StopPlayback();
                model.VideoPosition--;
            });
            var play = Transport(T("Reproducir", "Play"), "M5,3 L20,12 5,21 Z", "TimelapsePlayPause", () =>
            {
                if (owner._timer.IsEnabled)
                {
                    owner.StopPlayback();
                }
                else if (model.ValidateVideoPreview() && !model.IsBusy)
                {
                    owner._timer.Interval = TimeSpan.FromSeconds(1d / model.Timelapse.Fps);
                    owner._timer.Start();
                    owner.IsPlaying = true;
                }
            }, iconOnly: false);
            ConfigurePlayButton(play);
            Transport(T("Fotograma siguiente", "Next frame"), "M5,3 L18,12 5,21 Z M22,3 L22,21", "TimelapseNextFrame", () =>
            {
                owner.StopPlayback();
                model.VideoPosition++;
            });
            var cancel = VideoAction(T("Cancelar", "Cancel"), "M5,5 L19,19 M19,5 L5,19", "TimelapseCancel");
            cancel.Margin = new Thickness(12, 0, 0, 0);
            cancel.HorizontalAlignment = HorizontalAlignment.Right;
            cancel.SetBinding(System.Windows.Controls.Button.CommandProperty, new Binding("CancelCommand"));
            var controls = new DockPanel();
            DockPanel.SetDock(cancel, Dock.Right);
            controls.Children.Add(cancel);
            controls.Children.Add(rowButtons);
            transport.Children.Add(controls);
            transport.Children.Add(CompactSliderRow.Create(T("Fotograma (desde 0)", "Frame (from 0)"), CreatePlaybackSlider()));
            BuildCheckpoints(transport);
            BuildVideoImage(viewer);
        }

        private void BuildCheckpoints(Panel transport)
        {
            var checkpoints = new WrapPanel { Margin = new Thickness(0, 2, 0, 4) };
            checkpoints.SetBinding(IsEnabledProperty, new Binding("CanPlayVideo"));
            foreach (int percent in new[] { 0, 25, 50, 75, 100 })
            {
                int checkpoint = percent;
                string label = percent switch { 0 => R("VideoGrowthStart"), 100 => R("VideoGrowthEnd"), _ => percent + " %" };
                var button = new Button { Content = label, Margin = new Thickness(0, 0, 6, 0), Padding = new Thickness(6, 3, 6, 3) };
                System.Windows.Automation.AutomationProperties.SetAutomationId(button, "TimelapseCheckpoint" + percent);
                Help(button, R("VideoCheckpointsHelp"));
                button.Click += (_, _) => { owner.StopPlayback(); model.JumpToVideoGrowth(checkpoint / 100d); };
                checkpoints.Children.Add(button);
            }
            transport.Children.Add(checkpoints);
        }

        private static void BuildVideoImage(Panel viewer)
        {
            var image = new Image
            {
                Stretch = Stretch.Uniform
            };
            System.Windows.Automation.AutomationProperties.SetAutomationId(image, "TimelapseViewer");
            image.SetResourceReference(System.Windows.Automation.AutomationProperties.NameProperty, "ImageViewer");
            var imageStyle = new Style(typeof(Image));
            imageStyle.Setters.Add(new Setter(Image.SourceProperty, new Binding("VideoPreview")));
            var selectedPhoto = new DataTrigger { Binding = new Binding("VideoPreview"), Value = null };
            selectedPhoto.Setters.Add(new Setter(Image.SourceProperty, new Binding("PreviewImage")));
            imageStyle.Triggers.Add(selectedPhoto);
            image.Style = imageStyle;
            viewer.Children.Add(image);
        }

        private static TextBlock CreatePreviewHint()
        {
            var previewHint = new TextBlock
            {
                Margin = new Thickness(0, 0, 0, 8),
                FontSize = 12,
                TextWrapping = TextWrapping.Wrap
            };
            previewHint.SetResourceReference(TextBlock.TextProperty, "TimelapsePreviewHint");
            previewHint.SetResourceReference(TextBlock.ForegroundProperty, "SecondaryTextBrush");
            System.Windows.Automation.AutomationProperties.SetAutomationId(previewHint, "TimelapsePreviewHint");
            var hintStyle = new Style(typeof(TextBlock));
            hintStyle.Setters.Add(new Setter(VisibilityProperty, Visibility.Collapsed));
            var noVideo = new DataTrigger { Binding = new Binding("VideoPreview"), Value = null };
            noVideo.Setters.Add(new Setter(VisibilityProperty, Visibility.Visible));
            hintStyle.Triggers.Add(noVideo);
            previewHint.Style = hintStyle;
            return previewHint;
        }

        private void ConfigurePlayButton(Button play)
        {
            var playContent = (StackPanel)play.Content;
            var playIcon = (Path)playContent.Children[0];
            var playLabel = (TextBlock)playContent.Children[1];
            var playing = new Binding(nameof(IsPlaying)) { Source = owner };
            var iconStyle = new Style(typeof(Path));
            iconStyle.Setters.Add(new Setter(Path.DataProperty, Geometry.Parse("M5,3 L20,12 5,21 Z")));
            var pauseIcon = new DataTrigger { Binding = playing, Value = true };
            pauseIcon.Setters.Add(new Setter(Path.DataProperty, Geometry.Parse("M7,3 L7,21 M17,3 L17,21")));
            iconStyle.Triggers.Add(pauseIcon);
            playIcon.ClearValue(Path.DataProperty);
            playIcon.Style = iconStyle;
            var labelStyle = new Style(typeof(TextBlock));
            labelStyle.Setters.Add(new Setter(TextBlock.TextProperty, T("Reproducir", "Play")));
            var pauseLabel = new DataTrigger { Binding = playing, Value = true };
            pauseLabel.Setters.Add(new Setter(TextBlock.TextProperty, T("Pausar", "Pause")));
            labelStyle.Triggers.Add(pauseLabel);
            playLabel.ClearValue(TextBlock.TextProperty);
            playLabel.Style = labelStyle;
            play.MinWidth = 108;
            play.SetResourceReference(StyleProperty, "PrimaryButton");
            play.SetBinding(System.Windows.Automation.AutomationProperties.NameProperty, new Binding(nameof(TextBlock.Text)) { Source = playLabel });
            play.SetBinding(ToolTipProperty, new Binding(nameof(TextBlock.Text)) { Source = playLabel });
            play.SetBinding(System.Windows.Automation.AutomationProperties.HelpTextProperty, new Binding(nameof(TextBlock.Text)) { Source = playLabel });
        }

        private void BuildExposureControls()
        {
            Section("exposure", T("Exposición y parpadeo", "Exposure and flicker"));
            Range(T("Exposición (EV)", "Exposure (EV)"), "Timelapse.Exposure", -10, 10, .1, 10, help: T("Exposición del Timelapse, independiente del revelado de cada foto. +1 EV duplica la señal y −1 EV la divide por dos.", "Timelapse exposure, independent of each photo’s development. +1 EV doubles the signal and −1 EV halves it."));
            Check(T("Aplicar revelado de las fotos", "Apply photo development"), "Timelapse.UsePhotoDevelopment", help: T("Aplica el revelado individual de las fotos antes de generar los fotogramas. Desactívalo para generar el Timelapse sin esos ajustes.", "Applies individual photo development before generating frames. Turn off to generate the Timelapse without those adjustments."));
            Check(T("Reducir parpadeo", "Reduce flicker"), "Timelapse.Deflicker", help: T("Suaviza las variaciones de luminosidad entre tomas usando la región de referencia y el radio temporal. Analiza las tomas antes de generar el resultado.", "Smooths brightness variations between shots using the reference region and temporal radius. Analyzes shots before generating the result."));
            Range(T("Radio temporal (tomas)", "Temporal radius (frames)"), "Timelapse.SmoothingRadius", 1, 120, help: T("Fotogramas vecinos por lado usados para suavizar la luminosidad al activar Reducir parpadeo. Un radio mayor suaviza variaciones más largas.", "Neighboring frames on each side used to smooth brightness when Reduce flicker is enabled. A larger radius smooths longer variations."));
            Button(T("Región de referencia…", "Reference region…"), () => model.EditStudioRegion("reference"), help: T("Zona donde se mide la luminosidad para reducir el parpadeo. Elige una región representativa y evita luces presentes solo en algunas tomas.", "Region used to measure brightness for flicker reduction. Choose a representative area and avoid lights appearing in only some shots."));
            var curves = new Canvas
            {
                Width = 280,
                Height = 80,
                Background = Brushes.Black,
                Margin = new Thickness(0, 8, 0, 4)
            };
            var original = new Polyline
            {
                Stroke = Brushes.Orange,
                StrokeThickness = 1
            };
            original.SetBinding(Polyline.PointsProperty, new Binding("OriginalCurve"));
            curves.Children.Add(original);
            var corrected = new Polyline
            {
                Stroke = Brushes.Cyan,
                StrokeThickness = 1
            };
            corrected.SetBinding(Polyline.PointsProperty, new Binding("CorrectedCurve"));
            curves.Children.Add(corrected);
            settings.Children.Add(new Viewbox { Child = curves, Stretch = Stretch.Uniform });
            var legend = new StackPanel { Orientation = Orientation.Horizontal };
            legend.Children.Add(CurveLegendItem(T("Original", "Original"), original.Stroke, "OriginalExposureLegend"));
            legend.Children.Add(CurveLegendItem(T("Corregida", "Corrected"), corrected.Stroke, "CorrectedExposureLegend"));
            settings.Children.Add(legend);
        }

        private static FrameworkElement CurveLegendItem(string label, Brush stroke, string automationId)
        {
            var item = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 16, 0) };
            item.Children.Add(new Rectangle
            {
                Width = 18,
                Height = 2,
                Fill = stroke,
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(0, 0, 5, 0)
            });
            var text = new TextBlock { Text = label, FontSize = 11 };
            System.Windows.Automation.AutomationProperties.SetAutomationId(text, automationId);
            item.Children.Add(text);
            return item;
        }
    }
}



