using System;
using System.Windows.Forms;

namespace KeepOffline;

internal static class Program
{
    [STAThread]
    private static void Main()
    {
        Services.Log.Init();
        AppDomain.CurrentDomain.UnhandledException += (_, e) => Services.Log.Error("Lỗi không bắt được", e.ExceptionObject as Exception);
        Application.ThreadException += (_, e) => Services.Log.Error("Lỗi giao diện", e.Exception);
        Application.ApplicationExit += (_, _) => Services.Log.Info("=== Thoát ===");
        Application.EnableVisualStyles();
        Application.SetCompatibleTextRenderingDefault(false);
        Application.Run(new MainForm());
    }
}
