using System.Drawing;
using System.Windows.Forms;

namespace KeepOffline.UI;

internal sealed class PromptForm : Form
{
    private readonly TextBox _input = new() { Left = 18, Top = 44, Width = 324 };

    private PromptForm(string title, string label, string initial)
    {
        Text = title;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        StartPosition = FormStartPosition.CenterParent;
        MaximizeBox = false;
        MinimizeBox = false;
        ShowInTaskbar = false;
        ClientSize = new Size(360, 130);
        Font = new Font("Segoe UI", 9.5f);

        var lbl = new Label { Text = label, Left = 18, Top = 16, AutoSize = true };
        _input.Text = initial;
        var ok = new Button { Text = "OK", Left = 176, Top = 88, Width = 80, DialogResult = DialogResult.OK };
        var cancel = new Button { Text = "Hủy", Left = 262, Top = 88, Width = 80, DialogResult = DialogResult.Cancel };
        Controls.AddRange(new Control[] { lbl, _input, ok, cancel });
        AcceptButton = ok;
        CancelButton = cancel;
        Shown += (_, _) => { _input.Focus(); _input.SelectAll(); };
    }

    public static string? Ask(IWin32Window owner, string title, string label, string initial = "")
    {
        using var f = new PromptForm(title, label, initial);
        if (f.ShowDialog(owner) != DialogResult.OK) return null;
        string v = f._input.Text.Trim();
        return v.Length == 0 ? null : v;
    }
}
