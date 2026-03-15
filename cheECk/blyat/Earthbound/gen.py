import os
from PIL import Image, ImageDraw


def ensure_dir(file_path):
    directory = os.path.dirname(file_path)
    if directory and not os.path.exists(directory):
        os.makedirs(directory)


def generate_pig_texture():
    # Standard 64x32 texture size
    width, height = 64, 32
    img = Image.new("RGBA", (width, height), (0, 0, 0, 0))
    draw = ImageDraw.Draw(img)

    # Colors
    pink_skin = (240, 160, 160, 255)
    dark_pink = (200, 120, 120, 255)
    eye_white = (255, 255, 255, 255)
    eye_black = (0, 0, 0, 255)
    hoof_color = (140, 80, 80, 255)

    # --- HEAD ---
    draw.rectangle([0, 0, 32, 16], fill=pink_skin)

    # Eyes
    draw.rectangle([10, 10, 11, 11], fill=eye_white)
    draw.rectangle([11, 10, 12, 11], fill=eye_black)
    draw.rectangle([15, 10, 16, 11], fill=eye_white)
    draw.rectangle([16, 10, 17, 11], fill=eye_black)

    # Snout
    draw.rectangle([12, 12, 15, 14], fill=dark_pink)

    # --- BODY ---
    draw.rectangle([28, 16, 64, 32], fill=pink_skin)

    # --- LEGS ---
    draw.rectangle([0, 16, 16, 32], fill=pink_skin)
    draw.rectangle([0, 28, 16, 32], fill=hoof_color)

    output_path = "assets/textures/entity/pig/pig.png"
    ensure_dir(output_path)
    img.save(output_path)

    print(f"[OK] Generated pig texture at {output_path}")


if __name__ == "__main__":
    generate_pig_texture()
