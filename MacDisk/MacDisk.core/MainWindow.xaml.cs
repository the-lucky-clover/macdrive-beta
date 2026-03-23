using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using MacDisk.Core;

namespace MacDisk.App
{
    public partial class MainWindow : Window
    {
        private readonly DriveDetector _detector;
        private readonly MountManager _mounter;

        public MainWindow()
        {
            InitializeComponent();
            _detector = new DriveDetector();
            _mounter = new MountManager();

            _detector.DrivesUpdated += OnDrivesUpdated;
            _detector.StartMonitoring();

            InitializeDriveLetterOptions();
            InitializeTransferOptions();

            Loaded += (s, e) =>
            {
                RunIntroAnimations();
                RefreshDrives();
            };
        }

        private void OnDrivesUpdated(List<MacPartition> partitions)
        {
            Dispatcher.Invoke(() =>
            {
                DriveList.ItemsSource = partitions;
                StatusLabel.Text = $"SYSTEM READY. {partitions.Count} VOLUMES DETECTED.";
            });
        }

        private void RefreshDrives()
        {
            StatusLabel.Text = "SCANNING HARDWARE...";
            var partitions = _detector.ScanAllDrives();
            DriveList.ItemsSource = partitions;
            PasswordInput.Password = string.Empty;
            ResetTransferStateOnRefresh();
            StatusLabel.Text = partitions.Count > 0
                ? $"SYSTEM READY. {partitions.Count} VOLUMES DETECTED."
                : "NO MAC VOLUMES FOUND.";
        }

        private void DriveList_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (DriveList.SelectedItem is MacPartition selected)
            {
                DecryptionPanel.Visibility = selected.IsEncrypted ? Visibility.Visible : Visibility.Collapsed;
                MountButton.IsEnabled = true;
                SelectionHint.Text = selected.IsEncrypted
                    ? "Encrypted APFS volume detected. Provide FileVault key to mount."
                    : "Volume ready. Click initialize mount to assign the selected drive letter.";
                StatusLabel.Text = $"SELECTED: {selected.Name}\nFILESYSTEM: {selected.FilesystemType}\nENCRYPTION: {(selected.IsEncrypted ? "ACTIVE" : "NONE")}";
            }
            else
            {
                DecryptionPanel.Visibility = Visibility.Collapsed;
                MountButton.IsEnabled = false;
                SelectionHint.Text = "Select a volume from the left panel to continue.";
            }
        }

        private void RefreshButton_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                RefreshDrives();
            }
            catch (Exception ex)
            {
                StatusLabel.Text = $"ERROR: {ex.Message}";
                MessageBox.Show($"Refresh failed: {ex.Message}", "Error", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private void MountButton_Click(object sender, RoutedEventArgs e)
        {
            AttemptMountSelectedVolume();
        }

        private void PasswordInput_KeyDown(object sender, KeyEventArgs e)
        {
            if (e.Key == Key.Enter && MountButton.IsEnabled)
            {
                AttemptMountSelectedVolume();
                e.Handled = true;
            }
        }

        private void AttemptMountSelectedVolume()
        {
            if (DriveList.SelectedItem is not MacPartition selected)
            {
                return;
            }

            string password = PasswordInput.Password;
            string preferredLetter = GetSelectedDriveLetterOverride();

            StatusLabel.Text = "INITIALIZING MOUNT SEQUENCE...";

            bool success = _mounter.MountAuto(selected, password, out string driveLetter, preferredLetter);

            if (success)
            {
                OnMountSucceeded($"{driveLetter}:\\");
                SelectionHint.Text = $"Mounted at {driveLetter}:\\. You can now browse in File Explorer.";
                StatusLabel.Text = $"MOUNT SUCCESSFUL. VOLUME ACCESSIBLE AT {driveLetter}:\\";
                return;
            }

            if (string.IsNullOrWhiteSpace(password) && _mounter.LooksLikePasswordRequiredFailure())
            {
                DecryptionPanel.Visibility = Visibility.Visible;
                selected.IsEncrypted = true;
                SelectionHint.Text = "Password required by volume. Enter FileVault key and press Enter or click mount.";
                StatusLabel.Text = "PASSWORD REQUIRED. ENTER FILEVAULT KEY AND RETRY.";
                PasswordInput.Focus();
                return;
            }

            StatusLabel.Text = "MOUNT SEQUENCE ABORTED. CHECK CREDENTIALS OR DRIVER STATUS.";
            MessageBox.Show($"MOUNT FAILED. {_mounter.LastMountError}\n\nEnsure WinFsp and mount helpers are installed.", "SYSTEM ERROR", MessageBoxButton.OK, MessageBoxImage.Error);
        }

        private void InitializeDriveLetterOptions()
        {
            var options = new List<string> { "Auto (first free E:-Z:)" };
            options.AddRange(Enumerable.Range('E', 26 - ('E' - 'A')).Select(c => $"{(char)c}:"));
            DriveLetterCombo.ItemsSource = options;
            DriveLetterCombo.SelectedIndex = 0;
        }

        private string GetSelectedDriveLetterOverride()
        {
            if (DriveLetterCombo.SelectedItem is not string selected)
            {
                return string.Empty;
            }

            if (selected.StartsWith("Auto", StringComparison.OrdinalIgnoreCase))
            {
                return string.Empty;
            }

            return selected.Length > 0 ? selected[0].ToString() : string.Empty;
        }

        private void RunIntroAnimations()
        {
            Animations.FlyInScaleUp(MainContent, 0.00, 0, 24, 0.92, 0.74);
            Animations.FlyInScaleUp(HeaderPanel, 0.08, 0, -26, 0.94, 0.68);
            Animations.FlyInScaleUp(DriveListPanel, 0.16, -36, 0, 0.90, 0.72);
            Animations.FlyInScaleUp(InfoPanel, 0.24, 36, 0, 0.90, 0.72);
            Animations.FlyInScaleUp(FooterPanel, 0.30, 0, 22, 0.94, 0.66);
        }

        private void CloseButton_Click(object sender, RoutedEventArgs e)
        {
            Close();
        }

        protected override void OnMouseLeftButtonDown(MouseButtonEventArgs e)
        {
            base.OnMouseLeftButtonDown(e);
            DragMove();
        }
    }
}
