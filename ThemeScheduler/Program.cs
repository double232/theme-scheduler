using System.Runtime.InteropServices;

namespace ThemeScheduler;

class Program
{
    [DllImport("kernel32.dll")]
    private static extern bool AttachConsole(int dwProcessId);

    static Mutex? _mutex;

    [STAThread]
    static int Main(string[] args)
    {
        // CLI mode: quick commands for power users / scripts
        if (args.Length > 0)
            return RunCli(args);

        // GUI mode: single-instance tray app
        _mutex = new Mutex(true, "ThemeScheduler-SingleInstance", out bool isNew);
        if (!isNew)
            return 0; // already running

        Application.EnableVisualStyles();
        Application.SetCompatibleTextRenderingDefault(false);
        Application.Run(new TrayApp());
        return 0;
    }

    static int RunCli(string[] args)
    {
        // Attach to parent console so output is visible from terminal.
        // If no parent console (scheduled task, double-click), output goes nowhere -- fine.
        if (AttachConsole(-1))
        {
            Console.SetOut(new StreamWriter(Console.OpenStandardOutput()) { AutoFlush = true });
            Console.SetError(new StreamWriter(Console.OpenStandardError()) { AutoFlush = true });
        }

        var cmd = args[0].TrimStart('-', '/').ToLowerInvariant();

        switch (cmd)
        {
            case "light":
                ThemeEngine.SetTheme(dark: false);
                return 0;

            case "dark":
                ThemeEngine.SetTheme(dark: true);
                return 0;

            case "auto":
                var config = ThemeEngine.LoadOrAutoConfig();
                ThemeEngine.ApplyAuto(config);
                return 0;

            case "status":
                PrintStatus();
                return 0;

            case "help" or "?" or "h":
                PrintHelp();
                return 0;

            default:
                Console.Error.WriteLine($"Unknown command: {cmd}");
                PrintHelp();
                return 1;
        }
    }

    static void PrintStatus()
    {
        var config = ThemeEngine.LoadConfig();
        if (config == null)
        {
            Console.WriteLine("Not configured. Double-click the exe to set up.");
            return;
        }

        var sunset = ThemeEngine.CalcSunset(
            config.Latitude, config.Longitude, config.SunsetOffsetMinutes);
        bool isLight = ThemeEngine.IsLightTheme();

        Console.WriteLine();
        Console.WriteLine("=== Theme Scheduler ===");
        Console.WriteLine($"Location : {config.Latitude}, {config.Longitude}");
        Console.WriteLine($"Light at : {config.LightModeHour}:{config.LightModeMinute:D2} AM");
        Console.WriteLine($"Sunset   : {sunset:h:mm tt}");
        Console.WriteLine($"Theme    : {(isLight ? "Light" : "Dark")}");
        Console.WriteLine($"Startup  : {(ThemeEngine.IsStartupEnabled() ? "enabled" : "disabled")}");
        Console.WriteLine();
    }

    static void PrintHelp()
    {
        Console.WriteLine();
        Console.WriteLine("theme-scheduler [command]");
        Console.WriteLine();
        Console.WriteLine("  (no args)   Launch tray app (double-click)");
        Console.WriteLine("  light       Switch to Light mode");
        Console.WriteLine("  dark        Switch to Dark mode");
        Console.WriteLine("  auto        Auto-detect and apply");
        Console.WriteLine("  status      Show current state");
        Console.WriteLine("  help        Show this message");
        Console.WriteLine();
    }
}
