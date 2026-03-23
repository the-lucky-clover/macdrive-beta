using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;

namespace MacDisk.Core
{
    internal static class MountSecurity
    {
        private static readonly string[] PasswordRequiredKeywords =
        {
            "password",
            "passphrase",
            "encrypted",
            "filevault",
            "authentication",
            "unlock"
        };

        internal static string NormalizeDriveLetter(string driveLetter)
        {
            if (string.IsNullOrWhiteSpace(driveLetter))
            {
                return string.Empty;
            }

            char letter = char.ToUpperInvariant(driveLetter.Trim()[0]);
            if (letter < 'A' || letter > 'Z')
            {
                return string.Empty;
            }

            return letter.ToString();
        }

        internal static string SanitizeForLog(string? text, int maxLength = 2048)
        {
            if (string.IsNullOrEmpty(text))
            {
                return string.Empty;
            }

            StringBuilder cleaned = new StringBuilder(text.Length);
            foreach (char character in text)
            {
                if (character == '\r' || character == '\n' || character == '\t')
                {
                    cleaned.Append(' ');
                    continue;
                }

                if (!char.IsControl(character))
                {
                    cleaned.Append(character);
                }
            }

            string singleLine = cleaned.ToString().Trim();
            return singleLine.Length <= maxLength
                ? singleLine
                : singleLine.Substring(0, maxLength) + "...";
        }

        internal static bool LooksLikePasswordRequiredFailure(string? error)
        {
            if (string.IsNullOrWhiteSpace(error))
            {
                return false;
            }

            string text = error.ToLowerInvariant();
            return PasswordRequiredKeywords.Any(text.Contains);
        }

        internal static string BuildCommandPreview(string executablePath, IReadOnlyList<string> arguments, string password)
        {
            string sanitizedExecutable = SanitizeForLog(executablePath);
            List<string> redacted = new List<string>(arguments.Count);

            for (int index = 0; index < arguments.Count; index++)
            {
                string current = arguments[index] ?? string.Empty;
                if (!string.IsNullOrEmpty(password)
                    && index > 0
                    && string.Equals(arguments[index - 1], "-p", StringComparison.OrdinalIgnoreCase))
                {
                    redacted.Add("********");
                    continue;
                }

                redacted.Add(SanitizeForLog(current));
            }

            return string.Join(' ', new[] { sanitizedExecutable }.Concat(redacted));
        }

        internal static IReadOnlyList<string> GetMountHelperCandidates(string filesystemType)
        {
            if (string.Equals(filesystemType, "APFS", StringComparison.OrdinalIgnoreCase))
            {
                return new[]
                {
                    "fsapfsmount.exe",
                    "apfs-fuse.exe"
                };
            }

            if (string.Equals(filesystemType, "HFS+", StringComparison.OrdinalIgnoreCase)
                || string.Equals(filesystemType, "HFS", StringComparison.OrdinalIgnoreCase))
            {
                return new[]
                {
                    "fshfsmount.exe",
                    "hfsmount.exe",
                    "hfsplusmount.exe"
                };
            }

            return new[]
            {
                "fsapfsmount.exe",
                "fshfsmount.exe"
            };
        }

        internal static string? ResolveExecutablePath(string executable)
        {
            if (string.IsNullOrWhiteSpace(executable))
            {
                return null;
            }

            if (Path.IsPathRooted(executable))
            {
                return File.Exists(executable) ? executable : null;
            }

            foreach (string candidate in EnumerateExecutableCandidates(executable))
            {
                if (File.Exists(candidate))
                {
                    return candidate;
                }
            }

            return null;
        }

        private static IEnumerable<string> EnumerateExecutableCandidates(string executable)
        {
            string baseDirectory = AppContext.BaseDirectory;
            string currentDirectory = Environment.CurrentDirectory;

            yield return executable;
            yield return Path.Combine(currentDirectory, executable);
            yield return Path.Combine(baseDirectory, executable);
            yield return Path.Combine(baseDirectory, "tools", executable);
            yield return Path.Combine(baseDirectory, "bin", executable);

            string? pathEnv = Environment.GetEnvironmentVariable("PATH");
            if (string.IsNullOrWhiteSpace(pathEnv))
            {
                yield break;
            }

            foreach (string rawPath in pathEnv.Split(Path.PathSeparator))
            {
                string path = rawPath.Trim();
                if (string.IsNullOrWhiteSpace(path))
                {
                    continue;
                }

                yield return Path.Combine(path, executable);
            }
        }
    }
}
