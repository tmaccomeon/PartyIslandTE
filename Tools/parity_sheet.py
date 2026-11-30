"""把新旧两组同名截图左右并排拼成对照总览图。用法：parity_sheet.py 旧目录 新目录 输出前缀 [每格宽度]"""
import glob, os, sys
from PIL import Image, ImageDraw
old_dir, new_dir, out = sys.argv[1], sys.argv[2], sys.argv[3]
cell = int(sys.argv[4]) if len(sys.argv) > 4 else 400
old = {os.path.basename(f): f for f in glob.glob(os.path.join(old_dir, "*.png"))}
new = {os.path.basename(f): f for f in glob.glob(os.path.join(new_dir, "*.png"))}
names = sorted(set(old) | set(new))
print("旧", len(old), "张；新", len(new), "张；仅旧有：", sorted(set(old) - set(new)), "；仅新有：", sorted(set(new) - set(old)))
for page in range(0, len(names), 6):
    group = names[page:page + 6]
    rows = []
    for n in group:
        ims = []
        for d in (old, new):
            if n in d:
                im = Image.open(d[n]).convert("RGB")
                ims.append(im.resize((cell, int(im.height * cell / im.width))))
            else:
                ims.append(Image.new("RGB", (cell, int(cell * 0.5625)), (60, 60, 60)))
        rows.append((n, ims[0], ims[1]))
    h = max(im.height for _, a, _ in rows for im in (a,))
    h = rows[0][1].height
    sheet = Image.new("RGB", (cell * 2, (h + 20) * len(rows)), (20, 20, 20))
    d = ImageDraw.Draw(sheet)
    for i, (n, a, b) in enumerate(rows):
        y = i * (h + 20)
        sheet.paste(a, (0, y + 20))
        sheet.paste(b, (cell, y + 20))
        d.text((4, y + 3), n + "  |  左：存档版  右：TEngine 版", fill=(255, 255, 0))
    sheet.save("%s_%d.png" % (out, page // 6 + 1))
    print("%s_%d.png" % (out, page // 6 + 1), len(group))
