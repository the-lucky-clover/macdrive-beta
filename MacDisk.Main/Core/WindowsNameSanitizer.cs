using System;
using System.Collections.Generic;
using System.Linq;

namespace MacDisk.Core
{
    internal static class WindowsNameSanitizer
    {
        private static readonly HashSet<string> ReservedDeviceNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "CON", "PRN", "AUX", "NUL",
            "COM1", "COM2", "COM3", "COM4", "COM5", "COM6", "COM7", "COM8", "COM9",
            "LPT1", "LPT2", "LPT3", "LPT4", "LPT5", "LPT6", "LPT7", "LPT8", "LPT9"
        };

        internal static string SanitizeSegment(string segment)
        {
            if (string.IsNullOrWhiteSpace(segment))
            {
                return "_";
            }

            // Block path traversal segments explicitly.
            if (segment is "." or "..")
            {
                return "_";
            }

            char[] invalid = System.IO.Path.GetInvalidFileNameChars();
            HashSet<char> invalidSet = new HashSet<char>(invalid);

            char[] buffer = segment
                .Select(ch => invalidSet.Contains(ch) ? '_' : ch)
                .ToArray();

            string cleaned = new string(buffer);

            // Windows disallows trailing spaces/dots.
            cleaned = cleaned.TrimEnd(' ', '.');
            if (cleaned.Length == 0)
            {
                cleaned = "_";
            }

            // Reserved device names are invalid even with extensions (CON.txt).
            string baseName = cleaned.Split('.')[0];
            if (ReservedDeviceNames.Contains(baseName))
            {
                cleaned = cleaned + "_";
            }

            return cleaned;
        }
    }
}
