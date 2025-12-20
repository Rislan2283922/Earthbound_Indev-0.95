import os

BASE_DIR = os.path.dirname(os.path.abspath(__file__))
OUTPUT_FILE = os.path.join(BASE_DIR, "all.txt")

# игнор расширений
IGNORE_EXT = {".png", ".jpg", ".jpeg"}

# игнор файлов
IGNORE_FILES = {"all.txt", "all.py"}

# игнор папок
IGNORE_DIRS = {"obj", "bin"}

def allowed(path):
    return os.path.splitext(path)[1].lower() not in IGNORE_EXT

with open(OUTPUT_FILE, "w", encoding="utf-8", errors="ignore") as out:
    for root, dirs, files in os.walk(BASE_DIR):
        # ВАЖНО: чистим dirs на месте
        dirs[:] = [d for d in dirs if d not in IGNORE_DIRS]

        for file in files:
            if file in IGNORE_FILES:
                continue

            full_path = os.path.join(root, file)
            rel_path = os.path.relpath(full_path, BASE_DIR)

            if not allowed(full_path):
                continue

            try:
                with open(full_path, "r", encoding="utf-8", errors="ignore") as f:
                    content = f.read()
            except Exception as e:
                content = f"[ОШИБКА ЧТЕНИЯ: {e}]"

            out.write(rel_path + "\n")
            out.write(content + "\n\n")

print("Готово: all.txt создан")
