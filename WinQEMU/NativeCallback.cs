using System;

namespace WinQEMU
{
    /// <summary>
    /// Code Windows calls itself (a window procedure, a subclass, a task dialog's callback). An exception that leaves it
    /// crosses native frames, never reaches Application.UnhandledException (App.OnUnhandledException), and ends the
    /// process at once: WinQEMU, and every QEMU it started, a power cut for each guest. These procedures run arbitrary
    /// code (a click on the console, the pointer sent to QEMU, the tray menu, Windows' shutdown), so each is guarded:
    /// the exception is reported (crash.log, error bar) and Windows gets the answer it would have had by default.
    /// </summary>
    internal static class NativeCallback
    {
        public static IntPtr Guard(Func<IntPtr> body, Func<IntPtr> fallback)
        {
            try
            {
                return body();
            }
            catch (Exception exception)
            {
                App.Report(exception);
                try
                {
                    return fallback();
                }
                catch (Exception)
                {
                    return IntPtr.Zero;
                }
            }
        }

        public static int Guard(Func<int> body, int fallback)
        {
            try
            {
                return body();
            }
            catch (Exception exception)
            {
                App.Report(exception);
                return fallback;
            }
        }
    }
}
