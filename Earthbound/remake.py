import os
import math
import pygame
from PIL import Image

INPUT_DIR = r"C:\Users\Rb\source\repos\Earthbound\Earthbound\assets"
CELL_SIZE = 32
ATLAS_PATH = "generated_atlas.png"
zoom = 1.0
offset_x = 0
offset_y = 0

dragging = False
last_mouse = (0, 0)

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

    total_area = sum((img.width * img.height for img, _ in images))
    max_w = max((img.width for img, _ in images))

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

    return placements, max_x, total_h

def build_grid(placements):
    grid = {}

    for img, path, px, py in placements:
        gx = px // CELL_SIZE
        gy = py // CELL_SIZE
        grid[(gx, gy)] = path

    return grid

def main():
    print("Загрузка текстур...")
    images = load_images()

    if not images:
        print("Нет подходящих текстур.")
        return

    print(f"Найдено: {len(images)}")

    placements, w, h = build_atlas(images)
    grid = build_grid(placements)

    pygame.init()
    screen = pygame.display.set_mode((w, h))
    pygame.display.set_caption("Atlas Annotator")

    atlas_surface = pygame.image.load(ATLAS_PATH)

    marked = set()
    labels = {}

    running = True
    clock = pygame.time.Clock()

    while running:
        screen.blit(atlas_surface, (0, 0))

        # сетка
        for x in range(0, w, CELL_SIZE):
            pygame.draw.line(screen, (60, 60, 60), (x, 0), (x, h))
        for y in range(0, h, CELL_SIZE):
            pygame.draw.line(screen, (60, 60, 60), (0, y), (w, y))

        # кресты
        for (gx, gy) in marked:
            x = gx * CELL_SIZE
            y = gy * CELL_SIZE
            pygame.draw.line(screen, (255, 0, 0), (x, y), (x+CELL_SIZE, y+CELL_SIZE), 2)
            pygame.draw.line(screen, (255, 0, 0), (x+CELL_SIZE, y), (x, y+CELL_SIZE), 2)

        pygame.display.flip()

        for event in pygame.event.get():
            if event.type == pygame.QUIT:
                running = False

            if event.type == pygame.MOUSEBUTTONDOWN:
                mx, my = pygame.mouse.get_pos()
                gx = mx // CELL_SIZE
                gy = my // CELL_SIZE

                if (gx, gy) in marked:
                    print("Уже отмечено")
                    continue

                path = grid.get((gx, gy))

                if not path:
                    print("Пусто")
                    continue

                print(f"Что находится в клетке {gx},{gy} | {path} ?")
                label = input("> ")

                marked.add((gx, gy))
                labels[(gx, gy)] = (path, label)

                with open("labels.txt", "w", encoding="utf-8") as f:
                    for (x, y), (p, l) in labels.items():
                        f.write(f"{x},{y}|{p}:{l}\n")

        clock.tick(60)

    pygame.quit()

if __name__ == "__main__":
    main()