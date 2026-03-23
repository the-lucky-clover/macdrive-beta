using System;
using MacDisk.Core.Logging;

namespace MacDisk.Core
{
    internal static class AppLogger
    {
        private static readonly IAppLogger Logger = new FileAppLogger("macdisk");

        internal static void Log(string source, string message)
        {
            Logger.Log(source, message);
        }
    }
}
