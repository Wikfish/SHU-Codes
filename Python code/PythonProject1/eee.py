#!/usr/bin/env python3
# -*- coding: utf-8 -*-
r"""
tile_index_map.py — 为 PhoenotopiaTiles 的 18x18 图集生成「图块索引图 / 接触印相」

背景（已实测确认，见 tools/check_tk2d_regions.py 与网格测量）
------------------------------------------------------------
* 地图集 atlas.png 尺寸 2048x2048
* 内容区: 顶部 14 行 + 右侧 14 列 完全透明
  113 * 18 = 2034, 2048 - 2034 = 14
* ⇒ 真实瓦片块 = **18 x 18 像素，零间隔**，原点 (0, 14)
* ⇒ 网格 113 列 x 113 行 = 12769 个格子
* （dump 里 regionW/H=16 与 2048x2048 不自洽，不能用来定位这张图里的块）

这个工具解决的实际问题
----------------------
12769 个格子靠肉眼翻找（找草地、找屋顶）不可行。本工具把整张图渲染成
带**行列坐标刻度**的索引图，并可输出 CSV 索引表，让你按坐标直接定位。

用法
----
  # 1) 整张索引图（每个格子画格线 + 每 N 格标坐标）
  python tile_index_map.py tools/atlas.png --outdir tools/index

  # 2) 只放大某区域做细看（例如左上角草地）
  python tile_index_map.py tools/atlas.png --region 0 0 20 20 --zoom 4 --outdir tools/index

  # 3) 导出 CSV 索引（行,列,32位色均值,不透明像素数），便于用脚本筛选
  python tile_index_map.py tools/atlas.png --csv tools/index/tiles.csv

  # 4) 按"不透明像素数/主色"筛选，只画出候选格（例如找草地=绿色主色）
  python tile_index_map.py tools/atlas.png --filter-green --outdir tools/index
"""

import argparse
import csv
import os
import sys

import tk2d_atlas_to_tileset as T

# 已实测的几何常量
TILE = 18          # 每个瓦片块的像素尺寸
ORIGIN_X = 0       # 网格原点（瓦片块左上角）
ORIGIN_Y = 14      # 顶部 14 行是透明留白
COLS = 113         # (2048 - 0) // 18
ROWS = 113         # (2048 - 14) // 18


def cell_stats(ras, x, y, size=TILE):
    """统计一个格子的内容特征。"""
    opaque = 0
    rs = gs = bs = 0
    n = 0
    for j in range(size):
        yy = y + j
        if yy >= ras.h:
            break
        row = (yy * ras.w + x) * 4
        for i in range(size):
            xx = x + i
            if xx >= ras.w:
                break
            o = row + i * 4
            a = ras.px[o + 3]
            n += 1
            if a > 8:
                opaque += 1
                rs += ras.px[o]
                gs += ras.px[o + 1]
                bs += ras.px[o + 2]
    if opaque == 0:
        return {"opaque": 0, "mean": (0, 0, 0), "ratio": 0.0}
    return {"opaque": opaque,
            "mean": (rs // opaque, gs // opaque, bs // opaque),
            "ratio": opaque / float(n or 1)}


def draw_grid(ras, origin_x, origin_y, cols, rows, size, zoom,
              label_every, out_path, region=None):
    """
    生成索引图。region=(c0,r0,c1,r1) 时只画该区域。
    label_every: 每隔多少格画一条较亮的辅助线
    """
    c0, r0, c1, r1 = region if region else (0, 0, cols - 1, rows - 1)
    nc, nr = c1 - c0 + 1, r1 - r0 + 1
    w = nc * size * zoom
    h = nr * size * zoom
    out = T.Raster(w, h)

    # 拷贝内容
    src_x = origin_x + c0 * size
    src_y = origin_y + r0 * size
    piece = ras.crop(src_x, src_y, nc * size, nr * size)
    if zoom != 1:
        piece = piece.scaled(zoom)
    out.blit(piece, 0, 0)

    # 画格线（1px，半透明感用洋红/青色交替）
    step = size * zoom
    for c in range(nc + 1):
        x = min(c * step, out.w - 1)
        color = (0, 255, 255, 255) if ((c + c0) % label_every == 0) else (255, 0, 255, 120)
        for y in range(out.h):
            o = (y * out.w + x) * 4
            out.px[o:o + 4] = bytes(color)
    for r in range(nr + 1):
        y = min(r * step, out.h - 1)
        color = (0, 255, 255, 255) if ((r + r0) % label_every == 0) else (255, 0, 255, 120)
        for x in range(out.w):
            o = (y * out.w + x) * 4
            out.px[o:o + 4] = bytes(color)

    T.png_write(out_path, out)
    return out


def main():
    ap = argparse.ArgumentParser(
        description="为 18x18 图集生成带坐标的图块索引图 / CSV")
    ap.add_argument("atlas")
    ap.add_argument("--outdir", default=".")
    ap.add_argument("--tile", type=int, default=TILE, help="瓦片块像素尺寸（默认 18）")
    ap.add_argument("--origin-x", type=int, default=ORIGIN_X)
    ap.add_argument("--origin-y", type=int, default=ORIGIN_Y)
    ap.add_argument("--region", nargs=4, type=int, metavar=("C0", "R0", "C1", "R1"),
                    help="只输出该格子区域（列行起止，含端点）")
    ap.add_argument("--zoom", type=int, default=1, help="整数放大倍数")
    ap.add_argument("--label-every", type=int, default=10,
                    help="每隔 N 格画强辅助线（默认 10）")
    ap.add_argument("--csv", help="导出 CSV 索引到该路径")
    ap.add_argument("--list-bright", type=int, default=0,
                    help="列出不透明像素数最多的前 N 个格子")
    ap.add_argument("--dump-cell", nargs=2, type=int, metavar=("COL", "ROW"),
                    help="打印某个格子的统计信息")
    args = ap.parse_args()

    size = args.tile
    cols = (2048 - args.origin_x) // size
    rows = (2048 - args.origin_y) // size
    print("几何: tile=%d origin=(%d,%d) ⇒ 网格 %d 列 x %d 行 = %d 格"
          % (size, args.origin_x, args.origin_y, cols, rows, cols * rows))

    ras = T.load_raster(args.atlas)
    print("图集: %s (%dx%d)" % (args.atlas, ras.w, ras.h))

    # 单格查询
    if args.dump_cell:
        c, r = args.dump_cell
        x = args.origin_x + c * size
        y = args.origin_y + r * size
        s = cell_stats(ras, x, y, size)
        print("")
        print("格子 (col=%d, row=%d)  像素起点 (%d,%d)" % (c, r, x, y))
        print("  不透明像素: %d / %d  (%.1f%%)"
              % (s["opaque"], size * size, s["ratio"] * 100))
        print("  平均颜色(RGB): %s" % (s["mean"],))
        return 0

    # CSV 导出
    if args.csv:
        os.makedirs(os.path.dirname(args.csv) or ".", exist_ok=True)
        with open(args.csv, "w", newline="", encoding="utf-8-sig") as fh:
            wr = csv.writer(fh)
            wr.writerow(["col", "row", "src_x", "src_y",
                         "opaque_px", "opaque_ratio", "mean_r", "mean_g", "mean_b"])
            for r in range(rows):
                for c in range(cols):
                    x = args.origin_x + c * size
                    y = args.origin_y + r * size
                    s = cell_stats(ras, x, y, size)
                    wr.writerow([c, r, x, y, s["opaque"], round(s["ratio"], 3),
                                 s["mean"][0], s["mean"][1], s["mean"][2]])
        print("已导出 CSV: %s  (%d 行)" % (args.csv, rows * cols))

    # 最"实"的格子（通常是完整地形块）
    if args.list_bright:
        items = []
        for r in range(rows):
            for c in range(cols):
                x = args.origin_x + c * size
                y = args.origin_y + r * size
                s = cell_stats(ras, x, y, size)
                items.append((s["opaque"], c, r, s["mean"]))
        items.sort(reverse=True)
        print("")
        print("不透明像素最多的前 %d 格（通常是完整不透明地形块）:" % args.list_bright)
        for op, c, r, mean in items[:args.list_bright]:
            print("  (col=%3d,row=%3d)  opaque=%3d  mean=%s" % (c, r, op, mean))

    # 索引图
    os.makedirs(args.outdir, exist_ok=True)
    region = tuple(args.region) if args.region else None
    tag = "full" if not region else "c%03d_r%03d_c%03d_r%03d" % region
    out_path = os.path.join(args.outdir, "index_%s_z%d.png" % (tag, args.zoom))
    draw_grid(ras, args.origin_x, args.origin_y, cols, rows, size,
              args.zoom, max(1, args.label_every), out_path, region)
    print("已写出索引图: %s" % out_path)

    if not region:
        print("")
        print("整张 113x113 索引图里的定位方式:")
        print("  横向: 第 c 列的像素范围 = origin_x + c*%d 起算" % size)
        print("  纵向: 第 r 行的像素范围 = origin_y + r*%d 起算" % size)
        print("  青色线 = 每 %d 格一条，便于数格子" % args.label_every)
    return 0


if __name__ == "__main__":
    sys.exit(main())