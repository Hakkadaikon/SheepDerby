"""Web 版に同梱する日本語フォントを作る。Noto Sans JP（OFL）から、ゲームに出る字だけを太字で抜き出す。

    pip install fonttools
    python Tools/web_font.py [NotoSansJP-VF.ttf]

画面の文言を増やしたら作り直す。
"""
import glob
import os
import re
import sys

from fontTools import subset
from fontTools.ttLib import TTFont
from fontTools.varLib import instancer

os.chdir(os.path.join(os.path.dirname(os.path.abspath(__file__)), ".."))
source = sys.argv[1] if len(sys.argv) > 1 else r"C:\Windows\Fonts\NotoSansJP-VF.ttf"
output = "WebSource/Fonts/NotoSansJP-Bold.ttf"

font = TTFont(source)
for i in (0, 5, 13, 14):
    print(i, font["name"].getDebugName(i))

ranges = [(0x20, 0x7F), (0x3000, 0x3100), (0xFF01, 0xFF5F)]
chars = {chr(c) for a, b in ranges for c in range(a, b)} | set("←→↑↓●○■□▲▼★☆…—×÷°・")
for pattern in ("Assets/_Project/Scripts/**/*.cs", "Assets/StreamingAssets/**/*.csv", "Assets/_Project/Resources/**/*.txt"):
    for path in glob.glob(pattern, recursive=True):
        with open(path, encoding="utf-8-sig") as f:
            chars |= set(f.read())
with open("Assets/_Project/Scenes/Main.unity", encoding="utf-8") as f:  # 看板の文字
    chars |= {chr(int(x, 16)) for x in re.findall(r"\\u([0-9A-Fa-f]{4})", f.read())}
chars = {c for c in chars if ord(c) >= 0x20}

bold = instancer.instantiateVariableFont(font, {"wght": 700})
options = subset.Options()
options.layout_features = ["kern"]
options.name_IDs = ["*"]
options.notdef_outline = True
options.hinting = False
subsetter = subset.Subsetter(options)
subsetter.populate(text="".join(chars))
subsetter.subset(bold)
bold.save(output)
have = TTFont(output).getBestCmap()
print(f"{len(chars)}字 {os.path.getsize(output) // 1024}KB 足りない字:", "".join(sorted(c for c in chars if ord(c) not in have)))
