using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using KeepOffline.Services;

namespace KeepOffline.UI;

/// <summary>Tìm kiếm ghi chú trong bản sao lưu của mọi tài khoản cùng lúc.</summary>
internal sealed class SearchForm : Form
{
    private sealed class Hit
    {
        public Account Account { get; }
        public NoteItem Note { get; }
        public Hit(Account account, NoteItem note) { Account = account; Note = note; }
    }

    private readonly List<Hit> _all = new();
    private readonly TextBox _query = new() { BorderStyle = BorderStyle.FixedSingle, Font = new Font("Segoe UI", 11f), Dock = DockStyle.Fill };
    private readonly ListView _list = new() { Dock = DockStyle.Fill, View = View.Details, FullRowSelect = true, HeaderStyle = ColumnHeaderStyle.Nonclickable, BorderStyle = BorderStyle.None, MultiSelect = false, HideSelection = false, Font = new Font("Segoe UI", 9.5f) };
    private readonly TextBox _detail = new() { Dock = DockStyle.Fill, Multiline = true, ReadOnly = true, ScrollBars = ScrollBars.Vertical, BorderStyle = BorderStyle.None, Font = new Font("Segoe UI", 10f) };
    private readonly Label _count = new() { AutoSize = true };

    /// <summary>Tài khoản người dùng chọn "Mở bản Offline" (rỗng nếu không).</summary>
    public string OpenAccountId { get; private set; } = string.Empty;

    public SearchForm(List<Account> accounts)
    {
        var p = Theme.Current;
        DialogKit.Setup(this, Loc.T("Tìm trong mọi tài khoản"), 860, 620);
        FormBorderStyle = FormBorderStyle.Sizable;
        AppIcon.Apply(this);
        MaximizeBox = true;
        MinimumSize = new Size(640, 460);
        DialogKit.AddHeader(this, Loc.T("Tìm trong mọi tài khoản"));

        foreach (var a in accounts)
        {
            foreach (var n in NoteCryptoStorage.LoadDecrypted(AppPaths.NotesPath(a.Id)).Notes) _all.Add(new Hit(a, n));
        }

        var top = new Panel { Dock = DockStyle.Top, Height = 58, Padding = new Padding(16, 12, 16, 8), BackColor = p.Page };
        _query.BackColor = p.Input;
        _query.ForeColor = p.Text;
        top.Controls.Add(_query);

        var bottom = new Panel { Dock = DockStyle.Bottom, Height = 52, BackColor = p.Header };
        bottom.Controls.Add(new Panel { Dock = DockStyle.Top, Height = 1, BackColor = p.Line });
        var flow = new FlowLayoutPanel { Dock = DockStyle.Fill, FlowDirection = FlowDirection.LeftToRight, Padding = new Padding(14, 8, 14, 0), BackColor = Color.Transparent };
        var copy = new FlatButton(Loc.T("Copy nội dung"));
        var open = new FlatButton(Loc.T("Mở bản Offline của tài khoản này"), primary: true);
        var close = new FlatButton(Loc.T("Đóng")) { DialogResult = DialogResult.Cancel };
        copy.Click += (_, _) => { if (_detail.Text.Length > 0) Clipboard.SetText(_detail.Text); };
        open.Click += (_, _) =>
        {
            if (Selected() is { } h) { OpenAccountId = h.Account.Id; DialogResult = DialogResult.OK; }
        };
        _count.ForeColor = p.Muted;
        _count.Margin = new Padding(12, 8, 0, 0);
        flow.Controls.AddRange(new Control[] { copy, open, close, _count });
        bottom.Controls.Add(flow);
        CancelButton = close;

        _list.BackColor = p.Input;
        _list.ForeColor = p.Text;
        _list.Columns.Add(Loc.T("Tài khoản"), 170);
        _list.Columns.Add(Loc.T("Ghi chú"), 600);
        _list.Resize += (_, _) => { if (_list.ClientSize.Width > 220) _list.Columns[1].Width = _list.ClientSize.Width - 174; };
        _list.SelectedIndexChanged += (_, _) => ShowDetail();
        _list.DoubleClick += (_, _) => { if (Selected() is { } h) { OpenAccountId = h.Account.Id; DialogResult = DialogResult.OK; } };

        _detail.BackColor = p.Card;
        _detail.ForeColor = p.Text;
        var split = new SplitContainer { Dock = DockStyle.Fill, Orientation = Orientation.Horizontal, BackColor = p.Line, SplitterWidth = 1 };
        split.Panel1.Controls.Add(_list);
        split.Panel2.Controls.Add(_detail);
        split.Panel2.Padding = new Padding(16, 12, 16, 8);
        split.Panel2.BackColor = p.Card;

        Controls.Add(split);
        Controls.Add(bottom);
        Controls.Add(top);
        top.BringToFront();
        split.BringToFront();
        Shown += (_, _) => { split.SplitterDistance = Math.Max(120, split.Height * 55 / 100); _query.Focus(); };

        _query.TextChanged += (_, _) => Refresh(_query.Text);
        Refresh(string.Empty);
    }

    private Hit? Selected() => _list.SelectedItems.Count == 0 ? null : (Hit)_list.SelectedItems[0].Tag;

    private static string Flat(NoteItem n) =>
        n.Title + "\n" + n.Content + "\n" + string.Join("\n", n.Checklist.Select(c => c.Text)) + "\n" + string.Join(" ", n.Labels);

    /// <summary>Hạ chữ thường, bỏ dấu tiếng Việt (tách ký tự rồi loại dấu kết hợp) và đ → d, để gõ không dấu vẫn tìm ra.</summary>
    internal static string Fold(string s)
    {
        var sb = new System.Text.StringBuilder(s.Length);
        foreach (char c in s.ToLowerInvariant().Normalize(System.Text.NormalizationForm.FormD))
        {
            if (System.Globalization.CharUnicodeInfo.GetUnicodeCategory(c) == System.Globalization.UnicodeCategory.NonSpacingMark) continue;
            sb.Append(c == 'đ' ? 'd' : c);
        }
        return sb.ToString();
    }

    private void Refresh(string q)
    {
        q = Fold(q.Trim());
        var terms = q.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
        _list.BeginUpdate();
        _list.Items.Clear();
        int n = 0;
        foreach (var h in _all)
        {
            string hay = Fold(Flat(h.Note));
            if (terms.Length > 0 && !terms.All(t => hay.Contains(t))) continue;
            string head = !string.IsNullOrWhiteSpace(h.Note.Title) ? h.Note.Title
                : !string.IsNullOrWhiteSpace(h.Note.Content) ? h.Note.Content
                : h.Note.Checklist.Count > 0 ? h.Note.Checklist[0].Text : Loc.T("(trống)");
            head = head.Replace("\r", " ").Replace("\n", " ").Trim();
            if (head.Length > 90) head = head.Substring(0, 90) + "…";
            var item = new ListViewItem(h.Account.Name) { Tag = h };
            item.SubItems.Add((h.Note.IsPinned ? "📌 " : "") + head);
            _list.Items.Add(item);
            if (++n >= 300) break;
        }
        _list.EndUpdate();
        _count.Text = Loc.F("{0} / {1} ghi chú", n, _all.Count);
        _detail.Text = string.Empty;
    }

    private void ShowDetail()
    {
        var h = Selected();
        if (h == null) { _detail.Text = string.Empty; return; }
        var n = h.Note;
        var sb = new System.Text.StringBuilder();
        if (!string.IsNullOrWhiteSpace(n.Title)) sb.AppendLine(n.Title).AppendLine();
        if (!string.IsNullOrWhiteSpace(n.Content)) sb.AppendLine(n.Content.Replace("\r", string.Empty).Replace("\n", Environment.NewLine));
        foreach (var c in n.Checklist) sb.AppendLine((c.Checked ? "☑ " : "☐ ") + c.Text);
        if (n.Labels.Count > 0) sb.AppendLine().AppendLine(Loc.T("Nhãn: ") + string.Join(", ", n.Labels));
        _detail.Text = sb.ToString().TrimEnd();
    }
}
