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
        public float Health = 20.0f;
        public int Hunger = 20;
        public float XP = 0;
        public int Level = 0;

        public float X, Y, Z;
        public float RotX, RotY;

        public List<InventorySlot> Inventory = new List<InventorySlot>();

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