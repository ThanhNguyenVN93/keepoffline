using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Forms;
using KeepOffline.Services;

namespace KeepOffline.UI;

/// <summary>Cửa sổ 2 cột kiểu AirExplorer: chọn ghi chú ở tài khoản nguồn → chép sang bản sao lưu của tài khoản đích; xuất/nhập gói .keepoffline.</summary>
internal sealed class TransferForm : Form
{
    private sealed class Pane
    {
        public ComboBox Combo = null!;
        public ListView List = null!;
        public Label Count = null!;
        public Account? Account => Combo.SelectedItem as Account;
    }

    private readonly List<Account> _accounts;
    private readonly Pane _left = new();
    private readonly Pane _right = new();
    private readonly Label _message = new() { AutoSize = false, Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleLeft };

    /// <summary>Khác rỗng nếu người dùng bấm "Mở Keep của tài khoản đích" (MainForm sẽ chuyển tới tài khoản đó).</summary>
    public string OpenAccountId { get; private set; } = string.Empty;

    private readonly Func<string, List<NoteItem>, Action<int, int>, Task<int>> _push;
    private FlatButton _pushBtn = null!;
    private ComboBox _labelFilter = null!;

    public TransferForm(List<Account> accounts, Func<string, List<NoteItem>, Action<int, int>, Task<int>> push)
    {
        _accounts = accounts;
        _push = push;
        var p = Theme.Current;
        DialogKit.Setup(this, "Xuất / Nhập ghi chú", 1040, 640);
        FormBorderStyle = FormBorderStyle.Sizable;
        MaximizeBox = true;
        MinimumSize = new Size(860, 520);
        ClientSize = new Size(1040, 640);
        DialogKit.AddHeader(this, "Xuất / Nhập ghi chú");
        BuildFooter(p);

        var grid = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 3, RowCount = 1, Padding = new Padding(16, 12, 16, 8), BackColor = p.Page };
        grid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
        grid.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 74));
        grid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
        grid.Controls.Add(BuildPane(_left, "NGUỒN", 0), 0, 0);
        grid.Controls.Add(BuildCenter(p), 1, 0);
        grid.Controls.Add(BuildPane(_right, "ĐÍCH", Math.Min(1, _accounts.Count - 1)), 2, 0);
        Controls.Add(grid);
        grid.BringToFront();

        LoadPane(_left);
        LoadPane(_right);
        ShowMessage("Chọn ghi chú ở bên nguồn rồi bấm  →  để chép vào bản sao lưu của tài khoản đích.");
    }

    // ───────────── Dựng giao diện ─────────────

    private Control BuildPane(Pane pane, string caption, int selectIndex)
    {
        var p = Theme.Current;
        var card = new Panel { Dock = DockStyle.Fill, BackColor = p.Card, Padding = new Padding(12, 10, 12, 10), Margin = Padding.Empty };
        card.Paint += (_, e) => { using var pen = new Pen(p.Line); e.Graphics.DrawRectangle(pen, 0, 0, card.Width - 1, card.Height - 1); };

        var top = new Panel { Dock = DockStyle.Top, Height = 62, BackColor = Color.Transparent };
        top.Controls.Add(new Label { Text = caption, Left = 0, Top = 0, AutoSize = true, Font = new Font("Segoe UI Semibold", 8.5f), ForeColor = p.Muted });
        pane.Combo = new ComboBox
        {
            Left = 0, Top = 22, Width = 300, DropDownStyle = ComboBoxStyle.DropDownList, FlatStyle = FlatStyle.Flat,
            BackColor = p.Input, ForeColor = p.Text, DisplayMember = "Name", Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right
        };
        foreach (var a in _accounts) pane.Combo.Items.Add(a);
        pane.Combo.SelectedIndex = Math.Max(0, selectIndex);
        pane.Combo.SelectedIndexChanged += (_, _) => LoadPane(pane);
        top.Controls.Add(pane.Combo);
        top.Resize += (_, _) => pane.Combo.Width = top.Width;

        var selectAll = new LinkLabel { Text = "Chọn tất cả", Left = 0, Top = 46, AutoSize = true, LinkColor = p.Muted, ActiveLinkColor = p.Text };
        var selectNone = new LinkLabel { Text = "Bỏ chọn", Left = 86, Top = 46, AutoSize = true, LinkColor = p.Muted, ActiveLinkColor = p.Text };
        selectAll.Click += (_, _) => SetAll(pane, true);
        selectNone.Click += (_, _) => SetAll(pane, false);
        pane.Count = new Label { Text = "", AutoSize = true, Top = 46, Left = 160, ForeColor = p.Muted };
        var del = new LinkLabel { Text = "🗑 Xóa đã chọn", Top = 46, AutoSize = true, LinkColor = Color.IndianRed, ActiveLinkColor = Color.Red, Anchor = AnchorStyles.Top | AnchorStyles.Right };
        top.Resize += (_, _) => del.Left = top.Width - del.Width;
        del.Click += (_, _) => DeleteChecked(pane);
        top.Controls.Add(del);
        top.Controls.Add(selectAll);
        top.Controls.Add(selectNone);
        top.Controls.Add(pane.Count);

        pane.List = new ListView
        {
            Dock = DockStyle.Fill, View = View.Details, CheckBoxes = true, FullRowSelect = true, HeaderStyle = ColumnHeaderStyle.None,
            BorderStyle = BorderStyle.None, BackColor = p.Input, ForeColor = p.Text, MultiSelect = false, HideSelection = false,
            Font = new Font("Segoe UI", 9.5f)
        };
        pane.List.Columns.Add("Ghi chú", 360);
        pane.List.Columns.Add("Nguồn", 110);
        pane.List.Resize += (_, _) =>
        {
            if (pane.List.Columns.Count == 2 && pane.List.ClientSize.Width > 160)
            {
                pane.List.Columns[1].Width = 110;
                pane.List.Columns[0].Width = pane.List.ClientSize.Width - 114;
            }
        };
        pane.List.ItemChecked += (_, _) => UpdateCount(pane);

        card.Controls.Add(pane.List);
        card.Controls.Add(top);
        return card;
    }

    private Control BuildCenter(Palette p)
    {
        var col = new FlowLayoutPanel { Dock = DockStyle.Fill, FlowDirection = FlowDirection.TopDown, WrapContents = false, Padding = new Padding(8, 140, 8, 0), BackColor = Color.Transparent };
        var toRight = new FlatButton("→", primary: true) { AutoSize = false, Size = new Size(56, 40), Margin = new Padding(0, 0, 0, 10), Font = new Font("Segoe UI Semibold", 13f) };
        var toLeft = new FlatButton("←") { AutoSize = false, Size = new Size(56, 40), Font = new Font("Segoe UI Semibold", 13f), Margin = Padding.Empty };
        toRight.Click += (_, _) => Copy(_left, _right);
        toLeft.Click += (_, _) => Copy(_right, _left);
        col.Controls.Add(toRight);
        col.Controls.Add(toLeft);
        return col;
    }

    private void BuildFooter(Palette p)
    {
        var footer = new Panel { Dock = DockStyle.Bottom, Height = 152, BackColor = p.Header };
        footer.Controls.Add(new Panel { Dock = DockStyle.Top, Height = 1, BackColor = p.Line });

        var msgHost = new Panel { Dock = DockStyle.Top, Height = 40, Padding = new Padding(20, 0, 20, 0), BackColor = Color.Transparent };
        _message.ForeColor = p.Muted;
        msgHost.Controls.Add(_message);

        var buttons = new FlowLayoutPanel { Dock = DockStyle.Fill, FlowDirection = FlowDirection.LeftToRight, Padding = new Padding(14, 6, 14, 0), BackColor = Color.Transparent };
        var export = new FlatButton("Xuất gói…");
        var import = new FlatButton("Nhập gói…");
        var openKeep = new FlatButton("Mở Keep của tài khoản đích");
        _pushBtn = new FlatButton("Đẩy lên Keep (tự động)", primary: true);
        _pushBtn.Click += async (_, _) => await PushSelectedAsync();
        var close = new FlatButton("Đóng", primary: true) { DialogResult = DialogResult.OK, MinimumSize = new Size(88, 34) };
        export.Click += (_, _) => ExportPackage();
        import.Click += (_, _) => ImportPackage();
        openKeep.Click += (_, _) =>
        {
            if (_right.Account == null) return;
            OpenAccountId = _right.Account.Id;
            DialogResult = DialogResult.OK;
        };
        buttons.Controls.Add(export);
        buttons.Controls.Add(import);
        buttons.Controls.Add(openKeep);
        buttons.Controls.Add(_pushBtn);
        var spacer = new Panel { Width = 250, Height = 1 };
        close.Anchor = AnchorStyles.Right;
        footer.Controls.Add(buttons);

        var quick = new FlowLayoutPanel { Dock = DockStyle.Top, Height = 44, FlowDirection = FlowDirection.LeftToRight, WrapContents = false, Padding = new Padding(14, 4, 14, 0), BackColor = Color.Transparent };
        quick.Controls.Add(new Label { Text = "Đồng bộ nhanh · chỉ ghi chú có nhãn:", AutoSize = true, ForeColor = p.Muted, Margin = new Padding(6, 9, 6, 0) });
        _labelFilter = new ComboBox { Width = 190, DropDownStyle = ComboBoxStyle.DropDownList, FlatStyle = FlatStyle.Flat, BackColor = p.Input, ForeColor = p.Text, Margin = new Padding(0, 5, 10, 0) };
        _labelFilter.Items.Add("(tất cả ghi chú)");
        _labelFilter.SelectedIndex = 0;
        var quickBtn = new FlatButton("⚡ Đồng bộ nhanh: nguồn → đích") { Margin = new Padding(0, 1, 0, 0) };
        quickBtn.Click += async (_, _) => await QuickSyncAsync();
        quick.Controls.Add(_labelFilter);
        quick.Controls.Add(quickBtn);
        footer.Controls.Add(quick);
        footer.Controls.Add(msgHost);

        var closeHost = new Panel { Dock = DockStyle.Right, Width = 120, Padding = new Padding(0, 6, 14, 0), BackColor = Color.Transparent };
        close.Dock = DockStyle.Top;
        close.AutoSize = false;
        close.Height = 34;
        closeHost.Controls.Add(close);
        footer.Controls.Add(closeHost);
        closeHost.BringToFront();
        _ = spacer;
        AcceptButton = close;
        CancelButton = close;
        Controls.Add(footer);
    }

    // ───────────── Dữ liệu ─────────────

    private void LoadPane(Pane pane)
    {
        pane.List.Items.Clear();
        var acc = pane.Account;
        if (acc == null) return;
        var snap = NoteCryptoStorage.LoadDecrypted(AppPaths.NotesPath(acc.Id));
        pane.List.BeginUpdate();
        foreach (var n in snap.Notes.OrderByDescending(x => x.IsPinned))
        {
            var item = new ListViewItem(Describe(n)) { Tag = n };
            item.SubItems.Add(string.IsNullOrEmpty(n.ImportedFrom) ? "" : "↘ " + n.ImportedFrom);
            pane.List.Items.Add(item);
        }
        pane.List.EndUpdate();
        UpdateCount(pane);
        if (pane == _left) RefreshLabelFilter();
    }

    private void RefreshLabelFilter()
    {
        if (_labelFilter == null) return;
        string? keep = _labelFilter.SelectedIndex > 0 ? _labelFilter.SelectedItem as string : null;
        _labelFilter.Items.Clear();
        _labelFilter.Items.Add("(tất cả ghi chú)");
        var src = _left.Account == null ? null : NoteCryptoStorage.LoadDecrypted(AppPaths.NotesPath(_left.Account.Id));
        if (src != null)
        {
            foreach (string l in src.Notes.SelectMany(n => n.Labels).Distinct().OrderBy(x => x)) _labelFilter.Items.Add(l);
        }
        int idx = keep == null ? 0 : _labelFilter.Items.IndexOf(keep);
        _labelFilter.SelectedIndex = idx < 0 ? 0 : idx;
    }

    /// <summary>Chép mọi ghi chú (theo nhãn đã chọn) có ở nguồn mà đích chưa có, rồi đẩy lên Keep của đích.</summary>
    private async Task QuickSyncAsync()
    {
        var src = _left.Account;
        var dst = _right.Account;
        if (src == null || dst == null) return;
        if (src.Id == dst.Id) { ShowMessage("Nguồn và đích đang là cùng một tài khoản."); return; }

        string? label = _labelFilter.SelectedIndex > 0 ? _labelFilter.SelectedItem as string : null;
        var srcNotes = NoteCryptoStorage.LoadDecrypted(AppPaths.NotesPath(src.Id)).Notes.Where(n => !n.DeletedOnKeep).ToList();
        var have = new HashSet<string>(NoteCryptoStorage.LoadDecrypted(AppPaths.NotesPath(dst.Id)).Notes.Select(n => n.Id));
        var missing = srcNotes.Where(n => !have.Contains(n.Id) && (label == null || n.Labels.Contains(label))).ToList();
        if (missing.Count == 0)
        {
            ShowMessage($"\"{dst.Name}\" đã có đủ ghi chú của \"{src.Name}\"" + (label != null ? $" (nhãn {label})" : "") + ", không có gì mới để đồng bộ.");
            return;
        }

        var ask = MessageBox.Show(this,
            $"Đồng bộ {missing.Count} ghi chú mới từ \"{src.Name}\" sang \"{dst.Name}\"?\n\n• Chép vào bản sao lưu của \"{dst.Name}\"\n• Rồi tự động tạo trên Google Keep của \"{dst.Name}\" (đừng thao tác chuột/bàn phím trong lúc chạy).",
            "Đồng bộ nhanh", MessageBoxButtons.YesNo, MessageBoxIcon.Question);
        if (ask != DialogResult.Yes) return;

        _pushBtn.Enabled = false;
        try
        {
            var (added, _) = NoteTransfer.Merge(dst.Id, missing, src.Name);
            LoadPane(_right);
            Log.Info($"Đồng bộ nhanh \"{src.Name}\" → \"{dst.Name}\": {added} ghi chú mới" + (label != null ? $", nhãn {label}" : ""));
            int n = await _push(dst.Id, missing, (d, t) => ShowMessage($"Đang đẩy lên Keep… {d}/{t}"));
            LoadPane(_right);
            ShowMessage($"Đồng bộ nhanh xong: chép {added} ghi chú và tạo {n} ghi chú trên Keep của \"{dst.Name}\".");
        }
        catch (Exception ex)
        {
            Log.Error("Đồng bộ nhanh thất bại", ex);
            ShowMessage("Đã chép vào bản sao lưu nhưng chưa đẩy được lên Keep: " + ex.Message);
        }
        finally
        {
            _pushBtn.Enabled = true;
        }
    }

    private static string Describe(NoteItem n)
    {
        string head = !string.IsNullOrWhiteSpace(n.Title) ? n.Title
            : !string.IsNullOrWhiteSpace(n.Content) ? n.Content
            : n.Checklist.Count > 0 ? n.Checklist[0].Text : "(trống)";
        head = head.Replace("\r", " ").Replace("\n", " ").Trim();
        if (head.Length > 70) head = head.Substring(0, 70) + "…";
        return (n.IsPinned ? "📌 " : "") + head;
    }

    private void UpdateCount(Pane pane)
    {
        int total = pane.List.Items.Count;
        int sel = pane.List.CheckedItems.Count;
        pane.Count.Text = $"· {sel}/{total} ghi chú được chọn";
    }

    private static void SetAll(Pane pane, bool state)
    {
        foreach (ListViewItem i in pane.List.Items) i.Checked = state;
    }

    private static List<NoteItem> Checked(Pane pane) =>
        pane.List.CheckedItems.Cast<ListViewItem>().Select(i => (NoteItem)i.Tag).ToList();

    private void ShowMessage(string text) => _message.Text = text;

    // ───────────── Hành động ─────────────

    private void Copy(Pane from, Pane to)
    {
        var src = from.Account;
        var dst = to.Account;
        if (src == null || dst == null) return;
        if (src.Id == dst.Id)
        {
            ShowMessage("Nguồn và đích đang là cùng một tài khoản, hãy chọn tài khoản khác.");
            return;
        }
        var notes = Checked(from);
        if (notes.Count == 0)
        {
            ShowMessage("Chưa chọn ghi chú nào ở bên nguồn.");
            return;
        }
        var (added, skipped) = NoteTransfer.Merge(dst.Id, notes, src.Name);
        Log.Info($"Chép {added} ghi chú (bỏ qua {skipped}) từ \"{src.Name}\" sang \"{dst.Name}\"");
        LoadPane(to);
        ShowMessage($"Đã chép {added} ghi chú vào bản sao lưu của \"{dst.Name}\"" + (skipped > 0 ? $", bỏ qua {skipped} ghi chú đã có." : ".") +
                    " Để đưa lên Google Keep: mở bản Offline của tài khoản đích → Copy → dán vào Keep.");
    }

    private void DeleteChecked(Pane pane)
    {
        var acc = pane.Account;
        var notes = Checked(pane);
        if (acc == null || notes.Count == 0)
        {
            ShowMessage("Hãy tick ghi chú cần xóa khỏi bản sao lưu.");
            return;
        }
        var ask = MessageBox.Show(this,
            $"Xóa {notes.Count} ghi chú khỏi bản sao lưu offline của \"{acc.Name}\"?\n\nChỉ xóa bản lưu trên máy; ghi chú trên Google Keep không bị đụng tới (nếu còn trên Keep, lần đồng bộ sau sẽ lưu lại).",
            "Xóa ghi chú offline", MessageBoxButtons.YesNo, MessageBoxIcon.Warning);
        if (ask != DialogResult.Yes) return;
        int n = NoteTransfer.Remove(acc.Id, notes.Select(x => x.Id));
        Log.Info($"Xóa {n} ghi chú offline của \"{acc.Name}\" (cửa sổ Xuất/Nhập)");
        foreach (var p in new[] { _left, _right }) if (p.Account?.Id == acc.Id) LoadPane(p);
        ShowMessage($"Đã xóa {n} ghi chú khỏi bản sao lưu của \"{acc.Name}\".");
    }

    private async Task PushSelectedAsync()
    {
        var dst = _right.Account;
        if (dst == null) return;
        var notes = Checked(_right);
        if (notes.Count == 0)
        {
            ShowMessage("Hãy tick ghi chú ở bên ĐÍCH (cột phải) cần đẩy lên Google Keep của tài khoản đó.");
            return;
        }
        var ask = MessageBox.Show(this,
            $"Sẽ tự động tạo {notes.Count} ghi chú mới trên Google Keep của \"{dst.Name}\".\n\nĐể app điều khiển trang Keep, đừng thao tác chuột/bàn phím trong lúc chạy. Tiếp tục?",
            "Đẩy lên Keep", MessageBoxButtons.YesNo, MessageBoxIcon.Question);
        if (ask != DialogResult.Yes) return;

        _pushBtn.Enabled = false;
        try
        {
            int n = await _push(dst.Id, notes, (d, t) => ShowMessage($"Đang đẩy lên Keep… {d}/{t}"));
            ShowMessage($"Đã tạo {n} ghi chú trên Google Keep của \"{dst.Name}\". Danh sách sẽ tự cập nhật ở lần đồng bộ kế tiếp.");
        }
        catch (Exception ex)
        {
            Log.Error("Đẩy lên Keep thất bại", ex);
            ShowMessage("Không đẩy được: " + ex.Message);
        }
        finally
        {
            _pushBtn.Enabled = true;
        }
    }

    private void ExportPackage()
    {
        var acc = _left.Account;
        if (acc == null) return;
        var notes = Checked(_left);
        if (notes.Count == 0)
        {
            ShowMessage("Chưa chọn ghi chú nào ở bên nguồn để xuất.");
            return;
        }

        string? pw = PromptForm.Ask(this, "Mật khẩu gói", "Đặt mật khẩu để mã hóa gói (nhớ kỹ, không khôi phục được):", "", password: true);
        if (pw == null) return;
        string? pw2 = PromptForm.Ask(this, "Nhập lại mật khẩu", "Nhập lại mật khẩu để xác nhận:", "", password: true);
        if (pw2 == null) return;
        if (pw != pw2)
        {
            ShowMessage("Hai lần nhập mật khẩu không khớp, chưa xuất file.");
            return;
        }

        using var dlg = new SaveFileDialog
        {
            Filter = "Gói KeepOffline (*.keepoffline)|*.keepoffline",
            FileName = $"{Sanitize(acc.Name)}_{DateTime.Now:yyyyMMdd}.keepoffline",
            Title = "Xuất ghi chú đã chọn"
        };
        if (dlg.ShowDialog(this) != DialogResult.OK) return;
        try
        {
            NotePackage.Write(dlg.FileName, pw, acc.Name, notes);
            Log.Info($"Xuất {notes.Count} ghi chú của \"{acc.Name}\" ra gói .keepoffline");
            ShowMessage($"Đã xuất {notes.Count} ghi chú ra {Path.GetFileName(dlg.FileName)} (mã hóa bằng mật khẩu).");
        }
        catch (Exception ex)
        {
            ShowMessage("Không xuất được: " + ex.Message);
        }
    }

    private void ImportPackage()
    {
        var dst = _right.Account;
        if (dst == null) return;

        using var dlg = new OpenFileDialog { Filter = "Gói KeepOffline (*.keepoffline)|*.keepoffline", Title = "Chọn gói cần nhập" };
        if (dlg.ShowDialog(this) != DialogResult.OK) return;
        string? pw = PromptForm.Ask(this, "Mật khẩu gói", "Nhập mật khẩu của gói:", "", password: true);
        if (pw == null) return;

        try
        {
            var data = NotePackage.Read(dlg.FileName, pw);
            string from = string.IsNullOrWhiteSpace(data.SourceName) ? Path.GetFileNameWithoutExtension(dlg.FileName) : data.SourceName;
            var (added, skipped) = NoteTransfer.Merge(dst.Id, data.Notes, from);
            Log.Info($"Nhập gói: {added} ghi chú (bỏ qua {skipped}) vào \"{dst.Name}\"");
            LoadPane(_right);
            if (_left.Account?.Id == dst.Id) LoadPane(_left);
            ShowMessage($"Đã nhập {added} ghi chú từ gói (nguồn: {from}) vào \"{dst.Name}\"" + (skipped > 0 ? $", bỏ qua {skipped} ghi chú đã có." : "."));
        }
        catch (InvalidDataException ex)
        {
            ShowMessage(ex.Message);
        }
        catch (Exception ex)
        {
            ShowMessage("Không nhập được: " + ex.Message);
        }
    }

    private static string Sanitize(string name)
    {
        foreach (char c in Path.GetInvalidFileNameChars()) name = name.Replace(c, '_');
        return name;
    }
}
