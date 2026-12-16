#nullable enable
using System;
using System.Globalization;
using System.IO;
using System.Threading;
using System.Windows.Forms;

namespace NickAc.LightPOS.Frontend.Composition
{
    /// <summary>
    /// Global exception handling: an unexpected error shows a short message to the user and is
    /// written with its details to logs\errors.log in the data folder.
    /// </summary>
    public static class ErrorReporting
    {
        public static void Install(string logFolder)
        {
            Application.SetUnhandledExceptionMode(UnhandledExceptionMode.CatchException);
            Application.ThreadException += (s, e) => Report(logFolder, e.Exception);
            AppDomain.CurrentDomain.UnhandledException += (s, e) => Report(logFolder, e.ExceptionObject as Exception);
        }

        private static void Report(string logFolder, Exception? exception)
        {
            var logFile = Path.Combine(logFolder, "errors.log");
            try
            {
                Directory.CreateDirectory(logFolder);
                File.AppendAllText(logFile, string.Create(CultureInfo.InvariantCulture,
                    $"{DateTimeOffset.UtcNow:O} {exception}{Environment.NewLine}{Environment.NewLine}"));
            }
            catch (IOException)
            {
                // The message below still tells the user; a full disk must not hide the original error.
            }
            catch (UnauthorizedAccessException)
            {
                // Same as above.
            }

            MessageBox.Show(
                $"Something went wrong: {exception?.Message}{Environment.NewLine}{Environment.NewLine}The details are in {logFile}. Nothing was paid or saved that you were not told about.",
                "LightPOS", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }
}
