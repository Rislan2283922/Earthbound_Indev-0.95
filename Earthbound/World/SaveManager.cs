using System;
using System.Collections.Generic;
using System.IO;
using OpenTK.Mathematics;

namespace Minecraft_Clone_Tutorial_Series_videoproj.World
{
    // Структура данных о мире для списка в меню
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

        // Инициализация папки сохранений
        public static void Init()
        {
            if (!Directory.Exists(SavesPath))
            {
                Directory.CreateDirectory(SavesPath);
            }
        }

        // Получить список всех миров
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
                        // Ожидаемый формат: Name, Seed, LastPlayed, GameMode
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
                    catch { /* Игнорируем битые файлы */ }
                }
            }
            return worlds;
        }

        // Создание структуры нового мира
        public static void CreateWorld(string name, int seed)
        {
            // Убираем пробелы и запрещенные символы для имени папки
            string safeName = string.Join("_", name.Split(Path.GetInvalidFileNameChars()));
            if (string.IsNullOrEmpty(safeName)) safeName = "World_" + new Random().Next(1000);

            string worldPath = Path.Combine(SavesPath, safeName);

            // Если папка существует, добавляем цифру
            int counter = 1;
            while (Directory.Exists(worldPath))
            {
                worldPath = Path.Combine(SavesPath, safeName + "_" + counter);
                counter++;
            }

            Directory.CreateDirectory(worldPath);
            Directory.CreateDirectory(Path.Combine(worldPath, "regions"));
            Directory.CreateDirectory(Path.Combine(worldPath, "playerdata"));

            // Создаем level.dat
            SaveLevelData(worldPath, name, seed, "Creative");

            // Создаем иконку (пока пустой файл, как заглушка)
            File.WriteAllText(Path.Combine(worldPath, "icon.ico"), "ICON_PLACEHOLDER");

            // Создаем заглушку данных игрока
            string uuid = "a39395c9-3089-3ab9-722a-459624e77601"; // Фейковый UUID
            File.WriteAllText(Path.Combine(worldPath, "playerdata", $"{uuid}.dat"), $"Player: {Environment.UserName}");
        }

        // Обновление level.dat (например, при выходе)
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
                sw.WriteLine(DateTime.Now.ToString("dd.MM.yyyy : HH:mm"));
                sw.WriteLine(mode);
            }
        }

        // Удаление мира
        public static void DeleteWorld(string folderName)
        {
            string path = Path.Combine(SavesPath, folderName);
            if (Directory.Exists(path))
            {
                Directory.Delete(path, true);
            }
        }
    }
}