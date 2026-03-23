using System;
using System.Linq;
using MacDisk.Core.Services;

namespace MacDisk.Core.CLI
{
    public class MacDiskCli
    {
        private readonly DiskService _diskService = new();

        public void Execute(string[] args)
        {
            if (args.Length == 0)
            {
                PrintHelp();
                return;
            }

            switch (args[0].ToLower())
            {
                case "list":
                    ListDisks();
                    break;
                case "mount":
                    if (args.Length < 3) Console.WriteLine("Usage: macdisk mount <volume> <drive_letter>");
                    else Console.WriteLine($"Mounting {args[1]} to {args[2]}...");
                    break;
                default:
                    PrintHelp();
                    break;
            }
        }

        private void ListDisks()
        {
            var disks = _diskService.ScanForMacDisks();
            Console.WriteLine("Detected Mac Disks:");
            foreach (var disk in disks)
            {
                Console.WriteLine($"- {disk.VolumeName} ({disk.FileSystemType}) - {disk.TotalSize / 1024 / 1024 / 1024} GB");
            }
        }

        private void PrintHelp()
        {
            Console.WriteLine("MacDisk CLI v1.0");
            Console.WriteLine("Commands:");
            Console.WriteLine("  list              List all detected Mac disks");
            Console.WriteLine("  mount <vol> <dr>  Mount a volume to a drive letter");
            Console.WriteLine("  unmount <dr>      Unmount a drive letter");
        }
    }
}
