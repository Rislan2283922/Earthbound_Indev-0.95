import os

BASE_DIR = os.path.dirname(os.path.abspath(__file__))
OUTPUT_FILE = os.path.join(BASE_DIR, "all.txt")

# игнор расширений
IGNORE_EXT = {".png", ".jpg", ".jpeg"}

# игнор файлов полностью
IGNORE_FILES = {"all.txt", "all.py"}

# игнор папок
IGNORE_DIRS = {"obj", "bin", "assets"}

# файл, который нужно "обрезать"
TRUNCATED_FILE = "FastNoiseLite.cs"
TRUNCATED_TEXT = (
    "Тут было содержимое FastNoiseLite.cs, но он слишком большой,\n"
    "поэтому в all.txt он обрезан, но по факту там есть код.\n"
)

def allowed(path: str) -> bool:
    return os.path.splitext(path)[1].lower() not in IGNORE_EXT


with open(OUTPUT_FILE, "w", encoding="utf-8", errors="ignore") as out:
    for root, dirs, files in os.walk(BASE_DIR):
        # чистим dirs на месте, чтобы os.walk не заходил в них
        dirs[:] = [d for d in dirs if d not in IGNORE_DIRS]

        for file in files:
            if file in IGNORE_FILES:
                continue

            full_path = os.path.join(root, file)
            rel_path = os.path.relpath(full_path, BASE_DIR)

            if not allowed(full_path):
                continue

            out.write(f"START OF FILE '{rel_path}'\n")

            # спец-обработка FastNoiseLite.cs
            if file == TRUNCATED_FILE:
                out.write(TRUNCATED_TEXT)
            else:
                try:
                    with open(full_path, "r", encoding="utf-8", errors="ignore") as f:
                        out.write(f.read())
                except Exception as e:
                    out.write(f"[ОШИБКА ЧТЕНИЯ: {e}]")

            out.write(f"\nEND OF FILE '{rel_path}'\n\n")

print("Готово: all.txt создан")
