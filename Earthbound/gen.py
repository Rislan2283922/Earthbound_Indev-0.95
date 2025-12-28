import os
from PIL import Image, ImageDraw

# Пути
BASE_DIR = os.path.dirname(os.path.abspath(__file__))
MATERIALS_DIR = os.path.join(BASE_DIR, "assets", "items", "materials")

# Убедимся, что папка существует
if not os.path.exists(MATERIALS_DIR):
    os.makedirs(MATERIALS_DIR)
    print(f"Создана папка: {MATERIALS_DIR}")

def create_texture(name, color_map, shape_type):
    """
    Создает 16x16 текстуру.
    shape_type: 'ingot', 'gem', 'lump' (для угля/кремня)
    """
    img = Image.new("RGBA", (16, 16), (0, 0, 0, 0))
    draw = ImageDraw.Draw(img)

    # Базовые цвета
    base = color_map.get("base")
    shadow = color_map.get("shadow")
    light = color_map.get("light")
    outline = color_map.get("outline", (0,0,0,255))

    if shape_type == "ingot":
        # Рисуем форму слитка (кирпичик)
        # Контур
        draw.rectangle([3, 4, 12, 11], fill=outline)
        # Тело
        draw.rectangle([4, 5, 11, 10], fill=base)
        # Блик (сверху-слева)
        draw.rectangle([4, 5, 9, 6], fill=light)
        draw.point([4, 7], fill=light)
        # Тень (снизу-справа)
        draw.rectangle([6, 9, 11, 10], fill=shadow)
        draw.point([11, 8], fill=shadow)

    elif shape_type == "gem":
        # Рисуем алмаз
        # Контур
        draw.polygon([(8, 1), (13, 6), (8, 14), (3, 6)], fill=outline)
        # Тело
        draw.polygon([(8, 2), (12, 6), (8, 13), (4, 6)], fill=base)
        # Блик (центр-верх)
        draw.polygon([(8, 3), (10, 5), (6, 5)], fill=light)
        
    elif shape_type == "lump":
        # Рисуем кусок (уголь/кремень) - немного хаотичная форма
        draw.rectangle([4, 4, 11, 11], fill=outline) # Грубый контур
        draw.rectangle([5, 5, 10, 10], fill=base)    # Центр
        # Детали
        draw.point([6, 6], fill=light)
        draw.point([7, 5], fill=light)
        draw.point([9, 9], fill=shadow)
        draw.point([8, 10], fill=shadow)
        # Обрезаем углы для округлости
        img.putpixel((4, 4), (0,0,0,0))
        img.putpixel((11, 4), (0,0,0,0))
        img.putpixel((4, 11), (0,0,0,0))
        img.putpixel((11, 11), (0,0,0,0))

    elif shape_type == "flint":
        # Кремень (похож на lump, но более вытянутый или острый)
        draw.ellipse([4, 3, 11, 12], fill=outline)
        draw.ellipse([5, 4, 10, 11], fill=base)
        draw.point([7, 6], fill=light)
        draw.point([8, 9], fill=shadow)

    save_path = os.path.join(MATERIALS_DIR, name)
    img.save(save_path)
    print(f"✅ Сгенерировано: {name}")

# === НАСТРОЙКИ ЦВЕТОВ ===

# 1. Железный слиток
iron_colors = {
    "base": (220, 220, 220, 255),
    "light": (255, 255, 255, 255),
    "shadow": (160, 160, 160, 255),
    "outline": (100, 100, 100, 255)
}

# 2. Золотой слиток
gold_colors = {
    "base": (255, 215, 0, 255),     # Золотой
    "light": (255, 250, 150, 255),  # Светло-желтый
    "shadow": (184, 134, 11, 255),  # Темно-золотой
    "outline": (130, 90, 0, 255)
}

# 3. Алмаз
diamond_colors = {
    "base": (0, 255, 255, 255),     # Циан
    "light": (200, 255, 255, 255),  # Светлый циан
    "shadow": (0, 150, 150, 255),
    "outline": (0, 100, 100, 255)
}

# 4. Уголь
coal_colors = {
    "base": (40, 40, 40, 255),
    "light": (70, 70, 70, 255),
    "shadow": (20, 20, 20, 255),
    "outline": (10, 10, 10, 255)
}

# 5. Кремень
flint_colors = {
    "base": (80, 80, 80, 255),
    "light": (110, 110, 110, 255),
    "shadow": (50, 50, 50, 255),
    "outline": (30, 30, 30, 255)
}

# === ЗАПУСК ГЕНЕРАЦИИ ===
print("--- Начало генерации текстур ---")

create_texture("iron_ingot.png", iron_colors, "ingot")
create_texture("gold_ingot.png", gold_colors, "ingot")
create_texture("diamond.png",    diamond_colors, "gem")
create_texture("coal.png",       coal_colors,    "lump")
create_texture("flint.png",      flint_colors,   "flint")

print("--- Готово! Проверь assets/items/materials/ ---")