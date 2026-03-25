namespace ThemeScheduler;

class SettingsForm : Form
{
    private readonly NumericUpDown _latInput;
    private readonly NumericUpDown _lonInput;
    private readonly DateTimePicker _timePicker;
    private readonly NumericUpDown _offsetInput;
    private readonly CheckBox _startupCheckbox;
    private readonly Label _sunsetLabel;
    private readonly Label _themeLabel;
    private readonly Button _detectBtn;

    public SettingsForm()
    {
        Text = "Theme Scheduler";
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        MinimizeBox = false;
        StartPosition = FormStartPosition.CenterScreen;
        ClientSize = new Size(400, 370);
        Font = SystemFonts.MessageBoxFont ?? Font;
        if (TrayApp.FormIcon != null) Icon = TrayApp.FormIcon;

        var config = ThemeEngine.LoadConfig() ?? new Config();

        // ── Location Group ──────────────────────────────────────────────

        var locGroup = new GroupBox
        {
            Text = "Location",
            Location = new Point(12, 8),
            Size = new Size(376, 88)
        };

        locGroup.Controls.Add(new Label
        {
            Text = "Latitude:",
            Location = new Point(12, 28),
            AutoSize = true
        });

        _latInput = new NumericUpDown
        {
            Location = new Point(90, 25),
            Size = new Size(110, 23),
            DecimalPlaces = 4,
            Minimum = -90,
            Maximum = 90,
            Value = Clamp((decimal)config.Latitude, -90, 90),
            Increment = 0.01m
        };
        locGroup.Controls.Add(_latInput);

        _detectBtn = new Button
        {
            Text = "Auto-Detect",
            Location = new Point(215, 24),
            Size = new Size(145, 25)
        };
        _detectBtn.Click += OnAutoDetect;
        locGroup.Controls.Add(_detectBtn);

        locGroup.Controls.Add(new Label
        {
            Text = "Longitude:",
            Location = new Point(12, 58),
            AutoSize = true
        });

        _lonInput = new NumericUpDown
        {
            Location = new Point(90, 55),
            Size = new Size(110, 23),
            DecimalPlaces = 4,
            Minimum = -180,
            Maximum = 180,
            Value = Clamp((decimal)config.Longitude, -180, 180),
            Increment = 0.01m
        };
        locGroup.Controls.Add(_lonInput);

        Controls.Add(locGroup);

        // ── Schedule Group ──────────────────────────────────────────────

        var schedGroup = new GroupBox
        {
            Text = "Schedule",
            Location = new Point(12, 104),
            Size = new Size(376, 88)
        };

        schedGroup.Controls.Add(new Label
        {
            Text = "Light mode at:",
            Location = new Point(12, 28),
            AutoSize = true
        });

        _timePicker = new DateTimePicker
        {
            Format = DateTimePickerFormat.Custom,
            CustomFormat = "h:mm tt",
            ShowUpDown = true,
            Location = new Point(110, 25),
            Size = new Size(110, 23),
            Value = new DateTime(2024, 1, 1, config.LightModeHour, config.LightModeMinute, 0)
        };
        schedGroup.Controls.Add(_timePicker);

        schedGroup.Controls.Add(new Label
        {
            Text = "Sunset offset:",
            Location = new Point(12, 58),
            AutoSize = true
        });

        _offsetInput = new NumericUpDown
        {
            Location = new Point(110, 55),
            Size = new Size(60, 23),
            Minimum = -120,
            Maximum = 120,
            Value = Clamp(config.SunsetOffsetMinutes, -120, 120)
        };
        schedGroup.Controls.Add(_offsetInput);

        schedGroup.Controls.Add(new Label
        {
            Text = "minutes",
            Location = new Point(176, 58),
            AutoSize = true
        });

        Controls.Add(schedGroup);

        // ── Status Group ────────────────────────────────────────────────

        var statusGroup = new GroupBox
        {
            Text = "Today",
            Location = new Point(12, 200),
            Size = new Size(376, 65)
        };

        var sunset = ThemeEngine.CalcSunset(
            config.Latitude, config.Longitude, config.SunsetOffsetMinutes);
        bool isLight = ThemeEngine.IsLightTheme();

        _sunsetLabel = new Label
        {
            Text = $"Sunset: {sunset:h:mm tt}",
            Location = new Point(12, 22),
            AutoSize = true
        };
        statusGroup.Controls.Add(_sunsetLabel);

        _themeLabel = new Label
        {
            Text = $"Current theme: {(isLight ? "Light" : "Dark")}",
            Location = new Point(12, 42),
            AutoSize = true
        };
        statusGroup.Controls.Add(_themeLabel);

        Controls.Add(statusGroup);

        // ── Startup Checkbox ────────────────────────────────────────────

        _startupCheckbox = new CheckBox
        {
            Text = "Start with Windows",
            Location = new Point(14, 278),
            AutoSize = true,
            Checked = ThemeEngine.IsStartupEnabled()
        };
        Controls.Add(_startupCheckbox);

        // ── Buttons ─────────────────────────────────────────────────────

        var saveBtn = new Button
        {
            Text = "Save",
            Location = new Point(216, 330),
            Size = new Size(80, 28),
            DialogResult = DialogResult.None
        };
        saveBtn.Click += OnSave;
        Controls.Add(saveBtn);

        var cancelBtn = new Button
        {
            Text = "Cancel",
            Location = new Point(304, 330),
            Size = new Size(80, 28),
            DialogResult = DialogResult.Cancel
        };
        Controls.Add(cancelBtn);

        AcceptButton = saveBtn;
        CancelButton = cancelBtn;
    }

    // ── Event Handlers ──────────────────────────────────────────────────

    private async void OnAutoDetect(object? sender, EventArgs e)
    {
        _detectBtn.Enabled = false;
        _detectBtn.Text = "Detecting...";

        try
        {
            var (lat, lon, city, region) = await ThemeEngine.DetectLocationAsync();
            _latInput.Value = Clamp((decimal)lat, -90, 90);
            _lonInput.Value = Clamp((decimal)lon, -180, 180);
            _detectBtn.Text = $"{city}, {region}";
            UpdateStatus();
        }
        catch
        {
            _detectBtn.Text = "Detection failed";
        }
        finally
        {
            _detectBtn.Enabled = true;
        }
    }

    private void OnSave(object? sender, EventArgs e)
    {
        var config = new Config
        {
            Latitude = (double)_latInput.Value,
            Longitude = (double)_lonInput.Value,
            LightModeHour = _timePicker.Value.Hour,
            LightModeMinute = _timePicker.Value.Minute,
            SunsetOffsetMinutes = (int)_offsetInput.Value,
        };

        ThemeEngine.SaveConfig(config);
        ThemeEngine.SetStartup(_startupCheckbox.Checked);

        DialogResult = DialogResult.OK;
        Close();
    }

    private void UpdateStatus()
    {
        var sunset = ThemeEngine.CalcSunset(
            (double)_latInput.Value, (double)_lonInput.Value, (int)_offsetInput.Value);
        _sunsetLabel.Text = $"Sunset: {sunset:h:mm tt}";
        _themeLabel.Text = $"Current theme: {(ThemeEngine.IsLightTheme() ? "Light" : "Dark")}";
    }

    private static decimal Clamp(decimal value, decimal min, decimal max)
        => Math.Max(min, Math.Min(max, value));

    private static int Clamp(int value, int min, int max)
        => Math.Max(min, Math.Min(max, value));
}
