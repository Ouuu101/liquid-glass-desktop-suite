using System;
using System.Globalization;
using System.IO;

namespace GlassMonitor
{
    internal sealed class WidgetConfig
    {
        public bool Frosted { get; set; }
        public bool DarkTheme { get; set; }
        public int X { get; set; }
        public int Y { get; set; }
        public float UserScale { get; set; }

        private static readonly string ConfigPath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "config.ini");

        public WidgetConfig()
        {
            Frosted = false;
            DarkTheme = true;
            X = 64;
            Y = 64;
            UserScale = 1.0f;
        }

        public static WidgetConfig Load()
        {
            var cfg = new WidgetConfig();
            try
            {
                if (!File.Exists(ConfigPath)) return cfg;
                foreach (string rawLine in File.ReadAllLines(ConfigPath))
                {
                    string line = rawLine.Trim();
                    if (line.Length == 0 || line.StartsWith("#")) continue;
                    int eq = line.IndexOf('=');
                    if (eq <= 0) continue;
                    string key = line.Substring(0, eq).Trim().ToLowerInvariant();
                    string val = line.Substring(eq + 1).Trim().ToLowerInvariant();
                    if (key == "glass") cfg.Frosted = (val != "clear");
                    else if (key == "theme") cfg.DarkTheme = (val != "light");
                    else if (key == "x") { int v; if (int.TryParse(val, out v)) cfg.X = v; }
                    else if (key == "y") { int v; if (int.TryParse(val, out v)) cfg.Y = v; }
                    else if (key == "scale")
                    {
                        float s;
                        if (float.TryParse(val, NumberStyles.Float, CultureInfo.InvariantCulture, out s))
                            cfg.UserScale = Math.Max(0.55f, Math.Min(2.4f, s));
                    }
                }
            }
            catch { }
            return cfg;
        }

        public void Save()
        {
            try
            {
                string content =
                    "glass=" + (Frosted ? "frosted" : "clear") + Environment.NewLine +
                    "theme=" + (DarkTheme ? "dark" : "light") + Environment.NewLine +
                    "x=" + X + Environment.NewLine +
                    "y=" + Y + Environment.NewLine +
                    "scale=" + UserScale.ToString("0.00", CultureInfo.InvariantCulture) + Environment.NewLine;
                File.WriteAllText(ConfigPath, content);
            }
            catch { }
        }
    }
}
