from PIL import Image
import random
import math

# Разрешение текстур (судя по твоему атласу, блоки 16x16)
SIZE = 16

def create_spruce_log_side():
    img = Image.new('RGBA', (SIZE, SIZE))
    pixels = img.load()
    
    # Палитра коры ели (темно-коричневые цвета)
    base_color = (61, 40, 23, 255)
    dark_color = (43, 25, 14, 255)
    highlight = (82, 54, 33, 255)
    
    random.seed(42) # Фиксируем сид для одинакового результата при перезапуске
    
    for x in range(SIZE):
        for y in range(SIZE):
            # Создаем вертикальные полосы (кору)
            if x % 3 == 0 or x % 5 == 0:
                color = dark_color
            elif x % 4 == 0:
                color = highlight
            else:
                color = base_color
                
            # Добавляем немного шума для текстурности
            noise = random.randint(-1, 1)
            if noise == 1 and color != highlight:
                color = highlight
            elif noise == -1 and color != dark_color:
                color = dark_color
                
            pixels[x, y] = color
            
    img.save('spruce_log_side.png')
    print("Создано: spruce_log_side.png")

def create_spruce_log_top():
    img = Image.new('RGBA', (SIZE, SIZE))
    pixels = img.load()
    
    # Палитра
    bark_color = (43, 25, 14, 255)       # Кора сбоку
    wood_base = (145, 110, 70, 255)      # Срез светлый
    wood_ring = (120, 85, 50, 255)       # Годовые кольца
    
    center = SIZE / 2 - 0.5
    
    for x in range(SIZE):
        for y in range(SIZE):
            # Считаем дистанцию от центра для круговых колец
            dist = math.sqrt((x - center)**2 + (y - center)**2)
            
            # Если это самый край - рисуем кору
            if x == 0 or x == SIZE-1 or y == 0 or y == SIZE-1 or dist > 7:
                pixels[x, y] = bark_color
            # Рисуем годовые кольца (чередование по дистанции)
            elif int(dist) % 2 == 0:
                pixels[x, y] = wood_ring
            # Сердцевина
            else:
                pixels[x, y] = wood_base
                
    img.save('spruce_log_top.png')
    print("Создано: spruce_log_top.png")

def create_spruce_leaves():
    img = Image.new('RGBA', (SIZE, SIZE))
    pixels = img.load()
    
    # Палитра хвои (темно-сине-зеленая)
    darkest = (22, 36, 25, 255)
    base_green = (38, 61, 45, 255)
    light_green = (53, 84, 61, 255)
    transparent = (0, 0, 0, 0)
    
    random.seed(99) # Сид для красивого распределения иголок
    
    for x in range(SIZE):
        for y in range(SIZE):
            rand_val = random.random()
            
            # 10% пикселей делаем прозрачными, чтобы листва была "дырявой"
            if rand_val < 0.10:
                pixels[x, y] = transparent
            # 25% темные участки (глубина хвои)
            elif rand_val < 0.35:
                pixels[x, y] = darkest
            # 25% светлые иголочки
            elif rand_val < 0.60:
                pixels[x, y] = light_green
            # Остальное - базовый темно-зеленый
            else:
                pixels[x, y] = base_green
                
    img.save('spruce_leaves.png')
    print("Создано: spruce_leaves.png")

if __name__ == '__main__':
    print("Генерация текстур...")
    create_spruce_log_side()
    create_spruce_log_top()
    create_spruce_leaves()
    print("Готово! Все текстуры лежат рядом со скриптом.")