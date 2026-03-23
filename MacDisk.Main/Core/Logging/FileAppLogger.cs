using System;
using System.IO;

namespace MacDisk.Core.Logging
{
    public sealed class FileAppLogger : IAppLogger
    {
        private static readonly object SyncRoot = new object();
        private readonly string _logPath;

        public FileAppLogger(string productPrefix)
        {
            _logPath = BuildLogPath(productPrefix);
        }

        public void Log(string source, string message)
        {
            string safeSource = MountSecurity.SanitizeForLog(source, 128);
            string safeMessage = MountSecurity.SanitizeForLog(message);
            string entry = $"[{DateTime.Now:O}] [{safeSource}] {safeMessage}";

            try
            {
                lock (SyncRoot)
                {
                    File.AppendAllText(_logPath, entry + Environment.NewLine);
                }
            }
            catch
            {
                // Deliberately swallow logging failures.
            }
        }

        private static string BuildLogPath(string productPrefix)
        {
            string safePrefix = string.IsNullOrWhiteSpace(productPrefix)
                ? "app"
                : MountSecurity.SanitizeForLog(productPrefix, 64).Replace(" ", "_").ToLowerInvariant();

            string baseDirectory = AppContext.BaseDirectory;
            string logsDirectory = Path.Combine(baseDirectory, "logs");

            try
            {
                Directory.CreateDirectory(logsDirectory);
            }
            catch
            {
                return Path.Combine(baseDirectory, safePrefix + ".log");
            }

            return Path.Combine(logsDirectory, $"{safePrefix}_{DateTime.Now:yyyyMMdd_HHmmss}.log");
        }
    }
}
