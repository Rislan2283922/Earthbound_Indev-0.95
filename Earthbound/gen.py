from PIL import Image
import os

# Путь к файлу
BASE_DIR = os.path.dirname(os.path.abspath(__file__))
IMG_PATH = os.path.join(
    BASE_DIR,
    "assets", "blocks", "nature", "dead_bush.png"
)

img = Image.open(IMG_PATH).convert("RGBA")
pixels = img.load()

width, height = img.size

# Цвет верхнего левого пикселя
target_color = pixels[0, 0]

for y in range(height):
    for x in range(width):
        if pixels[x, y] == target_color:
            pixels[x, y] = (0, 0, 0, 0)

img.save(IMG_PATH)
