using System;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Threading;
using System.Windows.Forms;

namespace CrosshairFree
{
    internal static class Program
    {
        [STAThread]
        private static void Main(string[] args)
        {
            bool created;
            using (var mutex = new Mutex(true, "CrosshairFree_SingleInstance_v1", out created))
            using (var showEvent = new EventWaitHandle(false, EventResetMode.AutoReset, "CrosshairFree_Show_v1"))
            {
                if (!created)
                {
                    // ja esta aberto: so pede para mostrar o editor
                    showEvent.Set();
                    return;
                }

                Application.EnableVisualStyles();
                Application.SetCompatibleTextRenderingDefault(false);
                Application.SetUnhandledExceptionMode(UnhandledExceptionMode.CatchException);
                Application.ThreadException += (s, e) => Report(e.Exception);
                AppDomain.CurrentDomain.UnhandledException += (s, e) => Report(e.ExceptionObject as Exception);

                using (var g = Graphics.FromHwnd(IntPtr.Zero)) Theme.Init(g.DpiX);

                var app = new App(args.Any(a => a.Equals("--tray", StringComparison.OrdinalIgnoreCase)));
                ThreadPool.RegisterWaitForSingleObject(showEvent, (st, to) => app.InvokeShowEditor(), null, -1, false);
                Application.Run(app);
                GC.KeepAlive(mutex);
            }
        }

        private static void Report(Exception ex)
        {
            if (ex == null) return;
            try
            {
                Directory.CreateDirectory(AppSettings.Dir);
                File.AppendAllText(Path.Combine(AppSettings.Dir, "erros.log"),
                    DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss") + Environment.NewLine + ex + Environment.NewLine + Environment.NewLine);
            }
            catch { }
            try
            {
                MessageBox.Show("Ocorreu um erro, mas o app continua rodando.\n\n" + ex.Message +
                                "\n\nDetalhes salvos em %AppData%\\CrosshairFree\\erros.log",
                                "Crosshair Free", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
            catch { }
        }
    }
}
