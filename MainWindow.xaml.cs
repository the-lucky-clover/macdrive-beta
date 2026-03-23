using System.Collections.ObjectModel;
using System.Windows;
using MacDisk.Core.Interfaces;
using MacDisk.Core.Services;

namespace MacDisk.App
{
    public partial class MainWindow : Window
    {
        public ObservableCollection<DiskViewModel> Disks { get; set; } = new();

        public MainWindow()
        {
            InitializeComponent();
            DataContext = this;
            LoadDisks();
        }

        private void LoadDisks()
        {
            var diskService = new DiskService();
            foreach (var disk in diskService.ScanForMacDisks())
            {
                Disks.Add(new DiskViewModel(disk));
            }
        }
    }

    public class DiskViewModel
    {
        private readonly IMacFileSystem _disk;

        public string VolumeName => _disk.VolumeName;
        public string FileSystemType => _disk.FileSystemType;
        public string CapacityText => $"{(_disk.TotalSize - _disk.FreeSpace) / 1024 / 1024 / 1024} GB used of {_disk.TotalSize / 1024 / 1024 / 1024} GB";
        public double UsedPercentage => (double)(_disk.TotalSize - _disk.FreeSpace) / _disk.TotalSize * 100;

        public DiskViewModel(IMacFileSystem disk)
        {
            _disk = disk;
        }
    }
}
