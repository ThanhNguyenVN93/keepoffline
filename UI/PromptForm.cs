using System.Drawing;
using System.Windows.Forms;

namespace KeepOffline.UI;

internal sealed class PromptForm : Form
{
    private readonly TextBox _input = new() { Dock = DockStyle.Top, BorderStyle = BorderStyle.FixedSingle, Font = new Font("Segoe UI", 10.5f) };

    private PromptForm(string title, string label, string initial)
    {
        DialogKit.Setup(this, title, 420, 170);
        DialogKit.AddFooter(this, "OK");

        var body = new Panel { Dock = DockStyle.Fill, Padding = new Padding(24, 20, 24, 0), BackColor = Color.White };
        _input.Text = initial;
        body.Controls.Add(_input);
        body.Controls.Add(new Panel { Dock = DockStyle.Top, Height = 8 });
        body.Controls.Add(new Label { Text = label, Dock = DockStyle.Top, AutoSize = false, Height = 22 });
        Controls.Add(body);
        body.BringToFront();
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
