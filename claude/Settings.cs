using System;
using System.IO;
using System.Globalization;

namespace EarthBound
{
    public static class Settings
    {
        private static string SettingsFile = "options.txt";

        // --- Существующие настройки ---
        public static int RenderDistance = 8;
        public const int MinRenderDistance = 2;
        public const int MaxRenderDistance = 32;

        public static float Sensitivity = 1.0f;
        public static float MusicVolume = 0.5f;
        public static float SoundVolume = 1.0f;
        public static bool IsFullscreen = false;
        public static int CloudMode = 2;

        // --- DEV MODE Настройки ---
        public static bool DevModeEnabled = false; // Сохраняется в файл!
        public static bool NoClip = false;
        public static int TickRate = 20; // TPS
        public static bool DisableLiquids = false;

        public static void Load()
        {
            if (File.Exists(SettingsFile))
            {
                try
                {
                    string[] lines = File.ReadAllLines(SettingsFile);
                    foreach (var line in lines)
                    {
                        var parts = line.Split('=');
                        if (parts.Length != 2) continue;
                        string key = parts[0].Trim();
                        string val = parts[1].Trim();

                        if (key == "RenderDistance") int.TryParse(val, out RenderDistance);
                        if (key == "Sensitivity") float.TryParse(val, NumberStyles.Any, CultureInfo.InvariantCulture, out Sensitivity);
                        if (key == "MusicVolume") float.TryParse(val, NumberStyles.Any, CultureInfo.InvariantCulture, out MusicVolume);
                        if (key == "SoundVolume") float.TryParse(val, NumberStyles.Any, CultureInfo.InvariantCulture, out SoundVolume);
                        if (key == "Fullscreen") bool.TryParse(val, out IsFullscreen);
                        if (key == "CloudMode") int.TryParse(val, out CloudMode);
                        if (key == "DevModeEnabled") bool.TryParse(val, out DevModeEnabled);
                    }
                }
                catch { Console.WriteLine("Failed to load settings."); }
            }
        }

        public static void Save()
        {
            try
            {
                using (StreamWriter sw = new StreamWriter(SettingsFile))
                {
                    sw.WriteLine($"RenderDistance={RenderDistance}");
                    sw.WriteLine($"Sensitivity={Sensitivity.ToString(CultureInfo.InvariantCulture)}");
                    sw.WriteLine($"MusicVolume={MusicVolume.ToString(CultureInfo.InvariantCulture)}");
                    sw.WriteLine($"SoundVolume={SoundVolume.ToString(CultureInfo.InvariantCulture)}");
                    sw.WriteLine($"Fullscreen={IsFullscreen}");
                    sw.WriteLine($"CloudMode={CloudMode}");
                    sw.WriteLine($"DevModeEnabled={DevModeEnabled}");
                }
            }
            catch { Console.WriteLine("Failed to save settings."); }
        }
    }
}