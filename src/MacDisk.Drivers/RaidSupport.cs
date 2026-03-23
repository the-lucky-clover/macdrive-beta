using System;
using System.Collections.Generic;
using System.Linq;

namespace MacDisk.Drivers
{
    /// <summary>
    /// Apple RAID 0 (striping) volume implementation
    /// </summary>
    public class AppleRaid0Volume : IVolume
    {
        private readonly List<IPhysicalDisk> _disks;

        public AppleRaid0Volume(IEnumerable<IPhysicalDisk> disks)
        {
            _disks = disks.OrderBy(d => d.Index).ToList();
        }

        public string VolumeType => "Apple RAID 0";

        public long Size => _disks.Sum(d => d.Size);

        public byte[] ReadBlock(long blockNumber)
        {
            // Stripe across disks: block N goes to disk (N % diskCount)
            var diskIndex = (int)(blockNumber % _disks.Count);
            var diskBlock = blockNumber / _disks.Count;
            return _disks[diskIndex].ReadBlock(diskBlock);
        }

        public void WriteBlock(long blockNumber, byte[] data)
        {
            // Stripe across disks: block N goes to disk (N % diskCount)
            var diskIndex = (int)(blockNumber % _disks.Count);
            var diskBlock = blockNumber / _disks.Count;
            _disks[diskIndex].WriteBlock(diskBlock, data);
        }
    }

    /// <summary>
    /// Apple RAID 1 (mirroring) volume implementation
    /// </summary>
    public class AppleRaid1Volume : IVolume
    {
        private readonly List<IPhysicalDisk> _disks;

        public AppleRaid1Volume(IEnumerable<IPhysicalDisk> disks)
        {
            _disks = disks.OrderBy(d => d.Index).ToList();
        }

        public string VolumeType => "Apple RAID 1";

        public long Size => _disks.First().Size; // Size of one disk

        public byte[] ReadBlock(long blockNumber)
        {
            // Read from first available disk
            foreach (var disk in _disks)
            {
                try
                {
                    return disk.ReadBlock(blockNumber);
                }
                catch
                {
                    // Try next disk
                    continue;
                }
            }
            throw new IOException("All disks in RAID 1 set are unavailable");
        }

        public void WriteBlock(long blockNumber, byte[] data)
        {
            // Write to all disks
            var exceptions = new List<Exception>();
            foreach (var disk in _disks)
            {
                try
                {
                    disk.WriteBlock(blockNumber, data);
                }
                catch (Exception ex)
                {
                    exceptions.Add(ex);
                }
            }

            if (exceptions.Count == _disks.Count)
            {
                throw new AggregateException("Failed to write to all disks in RAID 1 set", exceptions);
            }
        }
    }

    /// <summary>
    /// SoftRAID volume implementation
    /// </summary>
    public class SoftRaidVolume : IVolume
    {
        private readonly List<IPhysicalDisk> _disks;
        private readonly string _raidType;

        public SoftRaidVolume(IEnumerable<IPhysicalDisk> disks, string raidType)
        {
            _disks = disks.OrderBy(d => d.Index).ToList();
            _raidType = raidType;
        }

        public string VolumeType => $"SoftRAID {_raidType}";

        public long Size
        {
            get
            {
                switch (_raidType)
                {
                    case "0": return _disks.Sum(d => d.Size);
                    case "1": return _disks.First().Size;
                    default: return 0;
                }
            }
        }

        public byte[] ReadBlock(long blockNumber)
        {
            switch (_raidType)
            {
                case "0":
                    var diskIndex = (int)(blockNumber % _disks.Count);
                    var diskBlock = blockNumber / _disks.Count;
                    return _disks[diskIndex].ReadBlock(diskBlock);
                case "1":
                    return ReadRaid1Block(blockNumber);
                default:
                    throw new NotSupportedException($"SoftRAID {_raidType} not supported");
            }
        }

        public void WriteBlock(long blockNumber, byte[] data)
        {
            switch (_raidType)
            {
                case "0":
                    var diskIndex0 = (int)(blockNumber % _disks.Count);
                    var diskBlock0 = blockNumber / _disks.Count;
                    _disks[diskIndex0].WriteBlock(diskBlock0, data);
                    break;
                case "1":
                    WriteRaid1Block(blockNumber, data);
                    break;
                default:
                    throw new NotSupportedException($"SoftRAID {_raidType} not supported");
            }
        }

        private byte[] ReadRaid1Block(long blockNumber)
        {
            foreach (var disk in _disks)
            {
                try
                {
                    return disk.ReadBlock(blockNumber);
                }
                catch
                {
                    continue;
                }
            }
            throw new IOException("All disks in SoftRAID 1 set are unavailable");
        }

        private void WriteRaid1Block(long blockNumber, byte[] data)
        {
            var exceptions = new List<Exception>();
            foreach (var disk in _disks)
            {
                try
                {
                    disk.WriteBlock(blockNumber, data);
                }
                catch (Exception ex)
                {
                    exceptions.Add(ex);
                }
            }

            if (exceptions.Count == _disks.Count)
            {
                throw new AggregateException("Failed to write to all disks in SoftRAID 1 set", exceptions);
            }
        }
    }
}