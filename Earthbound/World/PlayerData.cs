using OpenTK.Mathematics;
using System;
using System.Collections.Generic;

namespace Minecraft_Clone_Tutorial_Series_videoproj.World
{
    [Serializable]
    public class InventorySlot
    {
        public int Slot;        // 0-35
        public string ItemID;   // minecraft:dirt
        public int Count;       // 64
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
        public float RotYaw, RotPitch;

        // === Inventory ===
        public List<InventorySlot> Inventory = new List<InventorySlot>();

        public void SetFromCamera(Camera cam)
        {
            X = cam.position.X;
            Y = cam.position.Y;
            Z = cam.position.Z;
            // Вращение нужно вытащить из камеры, если оно публичное, 
            // но пока сохраним позицию
        }

        public void ApplyToCamera(Camera cam)
        {
            cam.position = new Vector3(X, Y, Z);
            // cam.rotation = ...
        }
    }
}