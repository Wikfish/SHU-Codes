#!/usr/bin/env python3
# -*- coding: utf-8 -*-
r"""
gen_dialogue_lines.py — 为 BossRush（A 方案：单 NPC + CHOICE 菜单）生成对话行

背景与依据（全部来自 Assembly-CSharp 反编译，见 docs/code_reference_dnspy.md）
------------------------------------------------------------------------------
对话表位置与格式：
    DB._LoadDialogueAndCutsceneLines:
        text = "Data/ENG_lines"                       // 按语言选 ENG/RUS/FRE/...
        List<Dictionary<string,string>> list = CSVReader.Read(text);
        DB.lines = new string[list.Count + 2];         // ★ 行号整体 +2
        DB.lines[i + 2] = CODE + "||||" + NAME + LINE;
        DB.line_id_map.Add(list[i]["ID"], i + 2);      // ★ 用 Add，重复 ID 会抛异常
    ⇒ CSV 表头列名必须是: ID, CODE, NAME, LINE
    ⇒ "||||" 是运行时用来分隔「代码」与「文本」的（由 game 自己拼，不是 CSV 分隔符）
    ⇒ CODE 里的 '*' 是相对行号宏: *N → (行号) + 2 + N

CHOICE 机制（DirectorLogic._ProcessTextAndCodes case 9 + _RenderChoicesText）：
    this._choice_string_array = text.Split({ "||" });      // CHOICE_SEPARATOR = "||"
    this._num_choices = array3.Length - 1;                 // CHOICE=a,b,c → 3
    for (j...) this._choice_goto_array[j] = DB.GetLine(array3[j + 1]);
    if (this._num_choices != this._choice_string_array.Length - 1)
        throw "Dialogue CHOICE error : Number of GOTO branches must match number of dialogue choices"
    ⇒ 同一行的 LINE 字段里用 '||' 分隔： [0]=提示语, [1..n]=各选项
    ⇒ 分支数必须 == 选项数，否则游戏抛异常
    _RenderChoicesText 里还有 stringBuilder.Replace("\\n", "\n")
    ⇒ CSV 里写 \n 可强制换行

选项容量上限（字段声明）：
    _choice_goto_array  = new int[10];
    _choice_string_array = new String[10];
    ⇒ 每级 CHOICE 最多 9 个选项（下标 0 是提示语）；超过必须分页

GIS 传送（DirectorLogic._ProcessTextAndCodes case 17）：
    case 17: PT2.GIS_ProcessInstructions(text4.Substring(4), Vector3.zero);
    ⇒ 代码里写 GIS=change_scene,<关卡名>,<end_door id>
    ⇒ 一条 GIS= 后面会被整段取走到行尾，故多条 GIS 必须用 ';' 分隔成多个 GIS= 段

本工具做的事
------------
1. 读入可选的「已有语言 CSV」→ 收集已存在的 ID，检查冲突（重复 ID 会让
   line_id_map.Add 抛异常）
2. 读入 BossRush 计划 JSON（Boss 列表 + 大厅/落点参数）
3. 按 A 方案生成对话行：
   - 一级菜单（Boss 数 ≤ 9）：一个 CHOICE 直接列出全部
   - 两级分页（Boss 数 > 9）：一级列出前 8 个 + "更多挑战…" → 二级 8 个 + "返回"
     并按 ``menu`` 节点自动生成多页，末页用 ``back`` 节点返回上一级
4. 按游戏 CSVReader 的解析规则做转义（含逗号/引号/换行的字段加引号，
   内部引号翻倍），并保证选项文本里没有 '|' 字符（会破坏 "||" 分隔）
5. 输出：
   - <out>.csv  : 可直接粘贴进语言文件（默认不含表头，--with-header 可加）
   - <out>.json : 给路线 ② 的 mod 做运行时注入用
       {
         "base_index": 现有行数 + 2,      // 见下面说明
         "base_index_known": true/false,  // 若知道现有对话条数则为 true
         "lines": [ {"id": "...", "runtime_line": "CODE||||NAME+LINE"} ],
         "line_id_map": [ {"id": "...", "index": <绝对下标或 null>} ]
       }
     runtime_line 是游戏内 DB.lines 元素的**最终字符串**，mod 直接用它即可，
     无需在 C# 侧再拼 "||||"。
     若给了 --existing-csv，则 base_index = (数据行数) + 2，index 是绝对下标；
     否则 index 为 null，mod 自己在注入时按当前 DB.lines 长度换算。

用法示例
--------
  # 最简单: 用 --count 生成 N 个占位 Boss（先跑通再用计划文件）
  python gen_dialogue_lines.py --count 12 --hall p1_hall --out br

  # 正经用法: 从计划 JSON 生成，同时检查与现有语言文件的 ID 冲突
  python gen_dialogue_lines.py --plan bossrush_plan.json \
         --existing-csv ENG_lines.csv --out br_dialogue

计划 JSON 格式
--------------
{
  "hall":     "p1_hall",                  // 大厅关卡名（返程目标）
  "return_id": 1,                         // 回到大厅时使用的 end_door id
  "menu":     ["br_m_p1", "br_m_p2"],     // 可选, 分页时各级菜单的对话 ID
  "back":     ["br_b_p2"],                // 可选, 各级"返回上一级"的对话 ID
  "bosses": [
    { "id": "br_b_toad",  "level": "p1_boss_toad",  "end_id": 1,
      "name": "大蟾蜍王", "text": "传送中……" },
    ...
  ]
}
  必填: bosses[].id / level / end_id
  可选: bosses[].name（若有则显示为该 Boss 的行首名）, bosses[].text
  可选: menu / back 为 ID 列表（用于分页）；不填则自动生成 ID
"""

import argparse
import io
import json
import os
import re
import sys

# ------------------------------------------------------------------ 游戏常量

RUNTIME_SEP = "||||"      # DB.lines 里「代码」与「文本」的分隔（游戏自己拼）
CHOICE_SEP = "||"          # CHOICE_SEPARATOR
MAX_CHOICES_PER_LEVEL = 9  # _choice_string_array 是 new String[10]，下标 0 是提示语
CSV_HEADER = ["ID", "CODE", "NAME", "LINE"]


# ------------------------------------------------------------------ CSV 读写

def _needs_quote(s):
    return any(ch in s for ch in (',', '"', '\n', '\r'))


def csv_field(s):
    """按 RFC4180 风格转义单个 CSV 字段（游戏用正则切分，引号转义是安全的）。"""
    s = "" if s is None else str(s)
    if _needs_quote(s):
        return '"' + s.replace('"', '""') + '"'
    return s


def csv_join(fields):
    return ",".join(csv_field(f) for f in fields)


def read_existing_ids(path, id_column="ID"):
    """
    读已有语言 CSV，返回 (ids 列表, 数据行数, 表头列名)。
    容错解析：支持带引号字段与双引号转义。第一行当表头。
    """
    with io.open(path, "r", encoding="utf-8-sig", newline="") as fh:
        raw = fh.read()
    rows = parse_csv_rows(raw)
    if not rows:
        return [], 0, []
    header = rows[0]
    try:
        idx = header.index(id_column)
    except ValueError:
        # 表头大小写/空白不匹配时做一次宽松查找
        idx = next((i for i, h in enumerate(header)
                    if h.strip().upper() == id_column.upper()), None)
        if idx is None:
            raise SystemExit(
                "在 %s 的表头里找不到列 %r；实际表头为 %r\n"
                "（代码取用的键是 ID / CODE / NAME / LINE）" % (path, id_column, header))
    ids = []
    for r in rows[1:]:
        if idx < len(r) and r[idx] != "":
            ids.append(r[idx].strip())
    return ids, len(rows) - 1, header


def parse_csv_rows(text):
    """极简 RFC4180 解析：支持引号包裹、字段内换行、"" 转义。"""
    rows, row, field = [], [], []
    in_quotes = False
    i, n = 0, len(text)
    while i < n:
        ch = text[i]
        if in_quotes:
            if ch == '"':
                if i + 1 < n and text[i + 1] == '"':
                    field.append('"')
                    i += 2
                    continue
                in_quotes = False
                i += 1
                continue
            field.append(ch)
            i += 1
            continue
        if ch == '"':
            in_quotes = True
            i += 1
            continue
        if ch == ',':
            row.append("".join(field))
            field = []
            i += 1
            continue
        if ch in ('\r', '\n'):
            if ch == '\r' and i + 1 < n and text[i + 1] == '\n':
                i += 1
            row.append("".join(field))
            field = []
            if any(c != "" for c in row):
                rows.append(row)
            row = []
            i += 1
            continue
        field.append(ch)
        i += 1
    if field or row:
        row.append("".join(field))
        if any(c != "" for c in row):
            rows.append(row)
    return rows


# ------------------------------------------------------------------ 生成

class Gen:
    def __init__(self, hall, return_id, warn):
        self.rows = []            # (id, code, name, line)
        self.hall = hall
        self.return_id = return_id
        self.warn = warn

    def add(self, line_id, code, name, line):
        if CHOICE_SEP in line and "CHOICE=" not in code:
            self.warn("对话 %r 的文本里含 %r 但该行不是 CHOICE 行 —— 只有 CHOICE 行才用 "
                      "'||' 分隔选项；普通文本里的 '|' 会被误解析。"
                      % (line_id, CHOICE_SEP))
        if "|" in name:
            self.warn("对话 %r 的 NAME 里含 '|'，可能在渲染时出问题。" % line_id)
        # 游戏用 Regex.Split 按行解析 CSV：字段里的真实换行会破坏行结构
        for label, val in (("NAME", name), ("LINE", line), ("CODE", code)):
            if "\n" in val or "\r" in val:
                self.warn("对话 %r 的 %s 含真实换行符 —— 游戏按行切分 CSV 时会错行。"
                          "请改用字面量 %s（在 JSON 里写成 \\\\n）。"
                          % (line_id, label, r"\n"))
        self.rows.append((line_id, code, name, line))

    def teleport_row(self, line_id, level, end_id, name, text):
        code = "GIS=change_scene,%s,%d" % (level, end_id)
        self.add(line_id, code, name, text)

    def choice_rows(self, line_id, prompt, options, targets):
        """options: 显示文本列表; targets: 对应对话 ID 列表。两者长度必须一致。"""
        if len(options) != len(targets):
            raise SystemExit("内部错误：CHOICE 选项数 %d != 分支数 %d"
                             % (len(options), len(targets)))
        if len(options) > MAX_CHOICES_PER_LEVEL:
            raise SystemExit("CHOICE 选项数 %d 超过游戏上限 %d（_choice_string_array 是 "
                             "new String[10]，下标 0 为提示语）"
                             % (len(options), MAX_CHOICES_PER_LEVEL))
        code = "CHOICE=" + ",".join(targets)
        line = prompt + "".join(CHOICE_SEP + o for o in options)
        self.add(line_id, code, "", line)


def build_plan(bosses, hall, return_id, menu_ids, back_ids, warn):
    """按 A 方案生成全部对话行，返回 Gen 实例。"""
    g = Gen(hall, return_id, warn)
    n = len(bosses)

    # 每个 Boss 一条传送行
    for b in bosses:
        g.teleport_row(b["id"], b["level"], b["end_id"],
                       b.get("name", ""), b.get("text", "传送中……"))

    if n <= MAX_CHOICES_PER_LEVEL:
        # 一级菜单搞定
        mid = menu_ids[0] if menu_ids else "br_menu"
        g.choice_rows(mid, "你想挑战哪个 Boss？",
                      [b.get("name") or b["id"] for b in bosses],
                      [b["id"] for b in bosses])
        return g, [mid]

    # ---- 两级分页 ----
    # 一级菜单: 前 (MAX-1) 个 Boss + "更多挑战…"
    pages = []
    rest = list(bosses)
    first = rest[:MAX_CHOICES_PER_LEVEL - 1]
    rest = rest[MAX_CHOICES_PER_LEVEL - 1:]
    while rest:
        pages.append(rest[:MAX_CHOICES_PER_LEVEL - 1])
        rest = rest[MAX_CHOICES_PER_LEVEL - 1:]

    # 为每一页生成一个二级菜单
    page_menu_ids = []
    for pi, page in enumerate(pages):
        if pi < len(menu_ids) - 1:
            pid = menu_ids[pi + 1]
        else:
            pid = "br_menu_p%d" % (pi + 2)
        page_menu_ids.append(pid)

    # 二级菜单各自的行（末页带"返回"）
    for pi, page in enumerate(pages):
        opts = [b.get("name") or b["id"] for b in page]
        tgts = [b["id"] for b in page]
        if pi < len(pages) - 1:
            nxt = page_menu_ids[pi + 1]
            opts.append("更多挑战…")
            tgts.append(nxt)
        else:
            back_id = back_ids[-1] if back_ids else "br_back"
            opts.append("返回")
            tgts.append(back_id)
        g.choice_rows(page_menu_ids[pi], "你想挑战哪个 Boss？", opts, tgts)

    # 一级菜单
    first_opts = [b.get("name") or b["id"] for b in first]
    first_tgts = [b["id"] for b in first]
    first_opts.append("更多挑战…")
    first_tgts.append(page_menu_ids[0])
    root_id = menu_ids[0] if menu_ids else "br_menu"
    g.choice_rows(root_id, "你想挑战哪个 Boss？", first_opts, first_tgts)

    # "返回"节点（回到一级菜单）
    if not back_ids:
        back_row_id = "br_back"
    else:
        back_row_id = back_ids[-1]
    g.add(back_row_id, "GO=" + root_id, "", "返回")

    return g, [root_id] + page_menu_ids


# ------------------------------------------------------------------ 输出

def write_outputs(g, out_base, with_header, existing_count, known_count, quiet):
    csv_path = out_base + ".csv"
    json_path = out_base + ".json"

    with io.open(csv_path, "w", encoding="utf-8", newline="") as fh:
        if with_header:
            fh.write(csv_join(CSV_HEADER) + "\n")
        for line_id, code, name, line in g.rows:
            fh.write(csv_join([line_id, code, name, line]) + "\n")

    base_index = (existing_count + 2) if known_count else None
    payload = {
        "base_index": base_index,
        "base_index_known": bool(known_count),
        "note": ("base_index = 现有对话数据行数 + 2（DB.lines = new string[list.Count + 2]）。"
                 "若为 null，请在 mod 侧用注入时的 DB.lines.Length 自行换算。"),
        "count": len(g.rows),
        "lines": [
            {"id": i, "runtime_line": c + RUNTIME_SEP + (n + t if n else t)}
            for (i, c, n, t) in g.rows
        ],
        "line_id_map": [
            {"id": i, "index": (base_index + k) if base_index is not None else None}
            for k, (i, _c, _n, _t) in enumerate(g.rows)
        ],
    }
    with io.open(json_path, "w", encoding="utf-8") as fh:
        json.dump(payload, fh, ensure_ascii=False, indent=2)
        fh.write("\n")

    if not quiet:
        print("已写出 CSV : %s  (%d 行%s)"
              % (csv_path, len(g.rows), "" if not with_header else " + 表头"))
        print("已写出 JSON: %s" % json_path)
    return csv_path, json_path


def main():
    ap = argparse.ArgumentParser(
        description="为 BossRush 的 A 方案（单 NPC + CHOICE 菜单）生成对话行")
    ap.add_argument("--plan", help="BossRush 计划 JSON")
    ap.add_argument("--count", type=int, default=0,
                    help="不写计划文件时，快速生成 N 个占位 Boss")
    ap.add_argument("--hall", default="p1_hall", help="大厅关卡名（默认 p1_hall）")
    ap.add_argument("--return-id", type=int, default=1,
                    help="回首大厅用的 end_door id（默认 1）")
    ap.add_argument("--existing-csv", help="已有语言 CSV（用于 ID 冲突检查与绝对下标换算）")
    ap.add_argument("--out", default="br_dialogue", help="输出文件前缀（默认 br_dialogue）")
    ap.add_argument("--with-header", action="store_true",
                    help="CSV 里带上表头 ID,CODE,NAME,LINE")
    ap.add_argument("--allow-duplicate-ids", action="store_true",
                    help="不因 ID 冲突而中止（默认中止）")
    ap.add_argument("--quiet", action="store_true")
    args = ap.parse_args()

    warnings = []

    def warn(msg):
        warnings.append(msg)

    # ---- 输入
    plan_bosses = []
    menu_ids, back_ids = [], []
    if args.plan:
        with io.open(args.plan, "r", encoding="utf-8") as fh:
            plan = json.load(fh)
        plan_bosses = plan.get("bosses") or []
        menu_ids = plan.get("menu") or []
        back_ids = plan.get("back") or []
        if not plan_bosses:
            raise SystemExit("计划文件里 bosses 为空")
        for i, b in enumerate(plan_bosses):
            for key in ("id", "level", "end_id"):
                if key not in b:
                    raise SystemExit("bosses[%d] 缺少必填字段 %r" % (i, key))
        hall = plan.get("hall") or args.hall
        return_id = int(plan.get("return_id", args.return_id))
    elif args.count > 0:
        for k in range(args.count):
            plan_bosses.append({
                "id": "br_b%02d" % (k + 1),
                "level": "p1_boss_%02d" % (k + 1),
                "end_id": 1,
                "name": "Boss %d" % (k + 1),
                "text": "传送中……",
            })
        hall, return_id = args.hall, args.return_id
    else:
        raise SystemExit("请提供 --plan 或 --count")

    # ---- 生成
    g, menu_root = build_plan(plan_bosses, hall, return_id, menu_ids, back_ids, warn)

    # ---- 已有 ID 冲突检查
    existing_count, known = 0, False
    existing_ids = set()
    if args.existing_csv:
        ids, existing_count, header = read_existing_ids(args.existing_csv)
        existing_ids = set(ids)
        known = True
        if not args.quiet:
            print("已有语言文件: %s" % args.existing_csv)
            print("  表头: %s" % header)
            print("  数据行数: %d  ⇒ 新行起始下标 = %d" % (existing_count, existing_count + 2))

    gen_ids = [r[0] for r in g.rows]
    dup_in_gen = sorted({i for i in gen_ids if gen_ids.count(i) > 1})
    clash = sorted(set(gen_ids) & existing_ids)
    bad = False
    if dup_in_gen:
        print("[错误] 生成结果内部有重复 ID（游戏 line_id_map.Add 会抛异常）: %s"
              % dup_in_gen, file=sys.stderr)
        bad = True
    if clash:
        print("[错误] 与现有语言文件冲突的 ID（游戏 line_id_map.Add 会抛异常）: %s"
              % clash, file=sys.stderr)
        print("       请改名，或加 --allow-duplicate-ids 仅告警不中止。", file=sys.stderr)
        if not args.allow_duplicate_ids:
            bad = True
    if bad:
        return 2

    # ---- 输出
    out_base = args.out
    d = os.path.dirname(out_base)
    if d:
        os.makedirs(d, exist_ok=True)
    write_outputs(g, out_base, args.with_header, existing_count, known, args.quiet)

    # ---- 摘要
    if not args.quiet:
        print("")
        print("生成了 %d 行：" % len(g.rows))
        print("  传送行 %d 个（每个 Boss 一条 GIS=change_scene）"
              % sum(1 for r in g.rows if r[1].startswith("GIS=")))
        print("  CHOICE 菜单 %d 个（根菜单 ID: %s）"
              % (sum(1 for r in g.rows if r[1].startswith("CHOICE=")), menu_root[0]))
        lvl = 1 if len(plan_bosses) <= MAX_CHOICES_PER_LEVEL else 2
        print("  菜单层级: %d 级（Boss 数 %d，每级上限 %d）"
              % (lvl, len(plan_bosses), MAX_CHOICES_PER_LEVEL))
        print("")
        print("接入方式（路线 ② 运行时注入）:")
        print("  1. 从 JSON 的 lines[].runtime_line 取最终字符串，直接 append 到 DB.lines")
        print("     （DB.lines 是普通 string[]，需先扩容再写入）")
        print("  2. 用 JSON 的 line_id_map[].index 填入 DB.line_id_map[id]")
        print("  3. 注入时机必须在 DB._LoadDialogueAndCutsceneLines 之后")
        print("  4. 大厅 NPC 的 XML: speech=%s" % menu_root[0])

    if warnings:
        print("")
        print("警告 %d 条：" % len(warnings))
        for w in warnings:
            print("  - %s" % w)

    return 0


if __name__ == "__main__":
    sys.exit(main())
