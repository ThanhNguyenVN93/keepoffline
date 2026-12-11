using System;
using System.Linq;
using System.Threading;
using System.Windows.Forms;

namespace KeepOffline;

internal static class Program
{
    [STAThread]
    private static int Main(string[] args)
    {
        // Kiểm thử tự động không giao diện: KeepOffline.exe --selftest (dùng dữ liệu tạm, không đụng dữ liệu thật)
        if (args.Contains("--selftest")) return Services.SelfTest.Run();

        Services.Log.Init();
        try { Loc.Init(Services.AppSettings.Load().Language); } catch { Loc.Init("auto"); }
        AppDomain.CurrentDomain.UnhandledException += (_, e) => Services.Log.Error("Lỗi không bắt được", e.ExceptionObject as Exception);
        Application.ThreadException += (_, e) => Services.Log.Error("Lỗi giao diện", e.Exception);
        Application.ApplicationExit += (_, _) => Services.Log.Info("=== Thoát ===");

        // Một bản chạy duy nhất (hai bản dùng chung hồ sơ WebView2 sẽ xung đột); bản thứ hai chỉ đánh thức bản đầu
        Mutex? single = null;
        EventWaitHandle? showEvent = null;
        try
        {
            single = new Mutex(true, @"Local\KeepOffline.Single", out bool createdNew);
            showEvent = new EventWaitHandle(false, EventResetMode.AutoReset, @"Local\KeepOffline.Show");
            if (!createdNew)
            {
                Services.Log.Info("Đã có bản đang chạy, đánh thức bản đó rồi thoát");
                showEvent.Set();
                return 0;
            }
        }
        catch (Exception ex)
        {
            Services.Log.Warn("Không tạo được khóa một-bản-chạy (" + ex.Message + "), vẫn chạy tiếp");
        }

        Application.EnableVisualStyles();
        Application.SetCompatibleTextRenderingDefault(false);
        var form = new MainForm(args.Contains("--tray"));
        if (showEvent != null)
        {
            var waiter = new Thread(() =>
            {
                while (showEvent.WaitOne())
                {
                    try { if (form.IsHandleCreated) form.BeginInvoke(new Action(form.ActivateFromAnotherInstance)); } catch { return; }
                }
            }) { IsBackground = true };
            waiter.Start();
        }
        Application.Run(form);
        GC.KeepAlive(single);
        return 0;
    }
}
