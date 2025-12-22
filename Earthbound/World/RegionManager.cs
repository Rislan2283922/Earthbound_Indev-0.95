using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using OpenTK.Mathematics;

namespace Minecraft_Clone_Tutorial_Series_videoproj.World
{
    internal static class RegionManager
    {
        // === СОХРАНЕНИЕ ===
        public static void SaveChunks(string worldFolder, Dictionary<Vector2i, Chunk> activeChunks)
        {
            string regionPath = Path.Combine("saves", worldFolder, "regions");
            if (!Directory.Exists(regionPath)) Directory.CreateDirectory(regionPath);

            // 1. Группируем чанки по регионам
            var regionsToSave = new Dictionary<Vector2i, List<Chunk>>();

            foreach (var chunk in activeChunks.Values)
            {
                int rx = (int)Math.Floor((double)chunk.Coord.X / 32.0);
                int rz = (int)Math.Floor((double)chunk.Coord.Y / 32.0);
                Vector2i rCoord = new Vector2i(rx, rz);

                if (!regionsToSave.ContainsKey(rCoord)) regionsToSave[rCoord] = new List<Chunk>();
                regionsToSave[rCoord].Add(chunk);
            }

            // 2. Обрабатываем каждый регион
            foreach (var kvp in regionsToSave)
            {
                Vector2i rCoord = kvp.Key;
                List<Chunk> newChunks = kvp.Value;
                string filename = Path.Combine(regionPath, $"r.{rCoord.X}.{rCoord.Y}.bin");

                // Словарь всех данных региона: Координата -> Байты
                Dictionary<Vector2i, byte[]> allRegionData = new Dictionary<Vector2i, byte[]>();

                // А. СЧИТЫВАЕМ СТАРЫЕ ДАННЫЕ (если файл есть)
                if (File.Exists(filename))
                {
                    try
                    {
                        using (FileStream fs = new FileStream(filename, FileMode.Open))
                        using (BinaryReader reader = new BinaryReader(fs))
                        {
                            int count = reader.ReadInt32();
                            for (int i = 0; i < count; i++)
                            {
                                int cx = reader.ReadInt32();
                                int cz = reader.ReadInt32();
                                int len = reader.ReadInt32();
                                byte[] data = reader.ReadBytes(len);
                                allRegionData[new Vector2i(cx, cz)] = data;
                            }
                        }
                    }
                    catch (Exception e)
                    {
                        Console.WriteLine($"[SAVE ERROR] Reading region {filename} failed: {e.Message}");
                    }
                }

                // Б. ОБНОВЛЯЕМ ДАННЫМИ ИЗ ПАМЯТИ (Твои изменения)
                foreach (Chunk c in newChunks)
                {
                    // Serialize вернет массив байтов текущего состояния (сломанные блоки и т.д.)
                    allRegionData[c.Coord] = c.Serialize();
                }

                // В. ЗАПИСЫВАЕМ ВСЕ ОБРАТНО
                try
                {
                    // Пишем во временный файл, чтобы не повредить основной при сбое
                    string tempFile = filename + ".tmp";
                    using (FileStream fs = new FileStream(tempFile, FileMode.Create))
                    using (BinaryWriter writer = new BinaryWriter(fs))
                    {
                        writer.Write(allRegionData.Count);
                        foreach (var entry in allRegionData)
                        {
                            writer.Write(entry.Key.X);
                            writer.Write(entry.Key.Y);
                            writer.Write(entry.Value.Length);
                            writer.Write(entry.Value);
                        }
                    }

                    // Если запись прошла успешно, заменяем старый файл
                    if (File.Exists(filename)) File.Delete(filename);
                    File.Move(tempFile, filename);
                }
                catch (Exception e)
                {
                    Console.WriteLine($"[SAVE ERROR] Writing region {filename} failed: {e.Message}");
                }
            }
        }

        // === ЗАГРУЗКА ===
        public static void LoadRegion(string worldFolder, int rX, int rZ, Dictionary<Vector2i, Chunk> loadedChunks)
        {
            string path = Path.Combine("saves", worldFolder, "regions", $"r.{rX}.{rZ}.bin");
            if (!File.Exists(path)) return;

            try
            {
                using (FileStream fs = new FileStream(path, FileMode.Open))
                using (BinaryReader reader = new BinaryReader(fs))
                {
                    int count = reader.ReadInt32();
                    for (int i = 0; i < count; i++)
                    {
                        int cx = reader.ReadInt32();
                        int cz = reader.ReadInt32();
                        int len = reader.ReadInt32();
                        byte[] data = reader.ReadBytes(len);

                        Vector2i coord = new Vector2i(cx, cz);

                        if (!loadedChunks.ContainsKey(coord))
                        {
                            Chunk chunk = new Chunk(coord);
                            chunk.Deserialize(data);
                            loadedChunks[coord] = chunk;
                        }
                    }
                }
            }
            catch (Exception e)
            {
                Console.WriteLine($"[LOAD ERROR] Region {rX}.{rZ}: {e.Message}");
            }
        }
    }
}