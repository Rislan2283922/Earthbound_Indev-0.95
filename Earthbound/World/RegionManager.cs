using System;
using System.Collections.Generic;
using System.IO;
using OpenTK.Mathematics;

namespace Minecraft_Clone_Tutorial_Series_videoproj.World
{
    internal static class RegionManager
    {
        // === СОХРАНЕНИЕ ===
        public static void SaveChunks(string worldFolder, Dictionary<Vector2i, Chunk> chunks)
        {
            string regionPath = Path.Combine("saves", worldFolder, "regions");
            if (!Directory.Exists(regionPath)) Directory.CreateDirectory(regionPath);

            // 1. Группируем чанки по файлам регионов (32x32)
            Dictionary<Vector2i, List<Chunk>> regions = new Dictionary<Vector2i, List<Chunk>>();

            foreach (var chunk in chunks.Values)
            {
                // Вычисляем координаты региона: floor(chunk / 32)
                int rx = (int)Math.Floor((double)chunk.Coord.X / 32.0);
                int rz = (int)Math.Floor((double)chunk.Coord.Y / 32.0);
                Vector2i rCoord = new Vector2i(rx, rz);

                if (!regions.ContainsKey(rCoord)) regions[rCoord] = new List<Chunk>();
                regions[rCoord].Add(chunk);
            }

            // 2. Пишем файлы
            foreach (var kvp in regions)
            {
                SaveRegionFile(regionPath, kvp.Key, kvp.Value);
            }
        }

        private static void SaveRegionFile(string path, Vector2i rCoord, List<Chunk> chunks)
        {
            string filename = Path.Combine(path, $"r.{rCoord.X}.{rCoord.Y}.bin");

            // Формат файла:
            // [Int32: Количество чанков]
            // Для каждого чанка:
            //   [Int32: ChunkX], [Int32: ChunkZ]
            //   [Int32: Длина данных в байтах]
            //   [Byte[]: Сырые данные]

            using (FileStream fs = new FileStream(filename, FileMode.Create))
            using (BinaryWriter writer = new BinaryWriter(fs))
            {
                writer.Write(chunks.Count);
                foreach (Chunk c in chunks)
                {
                    byte[] data = c.Serialize();
                    writer.Write(c.Coord.X);
                    writer.Write(c.Coord.Y);
                    writer.Write(data.Length);
                    writer.Write(data);
                }
            }
        }

        // === ЗАГРУЗКА (Базовая реализация) ===
        // Вызывай этот метод при загрузке мира, если хочешь грузить сохраненные чанки
        public static void LoadRegion(string worldFolder, int rX, int rZ, Dictionary<Vector2i, Chunk> loadedChunks)
        {
            string path = Path.Combine("saves", worldFolder, "regions", $"r.{rX}.{rZ}.bin");
            if (!File.Exists(path)) return;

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

                    // Создаем и наполняем чанк
                    Chunk chunk = new Chunk(coord);
                    chunk.Deserialize(data);

                    if (!loadedChunks.ContainsKey(coord))
                    {
                        loadedChunks[coord] = chunk;
                    }
                }
            }
        }
    }
}