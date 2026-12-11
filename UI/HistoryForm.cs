using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Windows.Forms;
using KeepOffline.Services;

namespace KeepOffline.UI;

/// <summary>Xem các bản sao lưu cũ của một tài khoản và khôi phục ghi chú đã mất.</summary>
internal sealed class HistoryForm : Form
{
    private readonly Account _account;
    private readonly ListView _list = new() { Dock = DockStyle.Fill, View = View.Details, FullRowSelect = true, HeaderStyle = ColumnHeaderStyle.Nonclickable, BorderStyle = BorderStyle.None, MultiSelect = false, HideSelection = false, Font = new Font("Segoe UI", 9.5f) };
    private readonly Label _info = new() { AutoSize = false, Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleLeft };

    public HistoryForm(Account account)
    {
        _account = account;
        var p = Theme.Current;
        DialogKit.Setup(this, Loc.T("Lịch sử bản sao lưu"), 640, 520);
        DialogKit.AddHeader(this, Loc.F("Lịch sử · {0}", account.Name));

        var bottom = new Panel { Dock = DockStyle.Bottom, Height = 104, BackColor = p.Header };
        bottom.Controls.Add(new Panel { Dock = DockStyle.Top, Height = 1, BackColor = p.Line });
        var infoHost = new Panel { Dock = DockStyle.Top, Height = 48, Padding = new Padding(16, 0, 16, 0), BackColor = Color.Transparent };
        _info.ForeColor = p.Muted;
        infoHost.Controls.Add(_info);
        var flow = new FlowLayoutPanel { Dock = DockStyle.Fill, FlowDirection = FlowDirection.LeftToRight, Padding = new Padding(14, 4, 14, 0), BackColor = Color.Transparent };
        var restore = new FlatButton(Loc.T("Khôi phục ghi chú đang thiếu"), primary: true);
        var close = new FlatButton(Loc.T("Đóng")) { DialogResult = DialogResult.Cancel };
        restore.Click += (_, _) => Restore();
        flow.Controls.Add(restore);
        flow.Controls.Add(close);
        bottom.Controls.Add(flow);
        bottom.Controls.Add(infoHost);
        infoHost.BringToFront();
        CancelButton = close;

        _list.BackColor = p.Input;
        _list.ForeColor = p.Text;
        _list.Columns.Add(Loc.T("Thời điểm lưu bản cũ"), 260);
        _list.Columns.Add(Loc.T("Số ghi chú"), 100);
        _list.Columns.Add(Loc.T("Thiếu so với hiện tại"), 160);
        _list.SelectedIndexChanged += (_, _) => UpdateInfo();

        Controls.Add(_list);
        Controls.Add(bottom);
        _list.BringToFront();
        Load_();
    }

    private sealed class Version
    {
        public string Path = string.Empty;
        public List<NoteItem> Missing = new();
    }

    private void Load_()
    {
        string notesPath = AppPaths.NotesPath(_account.Id);
        var current = NoteCryptoStorage.LoadDecrypted(notesPath);
        var have = new HashSet<string>(current.Notes.Select(n => n.Id));
        string dir = NoteCryptoStorage.HistoryDir(notesPath);
        _list.Items.Clear();
        if (!Directory.Exists(dir)) { _info.Text = Loc.T("Chưa có bản cũ nào. Bản cũ được lưu tự động mỗi khi nội dung ghi chú thay đổi (giữ 30 bản gần nhất)."); return; }
        foreach (var f in new DirectoryInfo(dir).GetFiles("*.enc.json").OrderByDescending(x => x.Name))
        {
            var snap = NoteCryptoStorage.LoadDecrypted(f.FullName);
            var v = new Version { Path = f.FullName, Missing = snap.Notes.Where(n => !have.Contains(n.Id)).ToList() };
            string when = f.Name.Substring(0, 15);
            DateTime.TryParseExact(when, "yyyyMMdd-HHmmss", null, System.Globalization.DateTimeStyles.None, out var t);
            var item = new ListViewItem(t == default ? f.Name : t.ToString("dd/MM/yyyy HH:mm:ss")) { Tag = v };
            item.SubItems.Add(snap.Notes.Count.ToString());
            item.SubItems.Add(v.Missing.Count.ToString());
            _list.Items.Add(item);
        }
        _info.Text = _list.Items.Count == 0 ? Loc.T("Chưa có bản cũ nào.") : Loc.T("Chọn một bản cũ rồi bấm Khôi phục để thêm lại các ghi chú đã mất vào bản sao lưu hiện tại.");
    }

    private void UpdateInfo()
    {
        if (_list.SelectedItems.Count == 0) return;
        var v = (Version)_list.SelectedItems[0].Tag;
        _info.Text = v.Missing.Count == 0
            ? Loc.T("Bản này không có ghi chú nào mà bản hiện tại đang thiếu.")
            : Loc.F("Bản hiện tại đang thiếu {0} ghi chú có trong bản này. Bấm Khôi phục để thêm lại.", v.Missing.Count);
    }

    private void Restore()
    {
        if (_list.SelectedItems.Count == 0) { _info.Text = Loc.T("Hãy chọn một bản cũ trong danh sách."); return; }
        var v = (Version)_list.SelectedItems[0].Tag;
        if (v.Missing.Count == 0) { _info.Text = Loc.T("Không có gì để khôi phục từ bản này."); return; }
        var (added, _) = NoteTransfer.Merge(_account.Id, v.Missing, Loc.T("Lịch sử"));
        Log.Info($"Khôi phục {added} ghi chú từ lịch sử của \"{_account.Name}\"");
        Load_();
        _info.Text = Loc.F("Đã khôi phục {0} ghi chú (gắn nhãn \"↘ Lịch sử\"). Mở bản Offline để xem.", added);
    }
}
