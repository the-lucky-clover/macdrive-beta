using System;
using System.IO;

namespace MacDisk.Core
{
    internal static class AppLogger
    {
        private static readonly object SyncRoot = new object();
        private static readonly string LogPath = BuildLogPath();

        private static string BuildLogPath()
        {
            string baseDirectory = AppContext.BaseDirectory;
            string logsDirectory = Path.Combine(baseDirectory, "logs");

            try
            {
                Directory.CreateDirectory(logsDirectory);
            }
            catch
            {
                return Path.Combine(baseDirectory, "macdisk.log");
            }

            return Path.Combine(logsDirectory, $"macdisk_{DateTime.Now:yyyyMMdd_HHmmss}.log");
        }

        internal static void Log(string source, string message)
        {
            string safeSource = MountSecurity.SanitizeForLog(source, 128);
            string safeMessage = MountSecurity.SanitizeForLog(message);
            string entry = $"[{DateTime.Now:O}] [{safeSource}] {safeMessage}";

            try
            {
                lock (SyncRoot)
                {
                    File.AppendAllText(LogPath, entry + Environment.NewLine);
                }
            }
            catch
            {
            }
        }
    }
}
