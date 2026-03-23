using System;
using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using MacDisk.Core;

namespace MacDisk.GUI
{
    public partial class MainWindow
    {
        private readonly SecureDataTransferService _transferService = new SecureDataTransferService();
        private bool _isTransferBusy;
        private string _mountedDriveRoot = string.Empty;

        private void InitializeTransferOptions()
        {
            TransferDirectionCombo.ItemsSource = new List<string>
            {
                "Mac → Windows",
                "Windows → Mac"
            };
            TransferDirectionCombo.SelectedIndex = 0;

            TransferSourcePath.Text = string.Empty;
            TransferDestinationPath.Text = string.Empty;
            TransferStatus.Text = string.Empty;
            TransferProgress.Visibility = Visibility.Collapsed;

            UpdateTransferUiState();
        }

        private void TransferDirectionCombo_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            ApplyTransferDefaultsForDirection();
            UpdateTransferUiState();
        }

        private void TransferPaths_TextChanged(object sender, TextChangedEventArgs e)
        {
            UpdateTransferUiState();
        }

        private void ApplyTransferDefaultsForDirection()
        {
            if (string.IsNullOrWhiteSpace(_mountedDriveRoot) || !Directory.Exists(_mountedDriveRoot))
            {
                return;
            }

            if (TransferDirectionCombo.SelectedIndex == 0)
            {
                // Mac → Windows
                if (string.IsNullOrWhiteSpace(TransferSourcePath.Text))
                {
                    TransferSourcePath.Text = _mountedDriveRoot;
                }
            }
            else
            {
                // Windows → Mac
                if (string.IsNullOrWhiteSpace(TransferDestinationPath.Text))
                {
                    TransferDestinationPath.Text = _mountedDriveRoot;
                }
            }
        }

        private void BrowseSource_Click(object sender, RoutedEventArgs e)
        {
            string? path = BrowseForFolder();
            if (!string.IsNullOrWhiteSpace(path))
            {
                TransferSourcePath.Text = path;
            }
        }

        private void BrowseDestination_Click(object sender, RoutedEventArgs e)
        {
            string? path = BrowseForFolder();
            if (!string.IsNullOrWhiteSpace(path))
            {
                TransferDestinationPath.Text = path;
            }
        }

        private static string? BrowseForFolder()
        {
            var dialog = new Microsoft.Win32.OpenFileDialog
            {
                Title = "Select a folder",
                CheckFileExists = false,
                CheckPathExists = true,
                ValidateNames = false,
                FileName = "Select Folder"
            };

            bool? result = dialog.ShowDialog();
            if (result != true)
            {
                return null;
            }

            string? folder = Path.GetDirectoryName(dialog.FileName);
            return string.IsNullOrWhiteSpace(folder) ? null : folder;
        }

        private async void TransferButton_Click(object sender, RoutedEventArgs e)
        {
            string source = TransferSourcePath.Text.Trim();
            string destination = TransferDestinationPath.Text.Trim();

            if (string.IsNullOrWhiteSpace(source) || string.IsNullOrWhiteSpace(destination))
            {
                MessageBox.Show("Please choose both a source and destination path.", "Transfer", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            TransferDirection direction = TransferDirectionCombo.SelectedIndex == 0
                ? TransferDirection.MacToWindows
                : TransferDirection.WindowsToMac;

            SecureTransferOptions options = new SecureTransferOptions
            {
                Overwrite = false,
                VerifyIntegrity = true,
                PreserveTimestamps = true,
                BlockReparsePoints = true,
                BlockDevicePaths = true,
                BlockAlternateDataStreams = true,
                NormalizeWindowsNames = true
            };

            try
            {
                SetTransferUiBusy(true);
                TransferStatus.Text = "Secure transfer in progress...";

                SecureTransferResult result = await Task.Run(() => ExecuteTransfer(source, destination, direction, options));

                TransferStatus.Text = $"Transfer complete. Files: {result.FilesTransferred}, Bytes: {result.BytesTransferred}.";
                SelectionHint.Text = "Transfer complete. Integrity verified.";
                StatusLabel.Text = "SECURE TRANSFER COMPLETED.";
            }
            catch (IOException)
            {
                var overwrite = MessageBox.Show(
                    "Some destination files already exist. Overwrite them and retry?",
                    "Transfer",
                    MessageBoxButton.YesNo,
                    MessageBoxImage.Question);

                if (overwrite == MessageBoxResult.Yes)
                {
                    try
                    {
                        SetTransferUiBusy(true);
                        TransferStatus.Text = "Secure transfer (overwrite) in progress...";

                        options.Overwrite = true;
                        SecureTransferResult result = await Task.Run(() => ExecuteTransfer(source, destination, direction, options));

                        TransferStatus.Text = $"Transfer complete. Files: {result.FilesTransferred}, Bytes: {result.BytesTransferred}.";
                        SelectionHint.Text = "Transfer complete. Integrity verified.";
                        StatusLabel.Text = "SECURE TRANSFER COMPLETED.";
                    }
                    catch (Exception ex)
                    {
                        MessageBox.Show(ex.Message, "Transfer failed", MessageBoxButton.OK, MessageBoxImage.Error);
                        TransferStatus.Text = "Transfer failed.";
                    }
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show(ex.Message, "Transfer failed", MessageBoxButton.OK, MessageBoxImage.Error);
                TransferStatus.Text = "Transfer failed.";
            }
            finally
            {
                SetTransferUiBusy(false);
            }
        }

        private SecureTransferResult ExecuteTransfer(string source, string destination, TransferDirection direction, SecureTransferOptions options)
        {
            if (File.Exists(source))
            {
                return _transferService.TransferFile(source, destination, direction, options);
            }

            return _transferService.TransferDirectory(source, destination, direction, options);
        }

        private void SetTransferUiBusy(bool isBusy)
        {
            _isTransferBusy = isBusy;
            TransferProgress.Visibility = isBusy ? Visibility.Visible : Visibility.Collapsed;
            UpdateTransferUiState();
        }

        private void UpdateTransferUiState()
        {
            bool hasMount = !string.IsNullOrWhiteSpace(_mountedDriveRoot);
            bool hasPaths = !string.IsNullOrWhiteSpace(TransferSourcePath.Text) && !string.IsNullOrWhiteSpace(TransferDestinationPath.Text);

            TransferDirectionCombo.IsEnabled = !_isTransferBusy;
            TransferSourcePath.IsEnabled = !_isTransferBusy;
            TransferDestinationPath.IsEnabled = !_isTransferBusy;

            TransferButton.IsEnabled = !_isTransferBusy && hasMount && hasPaths;
            MountButton.IsEnabled = !_isTransferBusy && DriveList.SelectedItem is MacPartition;
        }

        private void ResetTransferStateOnRefresh()
        {
            _mountedDriveRoot = string.Empty;
            TransferSourcePath.Text = string.Empty;
            TransferDestinationPath.Text = string.Empty;
            TransferStatus.Text = string.Empty;
            TransferProgress.Visibility = Visibility.Collapsed;
            _isTransferBusy = false;
            UpdateTransferUiState();
        }

        private void OnMountSucceeded(string driveRoot)
        {
            _mountedDriveRoot = driveRoot;
            ApplyTransferDefaultsForDirection();
            UpdateTransferUiState();
        }
    }
}
