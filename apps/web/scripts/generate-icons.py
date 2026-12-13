#!/usr/bin/env python3
"""Генерирует иконки PWA в apps/web/public. Нужен Pillow: pip install pillow."""
from pathlib import Path
from PIL import Image, ImageDraw, ImageFont

PUBLIC = Path(__file__).resolve().parent.parent / "public"
FONT = "/usr/share/fonts/truetype/dejavu/DejaVuSans-Bold.ttf"   # любой жирный TTF с кириллицей/латиницей
BG, PANEL, ACCENT, LIGHT = (11, 19, 14), (20, 36, 27), (155, 225, 93), (217, 239, 224)


def icon(size: int, maskable: bool, out: Path) -> None:
    img = Image.new("RGBA", (size, size), BG + (255,))
    d = ImageDraw.Draw(img)
    if not maskable:  # обычная иконка — скруглённая плитка; maskable — фон на весь холст (система обрежет сама)
        d.rounded_rectangle([0, 0, size - 1, size - 1], radius=int(size * 0.22), fill=PANEL)
    cx, cy = size / 2, size * 0.60
    w, h = size * (0.30 if maskable else 0.36), size * (0.15 if maskable else 0.18)
    d.polygon([(cx, cy - h), (cx + w, cy), (cx, cy + h), (cx - w, cy)], fill=(99, 77, 52))        # грядка
    d.line([(cx, cy), (cx, cy - size * 0.18)], fill=ACCENT, width=max(2, size // 40))               # стебель
    for dx in (-1, 1):                                                                              # листья
        d.ellipse([cx + dx * size * 0.05 - size * 0.045, cy - size * 0.24 - size * 0.02,
                   cx + dx * size * 0.05 + size * 0.045, cy - size * 0.24 + size * 0.07], fill=ACCENT)
    font = ImageFont.truetype(FONT, int(size * (0.17 if maskable else 0.19)))
    tw = d.textlength("GB", font=font)
    d.text(((size - tw) / 2, size * (0.70 if maskable else 0.72)), "GB", font=font, fill=LIGHT)
    img.save(out)


(PUBLIC / "icons").mkdir(parents=True, exist_ok=True)
icon(192, False, PUBLIC / "icons/icon-192.png")
icon(512, False, PUBLIC / "icons/icon-512.png")
icon(512, True, PUBLIC / "icons/maskable-512.png")
icon(180, True, PUBLIC / "icons/apple-touch-icon.png")
print("icons written to", PUBLIC / "icons")
