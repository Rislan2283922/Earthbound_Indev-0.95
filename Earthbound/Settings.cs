using System;
using System.IO;
using System.Globalization;

namespace EarthBound
{
    public static class Settings
    {
        private static string SettingsFile = "options.txt";

        // Graphics
        public static int RenderDistance = 8;
        public const int MinRenderDistance = 2;
        public const int MaxRenderDistance = 32;
        public static int CloudMode = 2;

        // Window
        public static int WindowMode = 0; // 0=Windowed, 1=Borderless, 2=Fullscreen
        public static int ResolutionIndex = 1; // 0=800x600, 1=1280x720, 2=1600x900, 3=1920x1080
        public static int MaxFPS = 60; // 0 = Unlimited

        // Gameplay
        public static float FOV = 75.0f;
        public static bool ViewBobbing = true;

        // Controls
        public static float Sensitivity = 1.0f;
        public static bool InvertMouseY = false;
        public static bool InvertMouseX = false;

        // Audio
        public static float MasterVolume = 1.0f;
        public static float MusicVolume = 0.5f;
        public static float SoundVolume = 1.0f;

        // UI
        public static int UIScaleIndex = 1; // 0=Small, 1=Medium, 2=Big

        // DEV MODE
        public static bool DevModeEnabled = false;
        public static bool NoClip = false;
        public static int TickRate = 20;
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
                        if (key == "CloudMode") int.TryParse(val, out CloudMode);
                        if (key == "WindowMode") int.TryParse(val, out WindowMode);
                        if (key == "ResolutionIndex") int.TryParse(val, out ResolutionIndex);
                        if (key == "MaxFPS") int.TryParse(val, out MaxFPS);
                        if (key == "FOV") float.TryParse(val, NumberStyles.Any, CultureInfo.InvariantCulture, out FOV);
                        if (key == "ViewBobbing") bool.TryParse(val, out ViewBobbing);
                        if (key == "Sensitivity") float.TryParse(val, NumberStyles.Any, CultureInfo.InvariantCulture, out Sensitivity);
                        if (key == "InvertMouseY") bool.TryParse(val, out InvertMouseY);
                        if (key == "InvertMouseX") bool.TryParse(val, out InvertMouseX);
                        if (key == "MasterVolume") float.TryParse(val, NumberStyles.Any, CultureInfo.InvariantCulture, out MasterVolume);
                        if (key == "MusicVolume") float.TryParse(val, NumberStyles.Any, CultureInfo.InvariantCulture, out MusicVolume);
                        if (key == "SoundVolume") float.TryParse(val, NumberStyles.Any, CultureInfo.InvariantCulture, out SoundVolume);
                        if (key == "UIScaleIndex") int.TryParse(val, out UIScaleIndex);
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
                    sw.WriteLine($"CloudMode={CloudMode}");
                    sw.WriteLine($"WindowMode={WindowMode}");
                    sw.WriteLine($"ResolutionIndex={ResolutionIndex}");
                    sw.WriteLine($"MaxFPS={MaxFPS}");
                    sw.WriteLine($"FOV={FOV.ToString(CultureInfo.InvariantCulture)}");
                    sw.WriteLine($"ViewBobbing={ViewBobbing}");
                    sw.WriteLine($"Sensitivity={Sensitivity.ToString(CultureInfo.InvariantCulture)}");
                    sw.WriteLine($"InvertMouseY={InvertMouseY}");
                    sw.WriteLine($"InvertMouseX={InvertMouseX}");
                    sw.WriteLine($"MasterVolume={MasterVolume.ToString(CultureInfo.InvariantCulture)}");
                    sw.WriteLine($"MusicVolume={MusicVolume.ToString(CultureInfo.InvariantCulture)}");
                    sw.WriteLine($"SoundVolume={SoundVolume.ToString(CultureInfo.InvariantCulture)}");
                    sw.WriteLine($"UIScaleIndex={UIScaleIndex}");
                    sw.WriteLine($"DevModeEnabled={DevModeEnabled}");
                }
            }
            catch { Console.WriteLine("Failed to save settings."); }
        }
    }
}