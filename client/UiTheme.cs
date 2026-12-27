using System;
using System.Drawing;
using System.IO;
using System.Windows.Forms;

namespace VrcModelRipper;

internal enum AppTheme { Light, Dark }

internal static class UiTheme
{
    public static AppTheme Current { get; private set; } = AppTheme.Dark;
    private static string PrefPath => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "VrcModelRipper", "theme.txt");

    public static Color WindowBg => Color.FromArgb(6, 9, 15);
    public static Color Surface => Color.FromArgb(11, 17, 26);
    public static Color SurfaceAlt => Color.FromArgb(18, 27, 40);
    public static Color Text => Color.FromArgb(232, 244, 255);
    public static Color Muted => Color.FromArgb(124, 141, 166);
    public static Color Border => Color.FromArgb(27, 42, 61);
    public static Color Accent => Color.FromArgb(0, 217, 255);
    public static Color AccentHover => Color.FromArgb(92, 230, 255);
    public static Color OnAccent => Color.FromArgb(4, 16, 24);
    public static Color HeaderBg => Color.FromArgb(9, 14, 22);
    public static Color HeaderText => Color.White;
    public static Color Success => Color.FromArgb(61, 245, 176);
    public static Color Warning => Color.FromArgb(255, 200, 87);
    public static Color Danger => Color.FromArgb(255, 84, 112);

    public static void Load()
    {
        try
        {
            if (File.Exists(PrefPath) && File.ReadAllText(PrefPath).Trim().Equals("dark", StringComparison.OrdinalIgnoreCase))
                Current = AppTheme.Dark;
        }
        catch { }
    }

    public static void Save()
    {
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(PrefPath)!);
            File.WriteAllText(PrefPath, Current == AppTheme.Dark ? "dark" : "light");
        }
        catch { }
    }

    public static void Toggle() { Current = AppTheme.Dark; }

    public static Color StateColor(int kind)
    {
        // 0 muted, 1 success, 2 warning, 3 danger, 4 accent
        return kind switch { 1 => Success, 2 => Warning, 3 => Danger, 4 => Accent, _ => Muted };
    }

    public static void Apply(Control root)
    {
        root.BackColor = WindowBg;
        root.ForeColor = Text;
        foreach (Control c in root.Controls) ApplyOne(c);
    }

    private static void ApplyOne(Control c)
    {
        string tag = c.Tag as string ?? "";
        if (tag == "header")
        {
            c.BackColor = HeaderBg;
            c.ForeColor = HeaderText;
        }
        else if (tag == "headerText")
        {
            c.BackColor = Color.Transparent;
            c.ForeColor = HeaderText;
        }
        else if (tag == "themeButton")
        {
            c.BackColor = HeaderBg;
            c.ForeColor = HeaderText;
        }
        else if (c is Button b)
        {
            b.FlatStyle = FlatStyle.Flat;
            b.FlatAppearance.BorderSize = 1;
            b.UseVisualStyleBackColor = false;
            if (tag == "primary")
            {
                b.BackColor = Accent;
                b.ForeColor = OnAccent;
                b.FlatAppearance.BorderColor = Accent;
            }
            else
            {
                b.BackColor = SurfaceAlt;
                b.ForeColor = b.ForeColor == Color.Firebrick ? Danger : Text;
                b.FlatAppearance.BorderColor = Border;
                b.FlatAppearance.MouseOverBackColor = Surface;
            }
        }
        else if (c is TextBox tb)
        {
            tb.BackColor = Surface;
            tb.ForeColor = Text;
            tb.BorderStyle = BorderStyle.FixedSingle;
        }
        else if (c is ListView lv)
        {
            lv.BackColor = Surface;
            lv.ForeColor = Text;
            lv.BorderStyle = BorderStyle.FixedSingle;
        }
        else if (c is GroupBox gb)
        {
            gb.BackColor = Surface;
            gb.ForeColor = Text;
        }
        else if (c is Label l)
        {
            if (tag == "dynamic") { if (l.ForeColor == Color.DimGray) l.ForeColor = Muted; }
            else if (tag == "muted" || l.ForeColor == Color.DimGray) l.ForeColor = Muted;
            else if (l.ForeColor == Color.Firebrick) l.ForeColor = Danger;
            else if (l.ForeColor == Color.DarkGreen) l.ForeColor = Success;
            else if (l.ForeColor == Color.DarkOrange) l.ForeColor = Warning;
            else if (l.ForeColor == Color.DarkBlue) l.ForeColor = Accent;
            else if (l.ForeColor == Color.White) l.ForeColor = Text;
            else l.ForeColor = Text;
            if (l.BackColor != Color.Transparent) l.BackColor = tag == "statusBar" ? SurfaceAlt : WindowBg;
        }
        else if (c is Panel || c is TableLayoutPanel || c is FlowLayoutPanel || c is SplitContainer || c is SplitterPanel)
        {
            c.BackColor = tag == "statusBar" ? SurfaceAlt : WindowBg;
            c.ForeColor = Text;
        }
        else
        {
            c.BackColor = WindowBg;
            c.ForeColor = Text;
        }
        foreach (Control child in c.Controls) ApplyOne(child);
    }
}
