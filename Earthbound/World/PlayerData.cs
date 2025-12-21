using OpenTK.Mathematics;
using System;
using System.Collections.Generic;

namespace Minecraft_Clone_Tutorial_Series_videoproj.World
{
    [Serializable]
    public class InventorySlot
    {
        public int Slot { get; set; }
        public string ItemID { get; set; }
        public int Count { get; set; }
    }

    [Serializable]
    public class PlayerData
    {
        // ВАЖНО: Добавлены { get; set; }, иначе JSON не сохранит данные!
        public float Health { get; set; } = 20.0f;
        public int Hunger { get; set; } = 20;
        public float XP { get; set; } = 0;
        public int Level { get; set; } = 0;

        public float X { get; set; }
        public float Y { get; set; }
        public float Z { get; set; }
        public float RotX { get; set; }
        public float RotY { get; set; }

        public List<InventorySlot> Inventory { get; set; } = new List<InventorySlot>();

        public void SetFromGame(Camera cam, InventorySystem inv)
        {
            X = cam.position.X;
            Y = cam.position.Y;
            Z = cam.position.Z;
            RotX = cam.rawRotation.X;
            RotY = cam.rawRotation.Y;

            Inventory.Clear();
            for (int i = 0; i < InventorySystem.TOTAL_SIZE; i++)
            {
                var s = inv.Slots[i];
                if (s != null)
                {
                    Inventory.Add(new InventorySlot { Slot = i, ItemID = s.Type.ToString(), Count = s.Count });
                }
            }
        }

        public void ApplyToGame(Camera cam, InventorySystem inv)
        {
            cam.position = new Vector3(X, Y, Z);
            cam.rawRotation = new Vector3(RotX, RotY, 0);
            cam.smoothRotation = cam.rawRotation;

            inv.Slots = new ItemStack[InventorySystem.TOTAL_SIZE];
            if (Inventory != null)
            {
                foreach (var slot in Inventory)
                {
                    if (slot.Slot >= 0 && slot.Slot < InventorySystem.TOTAL_SIZE)
                    {
                        if (Enum.TryParse(slot.ItemID, out BlockType type))
                        {
                            inv.Slots[slot.Slot] = new ItemStack(type, slot.Count);
                        }
                    }
                }
            }
        }
    }
}