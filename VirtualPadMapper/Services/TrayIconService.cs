using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;
using VirtualPadMapper.Models;

namespace VirtualPadMapper.Services;

/// <summary>
/// Manages the Windows system tray NotifyIcon and context menu for quick start/stop and profile switching.
/// </summary>
public sealed class TrayIconService : IDisposable
{
    private readonly NotifyIcon _notifyIcon;
    private readonly ContextMenuStrip _menu;
    private readonly ToolStripMenuItem _toggleItem;
    private readonly ToolStripMenuItem _profilesItem;
    private readonly Icon _icon;

    public event Action? ShowWindowRequested;
    public event Action? ToggleRemappingRequested;
    public event Action<RemapProfile>? ProfileSelectedRequested;
    public event Action? ExitRequested;

    public TrayIconService()
    {
        _icon = CreateGamepadTrayIcon();
        _menu = new ContextMenuStrip();

        var showItem = new ToolStripMenuItem("Show VirtualPadMapper");
        showItem.Click += (_, _) => ShowWindowRequested?.Invoke();

        _toggleItem = new ToolStripMenuItem("Start Remapping");
        _toggleItem.Click += (_, _) => ToggleRemappingRequested?.Invoke();

        _profilesItem = new ToolStripMenuItem("Switch Profile");

        var exitItem = new ToolStripMenuItem("Exit");
        exitItem.Click += (_, _) => ExitRequested?.Invoke();

        _menu.Items.Add(showItem);
        _menu.Items.Add(_toggleItem);
        _menu.Items.Add(_profilesItem);
        _menu.Items.Add(new ToolStripSeparator());
        _menu.Items.Add(exitItem);

        _notifyIcon = new NotifyIcon
        {
            Icon = _icon,
            Text = "VirtualPadMapper (Inactive)",
            ContextMenuStrip = _menu,
            Visible = true
        };
        _notifyIcon.DoubleClick += (_, _) => ShowWindowRequested?.Invoke();
    }

    public void UpdateState(bool isActive, bool isPausedByFocus, ControllerType controllerType, string profileName)
    {
        string stateLabel = !isActive
            ? "Inactive"
            : isPausedByFocus
                ? "Paused (Unfocused)"
                : $"Active ({ControllerTypeLabels.GetLabel(controllerType)})";

        string tooltip = $"VirtualPadMapper — {stateLabel}\nProfile: {profileName}";
        if (tooltip.Length > 63)
            tooltip = tooltip[..63];

        _notifyIcon.Text = tooltip;
        _toggleItem.Text = isActive ? "Stop Remapping" : "Start Remapping";
    }

    public void UpdateProfiles(IEnumerable<RemapProfile> profiles, RemapProfile? currentProfile)
    {
        _profilesItem.DropDownItems.Clear();
        foreach (var profile in profiles)
        {
            var captured = profile;
            var item = new ToolStripMenuItem(profile.Name)
            {
                Checked = ReferenceEquals(profile, currentProfile)
            };
            item.Click += (_, _) => ProfileSelectedRequested?.Invoke(captured);
            _profilesItem.DropDownItems.Add(item);
        }
    }

    public void ShowBalloon(string title, string text)
    {
        _notifyIcon.ShowBalloonTip(2000, title, text, ToolTipIcon.Info);
    }

    private static Icon CreateGamepadTrayIcon()
    {
        using var bmp = new Bitmap(32, 32);
        using var g = Graphics.FromImage(bmp);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.Clear(Color.Transparent);

        using var bgBrush = new SolidBrush(Color.FromArgb(24, 34, 52));
        using var borderPen = new Pen(Color.FromArgb(56, 189, 248), 2f);
        g.FillRoundedRectangle(bgBrush, 2, 6, 28, 20, 7);
        g.DrawRoundedRectangle(borderPen, 2, 6, 28, 20, 7);

        using var padBrush = new SolidBrush(Color.FromArgb(34, 197, 94));
        g.FillEllipse(padBrush, 8, 12, 6, 6);
        g.FillEllipse(padBrush, 18, 12, 6, 6);

        IntPtr hIcon = bmp.GetHicon();
        using var temp = Icon.FromHandle(hIcon);
        return (Icon)temp.Clone();
    }

    public void Dispose()
    {
        _notifyIcon.Visible = false;
        _notifyIcon.Dispose();
        _menu.Dispose();
        _icon.Dispose();
    }
}

internal static class GraphicsExtensions
{
    public static void FillRoundedRectangle(this Graphics g, Brush brush, int x, int y, int w, int h, int radius)
    {
        using var path = CreateRoundedRect(x, y, w, h, radius);
        g.FillPath(brush, path);
    }

    public static void DrawRoundedRectangle(this Graphics g, Pen pen, int x, int y, int w, int h, int radius)
    {
        using var path = CreateRoundedRect(x, y, w, h, radius);
        g.DrawPath(pen, path);
    }

    private static GraphicsPath CreateRoundedRect(int x, int y, int w, int h, int r)
    {
        int d = r * 2;
        var path = new GraphicsPath();
        path.AddArc(x, y, d, d, 180, 90);
        path.AddArc(x + w - d, y, d, d, 270, 90);
        path.AddArc(x + w - d, y + h - d, d, d, 0, 90);
        path.AddArc(x, y + h - d, d, d, 90, 90);
        path.CloseFigure();
        return path;
    }
}
