using System;
using System.Globalization;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Windows.Forms;

namespace MosBondScreener
{
    internal static class Program
    {
        [STAThread]
        private static void Main()
        {
            CultureInfo culture = CultureInfo.GetCultureInfo("ru-RU");
            Thread.CurrentThread.CurrentCulture = culture;
            Thread.CurrentThread.CurrentUICulture = culture;
            CultureInfo.DefaultThreadCurrentCulture = culture;
            CultureInfo.DefaultThreadCurrentUICulture = culture;

            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            Application.ThreadException += Application_ThreadException;
            AppDomain.CurrentDomain.UnhandledException += CurrentDomain_UnhandledException;

            try
            {
                SetProcessDPIAware();
            }
            catch
            {
            }

            try
            {
                Application.Run(new MainForm());
            }
            catch (Exception ex)
            {
                ShowFatal(ex);
            }
        }

        private static void Application_ThreadException(object sender, ThreadExceptionEventArgs e)
        {
            ShowFatal(e == null ? null : e.Exception);
        }

        private static void CurrentDomain_UnhandledException(object sender, UnhandledExceptionEventArgs e)
        {
            ShowFatal(e == null ? null : e.ExceptionObject as Exception);
        }

        private static void ShowFatal(Exception exception)
        {
            string logPath = WriteErrorLog(exception);
            string message =
                "\u041f\u0440\u043e\u0438\u0437\u043e\u0448\u043b\u0430 \u043d\u0435\u043f\u0440\u0435\u0434\u0432\u0438\u0434\u0435\u043d\u043d\u0430\u044f \u043e\u0448\u0438\u0431\u043a\u0430.";

            if (!string.IsNullOrEmpty(logPath))
            {
                message += "\n\n\u0416\u0443\u0440\u043d\u0430\u043b: " + logPath;
            }
            if (exception != null && !string.IsNullOrEmpty(exception.Message))
            {
                message += "\n\n" + exception.Message;
            }

            try
            {
                MessageBox.Show(
                    message,
                    "MOS Bond Screener",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Error);
            }
            catch
            {
            }
        }

        private static string WriteErrorLog(Exception exception)
        {
            try
            {
                string directory = Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                    "MosBondScreener");
                Directory.CreateDirectory(directory);
                string path = Path.Combine(directory, "error.log");

                StringBuilder text = new StringBuilder();
                text.AppendLine("MOS Bond Screener");
                text.AppendLine(DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture));
                text.AppendLine();
                text.AppendLine(exception == null ? "Unknown error." : exception.ToString());
                text.AppendLine();

                File.AppendAllText(path, text.ToString(), new UTF8Encoding(false));
                return path;
            }
            catch
            {
                return null;
            }
        }

        [DllImport("user32.dll")]
        private static extern bool SetProcessDPIAware();
    }
}
