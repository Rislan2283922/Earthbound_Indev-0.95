import os
import math
from PIL import Image

INPUT_DIR = r"C:\Users\Rb\source\repos\Earthbound\Earthbound\assets"
ATLAS_PATH = "atlas_.png"
LIST_PATH = "list.txt"

def load_images():
    files = []

    for root, dirs, filenames in os.walk(INPUT_DIR):
        for f in filenames:
            if f.lower().endswith(".png"):
                files.append(os.path.join(root, f))

    images = []
    for f in files:
        try:
            img = Image.open(f).convert("RGBA")
            if img.width <= 32 and img.height <= 32:
                images.append((img, f))
        except:
            pass

    return images

def build_atlas(images):
    images.sort(key=lambda i: i[0].height, reverse=True)

    total_area = sum(img.width * img.height for img, _ in images)
    max_w = max(img.width for img, _ in images)

    target_width = max(max_w, int(math.sqrt(total_area) * 1.5))

    placements = []

    x = 0
    y = 0
    row_h = 0
    max_x = 0

    for img, path in images:
        if x + img.width > target_width:
            y += row_h
            x = 0
            row_h = 0

        placements.append((img, path, x, y))

        x += img.width
        row_h = max(row_h, img.height)
        max_x = max(max_x, x)

    total_h = y + row_h

    atlas = Image.new("RGBA", (max_x, total_h), (0, 0, 0, 0))

    for img, path, px, py in placements:
        atlas.paste(img, (px, py))

    atlas.save(ATLAS_PATH)

    return placements

def save_list(placements):
    with open(LIST_PATH, "w", encoding="utf-8") as f:
        for img, path, px, py in placements:
            gx = px // 32
            gy = py // 32

            line = f"({gx},{gy}) {path} {img.width}x{img.height}\n"
            f.write(line)

def main():
    print("Сканирование текстур...")
    images = load_images()

    if not images:
        print("Нет подходящих текстур.")
        return

    print(f"Найдено: {len(images)}")

    placements = build_atlas(images)
    save_list(placements)

    print("Готово!")
    print(f"Атлас: {ATLAS_PATH}")
    print(f"Список: {LIST_PATH}")

if __name__ == "__main__":
    main()