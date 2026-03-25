using System.Drawing;
using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;

namespace ThemeScheduler;

class TrayApp : ApplicationContext
{
    private readonly NotifyIcon _tray;
    private readonly System.Windows.Forms.Timer _timer;
    private readonly Icon _lightIcon;
    private readonly Icon _darkIcon;
    private readonly Icon _appIcon;

    private ToolStripMenuItem _lightItem = null!;
    private ToolStripMenuItem _darkItem = null!;
    private ToolStripMenuItem _sunsetItem = null!;

    /// <summary>Shared app icon for forms to use.</summary>
    public static Icon? FormIcon { get; private set; }

    public TrayApp()
    {
        _appIcon = CreateAppIcon(48);
        _lightIcon = CreateThemeIcon(isLight: true, 32);
        _darkIcon = CreateThemeIcon(isLight: false, 32);
        FormIcon = _appIcon;

        _tray = new NotifyIcon
        {
            ContextMenuStrip = BuildMenu(),
            Icon = ThemeEngine.IsLightTheme() ? _lightIcon : _darkIcon,
            Text = "Theme Scheduler",
            Visible = true
        };
        _tray.DoubleClick += (_, _) => ShowSettings();

        _timer = new System.Windows.Forms.Timer { Interval = 60_000 };
        _timer.Tick += (_, _) => Tick();
        _timer.Start();

        // First run: open settings
        if (ThemeEngine.LoadConfig() == null)
            ShowSettings();

        // Apply correct theme now
        Tick();
    }

    // ── Timer ───────────────────────────────────────────────────────────

    private void Tick()
    {
        var config = ThemeEngine.LoadConfig();
        if (config == null) return;

        ThemeEngine.ApplyAuto(config);
        UpdateTray(config);
    }

    private void UpdateTray(Config config)
    {
        bool isLight = ThemeEngine.IsLightTheme();
        _tray.Icon = isLight ? _lightIcon : _darkIcon;

        var sunset = ThemeEngine.CalcSunset(
            config.Latitude, config.Longitude, config.SunsetOffsetMinutes);
        _tray.Text = $"Theme Scheduler - {(isLight ? "Light" : "Dark")}\nSunset: {sunset:h:mm tt}";
    }

    // ── Context Menu ────────────────────────────────────────────────────

    private ContextMenuStrip BuildMenu()
    {
        _lightItem = new ToolStripMenuItem("Light Mode", null, (_, _) =>
        {
            ThemeEngine.SetTheme(dark: false);
            Tick();
        });

        _darkItem = new ToolStripMenuItem("Dark Mode", null, (_, _) =>
        {
            ThemeEngine.SetTheme(dark: true);
            Tick();
        });

        _sunsetItem = new ToolStripMenuItem("") { Enabled = false };

        var menu = new ContextMenuStrip();
        menu.Items.AddRange(
        [
            _lightItem,
            _darkItem,
            new ToolStripSeparator(),
            _sunsetItem,
            new ToolStripSeparator(),
            new ToolStripMenuItem("Settings...", null, (_, _) => ShowSettings()),
            new ToolStripSeparator(),
            new ToolStripMenuItem("Exit", null, (_, _) => ExitThread()),
        ]);

        menu.Opening += (_, _) => RefreshMenu();
        return menu;
    }

    private void RefreshMenu()
    {
        bool isLight = ThemeEngine.IsLightTheme();
        _lightItem.Checked = isLight;
        _darkItem.Checked = !isLight;

        var config = ThemeEngine.LoadConfig();
        if (config != null)
        {
            var sunset = ThemeEngine.CalcSunset(
                config.Latitude, config.Longitude, config.SunsetOffsetMinutes);
            _sunsetItem.Text = $"Sunset today: {sunset:h:mm tt}";
        }
    }

    // ── Settings ────────────────────────────────────────────────────────

    private SettingsForm? _settingsForm;

    private void ShowSettings()
    {
        if (_settingsForm is { Visible: true })
        {
            _settingsForm.BringToFront();
            _settingsForm.Activate();
            return;
        }

        _timer.Stop();
        _settingsForm = new SettingsForm();
        if (_settingsForm.ShowDialog() == DialogResult.OK)
            Tick();
        _timer.Start();
    }

    // ── Cleanup ─────────────────────────────────────────────────────────

    protected override void ExitThreadCore()
    {
        _timer.Stop();
        _tray.Visible = false;
        _tray.Dispose();
        _lightIcon.Dispose();
        _darkIcon.Dispose();
        _appIcon.Dispose();
        FormIcon = null;
        base.ExitThreadCore();
    }

    // ── Icon Generation ─────────────────────────────────────────────────

    [DllImport("user32.dll")]
    private static extern bool DestroyIcon(IntPtr handle);

    /// <summary>Tray icon: sun (light) or moon (dark).</summary>
    private static Icon CreateThemeIcon(bool isLight, int size)
    {
        using var bmp = new Bitmap(size, size);
        using var g = Graphics.FromImage(bmp);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.Clear(Color.Transparent);

        float cx = size / 2f;
        float cy = size / 2f;
        float r = size * 0.30f;   // main circle radius
        float rayIn = size * 0.38f;
        float rayOut = size * 0.47f;

        if (isLight)
        {
            // Sun body: golden gradient circle
            var sunRect = new RectangleF(cx - r, cy - r, r * 2, r * 2);
            using var sunPath = new GraphicsPath();
            sunPath.AddEllipse(sunRect);
            using var sunBrush = new PathGradientBrush(sunPath)
            {
                CenterColor = Color.FromArgb(255, 240, 120),
                SurroundColors = [Color.FromArgb(255, 170, 0)]
            };
            g.FillPath(sunBrush, sunPath);

            // 8 rays
            using var rayPen = new Pen(Color.FromArgb(255, 180, 0), size / 12f)
            {
                StartCap = LineCap.Round,
                EndCap = LineCap.Round
            };
            for (int i = 0; i < 8; i++)
            {
                double a = i * Math.PI / 4;
                g.DrawLine(rayPen,
                    cx + (float)(Math.Cos(a) * rayIn),
                    cy + (float)(Math.Sin(a) * rayIn),
                    cx + (float)(Math.Cos(a) * rayOut),
                    cy + (float)(Math.Sin(a) * rayOut));
            }
        }
        else
        {
            // Moon: crescent via region subtraction
            float moonR = size * 0.36f;
            float cutR = moonR;
            float cutOffset = size * 0.22f;

            using var moonPath = new GraphicsPath();
            moonPath.AddEllipse(cx - moonR, cy - moonR, moonR * 2, moonR * 2);

            using var cutPath = new GraphicsPath();
            cutPath.AddEllipse(cx - cutR + cutOffset, cy - cutR - size * 0.06f,
                cutR * 2, cutR * 2);

            using var region = new Region(moonPath);
            region.Exclude(cutPath);

            // Silver gradient
            using var moonBrush = new LinearGradientBrush(
                new PointF(0, 0), new PointF(size, size),
                Color.FromArgb(230, 230, 245),
                Color.FromArgb(160, 165, 200));
            g.FillRegion(moonBrush, region);
        }

        return BitmapToIcon(bmp);
    }

    /// <summary>App icon for form title bar: split sun/moon circle.</summary>
    private static Icon CreateAppIcon(int size)
    {
        using var bmp = new Bitmap(size, size);
        using var g = Graphics.FromImage(bmp);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.Clear(Color.Transparent);

        int pad = size / 10;
        int d = size - 2 * pad;
        float cx = size / 2f;
        float cy = size / 2f;

        // Clip to circle
        using var circlePath = new GraphicsPath();
        circlePath.AddEllipse(pad, pad, d, d);

        // Left half: warm sun gradient
        g.SetClip(circlePath);
        g.IntersectClip(new Rectangle(0, 0, size / 2, size));
        using (var sunBrush = new LinearGradientBrush(
            new PointF(pad, pad), new PointF(pad, pad + d),
            Color.FromArgb(255, 210, 50),
            Color.FromArgb(245, 130, 0)))
        {
            g.FillRectangle(sunBrush, 0, 0, size, size);
        }
        // Sun rays on left half
        using (var rayPen = new Pen(Color.FromArgb(180, 255, 255, 255), size / 20f)
            { StartCap = LineCap.Round, EndCap = LineCap.Round })
        {
            float rayIn = d * 0.28f;
            float rayOut = d * 0.42f;
            for (int i = 0; i < 8; i++)
            {
                double a = i * Math.PI / 4;
                g.DrawLine(rayPen,
                    cx + (float)(Math.Cos(a) * rayIn),
                    cy + (float)(Math.Sin(a) * rayIn),
                    cx + (float)(Math.Cos(a) * rayOut),
                    cy + (float)(Math.Sin(a) * rayOut));
            }
        }

        // Right half: cool night gradient
        g.SetClip(circlePath);
        g.IntersectClip(new Rectangle(size / 2, 0, size / 2, size));
        using (var nightBrush = new LinearGradientBrush(
            new PointF(pad, pad), new PointF(pad, pad + d),
            Color.FromArgb(50, 50, 120),
            Color.FromArgb(15, 15, 50)))
        {
            g.FillRectangle(nightBrush, 0, 0, size, size);
        }
        // Small crescent on right half
        float mr = d * 0.22f;
        float mcx = cx + d * 0.18f;
        float mcy = cy - d * 0.05f;
        using (var crescentPath = new GraphicsPath())
        {
            crescentPath.AddEllipse(mcx - mr, mcy - mr, mr * 2, mr * 2);
            using var cutPath = new GraphicsPath();
            cutPath.AddEllipse(mcx - mr + mr * 0.6f, mcy - mr - mr * 0.15f, mr * 2, mr * 2);
            using var crescentRegion = new Region(crescentPath);
            crescentRegion.Exclude(cutPath);
            using var moonBrush = new SolidBrush(Color.FromArgb(200, 210, 210, 235));
            g.FillRegion(moonBrush, crescentRegion);
        }
        // A couple stars
        using (var starBrush = new SolidBrush(Color.FromArgb(180, 255, 255, 220)))
        {
            float s = size / 20f;
            g.FillEllipse(starBrush, cx + d * 0.05f, cy - d * 0.28f, s, s);
            g.FillEllipse(starBrush, cx + d * 0.30f, cy + d * 0.15f, s * 0.7f, s * 0.7f);
        }

        // Circle outline
        g.ResetClip();
        using (var pen = new Pen(Color.FromArgb(120, 80, 80, 80), size / 24f))
        {
            g.DrawEllipse(pen, pad, pad, d, d);
        }

        return BitmapToIcon(bmp);
    }

    private static Icon BitmapToIcon(Bitmap bmp)
    {
        var hIcon = bmp.GetHicon();
        var icon = (Icon)Icon.FromHandle(hIcon).Clone();
        DestroyIcon(hIcon);
        return icon;
    }
}
