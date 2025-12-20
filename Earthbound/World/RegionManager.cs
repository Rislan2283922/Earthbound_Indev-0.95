using System;
using System.Collections.Generic;
using System.IO;
using OpenTK.Mathematics;

namespace Minecraft_Clone_Tutorial_Series_videoproj.World
{
    internal static class RegionManager
    {
        // Сохраняет все чанки мира
        public static void SaveChunks(string worldFolder, Dictionary<Vector2i, Chunk> chunks)
        {
            string regionPath = Path.Combine("saves", worldFolder, "regions");
            if (!Directory.Exists(regionPath)) Directory.CreateDirectory(regionPath);

            // Группируем чанки по регионам
            // Ключ: Координаты региона (Vector2i), Значение: Список чанков
            Dictionary<Vector2i, List<Chunk>> regions = new Dictionary<Vector2i, List<Chunk>>();

            foreach (var chunk in chunks.Values)
            {
                int rx = (int)Math.Floor((double)chunk.Coord.X / 32.0);
                int rz = (int)Math.Floor((double)chunk.Coord.Y / 32.0);
                Vector2i rCoord = new Vector2i(rx, rz);

                if (!regions.ContainsKey(rCoord)) regions[rCoord] = new List<Chunk>();
                regions[rCoord].Add(chunk);
            }

            // Записываем каждый регион в файл
            foreach (var kvp in regions)
            {
                SaveRegionFile(regionPath, kvp.Key, kvp.Value);
            }
        }

        private static void SaveRegionFile(string path, Vector2i rCoord, List<Chunk> chunks)
        {
            string filename = Path.Combine(path, $"r.{rCoord.X}.{rCoord.Y}.bin");

            // Простой формат региона для туториала:
            // [Количество чанков (int)]
            // [Чанк X (int), Чанк Z (int), Размер данных (int), Данные (byte[])...]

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

        // Загрузку реализуем позже, когда нужно будет, пока главное - сохранить
    }
}