import os
import random
from PIL import Image, ImageDraw

# Обновленный список текстур (пути из твоего list.txt)
TEXTURES_TO_REPLACE = {
    # Исправленные старые (с ЧБ травой)
    "dirt": r"C:\Users\Rb\source\repos\Earthbound\Earthbound\assets\blocks\nature\dirt.png",
    "grass_top": r"C:\Users\Rb\source\repos\Earthbound\Earthbound\assets\blocks\nature\grass_top.png",
    "grass_side": r"C:\Users\Rb\source\repos\Earthbound\Earthbound\assets\blocks\nature\grass_side.png",
    "stone": r"C:\Users\Rb\source\repos\Earthbound\Earthbound\assets\blocks\stone\stone.png",
    "cobblestone": r"C:\Users\Rb\source\repos\Earthbound\Earthbound\assets\blocks\stone\cobblestone.png",
    "sand": r"C:\Users\Rb\source\repos\Earthbound\Earthbound\assets\blocks\stone\sand.png",
    "log_side": r"C:\Users\Rb\source\repos\Earthbound\Earthbound\assets\blocks\wood\log_side.png",
    "planks": r"C:\Users\Rb\source\repos\Earthbound\Earthbound\assets\blocks\wood\planks.png",
    
    # НОВЫЕ 5 ТЕКСТУР
    "leaves": r"C:\Users\Rb\source\repos\Earthbound\Earthbound\assets\blocks\nature\leaves.png",
    "gravel": r"C:\Users\Rb\source\repos\Earthbound\Earthbound\assets\blocks\stone\gravel.png",
    "bricks": r"C:\Users\Rb\source\repos\Earthbound\Earthbound\assets\blocks\stone\bricks.png",
    "ore_coal": r"C:\Users\Rb\source\repos\Earthbound\Earthbound\assets\blocks\stone\ore_coal.png",
    "glass_old_style": r"C:\Users\Rb\source\repos\Earthbound\Earthbound\assets\blocks\utility\glass_old_style.png"
}

SIZE = 32

# Вспомогательные функции
def clamp(val):
    return max(0, min(255, int(val)))

def noisy_color(base_color, variance):
    r, g, b = base_color
    noise = random.randint(-variance, variance)
    return (clamp(r + noise), clamp(g + noise), clamp(b + noise))

def noisy_grayscale(base_intensity, variance):
    noise = random.randint(-variance, variance)
    v = clamp(base_intensity + noise)
    return (v, v, v) # Возвращает одинаковые R, G, B для идеального ЧБ

# --- ГЕНЕРАТОРЫ ---

def gen_dirt():
    img = Image.new('RGB', (SIZE, SIZE))
    pixels = img.load()
    base_color = (92, 64, 51)
    for x in range(SIZE):
        for y in range(SIZE):
            pixels[x, y] = noisy_color(base_color, 15)
    return img

def gen_grass_top():
    # ИСПРАВЛЕНО: Теперь полностью Черно-Белая (Grayscale) для окраски биомом
    img = Image.new('RGB', (SIZE, SIZE))
    pixels = img.load()
    base_intensity = 150 # Светло-серый
    for x in range(SIZE):
        for y in range(SIZE):
            if random.random() > 0.95:
                pixels[x, y] = (110, 110, 110) # Темные травинки
            else:
                pixels[x, y] = noisy_grayscale(base_intensity, 15)
    return img

def gen_grass_side():
    # ИСПРАВЛЕНО: Сверху ЧБ трава, снизу обычная коричневая земля
    img = Image.new('RGB', (SIZE, SIZE))
    pixels = img.load()
    dirt_color = (92, 64, 51)
    
    grass_depth = [random.randint(6, 14) for _ in range(SIZE)]
    
    for x in range(SIZE):
        for y in range(SIZE):
            if y < grass_depth[x]:
                # ЧБ ТРАВА
                pixels[x, y] = noisy_grayscale(150, 15)
            elif y == grass_depth[x]:
                # Темная граница травы (ЧБ тень)
                pixels[x, y] = (80, 80, 80)
            else:
                # КОРИЧНЕВАЯ ЗЕМЛЯ
                pixels[x, y] = noisy_color(dirt_color, 15)
    return img

def gen_leaves():
    # ИСПРАВЛЕНО: ЧБ листва с поддержкой прозрачности (RGBA)
    img = Image.new('RGBA', (SIZE, SIZE), (0, 0, 0, 0)) # Прозрачный фон
    draw = ImageDraw.Draw(img)
    
    # Рисуем "куски" листвы в оттенках серого
    for _ in range(250):
        x, y = random.randint(-2, SIZE), random.randint(-2, SIZE)
        r = random.randint(2, 5)
        v = clamp(120 + random.randint(-30, 40)) # Серый цвет
        draw.ellipse([x-r, y-r, x+r, y+r], fill=(v, v, v, 255))
        
    # Вырезаем "дырки" для прозрачности, чтобы ветки просвечивали
    for _ in range(80):
        x, y = random.randint(0, SIZE), random.randint(0, SIZE)
        r = random.randint(1, 3)
        draw.ellipse([x-r, y-r, x+r, y+r], fill=(0, 0, 0, 0))
    return img

def gen_stone():
    img = Image.new('RGB', (SIZE, SIZE))
    pixels = img.load()
    base_color = (110, 110, 112)
    for x in range(SIZE):
        for y in range(SIZE):
            color = noisy_color(base_color, 20)
            if random.random() > 0.98: color = (60, 60, 60)
            pixels[x, y] = color
    return img

def gen_cobblestone():
    img = gen_stone()
    draw = ImageDraw.Draw(img)
    for y in range(0, SIZE, 8):
        offset = random.randint(0, 4)
        for x in range(0, SIZE, 8):
            real_x = (x + offset) % SIZE
            draw.rectangle([real_x, y, real_x+7, y+7], outline=(50, 50, 50))
            draw.point((real_x+1, y+1), fill=(160, 160, 160))
    return img

def gen_sand():
    img = Image.new('RGB', (SIZE, SIZE))
    pixels = img.load()
    base_color = (194, 178, 128)
    for x in range(SIZE):
        for y in range(SIZE):
            wave = int(5 * (y % 4 == 0)) 
            c = noisy_color(base_color, 8)
            pixels[x, y] = (clamp(c[0]-wave), clamp(c[1]-wave), clamp(c[2]-wave))
    return img

def gen_log_side():
    img = Image.new('RGB', (SIZE, SIZE))
    pixels = img.load()
    base_color = (65, 50, 40)
    for x in range(SIZE):
        stripe_darkness = random.randint(-20, 20)
        for y in range(SIZE):
            c = noisy_color(base_color, 5)
            if random.random() > 0.97:
                pixels[x, y] = (30, 20, 15)
            else:
                pixels[x, y] = (clamp(c[0]+stripe_darkness), clamp(c[1]+stripe_darkness), clamp(c[2]+stripe_darkness))
    return img

def gen_planks():
    img = Image.new('RGB', (SIZE, SIZE))
    draw = ImageDraw.Draw(img)
    base_color = (133, 94, 66)
    for board in range(4):
        y_start = board * 8
        for x in range(SIZE):
            for y in range(y_start, y_start + 8):
                img.putpixel((x, y), noisy_color(base_color, 10))
        draw.line([(0, y_start), (SIZE, y_start)], fill=(60, 40, 20))
        draw.line([(0, y_start+7), (SIZE, y_start+7)], fill=(100, 70, 50))
    return img

def gen_gravel():
    # Гравий: очень шумный камень
    img = Image.new('RGB', (SIZE, SIZE))
    pixels = img.load()
    base_color = (130, 125, 125)
    for x in range(SIZE):
        for y in range(SIZE):
            pixels[x, y] = noisy_color(base_color, 35) # Высокий разброс шума
            # Имитация отдельных камешков
            if random.random() > 0.96:
                pixels[x, y] = (60, 60, 60)
            elif random.random() > 0.96:
                pixels[x, y] = (180, 180, 180)
    return img

def gen_bricks():
    # Реалистичные кирпичи
    img = Image.new('RGB', (SIZE, SIZE), (160, 160, 160)) # Цвет цемента/швов
    draw = ImageDraw.Draw(img)
    brick_color = (140, 60, 50)
    
    # Размер кирпича ~ 16x8 (со швом)
    for row in range(4):
        y = row * 8
        offset = 0 if row % 2 == 0 else -8
        for col in range(-1, 3):
            x = col * 16 + offset
            # Рисуем сам кирпич, оставляя 1px под шов снизу и справа
            for bx in range(x, x+15):
                for by in range(y, y+7):
                    if 0 <= bx < SIZE and 0 <= by < SIZE:
                        img.putpixel((bx, by), noisy_color(brick_color, 12))
            
            # Тень для объема кирпича (внутри кирпича)
            if 0 <= x < SIZE and 0 <= y+6 < SIZE:
                draw.line([(x, y+6), (x+14, y+6)], fill=(90, 30, 20)) # низ кирпича
            if 0 <= x+14 < SIZE and 0 <= y < SIZE:
                draw.line([(x+14, y), (x+14, y+6)], fill=(90, 30, 20)) # правый бок кирпича
    return img

def gen_ore_coal():
    # Угольная руда = камень + черные куски
    img = gen_stone()
    draw = ImageDraw.Draw(img)
    for _ in range(14): # 14 кусков угля на блок
        x, y = random.randint(0, SIZE-3), random.randint(0, SIZE-3)
        # Угольный кусок (2x2 или 3x3)
        w, h = random.randint(1, 3), random.randint(1, 3)
        draw.rectangle([x, y, x+w, y+h], fill=(25, 25, 25))
        # Блик на угле (чтобы блестел)
        draw.point((x, y), fill=(70, 70, 70))
    return img

def gen_glass_old_style():
    # Старое стекло с полупрозрачностью и грязной рамкой (RGBA)
    img = Image.new('RGBA', (SIZE, SIZE), (200, 220, 255, 60)) # Голубоватое, почти прозрачное
    draw = ImageDraw.Draw(img)
    
    # Грубая рамка (ржавое железо / старое дерево)
    draw.rectangle([0, 0, SIZE-1, SIZE-1], outline=(70, 70, 70, 255), width=2)
    # Внутренняя тень рамки
    draw.rectangle([2, 2, SIZE-3, SIZE-3], outline=(120, 120, 120, 150), width=1)
    
    # Блики и грязь на стекле по диагонали
    for i in range(5):
        offset = random.randint(-10, 10)
        draw.line([(0, SIZE + offset), (SIZE + offset, 0)], fill=(255, 255, 255, 120), width=1)
    
    # Пара грязных пятен
    for _ in range(30):
        x, y = random.randint(3, SIZE-4), random.randint(3, SIZE-4)
        img.putpixel((x, y), (150, 150, 150, 100))
        
    return img

GENERATORS = {
    "dirt": gen_dirt, "grass_top": gen_grass_top, "grass_side": gen_grass_side,
    "stone": gen_stone, "cobblestone": gen_cobblestone, "sand": gen_sand,
    "log_side": gen_log_side, "planks": gen_planks,
    "leaves": gen_leaves, "gravel": gen_gravel, "bricks": gen_bricks,
    "ore_coal": gen_ore_coal, "glass_old_style": gen_glass_old_style
}

def main():
    print("Начинаю создание текстур (Survivalcraft Style, 32x32)...")
    
    for name, path in TEXTURES_TO_REPLACE.items():
        if os.path.exists(path):
            try:
                os.remove(path)
            except Exception as e:
                print(f"[ОШИБКА] Не удалось удалить {path}: {e}")
                continue
        else:
            os.makedirs(os.path.dirname(path), exist_ok=True)

        print(f"[ГЕНЕРАЦИЯ] Рисую {name}...")
        new_img = GENERATORS[name]()
        
        try:
            new_img.save(path, "PNG")
            print(f"[ГОТОВО] Сохранено: {path}")
        except Exception as e:
            print(f"[ОШИБКА] Не удалось сохранить {path}: {e}")

    print("\nУспешно! Теперь верх травы и листва — ЧБ, игра сможет их красить в цвет биома!")

if __name__ == "__main__":
    main()