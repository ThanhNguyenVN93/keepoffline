using System;
using System.Drawing;
using System.Threading.Tasks;
using System.Windows.Forms;
using KeepOffline.Services;

namespace KeepOffline.UI;

/// <summary>Màn khóa phủ kín cửa sổ chính, yêu cầu mật khẩu để mở.</summary>
internal sealed class LockScreen : Panel
{
    private readonly AppSettings _settings;
    private readonly TextBox _input = new() { Width = 280, BorderStyle = BorderStyle.FixedSingle, Font = new Font("Segoe UI", 12f), UseSystemPasswordChar = true };
    private readonly Label _error = new() { AutoSize = true, ForeColor = Color.IndianRed };
    private readonly FlatButton _unlock = new(Loc.T("Mở khóa"), primary: true) { AutoSize = false, Size = new Size(280, 40) };
    private readonly Label _title = new() { Text = Loc.T("Keep Offline đã khóa"), AutoSize = true, Font = new Font("Segoe UI Semibold", 15f) };
    private readonly Label _sub = new() { Text = Loc.T("Nhập mật khẩu để tiếp tục"), AutoSize = true };
    private readonly LogoBadge _logo = new();
    private bool _busy;

    public event Action? Unlocked;

    public LockScreen(AppSettings settings)
    {
        _settings = settings;
        Dock = DockStyle.Fill;
        Visible = false;
        Controls.AddRange(new Control[] { _logo, _title, _sub, _input, _unlock, _error });
        Resize += (_, _) => Relayout();
        _unlock.Click += async (_, _) => await TryUnlockAsync();
        _input.KeyDown += async (_, e) =>
        {
            if (e.KeyCode == Keys.Enter) { e.SuppressKeyPress = true; await TryUnlockAsync(); }
        };
        Theme.Changed += Recolor;
        Recolor();
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing) Theme.Changed -= Recolor;
        base.Dispose(disposing);
    }

    public void ShowLock()
    {
        _input.Clear();
        _error.Text = string.Empty;
        Visible = true;
        BringToFront();
        Relayout();
        _input.Focus();
    }

    private void Recolor()
    {
        var p = Theme.Current;
        BackColor = p.Page;
        _title.ForeColor = p.Text;
        _sub.ForeColor = p.Muted;
        _input.BackColor = p.Input;
        _input.ForeColor = p.Text;
    }

    private void Relayout()
    {
        int cx = Width / 2;
        int y = Math.Max(40, Height / 2 - 150);
        _logo.Left = cx - _logo.Width / 2; _logo.Top = y;
        _title.Left = cx - _title.Width / 2; _title.Top = y + 50;
        _sub.Left = cx - _sub.Width / 2; _sub.Top = y + 90;
        _input.Left = cx - _input.Width / 2; _input.Top = y + 130;
        _unlock.Left = cx - _unlock.Width / 2; _unlock.Top = y + 176;
        _error.Left = cx - _error.Width / 2; _error.Top = y + 226;
    }

    private async Task TryUnlockAsync()
    {
        if (_busy) return;
        _busy = true;
        try
        {
            string pw = _input.Text.Trim();
            bool ok = await Task.Run(() => AppLock.Verify(_settings, pw));
            if (ok)
            {
                Visible = false;
                _input.Clear();
                Log.Info("Mở khóa app");
                Unlocked?.Invoke();
            }
            else
            {
                Log.Warn("Nhập sai mật khẩu khóa");
                _error.Text = Loc.T("Sai mật khẩu");
                Relayout();
                _input.SelectAll();
                await Task.Delay(1000);
            }
        }
        finally
        {
            _busy = false;
        }
    }
}
