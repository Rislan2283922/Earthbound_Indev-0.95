using System;
using System.Collections.Generic;

namespace EarthBound.World
{
    [Serializable]
    public class ItemStack
    {
        public BlockType Type;
        public int Count;
        public int MaxDurability;
        public int CurrentDurability;
        public int Volume;

        public static int GetMaxStack(BlockType type)
        {
            if (type == BlockType.FLOUR) return 1000;

            // --- ФИКС НЕСТАКАЮЩИХСЯ ПРЕДМЕТОВ ---
            if (type == BlockType.WOOD_SWORD || type == BlockType.WOOD_PICKAXE || type == BlockType.WOOD_AXE || type == BlockType.WOOD_SHOVEL ||
                type == BlockType.COPPER_SWORD || type == BlockType.COPPER_PICKAXE || type == BlockType.COPPER_AXE || type == BlockType.COPPER_SHOVEL ||
                type == BlockType.IRON_SWORD || type == BlockType.IRON_PICKAXE || type == BlockType.IRON_AXE || type == BlockType.IRON_SHOVEL || type == BlockType.IRON_HOE ||
                type == BlockType.WOODEN_BUCKET || type == BlockType.WATER_WOODEN_BUCKET || type == BlockType.BURNING_WOODEN_BUCKET ||
                type == BlockType.METAL_BUCKET || type == BlockType.WATER_METAL_BUCKET || type == BlockType.LAVA_METAL_BUCKET ||
                type == BlockType.LEATHER_SACK || type == BlockType.LIGHTER || type == BlockType.LIGHTER_ON)
            {
                return 1;
            }

            return 64;
        }

        public ItemStack(BlockType type, int count)
        {
            Type = type;
            Count = count;

            if (type == BlockType.WOODEN_BUCKET || type == BlockType.WATER_WOODEN_BUCKET) { MaxDurability = 500; CurrentDurability = 500; }
            else if (type == BlockType.METAL_BUCKET || type == BlockType.WATER_METAL_BUCKET || type == BlockType.LAVA_METAL_BUCKET) { MaxDurability = 50000; CurrentDurability = 50000; }
            else { MaxDurability = 0; CurrentDurability = 0; }

            if (type == BlockType.WATER_WOODEN_BUCKET || type == BlockType.WATER_METAL_BUCKET || type == BlockType.LAVA_METAL_BUCKET) Volume = 1000;
            else if (type == BlockType.LEATHER_SACK) Volume = 0; // Мешок изначально пустой (0 грамм)
            else Volume = 0;
        }

        public ItemStack() { }
    }

    public class InventorySystem
    {
        public ItemStack[] Slots;
        public ItemStack[] CraftingGrid;
        public ItemStack CraftResult;

        public const int HOTBAR_SIZE = 9;
        public const int TOTAL_SIZE = 9 + (8 * 6); // 57

        public ItemStack DragStack;

        public InventorySystem()
        {
            Slots = new ItemStack[TOTAL_SIZE];
            CraftingGrid = new ItemStack[9]; // Max size 3x3
            CraftResult = null;
        }

        public bool AddItem(BlockType type, int count = 1)
        {
            // 1. Пытаемся добавить в существующие стаки
            for (int i = 0; i < TOTAL_SIZE; i++)
            {
                if (Slots[i] != null && Slots[i].Type == type && Slots[i].Count < ItemStack.GetMaxStack(type))
                {
                    int space = ItemStack.GetMaxStack(type) - Slots[i].Count;
                    int toAdd = Math.Min(space, count);
                    Slots[i].Count += toAdd;
                    count -= toAdd;
                    if (count <= 0) return true;
                }
            }
            // 2. Добавляем в пустые слоты
            for (int i = 0; i < TOTAL_SIZE; i++)
            {
                if (Slots[i] == null)
                {
                    Slots[i] = new ItemStack(type, count);
                    return true;
                }
            }
            return false;
        }

        public bool ConsumeItem(int slotIndex, int count = 1)
        {
            if (slotIndex < 0 || slotIndex >= TOTAL_SIZE || Slots[slotIndex] == null) return false;

            if (Slots[slotIndex].Count >= count)
            {
                Slots[slotIndex].Count -= count;
                if (Slots[slotIndex].Count <= 0) Slots[slotIndex] = null;
                return true;
            }
            return false;
        }

        public ItemStack GetStack(int index)
        {
            if (index < 0 || index >= TOTAL_SIZE) return null;
            return Slots[index];
        }

        public void SetStack(int index, ItemStack stack)
        {
            if (index >= 0 && index < TOTAL_SIZE) Slots[index] = stack;
        }

        public void ClearCrafting()
        {
            for (int i = 0; i < 9; i++) CraftingGrid[i] = null;
            CraftResult = null;
        }
    }
}