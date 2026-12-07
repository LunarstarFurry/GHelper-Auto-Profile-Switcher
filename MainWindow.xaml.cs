using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Diagnostics;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Windows.Forms;
using Microsoft.Win32;
using Application = System.Windows.Application;
using MessageBox = System.Windows.MessageBox;

namespace GHelperAutoProfileSwitcher
{
    public partial class MainWindow : Window
    {
        private ObservableCollection<AppProfile> _profiles;
        private TargetMode _defaultMode = TargetMode.Balanced;
        private DispatcherTimer _timer;
        private NotifyIcon? _notifyIcon;
        private TargetMode _currentMode = TargetMode.Balanced;
        private IntPtr _currentIconHandle = IntPtr.Zero;
        private bool _isSwitching = false;
        private bool _hadMatchedProfile = false;
        private string? _matchedProfileName = null;

        private bool _isPaused = false;
        private DateTime? _pauseUntil = null;
        private ToolStripMenuItem? _pauseMenuItem;
        private ToolStripMenuItem? _resumeMenuItem;

        [System.Runtime.InteropServices.DllImport("user32.dll", CharSet = System.Runtime.InteropServices.CharSet.Auto)]
        extern static bool DestroyIcon(IntPtr handle);

        private static GraphicsPath CreateRoundedRectPath(RectangleF rect, float radius)
        {
            float d = radius * 2f;
            var path = new GraphicsPath();
            path.AddArc(rect.X, rect.Y, d, d, 180, 90);
            path.AddArc(rect.Right - d, rect.Y, d, d, 270, 90);
            path.AddArc(rect.Right - d, rect.Bottom - d, d, d, 0, 90);
            path.AddArc(rect.X, rect.Bottom - d, d, d, 90, 90);
            path.CloseFigure();
            return path;
        }

        private void UpdateTrayIcon()
        {
            if (_notifyIcon == null) return;
            const int size = 32;
            using (Bitmap bitmap = new Bitmap(size, size, System.Drawing.Imaging.PixelFormat.Format32bppArgb))
            {
                using (Graphics g = Graphics.FromImage(bitmap))
                {
                    g.SmoothingMode = SmoothingMode.AntiAlias;
                    g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                    g.PixelOffsetMode = PixelOffsetMode.HighQuality;
                    g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
                    g.Clear(System.Drawing.Color.Transparent);

                    System.Drawing.Color topColor;
                    System.Drawing.Color bottomColor;
                    System.Drawing.Color borderColor;
                    System.Drawing.Color textColor = System.Drawing.Color.White;

                    if (_isPaused)
                    {
                        topColor = System.Drawing.Color.FromArgb(110, 118, 129);
                        bottomColor = System.Drawing.Color.FromArgb(66, 72, 82);
                        borderColor = System.Drawing.Color.FromArgb(170, 178, 189);
                    }
                    else
                    {
                        switch (_currentMode)
                        {
                            case TargetMode.Silent:
                                topColor = System.Drawing.Color.FromArgb(41, 182, 246);
                                bottomColor = System.Drawing.Color.FromArgb(2, 119, 189);
                                borderColor = System.Drawing.Color.FromArgb(144, 218, 252);
                                break;
                            case TargetMode.Turbo:
                                topColor = System.Drawing.Color.FromArgb(255, 82, 82);
                                bottomColor = System.Drawing.Color.FromArgb(183, 28, 28);
                                borderColor = System.Drawing.Color.FromArgb(255, 158, 158);
                                break;
                            default: // Balanced
                                topColor = System.Drawing.Color.FromArgb(255, 255, 255);
                                bottomColor = System.Drawing.Color.FromArgb(212, 220, 232);
                                borderColor = System.Drawing.Color.FromArgb(76, 86, 106);
                                textColor = System.Drawing.Color.FromArgb(24, 30, 40);
                                break;
                        }
                    }

                    var badgeRect = new RectangleF(1.5f, 1.5f, size - 3f, size - 3f);
                    using (GraphicsPath badgePath = CreateRoundedRectPath(badgeRect, 7f))
                    {
                        using (var bgBrush = new LinearGradientBrush(badgeRect, topColor, bottomColor, LinearGradientMode.Vertical))
                        {
                            g.FillPath(bgBrush, badgePath);
                        }

                        using (var borderPen = new Pen(borderColor, 1.75f))
                        {
                            g.DrawPath(borderPen, badgePath);
                        }
                    }

                    if (_isPaused)
                    {
                        using (var barBrush = new SolidBrush(System.Drawing.Color.White))
                        {
                            g.FillRectangle(barBrush, 9f, 8f, 5f, 16f);
                            g.FillRectangle(barBrush, 18f, 8f, 5f, 16f);
                        }
                    }
                    else
                    {
                        // Performance gauge icon (no letter): needle left = Silent, up = Balanced, right = Turbo
                        float cx = 16f;
                        float cy = 17.5f;
                        float r = 8.5f;
                        var arcRect = new RectangleF(cx - r, cy - r, r * 2f, r * 2f);

                        using (var arcPen = new Pen(textColor, 2.5f) { StartCap = LineCap.Round, EndCap = LineCap.Round })
                        {
                            g.DrawArc(arcPen, arcRect, 145f, 250f);
                        }

                        (float nx, float ny) = _currentMode switch
                        {
                            TargetMode.Silent => (cx - 6.2f, cy - 3.6f),
                            TargetMode.Turbo => (cx + 6.2f, cy - 3.6f),
                            _ => (cx, cy - 7.2f)
                        };

                        using (var needlePen = new Pen(textColor, 2.4f) { StartCap = LineCap.Round, EndCap = LineCap.Round })
                        {
                            g.DrawLine(needlePen, cx, cy, nx, ny);
                        }

                        using (var pivotBrush = new SolidBrush(textColor))
                        {
                            g.FillEllipse(pivotBrush, cx - 2.3f, cy - 2.3f, 4.6f, 4.6f);
                        }
                    }
                }

                IntPtr hIcon = bitmap.GetHicon();
                System.Drawing.Icon newIcon = System.Drawing.Icon.FromHandle(hIcon);

                var oldIcon = _notifyIcon.Icon;
                _notifyIcon.Icon = newIcon;
                _notifyIcon.Text = _isPaused ? "G-Helper - Paused" : $"G-Helper - {_currentMode}";

                if (_currentIconHandle != IntPtr.Zero)
                {
                    DestroyIcon(_currentIconHandle);
                }
                if (oldIcon != null && oldIcon != SystemIcons.Application)
                {
                    oldIcon.Dispose();
                }
                _currentIconHandle = hIcon;
            }
        }

        public MainWindow()
        {
            InitializeComponent();
            
            ModeColumn.ItemsSource = Enum.GetValues(typeof(TargetMode));

            var config = ConfigManager.LoadConfig();
            _defaultMode = config.DefaultMode;
            _profiles = new ObservableCollection<AppProfile>(config.Profiles);
            ProfilesGrid.ItemsSource = _profiles;

            DefaultModeComboBox.ItemsSource = Enum.GetValues(typeof(TargetMode));
            DefaultModeComboBox.SelectedItem = _defaultMode;

            _currentMode = GHelperStatus.GetCurrentMode() ?? _defaultMode;
            CurrentModeText.Text = _currentMode.ToString();

            SetupTrayIcon();
            CheckStartWithWindows();
            LiveStateWriter.WriteIfChanged(false, null, _currentMode, _isPaused);

            _timer = new DispatcherTimer();
            _timer.Interval = TimeSpan.FromSeconds(5);
            _timer.Tick += Timer_Tick;
            _timer.Start();
        }

        private void SetupTrayIcon()
        {
            _notifyIcon = new NotifyIcon
            {
                Visible = true
            };
            UpdateTrayIcon();
            
            _notifyIcon.DoubleClick += (s, e) =>
            {
                Show();
                WindowState = WindowState.Normal;
            };

            var contextMenu = new ContextMenuStrip();
            contextMenu.Items.Add("Open", null, (s, e) => 
            {
                Show();
                WindowState = WindowState.Normal;
            });

            _pauseMenuItem = new ToolStripMenuItem("Pause Agent");
            _pauseMenuItem.DropDownItems.Add("1 Hour", null, (s, e) => PauseAgent(1));
            _pauseMenuItem.DropDownItems.Add("4 Hours", null, (s, e) => PauseAgent(4));
            _pauseMenuItem.DropDownItems.Add("8 Hours", null, (s, e) => PauseAgent(8));
            _pauseMenuItem.DropDownItems.Add("24 Hours", null, (s, e) => PauseAgent(24));
            _pauseMenuItem.DropDownItems.Add("Indefinitely", null, (s, e) => PauseAgent(0));
            contextMenu.Items.Add(_pauseMenuItem);

            _resumeMenuItem = new ToolStripMenuItem("Resume Agent");
            _resumeMenuItem.Click += (s, e) => ResumeAgent();
            _resumeMenuItem.Visible = false;
            contextMenu.Items.Add(_resumeMenuItem);

            contextMenu.Items.Add("Exit", null, (s, e) => 
            {
                LiveStateWriter.WriteCleared(_defaultMode);
                CleanupTrayIcon();
                Application.Current.Shutdown();
            });

            _notifyIcon.ContextMenuStrip = contextMenu;
        }

        private void CleanupTrayIcon()
        {
            if (_notifyIcon != null)
            {
                _notifyIcon.Visible = false;
                var oldIcon = _notifyIcon.Icon;
                _notifyIcon.Icon = null;
                if (oldIcon != null && oldIcon != SystemIcons.Application)
                {
                    oldIcon.Dispose();
                }
                _notifyIcon.Dispose();
            }

            if (_currentIconHandle != IntPtr.Zero)
            {
                DestroyIcon(_currentIconHandle);
                _currentIconHandle = IntPtr.Zero;
            }
        }

        protected override void OnClosed(EventArgs e)
        {
            LiveStateWriter.WriteCleared(_defaultMode);
            CleanupTrayIcon();
            base.OnClosed(e);
        }

        private static HashSet<string> GetRunningProcessNames()
        {
            var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            Process[] processes = Process.GetProcesses();
            try
            {
                foreach (var proc in processes)
                {
                    names.Add(proc.ProcessName);
                }
            }
            finally
            {
                foreach (var proc in processes)
                {
                    proc.Dispose();
                }
            }
            return names;
        }

        private async void Timer_Tick(object? sender, EventArgs e)
        {
            if (_isPaused)
            {
                if (_pauseUntil.HasValue && DateTime.Now >= _pauseUntil.Value)
                {
                    ResumeAgent();
                }
                else
                {
                    if (_pauseUntil.HasValue)
                    {
                        var remaining = _pauseUntil.Value - DateTime.Now;
                        PauseDurationComboBox.Text = $"{(int)remaining.TotalHours:D2}h {remaining.Minutes:D2}m";
                    }
                    return;
                }
            }

            if (_isSwitching) return;

            var runningProcesses = GetRunningProcessNames();

            TargetMode targetMode = _defaultMode;
            bool hasMatchedProfile = false;
            string? matchedProfileName = null;

            foreach (var profile in _profiles)
            {
                if (runningProcesses.Contains(profile.ProcessName))
                {
                    hasMatchedProfile = true;
                    matchedProfileName = profile.ProcessName;
                    targetMode = profile.Mode;
                    if (targetMode == TargetMode.Turbo) break;
                }
            }

            bool isAppExit = _hadMatchedProfile && !hasMatchedProfile;
            _hadMatchedProfile = hasMatchedProfile;
            _matchedProfileName = matchedProfileName;

            TargetMode? actualMode = GHelperStatus.GetCurrentMode();
            bool needsSwitch = _currentMode != targetMode || (actualMode.HasValue && actualMode.Value != targetMode);

            if (needsSwitch)
            {
                await ApplyModeChangeAsync(targetMode, isAppExit);
            }

            LiveStateWriter.WriteIfChanged(hasMatchedProfile, _matchedProfileName, _currentMode, _isPaused);
        }

        private async Task ApplyModeChangeAsync(TargetMode targetMode, bool isAppExit)
        {
            _isSwitching = true;
            try
            {
                if (isAppExit)
                {
                    // Allow exclusive fullscreen / DirectX resolution changes to settle
                    await Task.Delay(300);
                }

                TargetMode? verifiedMode = null;
                const int maxAttempts = 3;

                for (int attempt = 1; attempt <= maxAttempts; attempt++)
                {
                    await GHelperHotkeys.SetModeAsync(targetMode);
                    await Task.Delay(700);

                    verifiedMode = GHelperStatus.GetCurrentMode();
                    if (!verifiedMode.HasValue || verifiedMode.Value == targetMode)
                    {
                        break;
                    }
                }

                _currentMode = verifiedMode ?? targetMode;
                CurrentModeText.Text = _currentMode.ToString();
                UpdateTrayIcon();
            }
            finally
            {
                _isSwitching = false;
            }
        }

        private void DefaultModeComboBox_SelectionChanged(object sender, System.Windows.Controls.SelectionChangedEventArgs e)
        {
            if (DefaultModeComboBox.SelectedItem is TargetMode mode)
            {
                _defaultMode = mode;
                SaveConfig();
            }
        }

        private void SaveConfig()
        {
            var config = new AppConfig
            {
                DefaultMode = _defaultMode,
                Profiles = _profiles.ToList()
            };
            ConfigManager.SaveConfig(config);
        }

        private void AddCurrentApp_Click(object sender, RoutedEventArgs e)
        {
            var existingProcesses = _profiles.Select(p => p.ProcessName).ToHashSet(StringComparer.OrdinalIgnoreCase);
            var runningApps = new List<ProcessInfo>();
            Process[] processes = Process.GetProcesses();
            try
            {
                runningApps = processes
                    .Where(p => !string.IsNullOrEmpty(p.MainWindowTitle)
                                && !p.ProcessName.Equals("GHelper", StringComparison.OrdinalIgnoreCase)
                                && !p.ProcessName.Equals("GHelperAutoProfileSwitcher", StringComparison.OrdinalIgnoreCase)
                                && !existingProcesses.Contains(p.ProcessName))
                    .Select(p => new ProcessInfo
                    {
                        ProcessName = p.ProcessName,
                        WindowTitle = p.MainWindowTitle
                    })
                    .GroupBy(p => p.ProcessName, StringComparer.OrdinalIgnoreCase)
                    .Select(g => g.First())
                    .OrderBy(p => p.ProcessName)
                    .ToList();
            }
            finally
            {
                foreach (var proc in processes)
                {
                    proc.Dispose();
                }
            }

            var dialog = new ProcessSelectionDialog(runningApps);
            dialog.Owner = this;
            if (dialog.ShowDialog() == true)
            {
                string selectedProcess = dialog.SelectedProcess;
                if (!string.IsNullOrEmpty(selectedProcess) && !_profiles.Any(p => p.ProcessName.Equals(selectedProcess, StringComparison.OrdinalIgnoreCase)))
                {
                    _profiles.Add(new AppProfile { ProcessName = selectedProcess, Mode = TargetMode.Turbo });
                    SaveConfig();
                }
            }
        }

        private void ProfilesGrid_CellEditEnding(object sender, DataGridCellEditEndingEventArgs e)
        {
            if (e.EditAction == DataGridEditAction.Commit)
            {
                Dispatcher.BeginInvoke(new Action(SaveConfig), DispatcherPriority.Background);
            }
        }

        private void RemoveProfile_Click(object sender, RoutedEventArgs e)
        {
            if ((sender as System.Windows.Controls.Button)?.DataContext is AppProfile profile)
            {
                _profiles.Remove(profile);
                SaveConfig();
            }
        }

        private void Save_Click(object sender, RoutedEventArgs e)
        {
            SaveConfig();
            MessageBox.Show("Configuration saved.", "Success", MessageBoxButton.OK, MessageBoxImage.Information);
        }

        private void Window_StateChanged(object sender, EventArgs e)
        {
            if (WindowState == WindowState.Minimized)
            {
                Hide();
            }
        }

        private void Window_Closing(object sender, System.ComponentModel.CancelEventArgs e)
        {
            e.Cancel = true;
            Hide();
        }

        private void CheckStartWithWindows()
        {
            using (RegistryKey? key = Registry.CurrentUser.OpenSubKey(@"SOFTWARE\Microsoft\Windows\CurrentVersion\Run", false))
            {
                if (key != null)
                {
                    StartWithWindowsCheckBox.IsChecked = key.GetValue("GHelperAutoProfileSwitcher") != null;
                }
            }
        }

        private void StartWithWindowsCheckBox_Click(object sender, RoutedEventArgs e)
        {
            using (RegistryKey? key = Registry.CurrentUser.OpenSubKey(@"SOFTWARE\Microsoft\Windows\CurrentVersion\Run", true))
            {
                if (key != null)
                {
                    if (StartWithWindowsCheckBox.IsChecked == true)
                    {
                        using var currentProc = Process.GetCurrentProcess();
                        string path = currentProc.MainModule?.FileName ?? string.Empty;
                        if (!string.IsNullOrEmpty(path))
                        {
                            key.SetValue("GHelperAutoProfileSwitcher", $"\"{path}\" -hidden");
                        }
                    }
                    else
                    {
                        key.DeleteValue("GHelperAutoProfileSwitcher", false);
                    }
                }
            }
        }

        private int _lastSelectedPauseIndex = 4; // Default to 'Indefinitely'

        private void PauseAgent(double hours)
        {
            _lastSelectedPauseIndex = PauseDurationComboBox.SelectedIndex;
            _isPaused = true;
            if (hours > 0)
                _pauseUntil = DateTime.Now.AddHours(hours);
            else
                _pauseUntil = null;
            
            UpdatePauseUI();
            UpdateTrayIcon();
            LiveStateWriter.WriteIfChanged(_hadMatchedProfile, _matchedProfileName, _currentMode, _isPaused);
        }

        private void ResumeAgent()
        {
            _isPaused = false;
            _pauseUntil = null;
            
            UpdatePauseUI();
            UpdateTrayIcon();
            PauseDurationComboBox.SelectedIndex = _lastSelectedPauseIndex;
            LiveStateWriter.WriteIfChanged(_hadMatchedProfile, _matchedProfileName, _currentMode, _isPaused);
        }

        private void UpdatePauseUI()
        {
            if (_pauseMenuItem != null) _pauseMenuItem.Visible = !_isPaused;
            if (_resumeMenuItem != null) _resumeMenuItem.Visible = _isPaused;
            
            if (_isPaused)
            {
                PauseResumeButton.Content = "Resume";
                PauseDurationComboBox.IsEditable = true;
                PauseDurationComboBox.IsReadOnly = true;
                if (_pauseUntil.HasValue)
                {
                    var remaining = _pauseUntil.Value - DateTime.Now;
                    PauseDurationComboBox.Text = $"{(int)remaining.TotalHours:D2}h {remaining.Minutes:D2}m";
                }
                else
                {
                    PauseDurationComboBox.Text = "Indefinite";
                }
            }
            else
            {
                PauseResumeButton.Content = "Pause";
                PauseDurationComboBox.IsEditable = false;
                PauseDurationComboBox.IsReadOnly = false;
            }
        }

        private void PauseResumeButton_Click(object sender, RoutedEventArgs e)
        {
            if (_isPaused)
            {
                ResumeAgent();
            }
            else
            {
                if (PauseDurationComboBox.SelectedItem is System.Windows.Controls.ComboBoxItem item && 
                    item.Tag != null && double.TryParse(item.Tag.ToString(), out double hours))
                {
                    PauseAgent(hours);
                }
                else
                {
                    PauseAgent(0);
                }
            }
        }
    }
}