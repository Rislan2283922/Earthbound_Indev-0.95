import os
from PIL import Image, ImageDraw

def create_slime_texture():
    folder = "."
    os.makedirs(folder, exist_ok=True)

    img = Image.new("RGBA", (64, 64), (0, 0, 0, 0))
    draw = ImageDraw.Draw(img)

    c_body = (70, 230, 100, 200)
    c_top = (100, 255, 130, 200)
    c_bot = (40, 180, 60, 200)
    c_eye = (20, 20, 20, 255)
    c_highlight = (255, 255, 255, 240)

    # Использую кортежи вместо списков
    draw.rectangle((16, 0, 31, 15), fill=c_top)
    draw.rectangle((32, 0, 47, 15), fill=c_bot)
    draw.rectangle((0, 16, 63, 31), fill=c_body)

    draw.rectangle((20, 22, 21, 24), fill=c_eye)
    draw.rectangle((26, 22, 27, 24), fill=c_eye)

    draw.rectangle((20, 22, 20, 22), fill=c_highlight)
    draw.rectangle((26, 22, 26, 22), fill=c_highlight)

    img.save(os.path.join(folder, "slime.png"))
    print("Slime texture generated!")

if __name__ == "__main__":
    create_slime_texture()