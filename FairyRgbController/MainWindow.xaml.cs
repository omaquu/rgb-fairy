using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using FairyRgbController.Models;
using FairyRgbController.Services;

namespace FairyRgbController
{
    public partial class MainWindow : Window
    {
        private readonly HelloFairyService _fairyService;
        private List<BleDeviceInfo> _foundDevices = new();
        private BleDeviceInfo? _selectedDevice;
        private bool _isPowerOn;
        private byte _selectedPresetId = 1; // Default: Valkoinen (todennettu ID 1; entinen "Kurpitsa" ID 8 oli arvaus)

        // All 58 presets for F15C
        private static readonly PresetDef[] Presets = new PresetDef[]
        {
            new PresetDef(1, "Valkoinen", "⚪"),
            new PresetDef(2, "Punainen", "🔴"),
            new PresetDef(3, "Vihreä", "🟢"),
            new PresetDef(4, "Sininen", "🔵"),
            new PresetDef(5, "Keltainen", "🟡"),
            new PresetDef(6, "Violetti", "🟣"),
            new PresetDef(7, "Oranssi", "🟠"),
            new PresetDef(8, "Sininen pinkki kimmely", "🎃"),
            new PresetDef(9, "Lumihiutale", "❄️"),
            new PresetDef(10, "Sydän", "❤️"),
            new PresetDef(11, "Ruusu", "🌹"),
            new PresetDef(12, "Kukka", "🌸"),
            new PresetDef(13, "Taivas", "🌌"),
            new PresetDef(14, "Aalto", "🌊"),
            new PresetDef(15, "Strobo", "⚡"),
            new PresetDef(16, "Sade", "🌧️"),
            new PresetDef(17, "Ilotulite", "🌫️"),
            new PresetDef(18, "Joulu", "🔥"),
            new PresetDef(19, "Pallo", "🎈"),
            new PresetDef(20, "Halloween", "🐰"),
            new PresetDef(21, "Lehti", "🍃"),
            new PresetDef(22, "Puunsiru", "🌿"),
            new PresetDef(23, "Perhonen", "🦋"),
            new PresetDef(24, "Kissa", "🐱"),
            new PresetDef(25, "Koira", "🐕"),
            new PresetDef(26, "Linnut", "🐦"),
            new PresetDef(27, "Kala", "🐟"),
            new PresetDef(28, "Simpukka", "🐚"),
            new PresetDef(29, "Daalhia", "🌺"),
            new PresetDef(30, "Orchidea", "🪻"),
            new PresetDef(31, "Jouluhattu", "🎅"),
            new PresetDef(32, "Joulukuusi", "🎄"),
            new PresetDef(33, "Lumiukko", "⛄"),
            new PresetDef(34, "Tonttu", "🧝"),
            new PresetDef(35, "Kynttilä", "🕯️"),
            new PresetDef(36, "Tähti", "⭐"),
            new PresetDef(37, "Muffinssi", "🧁"),
            new PresetDef(38, "Suklaa", "🍫"),
            new PresetDef(39, "Itsenäisyyspäivä", "🍬"),
            new PresetDef(40, "Punakulta", "🥧"),
            new PresetDef(41, "Sinivalkoinen haalistus", "🧚"),
            new PresetDef(42, "Poro", "🦌"),
            new PresetDef(43, "Reki", "🛷"),
            new PresetDef(44, "Suklaapatukka", "🍫"),
            new PresetDef(45, "Kermakakku", "🍥"),
            new PresetDef(46, "Ystävänpäivä", "🤡"),
            new PresetDef(47, "Irlannin päivä", "😜"),
            new PresetDef(48, "Vappu", "😊"),
            new PresetDef(49, "Surullinen", "😢"),
            new PresetDef(50, "Karkkikeppi", "😡"),
            new PresetDef(51, "Yllätys", "🎁"),
            new PresetDef(52, "Kulta", "🏆"),
            new PresetDef(53, "Hopea", "🥈"),
            new PresetDef(54, "Lumipäivä", "🥉"),
            new PresetDef(55, "Palkinto", "🏅"),
            new PresetDef(56, "Sininen kimmely", "🌈"),
            new PresetDef(57, "Valkoinen kimmely", "🌊"),
            new PresetDef(58, "Meri", "🏖️"),
        };

        public MainWindow()
        {
            InitializeComponent();

            _fairyService = new HelloFairyService();
            _fairyService.StatusChanged += OnStatusChanged;
            _fairyService.DevicesUpdated += OnDevicesUpdated;

            BuildEffectButtons();
        }

        #region Scanning & Connection

        private async void ScanButton_Click(object sender, RoutedEventArgs e)
        {
            if (_fairyService.IsConnected)
            {
                await _fairyService.DisconnectAsync();
                UpdateConnectionUI(false);
            }

            ScanButton.IsEnabled = false;
            ScanButton.Content = "⏳ Skannaa...";

            try
            {
                var allDevices = await _fairyService.ScanAsync(10000);
                _foundDevices = allDevices
                    .Where(d => d.Name.IndexOf("fairy", StringComparison.OrdinalIgnoreCase) >= 0 ||
                                d.Name.IndexOf("hello", StringComparison.OrdinalIgnoreCase) >= 0)
                    .ToList();

                DevicesListBox.ItemsSource = _foundDevices;
                DevicesListBox.Visibility = _foundDevices.Count > 1 ? Visibility.Visible : Visibility.Collapsed;

                if (_foundDevices.Count == 0)
                {
                    DeviceInfo.Text = "Laitteita ei löytynyt — tarkista Bluetooth";
                    }
                else if (_foundDevices.Count == 1)
                {
                    _selectedDevice = _foundDevices[0];
                    DeviceInfo.Text = $"✓ {_foundDevices[0].Name}";
                    ConnectButton.IsEnabled = true;
                }
                else
                {
                    DeviceInfo.Text = $"{_foundDevices.Count} laitetta — valitse alapuolelta";
                    ConnectButton.IsEnabled = true;
                }
            }
            catch (Exception ex)
            {
                DeviceInfo.Text = $"Virhe: {ex.Message}";
            }
            finally
            {
                ScanButton.IsEnabled = true;
                ScanButton.Content = "🔍 Skannaa";
            }
        }

        private void DevicesListBox_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (DevicesListBox.SelectedItem is BleDeviceInfo device)
            {
                _selectedDevice = device;
                DeviceInfo.Text = $"✓ {device.Name}";
                ConnectButton.IsEnabled = true;
            }
        }

        private async void ConnectButton_Click(object sender, RoutedEventArgs e)
        {
            if (_fairyService.IsConnected)
            {
                await _fairyService.DisconnectAsync();
                UpdateConnectionUI(false);
                ConnectButton.Content = "Yhdistä";
                PixelEditorButton.IsEnabled = false;
                PowerButton.Content = "⚡";
                return;
            }

            if (_selectedDevice == null) return;

            ConnectButton.IsEnabled = false;
            ConnectButton.Content = "⏳...";

            try
            {
                await _fairyService.ConnectAsync(_selectedDevice);
                UpdateConnectionUI(true);
                ConnectButton.Content = "Katkaise";
                ConnectButton.IsEnabled = true;
                PixelEditorButton.IsEnabled = true;
                PowerButton.Content = "💡";

                _isPowerOn = true;
                await _fairyService.SetPowerAsync(true);
                await _fairyService.SetPresetAsync(_selectedPresetId, (int)BrightnessSlider.Value);
            }
            catch (Exception ex)
            {
                ConnectionStatus.Text = ex.Message;
                DeviceInfo.Text = ex.Message;
                ConnectButton.Content = "Yhdistä";
                ConnectButton.IsEnabled = true;
            }
        }

        private void OnStatusChanged(object? sender, string status)
        {
            Dispatcher.Invoke(() =>
            {
                ConnectionStatus.Text = status;
                // Update status dot color
                if (StatusDot != null)
                {
                    if (status.Contains("✓") || status.Contains("Yhdistetty"))
                        StatusDot.Fill = (Brush)FindResource("Success");
                    else if (status.Contains("Virhe") || status.Contains("katkaistu"))
                        StatusDot.Fill = (Brush)FindResource("Danger");
                    else
                        StatusDot.Fill = (Brush)FindResource("AccentLight");
                }
            });
        }

        private void OnDevicesUpdated(object? sender, List<BleDeviceInfo> devices)
        {
            Dispatcher.Invoke(() =>
            {
                _foundDevices = devices;
                DevicesListBox.ItemsSource = devices;
                DevicesListBox.Visibility = devices.Count > 1 ? Visibility.Visible : Visibility.Collapsed;
                if (devices.Count == 1)
                {
                    _selectedDevice = devices[0];
                    DeviceInfo.Text = $"✓ {devices[0].Name}";
                    ConnectButton.IsEnabled = true;
                }
            });
        }

        private void UpdateConnectionUI(bool connected)
        {
            ConnectionStatus.Text = connected ? $"Yhdistetty: {_selectedDevice?.Name}" : "Ei yhdistetty";
            DeviceInfo.Text = connected ? "Valmiina" : "";
            if (StatusDot != null)
            {
                StatusDot.Fill = connected ? (Brush)FindResource("Success") : (Brush)FindResource("TextMuted");
            }
        }

        #endregion

        #region Effects

        private void BuildEffectButtons()
        {
            var effectList = new List<PresetDef>();
            foreach (var preset in Presets)
            {
                var effect = EffectsManager.GetOrCreateEffect((byte)preset.Id, preset.Name);
                // Use custom name if set, otherwise original
                effectList.Add(new PresetDef(preset.Id,
                    !string.IsNullOrEmpty(effect.CustomName) ? effect.CustomName : preset.Name,
                    preset.Icon));
            }
            EffectsItemsControl.ItemsSource = effectList;
        }

        private async void EffectButton_Click(object sender, RoutedEventArgs e)
        {
            if (sender is Button btn && btn.Tag is byte id)
            {
                _selectedPresetId = id;

                // Show selected effect name
                var preset = Presets.FirstOrDefault(p => p.Id == id);
                if (preset != null && SelectedEffectName != null)
                {
                    var effect = EffectsManager.GetOrCreateEffect(id, preset.Name);
                    var displayName = !string.IsNullOrEmpty(effect.CustomName) ? effect.CustomName : preset.Name;
                    SelectedEffectName.Text = $"→ {displayName} (ID: {id})";
                }

                if (_isPowerOn)
                {
                    await _fairyService.SetPresetAsync(id, (int)BrightnessSlider.Value);
                }
            }
        }

        private void EffectButton_RightClick(object sender, MouseButtonEventArgs e)
        {
            if (sender is Button btn && btn.Tag is byte id)
            {
                var preset = Presets.FirstOrDefault(p => p.Id == id);
                if (preset == null) return;

                var effect = EffectsManager.GetOrCreateEffect(id, preset.Name);

                var dialog = new Window
                {
                    Title = "Nimeä efekti",
                    Width = 320,
                    Height = 160,
                    WindowStartupLocation = WindowStartupLocation.CenterOwner,
                    Background = (Brush)FindResource("BgCard"),
                    Foreground = Brushes.White,
                    ResizeMode = ResizeMode.NoResize
                };

                var panel = new StackPanel { Margin = new Thickness(20) };
                panel.Children.Add(new TextBlock
                {
                    Text = $"{preset.Icon} {preset.Name} (ID: {id})",
                    FontSize = 14,
                    Margin = new Thickness(0, 0, 0, 12)
                });

                var textBox = new TextBox
                {
                    Text = effect.CustomName,
                    Padding = new Thickness(10, 8, 10, 8),
                    FontSize = 14
                };
                panel.Children.Add(textBox);

                var btnPanel = new StackPanel
                {
                    Orientation = Orientation.Horizontal,
                    HorizontalAlignment = HorizontalAlignment.Right,
                    Margin = new Thickness(0, 16, 0, 0)
                };

                var saveBtn = new Button
                {
                    Content = "Tallenna",
                    Padding = new Thickness(20, 8, 20, 8),
                    Background = (Brush)FindResource("Accent"),
                    Foreground = Brushes.White,
                    BorderThickness = new Thickness(0)
                };
                saveBtn.Click += (s, ev) =>
                {
                    EffectsManager.RenameEffect(effect.Id, textBox.Text);
                    BuildEffectButtons();
                    dialog.Close();
                };

                var cancelBtn = new Button
                {
                    Content = "Peruuta",
                    Padding = new Thickness(20, 8, 20, 8),
                    Margin = new Thickness(8, 0, 0, 0),
                    Background = (Brush)FindResource("BgHover"),
                    Foreground = Brushes.White,
                    BorderThickness = new Thickness(0)
                };
                cancelBtn.Click += (s, ev) => dialog.Close();

                btnPanel.Children.Add(saveBtn);
                btnPanel.Children.Add(cancelBtn);
                panel.Children.Add(btnPanel);

                dialog.Content = panel;
                dialog.Owner = this;
                dialog.ShowDialog();
            }
        }

        private void ManageEffectsButton_Click(object sender, RoutedEventArgs e)
        {
            var manageWindow = new EffectsManagerWindow();
            manageWindow.Owner = this;
            manageWindow.ShowDialog();
            BuildEffectButtons();
        }

        #endregion

        #region Brightness

        private DateTime _lastBrightnessSend = DateTime.MinValue;
        private const int BRIGHTNESS_DEBOUNCE_MS = 50;

        private async void BrightnessSlider_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
        {
            if (BrightnessValue == null || BrightnessSlider == null) return;

            BrightnessValue.Text = $"{(int)(BrightnessSlider.Value / 10)}%";

            var now = DateTime.Now;
            if ((now - _lastBrightnessSend).TotalMilliseconds < BRIGHTNESS_DEBOUNCE_MS)
                return;
            _lastBrightnessSend = now;

            if (_isPowerOn && _fairyService.IsConnected)
            {
                await _fairyService.SetPresetAsync(_selectedPresetId, (int)BrightnessSlider.Value);
            }
        }

        #endregion

        #region Power & Quick Colors

        private async void PowerButton_Click(object sender, RoutedEventArgs e)
        {
            if (!_fairyService.IsConnected)
            {
                DeviceInfo.Text = "Yhdistä ensin laite!";
                return;
            }

            _isPowerOn = !_isPowerOn;

            if (_isPowerOn)
            {
                await _fairyService.SetPowerAsync(true);
                await _fairyService.SetPresetAsync(_selectedPresetId, (int)BrightnessSlider.Value);
                PowerButton.Content = "💡";
            }
            else
            {
                await _fairyService.SetPowerAsync(false);
                PowerButton.Content = "⚡";
            }
        }

        private async void QuickColor_Click(object sender, RoutedEventArgs e)
        {
            if (!_fairyService.IsConnected)
            {
                DeviceInfo.Text = "Yhdistä ensin laite!";
                return;
            }

            if (sender is Button btn && btn.Tag is string colorHex)
            {
                var r = Convert.ToByte(colorHex.Substring(0, 2), 16);
                var g = Convert.ToByte(colorHex.Substring(2, 2), 16);
                var b = Convert.ToByte(colorHex.Substring(4, 2), 16);

                // F15C uses presets - find closest match
                byte presetId = 1; // Default white

                if (r > 200 && g < 50 && b < 50) presetId = 2;       // Red
                else if (r < 50 && g > 200 && b < 50) presetId = 3;  // Green
                else if (r < 50 && g < 50 && b > 200) presetId = 4;  // Blue
                else if (r > 200 && g > 200 && b < 50) presetId = 5; // Yellow
                else if (r > 200 && g < 50 && b > 200) presetId = 6; // Purple
                else if (r > 200 && g > 100 && b < 50) presetId = 7; // Orange

                _selectedPresetId = presetId;
                await _fairyService.SetPresetAsync(presetId, (int)BrightnessSlider.Value);

                // Update selected effect display
                var preset = Presets.FirstOrDefault(p => p.Id == presetId);
                if (preset != null && SelectedEffectName != null)
                {
                    SelectedEffectName.Text = $"→ {preset.Name} (ID: {presetId})";
                }

                if (!_isPowerOn)
                {
                    _isPowerOn = true;
                    await _fairyService.SetPowerAsync(true);
                    PowerButton.Content = "💡";
                }
            }
        }

        #endregion

        #region Pixel Editor

        private void OpenPixelEditor_Click(object sender, RoutedEventArgs e)
        {
            if (!_fairyService.IsConnected)
            {
                MessageBox.Show("Yhdistä ensin laite!", "Virhe", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            try
            {
                var pixelWindow = new PixelEditorWindow(_fairyService);
                pixelWindow.Show();
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Pixel-editorin avaaminen epäonnistui: {ex.Message}", "Virhe", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        #endregion
    }

    // Simple preset definition
    public class PresetDef
    {
        public byte Id { get; }
        public string Name { get; }
        public string Icon { get; }

        public PresetDef(int id, string name, string icon)
        {
            Id = (byte)id;
            Name = name;
            Icon = icon;
        }
    }
}
