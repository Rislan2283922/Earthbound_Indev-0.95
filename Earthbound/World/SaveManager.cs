using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json; // Для сохранения игрока в JSON (удобно)
using OpenTK.Graphics.OpenGL4;
using System.Drawing;
using System.Drawing.Imaging;

namespace Minecraft_Clone_Tutorial_Series_videoproj.World
{
    // ... (WorldMetadata struct остается) ...

    internal static class SaveManager
    {
        private static string SavesPath = "saves";

        // ... (Init, GetWorlds, CreateWorld, UpdateWorldData, DeleteWorld оставляем) ...

        // === СОХРАНЕНИЕ ИГРОКА ===
        public static void SavePlayer(string worldFolder, string playerName, PlayerData data)
        {
            string path = Path.Combine(SavesPath, worldFolder, "playerdata");
            if (!Directory.Exists(path)) Directory.CreateDirectory(path);

            // Генерируем UUID из ника (для пиратки)
            string uuid = GenerateUUID(playerName);
            string file = Path.Combine(path, uuid + ".dat"); // Можно юзать .json для читаемости

            string json = JsonSerializer.Serialize(data, new JsonSerializerOptions { WriteIndented = true });
            File.WriteAllText(file, json);
        }

        private static string GenerateUUID(string input)
        {
            // Простой хэш для генерации фейкового UUID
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
            string path = Path.Combine(SavesPath, worldFolder, "icon.png");

            // Читаем пиксели с экрана
            Bitmap bmp = new Bitmap(width, height);
            BitmapData data = bmp.LockBits(new Rectangle(0, 0, width, height), ImageLockMode.WriteOnly, System.Drawing.Imaging.PixelFormat.Format24bppRgb);

            GL.ReadPixels(0, 0, width, height, OpenTK.Graphics.OpenGL4.PixelFormat.Bgr, PixelType.UnsignedByte, data.Scan0);

            bmp.UnlockBits(data);
            bmp.RotateFlip(RotateFlipType.RotateNoneFlipY); // OpenGL перевернут

            // Ужимаем до 64x64
            Bitmap icon = new Bitmap(bmp, new Size(64, 64));
            icon.Save(path, ImageFormat.Png);

            bmp.Dispose();
            icon.Dispose();
        }
    }
}