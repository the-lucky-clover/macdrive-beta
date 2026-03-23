using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using MacDisk.Core;
using MacDisk.Core.Logging;

namespace MacDisk.GUI
{
    public partial class MainWindow : Window
    {
        private readonly DriveDetector _detector;
        private readonly MountManager _mounter;
        private readonly IDriveOperationService _driveOperationService;

        public MainWindow()
        {
            InitializeComponent();
            _detector = new DriveDetector();
            _mounter = new MountManager();
            _driveOperationService = new DriveOperationService(
                _mounter,
                new UnlockRetryPolicy(),
                new FileAppLogger("macdisk"));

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

        private void PasswordInput_KeyDown(object sender, System.Windows.Input.KeyEventArgs e)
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

            _ = AttemptMountSelectedVolumeAsync(selected);
        }

        private async Task AttemptMountSelectedVolumeAsync(MacPartition selected)
        {
            string initialPassword = PasswordInput.Password;
            string preferredLetter = GetSelectedDriveLetterOverride();

            StatusLabel.Text = "INITIALIZING MOUNT SEQUENCE...";

            DriveOperationResult result = await _driveOperationService.MountSelectedAsync(
                selected,
                preferredLetter,
                initialPassword,
                RequestPasswordForSelectedPartitionAsync);

            if (result.Success)
            {
                string mountedRoot = string.IsNullOrWhiteSpace(result.DriveLetter)
                    ? string.Empty
                    : $"{result.DriveLetter}:\\";
                if (!string.IsNullOrWhiteSpace(mountedRoot))
                {
                    OnMountSucceeded(mountedRoot);
                }
                SelectionHint.Text = string.IsNullOrWhiteSpace(result.DriveLetter)
                    ? "Mounted. You can now browse in File Explorer."
                    : $"Mounted at {result.DriveLetter}:\\. You can now browse in File Explorer.";
                StatusLabel.Text = string.IsNullOrWhiteSpace(result.DriveLetter)
                    ? "MOUNT SUCCESSFUL."
                    : $"MOUNT SUCCESSFUL. VOLUME ACCESSIBLE AT {result.DriveLetter}:\\";
                return;
            }

            if (result.PasswordRequired)
            {
                DecryptionPanel.Visibility = Visibility.Visible;
                selected.IsEncrypted = true;
                SelectionHint.Text = "Password required by volume. Enter FileVault key and press Enter or click mount.";
                StatusLabel.Text = "PASSWORD REQUIRED. ENTER FILEVAULT KEY AND RETRY.";
                PasswordInput.Focus();
                return;
            }

            StatusLabel.Text = "MOUNT SEQUENCE ABORTED. CHECK CREDENTIALS OR DRIVER STATUS.";
            MessageBox.Show($"MOUNT FAILED. {result.Message}\n\nEnsure WinFsp and mount helpers are installed.", "SYSTEM ERROR", MessageBoxButton.OK, MessageBoxImage.Error);
        }

        private Task<string?> RequestPasswordForSelectedPartitionAsync()
        {
            if (DriveList.SelectedItem is not MacPartition)
            {
                return Task.FromResult<string?>(null);
            }

            DecryptionPanel.Visibility = Visibility.Visible;
            PasswordInput.Focus();
            string password = PasswordInput.Password;
            return Task.FromResult<string?>(string.IsNullOrWhiteSpace(password) ? null : password);
        }

        private Task<string?> RequestPasswordForPartitionAsync(MacPartition partition)
        {
            if (partition == null || !partition.IsEncrypted)
            {
                return Task.FromResult<string?>(string.Empty);
            }

            DriveList.SelectedItem = partition;
            DecryptionPanel.Visibility = Visibility.Visible;
            PasswordInput.Focus();

            string password = PasswordInput.Password;
            if (!string.IsNullOrWhiteSpace(password))
            {
                return Task.FromResult<string?>(password);
            }

            SelectionHint.Text = $"Password required for {partition.Name}. Enter FileVault key, then retry the batch mount.";
            StatusLabel.Text = "PASSWORD REQUIRED FOR ENCRYPTED VOLUME.";
            return Task.FromResult<string?>(null);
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

        private async void MountAllButton_Click(object sender, RoutedEventArgs e)
        {
            if (DriveList.ItemsSource is not IEnumerable<MacPartition> partitions)
            {
                StatusLabel.Text = "NO VOLUMES AVAILABLE TO MOUNT.";
                return;
            }

            var mountable = partitions
                .Where(p => p != null)
                .ToList();

            if (mountable.Count == 0)
            {
                StatusLabel.Text = "NO VOLUMES AVAILABLE TO MOUNT.";
                return;
            }

            string batchPassword = PasswordInput.Password;

            MountAllButton.IsEnabled = false;
            DismountAllButton.IsEnabled = false;
            MountButton.IsEnabled = false;

            int successCount = 0;
            int failedCount = 0;

            try
            {
                BatchDriveOperationResult batchResult = await _driveOperationService.MountAllAsync(
                    mountable,
                    batchPassword,
                    RequestPasswordForPartitionAsync,
                    (current, total, name) => { StatusLabel.Text = $"BATCH MOUNT {current}/{total}: {name}"; });

                successCount = batchResult.Succeeded;
                failedCount = batchResult.Failed;
            }
            finally
            {
                RefreshDrives();
                MountAllButton.IsEnabled = true;
                DismountAllButton.IsEnabled = true;
                MountButton.IsEnabled = DriveList.SelectedItem is MacPartition;
            }

            StatusLabel.Text = $"BATCH COMPLETE. MOUNTED: {successCount}, FAILED: {failedCount}.";
            SelectionHint.Text = successCount > 0
                ? "Batch mount completed. Review status and mounted letters."
                : "Batch mount did not complete successfully. Check helper tools and credentials.";
        }

        private async void DismountAllButton_Click(object sender, RoutedEventArgs e)
        {
            MountAllButton.IsEnabled = false;
            DismountAllButton.IsEnabled = false;
            MountButton.IsEnabled = false;

            try
            {
                StatusLabel.Text = "DISMOUNTING ALL ACTIVE VOLUMES...";
                int released = await _driveOperationService.DismountAllAsync();
                RefreshDrives();
                StatusLabel.Text = $"DISMOUNT COMPLETE. RELEASED: {released}.";
                SelectionHint.Text = "All tracked mount helpers have been stopped.";
            }
            finally
            {
                MountAllButton.IsEnabled = true;
                DismountAllButton.IsEnabled = true;
                MountButton.IsEnabled = DriveList.SelectedItem is MacPartition;
            }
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

