#!/usr/bin/env python3
"""从模板生成一个卡片编辑器的两个文件。用法：
    python tools/automation/new-editor.py action RemindActionSettingsControl RemindSettings
    python tools/automation/new-editor.py trigger FooTriggerSettingsControl FooTriggerSettings
在仓库根目录运行。生成到 ClassIsland/Controls/{Action,Trigger}SettingsControls/，已存在则拒绝覆盖。
生成后按文件里的 TODO 填写即可；注册（AddAction/AddTrigger）仍需手写一行。
"""
import pathlib, sys

if len(sys.argv) != 4 or sys.argv[1] not in ("action", "trigger"):
    sys.exit(__doc__)
kind, name, settings = sys.argv[1:]
here = pathlib.Path(__file__).parent / "templates"
out = pathlib.Path("ClassIsland/Controls") / ("ActionSettingsControls" if kind == "action" else "TriggerSettingsControls")
out.mkdir(parents=True, exist_ok=True)
for ext in (".axaml", ".axaml.cs"):
    target = out / f"{name}{ext}"
    if target.exists():
        sys.exit(f"已存在，拒绝覆盖：{target}")
for ext in (".axaml", ".axaml.cs"):
    text = (here / f"{kind}-editor{ext}.txt").read_text(encoding="utf-8")
    (out / f"{name}{ext}").write_text(text.replace("__Name__", name).replace("__Settings__", settings), encoding="utf-8")
    print("已生成", out / f"{name}{ext}")
