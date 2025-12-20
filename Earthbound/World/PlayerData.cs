using OpenTK.Mathematics;
using System;
using System.Collections.Generic;

namespace Minecraft_Clone_Tutorial_Series_videoproj.World
{
    [Serializable]
    public class InventorySlot
    {
        public int Slot;
        public string ItemID;
        public int Count;
    }

    [Serializable]
    public class PlayerData
    {
        // === Stats ===
        public float Health = 20.0f;
        public int Hunger = 20;
        public float XP = 0;
        public int Level = 0;

        // === Position ===
        public float X, Y, Z;

        // === Rotation ===
        public float RotX, RotY; // Pitch, Yaw

        // === Inventory ===
        public List<InventorySlot> Inventory = new List<InventorySlot>();

        // Теперь Camera public, ошибки не будет
        public void SetFromCamera(Camera cam)
        {
            X = cam.position.X;
            Y = cam.position.Y;
            Z = cam.position.Z;
            RotX = cam.rawRotation.X;
            RotY = cam.rawRotation.Y;
        }

        public void ApplyToCamera(Camera cam)
        {
            cam.position = new Vector3(X, Y, Z);
            cam.rawRotation = new Vector3(RotX, RotY, 0);
            cam.smoothRotation = cam.rawRotation; // Сброс интерполяции
        }
    }
}