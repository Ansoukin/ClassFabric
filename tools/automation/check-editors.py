#!/usr/bin/env python3
"""卡片编辑器检查：扫描设置控件，报告违反基建约定的写法。用法（仓库根目录）：
    python tools/automation/check-editors.py            # 扫描全部
    python tools/automation/check-editors.py 路径...     # 只扫描指定文件
退出码 1 表示有错误（E），警告（W）不影响退出码。
进阶写法：在违规行或同一行末尾写注释 `CUSTOM: 原因`（AXAML 用 <!-- CUSTOM: 原因 -->），该行的检查被豁免，评审时看原因。
"""
import pathlib, re, sys

ROOT = pathlib.Path("ClassIsland/Controls")
DIRS = ["ActionSettingsControls", "TriggerSettingsControls"]
RULES = [  # (级别, 编号, 正则, 说明)
    ("E", "R1", r"#[0-9A-Fa-f]{6,8}\b|Color\.FromRgb|Color\.Parse|Brushes\.[A-Z]", "不要写死颜色，用主题资源或样式类"),
    ("E", "R2", r"GetVisualAncestors|FindAncestorOfType|PART_HeaderHost|FindLogicalAncestor", "不要查找宿主的可视树，头部由宿主按 Card 绘制"),
    ("E", "R3", r'Margin="(38|[3-9]\d)\s', "不要用大缩进，面板左缘与行边框对齐"),
    ("W", "R4", r"BuildSummaryButton|new Button\b.*Chevron", "不要自己造摘要按钮，写 Card.Summary"),
    ("W", "R5", r'<Border[^>]*(ComboBoxBackground|ComboBoxBorderBrush)', "不要自己画面板外框，宿主已画；确需自绘请声明 Card.Frameless 并写 CUSTOM 说明"),
    ("W", "R6", r'FontSize="(?!12|13|15|16|18)\d+"', "字号请用 12/13/15/16/18 或 card-* 样式类"),
]

def files(args):
    if args:
        return [pathlib.Path(a) for a in args]
    return [p for d in DIRS for p in (ROOT / d).rglob("*") if p.suffix in (".axaml", ".cs") and "obj" not in p.parts]

def strip_lambdas(body):
    """去掉 => 之后的 lambda 体（延迟执行，里面读 Settings 是安全的）。"""
    out, i = [], 0
    while i < len(body):
        j = body.find("=>", i)
        if j < 0:
            out.append(body[i:])
            break
        out.append(body[i:j])
        k = j + 2
        while k < len(body) and body[k].isspace():
            k += 1
        if k < len(body) and body[k] == "{":
            depth = 1
            k += 1
            while k < len(body) and depth:
                depth += {"{": 1, "}": -1}.get(body[k], 0)
                k += 1
        else:
            while k < len(body) and body[k] not in ";":
                k += 1
        i = k
    return "".join(out)

def ctor_reads_settings(text, cls):
    m = re.search(r"public\s+%s\s*\([^)]*\)\s*\{" % re.escape(cls), text)
    if not m:
        return False
    depth, i = 1, m.end()
    while i < len(text) and depth:
        depth += {"{": 1, "}": -1}.get(text[i], 0)
        i += 1
    body = re.sub(r"//[^\n]*", "", text[m.end():i])
    return re.search(r"\bSettings\b", strip_lambdas(body)) is not None

bad = 0
for f in files(sys.argv[1:]):
    text = f.read_text(encoding="utf-8", errors="replace")
    is_editor = "EditorBase" in text
    for n, line in enumerate(text.splitlines(), 1):
        if "CUSTOM:" in line:
            continue
        for lvl, rid, rx, msg in RULES:
            if rx and re.search(rx, line):
                print(f"{lvl} {rid} {f}:{n}: {msg}")
                bad += lvl == "E"
    if f.suffix == ".cs" and is_editor:
        cls = re.search(r"class\s+(\w+)\s*:\s*(?:Trigger|Action)EditorBase", text)
        if cls and ctor_reads_settings(text, cls.group(1)):
            print(f"E R7 {f}: 构造函数里不能读 Settings，挪到 OnSettingsAttached()")
            bad += 1
    if f.suffix == ".axaml" and "EditorBase" in text and "x:TypeArguments" not in text:
        print(f"E R8 {f}: 根元素缺少 x:TypeArguments")
        bad += 1
print("检查完成：%d 个错误" % bad)
sys.exit(1 if bad else 0)
