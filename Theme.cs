using System.Drawing;
using System.Windows.Forms;

namespace EzLAN;

public static class Theme
{
    public static readonly Font Normal = new Font("Segoe UI", 10f);
    public static readonly Font Header = new Font("Segoe UI Semibold", 11f);
    public static readonly Font Title = new Font("Segoe UI", 24f, FontStyle.Bold);
    public static readonly Font Mono = new Font("Consolas", 9f);
}

// Pure black button, white 1px outline, white text.
public class BlackButton : Button
{
    public BlackButton(string text)
    {
        Text = text;
        FlatStyle = FlatStyle.Flat;
        UseVisualStyleBackColor = false;
        BackColor = Color.Black;
        ForeColor = Color.White;
        Font = Theme.Normal;
        Cursor = Cursors.Hand;
        AutoSize = true;
        AutoSizeMode = AutoSizeMode.GrowAndShrink;
        MinimumSize = new Size(120, 38);
        Padding = new Padding(14, 4, 14, 4);
        Margin = new Padding(0, 0, 10, 0);
        FlatAppearance.BorderColor = Color.White;
        FlatAppearance.BorderSize = 1;
        FlatAppearance.MouseOverBackColor = Color.Black;
        FlatAppearance.MouseDownBackColor = Color.Black;
    }

    protected override bool ShowFocusCues => false;

    protected override void OnMouseEnter(EventArgs e)
    {
        base.OnMouseEnter(e);
        FlatAppearance.BorderSize = 2;
    }

    protected override void OnMouseLeave(EventArgs e)
    {
        base.OnMouseLeave(e);
        FlatAppearance.BorderSize = 1;
    }
}
