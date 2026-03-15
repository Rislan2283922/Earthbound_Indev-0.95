import os

output_file = "all.txt"

with open(output_file, "w", encoding="utf-8") as out:
    for root, dirs, files in os.walk("."):
        for file in files:
            if file == output_file or file == "all.py":
                continue

            path = os.path.join(root, file)

            try:
                with open(path, "r", encoding="utf-8", errors="ignore") as f:
                    content = f.read()
            except:
                content = "[НЕ УДАЛОСЬ ПРОЧИТАТЬ]"

            out.write(path + "\n")
            out.write(content + "\n")
            out.write("-\n")