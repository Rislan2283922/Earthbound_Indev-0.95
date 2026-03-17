using System.Collections.Generic;
using EarthBound.World.Blocks;

namespace EarthBound.World
{
    public class CraftingRecipe
    {
        public int Width;
        public int Height;
        public BlockType[] Pattern; // 1D array representing grid
        public ItemStack Result;

        public CraftingRecipe(int w, int h, BlockType[] pattern, ItemStack result)
        {
            Width = w;
            Height = h;
            Pattern = pattern;
            Result = result;
        }
    }

    public static class CraftingSystem
    {
        private static List<CraftingRecipe> recipes = new List<CraftingRecipe>();

        static CraftingSystem()
        {
            // --- БАЗОВЫЕ РЕЦЕПТЫ ---

            // Log -> 4 Planks
            recipes.Add(new CraftingRecipe(1, 1, new BlockType[] { BlockType.LOG }, new ItemStack(BlockType.PLANKS, 4)));

            // 2 Planks -> 4 Sticks
            recipes.Add(new CraftingRecipe(1, 2, new BlockType[] { BlockType.PLANKS, BlockType.PLANKS }, new ItemStack(BlockType.STICK, 4)));

            // 4 Planks -> Workbench
            recipes.Add(new CraftingRecipe(2, 2, new BlockType[] {
                BlockType.PLANKS, BlockType.PLANKS,
                BlockType.PLANKS, BlockType.PLANKS
            }, new ItemStack(BlockType.WORKBENCH, 1)));

            // --- НОВЫЕ КРАФТЫ (Креативные и Классические) ---

            // ЗАЖИГАЛКА: Кремень (слева) + Железный слиток (справа)
            recipes.Add(new CraftingRecipe(2, 1, new BlockType[] {
                BlockType.FLINT, BlockType.IRON_INGOT
            }, new ItemStack(BlockType.LIGHTER, 1)));

            // ФАКЕЛ: Уголь над Палкой (4 шт)
            recipes.Add(new CraftingRecipe(1, 2, new BlockType[] {
                BlockType.COAL,
                BlockType.STICK
            }, new ItemStack(BlockType.TORCH, 4)));

            // TNT: Песок + Порох (За неимением пороха используем Уголь) - Шахматный порядок
            // C S C
            // S C S
            // C S C
            recipes.Add(new CraftingRecipe(3, 3, new BlockType[] {
                BlockType.COAL, BlockType.SAND, BlockType.COAL,
                BlockType.SAND, BlockType.COAL, BlockType.SAND,
                BlockType.COAL, BlockType.SAND, BlockType.COAL
            }, new ItemStack(BlockType.TNT, 1)));

            // Печка: 8 булыжников по кругу
            recipes.Add(new CraftingRecipe(3, 3, new BlockType[] {
                BlockType.COBBLESTONE, BlockType.COBBLESTONE, BlockType.COBBLESTONE,
                BlockType.COBBLESTONE, BlockType.AIR,         BlockType.COBBLESTONE,
                BlockType.COBBLESTONE, BlockType.COBBLESTONE, BlockType.COBBLESTONE
            }, new ItemStack(BlockType.FURNACE, 1)));

            // Кирпичи: 4 Камня (Камень -> Кирпич, типа обтесали)
            recipes.Add(new CraftingRecipe(2, 2, new BlockType[] {
                BlockType.STONE, BlockType.STONE,
                BlockType.STONE, BlockType.STONE
            }, new ItemStack(BlockType.BRICKS, 4)));

            // Книжная полка: Доски сверху/снизу, Книги (За неимением книг - Бумага/Дерево? Пусть будет Доски + Листва типа бумага)
            recipes.Add(new CraftingRecipe(3, 3, new BlockType[] {
                BlockType.PLANKS, BlockType.PLANKS, BlockType.PLANKS,
                BlockType.LEAVES, BlockType.LEAVES, BlockType.LEAVES,
                BlockType.PLANKS, BlockType.PLANKS, BlockType.PLANKS
            }, new ItemStack(BlockType.BOOKSHELF, 1)));

            // Ступеньки (Каменные): Классическая лесенка
            recipes.Add(new CraftingRecipe(3, 3, new BlockType[] {
                BlockType.COBBLESTONE, BlockType.AIR,         BlockType.AIR,
                BlockType.COBBLESTONE, BlockType.COBBLESTONE, BlockType.AIR,
                BlockType.COBBLESTONE, BlockType.COBBLESTONE, BlockType.COBBLESTONE
            }, new ItemStack(BlockType.STONE_STAIRS, 4)));

            // Ступеньки (Деревянные)
            recipes.Add(new CraftingRecipe(3, 3, new BlockType[] {
                BlockType.PLANKS, BlockType.AIR,    BlockType.AIR,
                BlockType.PLANKS, BlockType.PLANKS, BlockType.AIR,
                BlockType.PLANKS, BlockType.PLANKS, BlockType.PLANKS
            }, new ItemStack(BlockType.PLANKS_STAIRS, 4)));

            // --- ИНСТРУМЕНТЫ (Пример меча и кирки, остальные по аналогии) ---

            // Деревянная кирка
            recipes.Add(new CraftingRecipe(3, 3, new BlockType[] {
                BlockType.PLANKS, BlockType.PLANKS, BlockType.PLANKS,
                BlockType.AIR,    BlockType.STICK,  BlockType.AIR,
                BlockType.AIR,    BlockType.STICK,  BlockType.AIR
            }, new ItemStack(BlockType.WOOD_PICKAXE, 1)));

            // Деревянный меч
            recipes.Add(new CraftingRecipe(1, 3, new BlockType[] {
                BlockType.PLANKS,
                BlockType.PLANKS,
                BlockType.STICK
            }, new ItemStack(BlockType.WOOD_SWORD, 1)));

            // Дополнительные крафты (обратная конвертация слитков в блоки - пока нет блоков золота/железа, так что пропустим)

            // Елка (Прикол): Листва + Бревно
            recipes.Add(new CraftingRecipe(1, 2, new BlockType[] {
                BlockType.LEAVES,
                BlockType.LOG
            }, new ItemStack(BlockType.CHRISTMAS_TREE, 1)));

            // 1 Wheat Ear -> 30 Wheat Seeds
            recipes.Add(new CraftingRecipe(1, 1, new BlockType[] { BlockType.WHEAT_EAR }, new ItemStack(BlockType.WHEAT_SEED, 30)));
        }
        public static ItemStack CheckRecipe(ItemStack[] grid, int gridWidth)
        {
            // Grid size is either 2 (for 2x2) or 3 (for 3x3)
            int gridSize = gridWidth * gridWidth; // 4 or 9

            foreach (var recipe in recipes)
            {
                if (recipe.Width > gridWidth || recipe.Height > gridWidth) continue;

                // Try to match pattern at every possible position in the grid
                for (int x = 0; x <= gridWidth - recipe.Width; x++)
                {
                    for (int y = 0; y <= gridWidth - recipe.Height; y++)
                    {
                        if (CheckMatch(grid, gridWidth, x, y, recipe))
                        {
                            // Create a copy of the result
                            return new ItemStack(recipe.Result.Type, recipe.Result.Count);
                        }
                    }
                }
            }
            return null;
        }

        private static bool CheckMatch(ItemStack[] grid, int gridW, int startX, int startY, CraftingRecipe recipe)
        {
            // 1. Проверяем паттерн рецепта
            for (int rx = 0; rx < recipe.Width; rx++)
            {
                for (int ry = 0; ry < recipe.Height; ry++)
                {
                    int gx = startX + rx;
                    int gy = startY + ry;
                    int index = gy * gridW + gx;

                    ItemStack slot = grid[index];
                    BlockType required = recipe.Pattern[ry * recipe.Width + rx];

                    if (required != BlockType.AIR)
                    {
                        if (slot == null || slot.Type != required) return false;
                    }
                }
            }

            // 2. Проверяем, что остальные слоты пусты (или соответствуют пустоте в рецепте)
            for (int i = 0; i < grid.Length; i++)
            {
                // !!! ВОТ ТУТ БЫЛА ОШИБКА, ДОБАВЛЯЕМ ОПРЕДЕЛЕНИЕ !!!
                ItemStack slot = grid[i];

                int x = i % gridW;
                int y = i / gridW;

                bool isInsideRecipe = (x >= startX && x < startX + recipe.Width &&
                                       y >= startY && y < startY + recipe.Height);

                if (isInsideRecipe)
                {
                    // Проверяем "дырки" внутри рецепта (если рецепт требует AIR, там должно быть пусто)
                    int rx = x - startX;
                    int ry = y - startY;
                    BlockType recipeBlock = recipe.Pattern[ry * recipe.Width + rx];

                    // Если в рецепте пустота, то и в слоте должно быть null
                    if (recipeBlock == BlockType.AIR && slot != null) return false;
                }
                else
                {
                    // Если слот вне зоны рецепта, он должен быть пуст
                    if (slot != null) return false;
                }
            }

            return true;
        }
    }
}