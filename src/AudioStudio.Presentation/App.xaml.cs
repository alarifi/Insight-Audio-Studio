using System;
using System.IO;
using System.Text;
using System.Threading.Tasks;
using System.Windows;

namespace AudioStudio.Presentation
{
    public partial class App : Application
    {
        public static string? StartupFilePath { get; private set; }
        private static readonly string LogFilePath = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "Insight Audio Studio",
            "logs",
            "app.log");
        private static bool _isShowingUiException;
        private static string? _lastUiExceptionSignature;
        private static DateTime _lastUiExceptionAtUtc;

        protected override void OnStartup(StartupEventArgs e)
        {
            DispatcherUnhandledException += (_, args) =>
            {
                LogException("DispatcherUnhandledException", args.Exception);
                args.Handled = true;

                Exception root = args.Exception.GetBaseException();
                string signature = $"{root.GetType().FullName}:{root.Message}";
                bool isDuplicate = signature == _lastUiExceptionSignature &&
                    DateTime.UtcNow - _lastUiExceptionAtUtc < TimeSpan.FromSeconds(4);

                if (_isShowingUiException || isDuplicate)
                    return;

                _lastUiExceptionSignature = signature;
                _lastUiExceptionAtUtc = DateTime.UtcNow;
                _isShowingUiException = true;

                try
                {
                    MessageBox.Show(
                        $"تعذر عرض هذا الجزء من الواجهة. تم تسجيل التفاصيل.\n\n{root.Message}",
                        "Insight Audio Studio",
                        MessageBoxButton.OK,
                        MessageBoxImage.Error);
                }
                finally
                {
                    _isShowingUiException = false;
                }
            };

            AppDomain.CurrentDomain.UnhandledException += (_, args) =>
            {
                if (args.ExceptionObject is Exception ex)
                {
                    LogException("UnhandledException", ex);
                }
            };

            TaskScheduler.UnobservedTaskException += (_, args) =>
            {
                LogException("UnobservedTaskException", args.Exception);
                args.SetObserved();
            };

            base.OnStartup(e);
            if (e.Args.Length > 0 && File.Exists(e.Args[0]))
            {
                StartupFilePath = e.Args[0];
            }
        }

        private static void LogException(string source, Exception exception)
        {
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(LogFilePath)!);
                var builder = new StringBuilder();
                builder.AppendLine($"[{DateTime.Now:yyyy-MM-dd HH:mm:ss}] {source}");
                builder.AppendLine(exception.ToString());
                builder.AppendLine(new string('-', 80));
                File.AppendAllText(LogFilePath, builder.ToString());
            }
            catch
            {
                // Logging must never crash the app.
            }
        }
    }
}
