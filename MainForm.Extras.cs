using System;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
using KeepOffline.Services;

namespace KeepOffline;

/// <summary>Phần mở rộng của MainForm: phím tắt toàn cục, khóa theo Windows, sao lưu định kỳ, thông báo, xuất file, kiểm tra tương thích, khởi động ẩn.</summary>
public sealed partial class MainForm
{
    private const int WmHotkey = 0x0312;
    private const int HotkeyId = 0x4B4F;            // "KO"
    private const uint ModAlt = 0x1, ModControl = 0x2, ModShift = 0x4, ModNoRepeat = 0x4000;

    [DllImport("user32.dll")] private static extern bool RegisterHotKey(IntPtr hWnd, int id, uint fsModifiers, uint vk);
    [DllImport("user32.dll")] private static extern bool UnregisterHotKey(IntPtr hWnd, int id);

    private readonly bool _startHidden;
    private bool _hotkeyRegistered;
    private bool _needCenter;
    private bool _hotkeyFallbackNotified;
    private readonly System.Windows.Forms.Timer _updateTimer = new() { Interval = 60 * 60 * 1000 };
    private readonly System.Windows.Forms.Timer _backupTimer = new() { Interval = 10 * 60 * 1000 };
    private bool _backupRunning;

    public MainForm(bool startHidden) : this()
    {
        _startHidden = startHidden;
        if (startHidden)
        {
            // WebView2 cần form có handle để khởi tạo nên vẫn phải "hiện" một lần: đặt ngoài màn hình rồi Hide ngay.
            // Không đổi Opacity/ShowInTaskbar vì chúng tạo lại handle và làm WebView2 đang khởi tạo bị hủy (E_ABORT).
            StartPosition = FormStartPosition.Manual;
            Location = new System.Drawing.Point(-32000, -32000);
            _needCenter = true;
            Shown += (_, _) =>
            {
                Hide();
                Log.Info("Khởi động ẩn dưới khay (--tray)");
            };
        }
    }

    /// <summary>Bản chạy thứ hai báo hiệu: đưa cửa sổ lên trước.</summary>
    public void ActivateFromAnotherInstance() => ShowFromTray();

    private void InitExtras()
    {
        // Khóa khi Windows khóa màn hình / ngủ
        Microsoft.Win32.SystemEvents.SessionSwitch += OnSessionSwitch;
        Microsoft.Win32.SystemEvents.PowerModeChanged += OnPowerModeChanged;
        FormClosed += (_, _) =>
        {
            Microsoft.Win32.SystemEvents.SessionSwitch -= OnSessionSwitch;
            Microsoft.Win32.SystemEvents.PowerModeChanged -= OnPowerModeChanged;
        };

        // Sao lưu định kỳ
        _backupTimer.Tick += async (_, _) => await RunBackupIfDueAsync();
        _backupTimer.Start();
        Load += async (_, _) => { await Task.Delay(20000); await RunBackupIfDueAsync(); };

        // Kiểm tra bản mới (tối đa mỗi ngày một lần, im lặng nếu không có gì)
        // Kiểm tra sớm sau khi mở (8s), rồi lặp mỗi giờ để app chạy nền lâu cũng thấy bản mới; mất mạng thì lần sau thử lại
        Load += async (_, _) => { await Task.Delay(8000); await CheckForUpdateAsync(); };
        _updateTimer.Tick += async (_, _) => await CheckForUpdateAsync();
        _updateTimer.Start();
        Load += async (_, _) => { await Task.Delay(4000); if (Visible) await ShowWhatsNewAsync(); else { _settings.LastRunVersion = Services.UpdateChecker.Current.ToString(3); } };
        if (_tray != null) _tray.BalloonTipClicked += (_, _) => { if (_pendingUpdate != null) { ShowFromTray(); _ = RunUpdateFlowAsync(_pendingUpdate); } };

        // Giữ đường dẫn khởi động cùng Windows luôn đúng (khi đã bật mà exe bị di chuyển)
        StartupManager.Heal(_settings.StartWithWindows);
    }

    // ───────────── Phím tắt toàn cục ─────────────

    protected override void OnHandleCreated(EventArgs e)
    {
        base.OnHandleCreated(e);
        RegisterGlobalHotkey();
    }

    protected override void OnHandleDestroyed(EventArgs e)
    {
        if (_hotkeyRegistered) { UnregisterHotKey(Handle, HotkeyId); _hotkeyRegistered = false; }
        base.OnHandleDestroyed(e);
    }

    /// <summary>Đăng ký lại theo cài đặt (gọi sau khi đổi Cài đặt). Thử Ctrl+Alt+K, nếu bị chiếm thì Ctrl+Alt+Shift+K.</summary>
    private void RegisterGlobalHotkey()
    {
        if (!IsHandleCreated) return;
        if (_hotkeyRegistered) { UnregisterHotKey(Handle, HotkeyId); _hotkeyRegistered = false; }
        if (!_settings.HotkeyEnabled) return;
        if (RegisterHotKey(Handle, HotkeyId, ModControl | ModAlt | ModNoRepeat, (uint)Keys.K))
        {
            _hotkeyRegistered = true;
            Log.Info("Phím tắt toàn cục: Ctrl+Alt+K");
        }
        else if (RegisterHotKey(Handle, HotkeyId, ModControl | ModAlt | ModShift | ModNoRepeat, (uint)Keys.K))
        {
            _hotkeyRegistered = true;
            Log.Info("Ctrl+Alt+K đã bị ứng dụng khác chiếm, dùng Ctrl+Alt+Shift+K");
            if (!_hotkeyFallbackNotified)
            {
                _hotkeyFallbackNotified = true;
                ShowNotice("Keep Offline", Loc.T("Ctrl+Alt+K đang bị app khác dùng. Phím tắt mở app là Ctrl+Alt+Shift+K."));
            }
        }
        else
        {
            Log.Warn("Không đăng ký được phím tắt toàn cục");
        }
    }

    protected override void WndProc(ref Message m)
    {
        if (m.Msg == WmHotkey && m.WParam.ToInt32() == HotkeyId)
        {
            if (Visible && ContainsFocus) { Hide(); }   // bấm lần nữa để ẩn
            else ShowFromTray();
            return;
        }
        base.WndProc(ref m);
    }

    // ───────────── Khóa theo Windows ─────────────

    private void OnSessionSwitch(object? sender, Microsoft.Win32.SessionSwitchEventArgs e)
    {
        if (e.Reason == Microsoft.Win32.SessionSwitchReason.SessionLock || e.Reason == Microsoft.Win32.SessionSwitchReason.ConsoleDisconnect)
            LockForWindows(Loc.T("Windows khóa màn hình"));
    }

    private void OnPowerModeChanged(object? sender, Microsoft.Win32.PowerModeChangedEventArgs e)
    {
        if (e.Mode == Microsoft.Win32.PowerModes.Suspend) LockForWindows(Loc.T("máy chuyển sang ngủ"));
    }

    private void LockForWindows(string why)
    {
        if (!_settings.LockOnWindowsLock || !AppLock.IsEnabled(_settings)) return;
        try
        {
            BeginInvoke(new Action(() => { Log.Info("Tự khóa app: " + why); LockNow(); }));
        }
        catch (Exception ex)
        {
            Log.Warn("Tự khóa theo Windows lỗi: " + ex.Message);
        }
    }

    // ───────────── Thông báo ─────────────

    private Services.UpdateResult? _pendingUpdate;

    /// <summary>Hộp thoại "Có gì mới" + Cập nhật ngay; nếu người dùng đồng ý thì thay file và mở lại app.</summary>
    private async Task RunUpdateFlowAsync(Services.UpdateResult r)
    {
        try
        {
            _pendingUpdate = null;
            using var dlg = new UI.UpdateDialog(Loc.F("Có bản mới {0} (đang dùng {1})", r.Latest, Services.UpdateChecker.Current.ToString(3)), r.Notes, r);
            if (dlg.ShowDialog(this) == DialogResult.OK && dlg.StagedDir != null)
            {
                Services.Updater.LaunchSwap(dlg.StagedDir);
                _reallyExit = true; Close();
            }
            await Task.CompletedTask;
        }
        catch (Exception ex) { Services.Log.Warn("Mở hộp thoại cập nhật lỗi: " + ex.Message); }
    }

    /// <summary>Sau khi vừa cập nhật (phiên bản khác lần chạy trước): hiện "Có gì mới" một lần.</summary>
    private async Task ShowWhatsNewAsync()
    {
        try
        {
            string cur = Services.UpdateChecker.Current.ToString(3);
            string last = _settings.LastRunVersion;
            _settings.LastRunVersion = cur;
            _settings.Save();
            if (string.IsNullOrEmpty(last) || last == cur) return;   // lần đầu cài hoặc không đổi
            var lastV = Services.UpdateChecker.ParseTag(last);
            if (lastV == null || lastV >= Services.UpdateChecker.Current) return;   // chỉ khi nâng cấp, không hiện khi hạ cấp
            string notes = await Services.UpdateChecker.FetchNotesAsync(Services.UpdateChecker.Current);
            using var dlg = new UI.UpdateDialog(Loc.F("Keep Offline đã lên bản {0}", cur), notes, null);
            dlg.ShowDialog(this);
        }
        catch (Exception ex) { Services.Log.Warn("Hiện 'Có gì mới' lỗi: " + ex.Message); }
    }

    /// <summary>Kiểm tra ngay theo yêu cầu (menu khay): luôn báo kết quả, không phụ thuộc "mỗi ngày một lần".</summary>
    private async Task CheckUpdateManualAsync()
    {
        var r = await Services.UpdateChecker.CheckAsync();
        Services.Log.Info("Kiểm tra bản mới (thủ công): " + r.State + (string.IsNullOrEmpty(r.Latest) ? "" : " " + r.Latest));
        switch (r.State)
        {
            case Services.UpdateState.Newer: await RunUpdateFlowAsync(r); break;
            case Services.UpdateState.UpToDate:
                MessageBox.Show(this, Loc.F("Bạn đang dùng bản mới nhất ({0}).", Services.UpdateChecker.Current.ToString(3)), "Keep Offline", MessageBoxButtons.OK, MessageBoxIcon.Information); break;
            default:
                MessageBox.Show(this, Loc.T("Không kiểm tra được (chưa có bản phát hành công khai, repo riêng tư hoặc mất mạng)."), "Keep Offline", MessageBoxButtons.OK, MessageBoxIcon.Warning); break;
        }
    }

    private bool _updateChecking;

    private async Task CheckForUpdateAsync()
    {
        try
        {
            if (!_settings.CheckUpdates) return;
            if (_updateChecking) return;
            _updateChecking = true;
            Services.UpdateResult r;
            try { r = await Services.UpdateChecker.CheckAsync(); } finally { _updateChecking = false; }
            _settings.LastUpdateCheck = DateTime.Now.ToString("yyyy-MM-dd HH:mm");
            Services.Log.Info("Kiểm tra bản mới: " + r.State + (string.IsNullOrEmpty(r.Latest) ? "" : " " + r.Latest) + (string.IsNullOrEmpty(r.Reason) ? "" : " (" + r.Reason + ")"));
            if (r.State == Services.UpdateState.Newer)
            {
                _pendingUpdate = r;   // luôn giữ để menu khay hiện "Cập nhật lên X", kể cả sau khi khởi động lại
                if (_settings.SkippedVersion == r.Latest) return;   // chỉ bật hộp thoại / thông báo một lần cho mỗi phiên bản
                _settings.SkippedVersion = r.Latest;
                _settings.Save();
                if (Visible && WindowState != FormWindowState.Minimized) await RunUpdateFlowAsync(r);   // đang xem app: hiện luôn hộp thoại
                else if (_tray != null)
                {
                    try { _tray.ShowBalloonTip(8000, "Keep Offline", Loc.F("Có bản mới {0}. Bấm vào đây để xem có gì mới và cập nhật.", r.Latest), ToolTipIcon.Info); } catch { }
                }
            }
        }
        catch (Exception ex) { Services.Log.Warn("Kiểm tra bản mới lỗi: " + ex.Message); }
    }

    private void ShowNotice(string title, string text)
    {
        if (InvokeRequired) { BeginInvoke(new Action(() => ShowNotice(title, text))); return; }
        Log.Warn($"Thông báo: {title} - {text}");
        if (!_settings.Notify || _tray == null) return;
        try { _tray.ShowBalloonTip(6000, title, text, ToolTipIcon.Warning); }
        catch (Exception ex) { Log.Warn("Không hiện được thông báo khay: " + ex.Message); }
    }

    // ───────────── Sao lưu tự động ─────────────

    private async Task RunBackupIfDueAsync()
    {
        if (_backupRunning || !AutoBackup.IsDue(_settings)) return;
        await RunBackupAsync(manual: false);
    }

    private async Task RunBackupAsync(bool manual)
    {
        if (_backupRunning) return;
        _backupRunning = true;
        try
        {
            var (files, dir, warning) = await Task.Run(() => AutoBackup.Run(_settings));
            if (warning != null) ShowNotice(Loc.T("Keep Offline - sao lưu có cảnh báo"), warning);
            if (manual) MessageBox.Show(this, Loc.F("Đã sao lưu {0} tệp vào:\n{1}", files, dir) + (warning != null ? "\n\n" + warning : ""), Loc.T("Sao lưu"), MessageBoxButtons.OK, MessageBoxIcon.Information);
        }
        catch (Exception ex)
        {
            Log.Error("Sao lưu tự động lỗi", ex);
            ShowNotice(Loc.T("Keep Offline - sao lưu lỗi"), ex.Message);
            if (manual) MessageBox.Show(this, Loc.T("Sao lưu lỗi: ") + ex.Message, Loc.T("Sao lưu"), MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }
        finally { _backupRunning = false; }
    }

    // ───────────── Xuất file đọc được ─────────────

    private void ExportReadable(string accountId)
    {
        var acc = _settings.Accounts.FirstOrDefault(a => a.Id == accountId);
        if (acc == null) return;
        var notes = NoteCryptoStorage.LoadDecrypted(AppPaths.NotesPath(acc.Id)).Notes;
        if (notes.Count == 0) { MessageBox.Show(this, Loc.T("Tài khoản này chưa có ghi chú nào để xuất."), Loc.T("Xuất file"), MessageBoxButtons.OK, MessageBoxIcon.Information); return; }

        var warn = MessageBox.Show(this,
            Loc.T("File xuất ra KHÔNG được mã hóa: ai mở được file là đọc được toàn bộ ghi chú (kể cả mật khẩu bạn lưu trong ghi chú).\n\nNếu cần an toàn hãy dùng Xuất / Nhập (.keepoffline, có mật khẩu).\n\nVẫn xuất file đọc được?"),
            Loc.T("Xuất file đọc được"), MessageBoxButtons.YesNo, MessageBoxIcon.Warning);
        if (warn != DialogResult.Yes) return;

        using var dlg = new SaveFileDialog
        {
            Title = Loc.T("Xuất ghi chú"),
            Filter = "Markdown (*.md)|*.md|JSON (*.json)|*.json",
            FileName = "keep-" + new string(acc.Name.Select(c => char.IsLetterOrDigit(c) ? c : '_').ToArray()) + "-" + DateTime.Now.ToString("yyyyMMdd")
        };
        if (dlg.ShowDialog(this) != DialogResult.OK) return;
        try
        {
            bool json = dlg.FileName.EndsWith(".json", StringComparison.OrdinalIgnoreCase);
            string content;
            try { content = json ? NoteExport.ToJson(notes) : NoteExport.ToMarkdown(acc.Name, notes); }
            catch (Exception ex)
            {
                // Dự phòng: định dạng chính lỗi thì thử định dạng còn lại thay vì mất công
                Log.Warn("Dựng file xuất lỗi (" + ex.Message + "), thử định dạng còn lại");
                content = json ? NoteExport.ToMarkdown(acc.Name, notes) : NoteExport.ToJson(notes);
            }
            string written = NoteExport.WriteWithFallback(dlg.FileName, content);
            Log.Info($"[{acc.Name}] Xuất {notes.Count} ghi chú ra file đọc được");
            MessageBox.Show(this, Loc.T("Đã xuất ra:\n") + written, Loc.T("Xuất file"), MessageBoxButtons.OK, MessageBoxIcon.Information);
        }
        catch (Exception ex)
        {
            Log.Error("Xuất file lỗi", ex);
            MessageBox.Show(this, Loc.T("Không xuất được file: ") + ex.Message, Loc.T("Xuất file"), MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }
    }

    // ───────────── Kiểm tra tương thích đẩy Keep ─────────────

    private async Task CheckPushCompatAsync(string accountId)
    {
        var s = _sessions.FirstOrDefault(x => x.Account.Id == accountId);
        if (s == null) return;
        if (!s.IsReady || s.IsOffline)
        {
            MessageBox.Show(this, Loc.T("Hãy chọn tài khoản này ở chế độ Online (trang Keep đã tải xong) rồi thử lại."), Loc.T("Kiểm tra tương thích"), MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }
        Cursor = Cursors.WaitCursor;
        try
        {
            var res = await new KeepPusher(s.View.CoreWebView2).SelfCheckAsync();
            bool allOk = res.All(r => r.ok);
            var sb = new StringBuilder();
            foreach (var (name, ok) in res) sb.AppendLine((ok ? "✓ " : "✗ ") + name);
            sb.AppendLine();
            sb.Append(allOk ? Loc.T("Giao diện Keep vẫn khớp, tính năng đẩy lên Keep dùng bình thường.") : Loc.T("Một số phần của giao diện Keep đã đổi: đẩy lên Keep có thể thiếu ghim/màu/nhãn hoặc lỗi. Hãy báo để cập nhật."));
            Log.Info($"[{s.Account.Name}] Kiểm tra tương thích đẩy Keep: " + string.Join(", ", res.Select(r => r.name + "=" + (r.ok ? "ok" : "LỖI"))));
            MessageBox.Show(this, sb.ToString(), Loc.T("Kiểm tra tương thích đẩy Keep"), MessageBoxButtons.OK, allOk ? MessageBoxIcon.Information : MessageBoxIcon.Warning);
        }
        catch (Exception ex)
        {
            Log.Error("Kiểm tra tương thích lỗi", ex);
            MessageBox.Show(this, Loc.T("Không kiểm tra được: ") + ex.Message, Loc.T("Kiểm tra tương thích"), MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }
        finally { Cursor = Cursors.Default; }
    }
}
