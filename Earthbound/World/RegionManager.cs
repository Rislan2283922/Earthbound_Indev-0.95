using System;
using System.Collections.Generic;
using System.IO;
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

            // 1. Группируем ТЕКУЩИЕ чанки по регионам
            Dictionary<Vector2i, List<Chunk>> regionsToSave = new Dictionary<Vector2i, List<Chunk>>();

            foreach (var chunk in activeChunks.Values)
            {
                int rx = (int)Math.Floor((double)chunk.Coord.X / 32.0);
                int rz = (int)Math.Floor((double)chunk.Coord.Y / 32.0);
                Vector2i rCoord = new Vector2i(rx, rz);

                if (!regionsToSave.ContainsKey(rCoord)) regionsToSave[rCoord] = new List<Chunk>();
                regionsToSave[rCoord].Add(chunk);
            }

            // 2. Для каждого региона...
            foreach (var kvp in regionsToSave)
            {
                Vector2i rCoord = kvp.Key;
                List<Chunk> newChunks = kvp.Value;
                string filename = Path.Combine(regionPath, $"r.{rCoord.X}.{rCoord.Y}.bin");

                // Словарь для слияния: Ключ = Координаты чанка, Значение = Байты данных
                Dictionary<Vector2i, byte[]> mergedData = new Dictionary<Vector2i, byte[]>();

                // А. Сначала читаем то, что УЖЕ было в файле (чтобы не стереть старое)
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
                                mergedData[new Vector2i(cx, cz)] = data;
                            }
                        }
                    }
                    catch (Exception e)
                    {
                        Console.WriteLine($"[ERROR] Corrupt region file {filename}: {e.Message}");
                    }
                }

                // Б. Перезаписываем/Добавляем НОВЫЕ данные из памяти (они важнее)
                foreach (Chunk c in newChunks)
                {
                    mergedData[c.Coord] = c.Serialize();
                }

                // В. Записываем итоговый файл
                using (FileStream fs = new FileStream(filename, FileMode.Create))
                using (BinaryWriter writer = new BinaryWriter(fs))
                {
                    writer.Write(mergedData.Count);
                    foreach (var chunkEntry in mergedData)
                    {
                        writer.Write(chunkEntry.Key.X);
                        writer.Write(chunkEntry.Key.Y);
                        writer.Write(chunkEntry.Value.Length);
                        writer.Write(chunkEntry.Value);
                    }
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

                        // Если чанк еще не загружен в игру - создаем его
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
                Console.WriteLine($"[ERROR] Failed to load region {rX}.{rZ}: {e.Message}");
            }
        }
    }
}