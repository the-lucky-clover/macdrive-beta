using System;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Threading;

namespace MacDisk
{
    public partial class App : System.Windows.Application
    {
        [DllImport("user32.dll")]
        private static extern int GetSystemMetrics(int nIndex);

        private const int SM_CXSCREEN = 0;
        private const int SM_CYSCREEN = 1;

        static App()
        {
            AppDomain.CurrentDomain.UnhandledException += CurrentDomain_UnhandledException;
        }

        private static void CurrentDomain_UnhandledException(object sender, UnhandledExceptionEventArgs e)
        {
            var ex = e.ExceptionObject as Exception;
            if (ex is System.ComponentModel.Win32Exception win32Ex && win32Ex.NativeErrorCode == 8)
            {
                Console.WriteLine("No display detected. This is a GUI application that requires a display.");
                Environment.Exit(0);
            }
        }

        public App()
        {
            this.DispatcherUnhandledException += App_DispatcherUnhandledException;
        }

        private void App_DispatcherUnhandledException(object sender, DispatcherUnhandledExceptionEventArgs e)
        {
            if (e.Exception is System.ComponentModel.Win32Exception win32Ex && win32Ex.NativeErrorCode == 8)
            {
                Console.WriteLine("No display detected. This is a GUI application that requires a display.");
                e.Handled = true;
                Environment.Exit(0);
            }
        }

        protected override void OnStartup(StartupEventArgs e)
        {
            base.OnStartup(e);
            var mainWindow = new GUI.MainWindow();
            mainWindow.Show();
        }
    }
}
