using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using OpenTK.Graphics.OpenGL4;
using System.Drawing;
using System.Drawing.Imaging;

namespace Minecraft_Clone_Tutorial_Series_videoproj.World
{
    // === СТРУКТУРА МЕТАДАННЫХ (Она должна быть тут) ===
    public struct WorldMetadata
    {
        public string Name;
        public string FolderName;
        public int Seed;
        public string LastPlayed;
        public string GameMode;
    }

    internal static class SaveManager
    {
        private static string SavesPath = "saves";

        // === ИНИЦИАЛИЗАЦИЯ ===
        public static void Init()
        {
            if (!Directory.Exists(SavesPath))
            {
                Directory.CreateDirectory(SavesPath);
            }
        }

        // === ПОЛУЧЕНИЕ СПИСКА МИРОВ ===
        public static List<WorldMetadata> GetWorlds()
        {
            List<WorldMetadata> worlds = new List<WorldMetadata>();
            if (!Directory.Exists(SavesPath)) return worlds;

            foreach (string dir in Directory.GetDirectories(SavesPath))
            {
                string levelDat = Path.Combine(dir, "level.dat");
                if (File.Exists(levelDat))
                {
                    try
                    {
                        string[] lines = File.ReadAllLines(levelDat);
                        if (lines.Length >= 4)
                        {
                            worlds.Add(new WorldMetadata
                            {
                                FolderName = new DirectoryInfo(dir).Name,
                                Name = lines[0],
                                Seed = int.Parse(lines[1]),
                                LastPlayed = lines[2],
                                GameMode = lines[3]
                            });
                        }
                    }
                    catch { }
                }
            }
            return worlds;
        }

        // === СОЗДАНИЕ МИРА ===
        public static void CreateWorld(string name, int seed)
        {
            string safeName = string.Join("_", name.Split(Path.GetInvalidFileNameChars()));
            if (string.IsNullOrEmpty(safeName)) safeName = "World_" + new Random().Next(1000);

            string worldPath = Path.Combine(SavesPath, safeName);
            int counter = 1;
            while (Directory.Exists(worldPath))
            {
                worldPath = Path.Combine(SavesPath, safeName + "_" + counter);
                counter++;
            }

            Directory.CreateDirectory(worldPath);
            Directory.CreateDirectory(Path.Combine(worldPath, "regions"));
            Directory.CreateDirectory(Path.Combine(worldPath, "playerdata"));

            SaveLevelData(worldPath, name, seed, "Creative");

            // Создаем заглушку иконки, чтобы не крашнулось при первой загрузке списка
            using (Bitmap bmp = new Bitmap(64, 64))
            {
                using (System.Drawing.Graphics g = System.Drawing.Graphics.FromImage(bmp)) { g.Clear(Color.Gray); }
                bmp.Save(Path.Combine(worldPath, "icon.png"), ImageFormat.Png);
            }
        }

        // === ОБНОВЛЕНИЕ ДАТЫ ВХОДА ===
        public static void UpdateWorldData(string folderName, string prettyName, int seed)
        {
            string path = Path.Combine(SavesPath, folderName);
            if (Directory.Exists(path))
            {
                SaveLevelData(path, prettyName, seed, "Creative");
            }
        }

        private static void SaveLevelData(string path, string name, int seed, string mode)
        {
            using (StreamWriter sw = new StreamWriter(Path.Combine(path, "level.dat")))
            {
                sw.WriteLine(name);
                sw.WriteLine(seed);
                sw.WriteLine(DateTime.Now.ToString("dd.MM.yyyy HH:mm"));
                sw.WriteLine(mode);
            }
        }

        // === УДАЛЕНИЕ МИРА ===
        public static void DeleteWorld(string folderName)
        {
            string path = Path.Combine(SavesPath, folderName);
            if (Directory.Exists(path))
            {
                Directory.Delete(path, true);
            }
        }

        // === СОХРАНЕНИЕ ИГРОКА (JSON) ===
        public static void SavePlayer(string worldFolder, string playerName, PlayerData data)
        {
            string path = Path.Combine(SavesPath, worldFolder, "playerdata");
            if (!Directory.Exists(path)) Directory.CreateDirectory(path);

            string uuid = GenerateUUID(playerName);
            string file = Path.Combine(path, uuid + ".dat");

            string json = JsonSerializer.Serialize(data, new JsonSerializerOptions { WriteIndented = true });
            File.WriteAllText(file, json);
        }

        private static string GenerateUUID(string input)
        {
            using (System.Security.Cryptography.MD5 md5 = System.Security.Cryptography.MD5.Create())
            {
                byte[] inputBytes = System.Text.Encoding.ASCII.GetBytes(input);
                byte[] hashBytes = md5.ComputeHash(inputBytes);
                return new Guid(hashBytes).ToString();
            }
        }

        // === СОХРАНЕНИЕ ИКОНКИ (СКРИНШОТ) ===
        public static void CaptureIcon(string worldFolder, int width, int height)
        {
            try
            {
                string path = Path.Combine(SavesPath, worldFolder, "icon.png");

                Bitmap bmp = new Bitmap(width, height);
                BitmapData data = bmp.LockBits(new Rectangle(0, 0, width, height), ImageLockMode.WriteOnly, System.Drawing.Imaging.PixelFormat.Format24bppRgb);

                GL.ReadPixels(0, 0, width, height, OpenTK.Graphics.OpenGL4.PixelFormat.Bgr, PixelType.UnsignedByte, data.Scan0);

                bmp.UnlockBits(data);
                bmp.RotateFlip(RotateFlipType.RotateNoneFlipY);

                // Ресайз до 64x64
                Bitmap icon = new Bitmap(bmp, new Size(64, 64));
                icon.Save(path, ImageFormat.Png);

                bmp.Dispose();
                icon.Dispose();
            }
            catch (Exception e)
            {
                Console.WriteLine($"[ERROR] Failed to capture icon: {e.Message}");
            }
        }
    }
}