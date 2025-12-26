import os
from PIL import Image, ImageDraw

# --- НАСТРОЙКИ ---
OUTPUT_DIR = r'C:\Users\Rb\source\repos\Earthbound\Earthbound\assets\blocks\nature'
FILENAME = 'ice.png'
SIZE = 16  # Размер блока 16x16

def create_procedural_ice():
    # 1. Создаем пустое изображение (RGBA)
    img = Image.new('RGBA', (SIZE, SIZE), (0, 0, 0, 0))
    draw = ImageDraw.Draw(img)

    # --- РИСУЕМ ТЕКСТУРУ ---
    
    # Цвета (R, G, B, Alpha)
    # Alpha: 0 - прозрачный, 255 - сплошной
    
    # Основной фон (Ледяной голубой, полупрозрачный)
    base_color = (180, 220, 255, 128) 
    
    # Цвет рамки (Чуть темнее и плотнее)
    border_color = (120, 180, 230, 180)
    
    # Цвет бликов (Почти белый, более заметный)
    highlight_color = (240, 250, 255, 200)

    # 1. Заливаем фон
    draw.rectangle([0, 0, SIZE-1, SIZE-1], fill=base_color)

    # 2. Рисуем рамку (по желанию, чтобы блок читался)
    draw.rectangle([0, 0, SIZE-1, SIZE-1], outline=border_color)

    # 3. Рисуем диагональные полоски (стиль льда)
    # Полоска 1 (короткая в углу)
    draw.point((3, 11), fill=highlight_color)
    draw.point((4, 12), fill=highlight_color)
    
    # Полоска 2 (длинная по центру)
    draw.line([(4, 4), (11, 11)], fill=highlight_color, width=1)
    # Добавим "жирности" блику местами
    draw.point((5, 4), fill=highlight_color)
    draw.point((10, 10), fill=highlight_color)

    # Полоска 3 (верхний угол)
    draw.line([(10, 3), (12, 5)], fill=highlight_color, width=1)

    # --- СОХРАНЕНИЕ ---
    if not os.path.exists(OUTPUT_DIR):
        try:
            os.makedirs(OUTPUT_DIR)
            print(f"Папка создана: {OUTPUT_DIR}")
        except OSError as e:
            print(f"Ошибка создания папки: {e}")
            return

    full_path = os.path.join(OUTPUT_DIR, FILENAME)
    img.save(full_path, "PNG")
    
    print(f"Готово. Текстура льда создана: {full_path}")
    print("Стиль: 16x16, полупрозрачный, с диагональными бликами.")

if __name__ == "__main__":
    create_procedural_ice()