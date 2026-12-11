using System.Drawing;
using System.Windows.Forms;

namespace KeepOffline.UI;

internal sealed class PromptForm : Form
{
    private readonly TextBox _input = new() { Width = 340, BorderStyle = BorderStyle.FixedSingle, Font = new Font("Segoe UI", 10.5f), Margin = new Padding(0, 6, 0, 0), BackColor = Theme.Current.Input, ForeColor = Theme.Current.Text };

    private PromptForm(string title, string label, string initial, bool password)
    {
        DialogKit.Setup(this, title, 420, 260);
        DialogKit.AddFooter(this, "OK");
        DialogKit.AddHeader(this, title);

        var body = DialogKit.Body();
        var card = DialogKit.Card(Loc.T("Thông tin"), 372);
        card.Controls.Add(new Label { Text = label, AutoSize = true, MaximumSize = new Size(340, 0) });
        _input.Text = initial;
        _input.UseSystemPasswordChar = password;
        card.Controls.Add(_input);
        body.Controls.Add(card);
        Controls.Add(body);
        body.BringToFront();
        Shown += (_, _) => { _input.Focus(); _input.SelectAll(); };
    }

    public static string? Ask(IWin32Window owner, string title, string label, string initial = "", bool password = false)
    {
        using var f = new PromptForm(title, label, initial, password);
        if (f.ShowDialog(owner) != DialogResult.OK) return null;
        string v = f._input.Text.Trim();
        return v.Length == 0 ? null : v;
    }
}
