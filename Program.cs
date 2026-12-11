using System;
using System.Linq;
using System.Threading;
using System.Windows.Forms;

namespace KeepOffline;

internal static class Program
{
    // Single file: DLL của WebView2 nằm trong exe (resource "asm.*"), loader native ("native.*") được giải ra một lần rồi LoadLibrary
    static Program()
    {
        AppDomain.CurrentDomain.AssemblyResolve += (_, e) =>
        {
            var name = new System.Reflection.AssemblyName(e.Name).Name;
            using var s = typeof(Program).Assembly.GetManifestResourceStream("asm." + name + ".dll");
            if (s == null) return null;
            var buf = new byte[s.Length];
            int off = 0, n;
            while (off < buf.Length && (n = s.Read(buf, off, buf.Length - off)) > 0) off += n;
            return System.Reflection.Assembly.Load(buf);
        };
        try
        {
            var res = "native." + (Environment.Is64BitProcess ? "x64" : "x86") + ".WebView2Loader.dll";
            using var s = typeof(Program).Assembly.GetManifestResourceStream(res);
            if (s != null)
            {
                var dir = System.IO.Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "KeepOffline", "native", s.Length.ToString());
                System.IO.Directory.CreateDirectory(dir);
                var path = System.IO.Path.Combine(dir, "WebView2Loader.dll");
                if (!System.IO.File.Exists(path) || new System.IO.FileInfo(path).Length != s.Length)
                    using (var f = System.IO.File.Create(path)) s.CopyTo(f);
                LoadLibrary(path);
            }
        }
        catch { }
    }

    [System.Runtime.InteropServices.DllImport("kernel32.dll", CharSet = System.Runtime.InteropServices.CharSet.Unicode)]
    private static extern IntPtr LoadLibrary(string path);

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
