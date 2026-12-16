"""Original artwork for Electric Ride, drawn with cairo: shop signs, shop interiors seen
through the windows, the game logo and a fallback loading background.
Fonts: Montserrat and Anton (SIL Open Font License), shipped with the game."""
import math
import os
import random
import sys

import cairocffi as cairo

OUT = sys.argv[1] if len(sys.argv) > 1 else "out"
os.makedirs(OUT, exist_ok=True)
FONTDIR = os.path.join(os.path.dirname(OUT.rstrip("/")), "Fonts")


def hexc(h, a=1.0):
    h = h.lstrip("#")
    return (int(h[0:2], 16) / 255, int(h[2:4], 16) / 255, int(h[4:6], 16) / 255, a)


def rounded(ctx, x, y, w, h, r):
    ctx.new_sub_path()
    ctx.arc(x + w - r, y + r, r, -math.pi / 2, 0)
    ctx.arc(x + w - r, y + h - r, r, 0, math.pi / 2)
    ctx.arc(x + r, y + h - r, r, math.pi / 2, math.pi)
    ctx.arc(x + r, y + r, r, math.pi, 1.5 * math.pi)
    ctx.close_path()


def font(ctx, family, weight=cairo.FONT_WEIGHT_BOLD, slant=cairo.FONT_SLANT_NORMAL):
    ctx.select_font_face(family, slant, weight)


def text_w(ctx, s):
    return ctx.text_extents(s)[4]


def fit_text(ctx, s, family, weight, max_w, start):
    size = start
    font(ctx, family, weight)
    while size > 10:
        ctx.set_font_size(size)
        if text_w(ctx, s) <= max_w:
            break
        size -= 2
    return size


# ------------------------------------------------------------------ icons (unit box 0..1)

def icon_scooter(ctx):
    ctx.set_line_cap(cairo.LINE_CAP_ROUND)
    ctx.set_line_join(cairo.LINE_JOIN_ROUND)
    ctx.set_line_width(0.075)
    for cx in (0.22, 0.8):
        ctx.arc(cx, 0.78, 0.13, 0, 2 * math.pi)
        ctx.stroke()
    ctx.move_to(0.22, 0.78)
    ctx.line_to(0.32, 0.68)
    ctx.line_to(0.66, 0.68)
    ctx.line_to(0.8, 0.78)
    ctx.stroke()
    ctx.move_to(0.72, 0.7)
    ctx.line_to(0.6, 0.14)
    ctx.line_to(0.46, 0.14)
    ctx.stroke()


def icon_wrench(ctx):
    # open-end spanner: handle plus a jaw head with its opening on top
    ctx.save()
    ctx.translate(0.5, 0.5)
    ctx.rotate(math.pi / 4)
    rounded(ctx, -0.075, -0.12, 0.15, 0.56, 0.07)
    ctx.fill()
    ctx.move_to(-0.2, -0.1)
    ctx.line_to(-0.2, -0.36)
    ctx.line_to(-0.08, -0.46)
    ctx.line_to(-0.08, -0.28)
    ctx.line_to(0.08, -0.28)
    ctx.line_to(0.08, -0.46)
    ctx.line_to(0.2, -0.36)
    ctx.line_to(0.2, -0.1)
    ctx.close_path()
    ctx.fill()
    ctx.restore()


def icon_shirt(ctx):
    ctx.move_to(0.32, 0.14)
    ctx.line_to(0.12, 0.26)
    ctx.line_to(0.2, 0.44)
    ctx.line_to(0.3, 0.38)
    ctx.line_to(0.3, 0.88)
    ctx.line_to(0.7, 0.88)
    ctx.line_to(0.7, 0.38)
    ctx.line_to(0.8, 0.44)
    ctx.line_to(0.88, 0.26)
    ctx.line_to(0.68, 0.14)
    ctx.curve_to(0.62, 0.26, 0.38, 0.26, 0.32, 0.14)
    ctx.close_path()
    ctx.fill()


def icon_paw(ctx):
    ctx.save()
    ctx.translate(0.5, 0.64)
    ctx.scale(0.26, 0.2)
    ctx.arc(0, 0, 1, 0, 2 * math.pi)
    ctx.restore()
    ctx.fill()
    for x, y, r in ((0.24, 0.42, 0.085), (0.38, 0.24, 0.09), (0.62, 0.24, 0.09), (0.76, 0.42, 0.085)):
        ctx.save()
        ctx.translate(x, y)
        ctx.scale(r, r * 1.25)
        ctx.arc(0, 0, 1, 0, 2 * math.pi)
        ctx.restore()
        ctx.fill()


def icon_cup(ctx):
    ctx.set_line_width(0.07)
    ctx.set_line_cap(cairo.LINE_CAP_ROUND)
    ctx.move_to(0.18, 0.36)
    ctx.line_to(0.7, 0.36)
    ctx.line_to(0.64, 0.78)
    ctx.curve_to(0.62, 0.86, 0.26, 0.86, 0.24, 0.78)
    ctx.close_path()
    ctx.fill()
    ctx.arc(0.72, 0.52, 0.1, -math.pi / 2, math.pi / 2)
    ctx.stroke()
    for x in (0.32, 0.46, 0.58):
        ctx.move_to(x, 0.26)
        ctx.curve_to(x - 0.05, 0.2, x + 0.05, 0.16, x, 0.1)
        ctx.stroke()
    ctx.move_to(0.12, 0.92)
    ctx.line_to(0.78, 0.92)
    ctx.stroke()


def icon_bolt(ctx):
    ctx.move_to(0.58, 0.06)
    ctx.line_to(0.22, 0.56)
    ctx.line_to(0.46, 0.56)
    ctx.line_to(0.38, 0.94)
    ctx.line_to(0.78, 0.4)
    ctx.line_to(0.54, 0.4)
    ctx.close_path()
    ctx.fill()


def icon_box(ctx):
    ctx.set_line_width(0.06)
    ctx.set_line_join(cairo.LINE_JOIN_ROUND)
    ctx.move_to(0.5, 0.12)
    ctx.line_to(0.88, 0.3)
    ctx.line_to(0.88, 0.72)
    ctx.line_to(0.5, 0.9)
    ctx.line_to(0.12, 0.72)
    ctx.line_to(0.12, 0.3)
    ctx.close_path()
    ctx.stroke()
    ctx.move_to(0.12, 0.3)
    ctx.line_to(0.5, 0.48)
    ctx.line_to(0.88, 0.3)
    ctx.move_to(0.5, 0.48)
    ctx.line_to(0.5, 0.9)
    ctx.stroke()


def icon_spray(ctx):
    # spray can with a nozzle and a cloud of paint
    rounded(ctx, 0.3, 0.34, 0.3, 0.56, 0.06)
    ctx.fill()
    ctx.rectangle(0.36, 0.22, 0.18, 0.14)
    ctx.fill()
    ctx.rectangle(0.4, 0.14, 0.12, 0.08)
    ctx.fill()
    for (x, y, r) in ((0.66, 0.12, 0.035), (0.74, 0.2, 0.045), (0.84, 0.1, 0.03), (0.86, 0.26, 0.04), (0.72, 0.32, 0.03), (0.92, 0.18, 0.025)):
        ctx.arc(x, y, r, 0, 2 * math.pi)
        ctx.fill()


ICONS = {"scooter": icon_scooter, "wrench": icon_wrench, "shirt": icon_shirt, "paw": icon_paw,
         "cup": icon_cup, "bolt": icon_bolt, "box": icon_box, "spray": icon_spray}


def poster(fname, title, sub, accent, icon, bg="#0f1318", W=512, H=768):
    """Framed shop poster: gradient, a big icon in a halo, title and tagline."""
    s = cairo.ImageSurface(cairo.FORMAT_ARGB32, W, H)
    c = cairo.Context(s)
    a = hexc(accent)
    g = cairo.LinearGradient(0, 0, W, H)
    g.add_color_stop_rgb(0, *hexc(bg)[:3])
    g.add_color_stop_rgb(1, a[0] * 0.35, a[1] * 0.35, a[2] * 0.35)
    c.set_source(g)
    c.rectangle(0, 0, W, H)
    c.fill()
    # diagonal speed stripes
    c.set_source_rgba(a[0], a[1], a[2], 0.12)
    for i in range(6):
        x = -200 + i * 140
        c.move_to(x, H)
        c.line_to(x + 60, H)
        c.line_to(x + 60 + 420, 0)
        c.line_to(x + 420, 0)
        c.close_path()
        c.fill()
    # halo and icon
    rg = cairo.RadialGradient(W / 2, H * 0.4, 10, W / 2, H * 0.4, W * 0.45)
    rg.add_color_stop_rgba(0, a[0], a[1], a[2], 0.55)
    rg.add_color_stop_rgba(1, a[0], a[1], a[2], 0.0)
    c.set_source(rg)
    c.arc(W / 2, H * 0.4, W * 0.45, 0, 2 * math.pi)
    c.fill()
    c.save()
    size = W * 0.5
    c.translate(W / 2 - size / 2, H * 0.4 - size / 2)
    c.scale(size, size)
    c.set_source_rgb(1, 1, 1)
    ICONS[icon](c)
    c.restore()
    font(c, "Montserrat", cairo.FONT_WEIGHT_BOLD)
    c.set_source_rgb(1, 1, 1)
    fs = 64
    c.set_font_size(fs)
    while text_w(c, title) > W - 60 and fs > 30:
        fs -= 2
        c.set_font_size(fs)
    c.move_to((W - text_w(c, title)) / 2, H * 0.78)
    c.show_text(title)
    c.set_source_rgba(*a)
    c.rectangle(W / 2 - 50, H * 0.81, 100, 6)
    c.fill()
    font(c, "Montserrat", cairo.FONT_WEIGHT_NORMAL)
    c.set_source_rgba(1, 1, 1, 0.85)
    c.set_font_size(26)
    c.move_to((W - text_w(c, sub)) / 2, H * 0.88)
    c.show_text(sub)
    s.write_to_png(os.path.join(OUT, fname))


def floor_texture(fname, kind, W=512):
    """Tileable interior floors: large tiles, oak planks, polished concrete."""
    rnd = random.Random(7)
    s = cairo.ImageSurface(cairo.FORMAT_ARGB32, W, W)
    c = cairo.Context(s)
    if kind == "tiles":
        n = 2
        for i in range(n):
            for j in range(n):
                v = 0.86 + rnd.uniform(-0.03, 0.03)
                c.set_source_rgb(v, v, v * 0.99)
                c.rectangle(i * W / n, j * W / n, W / n, W / n)
                c.fill()
                for _ in range(60):
                    v2 = v + rnd.uniform(-0.05, 0.03)
                    c.set_source_rgba(v2, v2, v2, 0.18)
                    c.arc(i * W / n + rnd.uniform(0, W / n), j * W / n + rnd.uniform(0, W / n), rnd.uniform(4, 22), 0, 2 * math.pi)
                    c.fill()
        c.set_source_rgb(0.55, 0.55, 0.56)
        c.set_line_width(3)
        for k in range(n + 1):
            c.move_to(k * W / n, 0); c.line_to(k * W / n, W)
            c.move_to(0, k * W / n); c.line_to(W, k * W / n)
        c.stroke()
    elif kind == "planks":
        rows = 4
        h = W / rows
        for r in range(rows):
            off = (r * 0.37 % 1.0) * W
            for k in range(-1, 3):
                x0 = off + k * W * 0.62
                tone = rnd.uniform(-0.06, 0.06)
                c.set_source_rgb(0.62 + tone, 0.45 + tone * 0.8, 0.3 + tone * 0.6)
                c.rectangle(x0 % W - W if x0 % W > 0 else x0, r * h, W * 0.62, h)
                c.rectangle(x0 % W, r * h, W * 0.62, h)
                c.fill()
                for g_ in range(14):
                    y = r * h + rnd.uniform(4, h - 4)
                    c.set_source_rgba(0.35, 0.22, 0.12, rnd.uniform(0.06, 0.16))
                    c.set_line_width(rnd.uniform(1, 2.5))
                    c.move_to(x0 % W - 20, y)
                    c.curve_to(x0 % W + 80, y + rnd.uniform(-4, 4), x0 % W + 200, y + rnd.uniform(-4, 4), x0 % W + W * 0.62, y)
                    c.stroke()
                c.set_source_rgba(0.2, 0.12, 0.06, 0.55)
                c.rectangle(x0 % W, r * h, 2, h)
                c.fill()
            c.set_source_rgba(0.2, 0.12, 0.06, 0.6)
            c.rectangle(0, r * h, W, 2)
            c.fill()
    else:
        c.set_source_rgb(0.6, 0.61, 0.6)
        c.paint()
        for _ in range(420):
            v = rnd.uniform(0.48, 0.72)
            c.set_source_rgba(v, v, v * 1.01, 0.07)
            r = rnd.uniform(8, 60)
            x, y = rnd.uniform(0, W), rnd.uniform(0, W)
            for dx in (-W, 0, W):
                for dy in (-W, 0, W):
                    c.arc(x + dx, y + dy, r, 0, 2 * math.pi)
                    c.fill()
        c.set_source_rgba(0.35, 0.35, 0.36, 0.5)
        c.set_line_width(2)
        c.move_to(0, 1); c.line_to(W, 1); c.move_to(1, 0); c.line_to(1, W)
        c.stroke()
    s.write_to_png(os.path.join(OUT, fname))


def depot_board(fname, W=1280, H=640):
    """The jobs board behind the depot counter: today's runs, like a station departures board."""
    s = cairo.ImageSurface(cairo.FORMAT_ARGB32, W, H)
    c = cairo.Context(s)
    c.set_source_rgb(0.04, 0.05, 0.07)
    c.rectangle(0, 0, W, H)
    c.fill()
    c.set_source_rgba(*hexc("#a5b4c4"))
    c.rectangle(0, 0, W, 92)
    c.fill()
    font(c, "Montserrat", cairo.FONT_WEIGHT_BOLD)
    c.set_font_size(52)
    c.set_source_rgb(0.04, 0.05, 0.07)
    c.move_to(36, 66)
    c.show_text("COURSES DU JOUR")
    c.set_font_size(30)
    w = text_w(c, "DÉPÔT LIVRAISONS")
    c.move_to(W - 36 - w, 60)
    c.show_text("DÉPÔT LIVRAISONS")
    rows = [("COLIS", "#1f7ad9", "12 rue des Lilas", "2,1 km", "55 €"),
            ("REPAS", "#d9661f", "Café du Parc  >  4 boulevard Est", "1,4 km", "65 €"),
            ("EXPRESS", "#c7263f", "7 rue du Nord", "1,8 km", "90 €"),
            ("TOURNÉE", "#7340d9", "3 adresses", "3,2 km", "85 €"),
            ("COLIS", "#1f7ad9", "9 allée du Stade", "2,6 km", "60 €")]
    y = 120
    for kind, col, dest, dist, pay in rows:
        c.set_source_rgba(1, 1, 1, 0.05)
        rounded(c, 24, y, W - 48, 86, 14)
        c.fill()
        c.set_source_rgba(*hexc(col))
        rounded(c, 40, y + 18, 190, 50, 10)
        c.fill()
        c.set_source_rgb(1, 1, 1)
        c.set_font_size(28)
        font(c, "Montserrat", cairo.FONT_WEIGHT_BOLD)
        tw = text_w(c, kind)
        c.move_to(135 - tw / 2, y + 53)
        c.show_text(kind)
        font(c, "Montserrat", cairo.FONT_WEIGHT_NORMAL)
        c.set_font_size(34)
        c.move_to(262, y + 56)
        c.show_text(dest)
        c.set_source_rgba(1, 1, 1, 0.6)
        c.set_font_size(30)
        c.move_to(W - 330, y + 55)
        c.show_text(dist)
        font(c, "Montserrat", cairo.FONT_WEIGHT_BOLD)
        c.set_source_rgb(1.0, 0.82, 0.25)
        c.set_font_size(36)
        tw = text_w(c, pay)
        c.move_to(W - 60 - tw, y + 57)
        c.show_text(pay)
        y += 100
    s.write_to_png(os.path.join(OUT, fname))


# ------------------------------------------------------------------ shop signs

def sign(fname, name, sub, accent, icon, bg="#101418"):
    W, H = 1024, 256
    s = cairo.ImageSurface(cairo.FORMAT_ARGB32, W, H)
    c = cairo.Context(s)
    # panel with a subtle vertical gradient
    g = cairo.LinearGradient(0, 0, 0, H)
    base = hexc(bg)
    g.add_color_stop_rgb(0, base[0] + 0.07, base[1] + 0.07, base[2] + 0.08)
    g.add_color_stop_rgb(1, base[0], base[1], base[2])
    c.set_source(g)
    c.rectangle(0, 0, W, H)
    c.fill()
    # accent bar at the bottom and thin frame
    c.set_source_rgba(*hexc(accent))
    c.rectangle(0, H - 14, W, 14)
    c.fill()
    c.set_source_rgba(1, 1, 1, 0.12)
    c.set_line_width(4)
    c.rectangle(2, 2, W - 4, H - 4)
    c.stroke()
    # icon in an accent disc
    cx, cy, r = 128, 118, 84
    c.set_source_rgba(*hexc(accent))
    c.arc(cx, cy, r, 0, 2 * math.pi)
    c.fill()
    c.save()
    c.translate(cx - r * 0.62, cy - r * 0.62)
    c.scale(r * 1.24, r * 1.24)
    c.set_source_rgba(*hexc(bg))
    ICONS[icon](c)
    c.restore()
    # name and subtitle
    x0 = 250
    size = fit_text(c, name, "Montserrat", cairo.FONT_WEIGHT_BOLD, W - x0 - 40, 104)
    c.set_font_size(size)
    font(c, "Montserrat", cairo.FONT_WEIGHT_BOLD)
    c.set_source_rgb(1, 1, 1)
    c.move_to(x0, 132)
    c.show_text(name)
    font(c, "Montserrat", cairo.FONT_WEIGHT_NORMAL)
    c.set_font_size(40)
    c.set_source_rgba(*hexc(accent))
    c.move_to(x0 + 4, 196)
    c.show_text(sub.upper())
    s.write_to_png(os.path.join(OUT, fname))


# ------------------------------------------------------------------ shop interiors (seen through glass)

def interior_base(c, W, H, wall, floor, light=(1, 0.97, 0.9)):
    # back wall
    c.set_source_rgba(*hexc(wall))
    c.rectangle(0, 0, W, H)
    c.fill()
    # floor (perspective band)
    g = cairo.LinearGradient(0, H * 0.72, 0, H)
    f = hexc(floor)
    g.add_color_stop_rgb(0, f[0] * 0.8, f[1] * 0.8, f[2] * 0.8)
    g.add_color_stop_rgb(1, f[0], f[1], f[2])
    c.set_source(g)
    c.rectangle(0, H * 0.72, W, H * 0.28)
    c.fill()
    # ceiling with light strips
    c.set_source_rgba(0.12, 0.12, 0.13, 1)
    c.rectangle(0, 0, W, H * 0.09)
    c.fill()
    for i in range(6):
        x = 40 + i * (W - 80) / 5 - 60
        c.set_source_rgba(light[0], light[1], light[2], 1)
        rounded(c, x, H * 0.04, 120, 10, 5)
        c.fill()
        # soft cone of light on the wall
        rg = cairo.RadialGradient(x + 60, H * 0.08, 5, x + 60, H * 0.35, 260)
        rg.add_color_stop_rgba(0, light[0], light[1], light[2], 0.35)
        rg.add_color_stop_rgba(1, light[0], light[1], light[2], 0)
        c.set_source(rg)
        c.rectangle(0, 0, W, H)
        c.fill()


def draw_scooter_side(c, x, y, s, color):
    c.save()
    c.translate(x, y)
    c.scale(s, s)
    c.set_line_cap(cairo.LINE_CAP_ROUND)
    c.set_source_rgba(0.08, 0.08, 0.09, 1)
    for cx in (0.0, 1.0):
        c.arc(cx, 0, 0.17, 0, 2 * math.pi)
        c.fill()
    c.set_source_rgba(0.5, 0.5, 0.52, 1)
    for cx in (0.0, 1.0):
        c.arc(cx, 0, 0.07, 0, 2 * math.pi)
        c.fill()
    c.set_source_rgba(*color)
    rounded(c, 0.08, -0.17, 0.78, 0.08, 0.03)
    c.fill()
    c.set_line_width(0.05)
    c.move_to(0.95, -0.05)
    c.line_to(0.84, -1.05)
    c.stroke()
    c.set_source_rgba(0.1, 0.1, 0.1, 1)
    c.move_to(0.72, -1.05)
    c.line_to(0.96, -1.05)
    c.stroke()
    c.restore()


def interior_showroom(fname):
    W, H = 1024, 512
    s = cairo.ImageSurface(cairo.FORMAT_RGB24, W, H)
    c = cairo.Context(s)
    interior_base(c, W, H, "#e9ecef", "#cfd4d8")
    # green brand wall and posters
    c.set_source_rgba(*hexc("#1fbf6c"))
    c.rectangle(0, H * 0.18, W, 18)
    c.fill()
    for i, col in enumerate(("#1d2430", "#283445", "#1d2430")):
        x = 120 + i * 300
        c.set_source_rgba(*hexc(col))
        rounded(c, x, 120, 170, 120, 8)
        c.fill()
        draw_scooter_side(c, x + 40, 215, 90, hexc("#3ddc85"))
    # podiums with scooters
    for i in range(4):
        x = 60 + i * 245
        c.set_source_rgba(1, 1, 1, 1)
        c.save()
        c.translate(x + 85, 448)
        c.scale(110, 22)
        c.arc(0, 0, 1, 0, 2 * math.pi)
        c.restore()
        c.fill()
        cols = ("#3ddc85", "#ff7a1a", "#3aa0ff", "#e5354d")
        draw_scooter_side(c, x + 20, 425, 130, hexc(cols[i]))
    s.write_to_png(os.path.join(OUT, fname))


def interior_workshop(fname):
    W, H = 1024, 512
    s = cairo.ImageSurface(cairo.FORMAT_RGB24, W, H)
    c = cairo.Context(s)
    interior_base(c, W, H, "#3a3f45", "#5b5f63", light=(1, 0.92, 0.8))
    # pegboard with tools
    c.set_source_rgba(0.55, 0.42, 0.28, 1)
    c.rectangle(60, 110, 420, 200)
    c.fill()
    rnd = random.Random(3)
    for i in range(14):
        x = 80 + (i % 7) * 58
        y = 130 + (i // 7) * 90
        c.set_source_rgba(0.75, 0.76, 0.78, 1)
        c.rectangle(x, y, 10 + rnd.random() * 10, 50 + rnd.random() * 20)
        c.fill()
        c.set_source_rgba(0.85, 0.2, 0.15, 1)
        c.rectangle(x - 4, y + 48, 18, 22)
        c.fill()
    # tyre rack
    for i in range(5):
        c.set_source_rgba(0.06, 0.06, 0.06, 1)
        c.arc(600 + i * 75, 220, 34, 0, 2 * math.pi)
        c.fill()
        c.set_source_rgba(0.35, 0.36, 0.38, 1)
        c.arc(600 + i * 75, 220, 14, 0, 2 * math.pi)
        c.fill()
    c.set_source_rgba(0.6, 0.6, 0.62, 1)
    c.rectangle(560, 258, 380, 10)
    c.fill()
    # workbench and a scooter on a stand
    c.set_source_rgba(0.2, 0.22, 0.24, 1)
    c.rectangle(40, 360, 460, 22)
    c.fill()
    c.rectangle(60, 382, 16, 80)
    c.rectangle(470, 382, 16, 80)
    c.fill()
    draw_scooter_side(c, 600, 430, 150, hexc("#ff7a1a"))
    s.write_to_png(os.path.join(OUT, fname))


def interior_clothes(fname):
    W, H = 1024, 512
    s = cairo.ImageSurface(cairo.FORMAT_RGB24, W, H)
    c = cairo.Context(s)
    interior_base(c, W, H, "#f3ede6", "#b98f63")
    rnd = random.Random(7)
    palette = ["#1c1c1c", "#e5354d", "#2d5bd7", "#f2c84b", "#ffffff", "#3ddc85", "#7a4bd1", "#ff8a3d", "#8a8f99"]
    for rack in range(3):
        x0 = 70 + rack * 320
        c.set_source_rgba(0.25, 0.25, 0.27, 1)
        c.rectangle(x0, 170, 250, 6)
        c.fill()
        c.rectangle(x0 + 10, 170, 6, 280)
        c.rectangle(x0 + 234, 170, 6, 280)
        c.fill()
        for k in range(9):
            col = hexc(rnd.choice(palette))
            x = x0 + 18 + k * 25
            c.set_source_rgba(*col)
            c.move_to(x, 182)
            c.line_to(x + 30, 182)
            c.line_to(x + 34, 330 + rnd.random() * 40)
            c.line_to(x - 4, 330 + rnd.random() * 40)
            c.close_path()
            c.fill()
            c.set_source_rgba(0, 0, 0, 0.18)
            c.rectangle(x + 26, 182, 4, 150)
            c.fill()
    # mannequin silhouettes
    for x in (300, 700):
        c.set_source_rgba(0.85, 0.85, 0.86, 1)
        c.arc(x, 105, 18, 0, 2 * math.pi)
        c.fill()
    s.write_to_png(os.path.join(OUT, fname))


def interior_pets(fname):
    W, H = 1024, 512
    s = cairo.ImageSurface(cairo.FORMAT_RGB24, W, H)
    c = cairo.Context(s)
    interior_base(c, W, H, "#dff1f7", "#c8b08a")
    # aquariums
    for i in range(3):
        x = 70 + i * 230
        g = cairo.LinearGradient(0, 140, 0, 300)
        g.add_color_stop_rgb(0, 0.35, 0.78, 0.95)
        g.add_color_stop_rgb(1, 0.05, 0.4, 0.62)
        c.set_source(g)
        c.rectangle(x, 140, 200, 150)
        c.fill()
        rnd = random.Random(i)
        for k in range(6):
            fx, fy = x + 20 + rnd.random() * 160, 160 + rnd.random() * 110
            c.set_source_rgba(1, 0.55 + rnd.random() * 0.3, 0.1, 1)
            c.save()
            c.translate(fx, fy)
            c.scale(12, 6)
            c.arc(0, 0, 1, 0, 2 * math.pi)
            c.restore()
            c.fill()
        c.set_source_rgba(0.1, 0.55, 0.25, 1)
        for k in range(4):
            c.rectangle(x + 20 + k * 50, 250, 8, 40)
            c.fill()
        c.set_source_rgba(0.2, 0.2, 0.22, 1)
        c.rectangle(x - 6, 290, 212, 14)
        c.fill()
    # shelves with bags and a cat tree
    c.set_source_rgba(0.55, 0.38, 0.22, 1)
    c.rectangle(780, 120, 18, 330)
    c.fill()
    for y, w in ((160, 160), (260, 140), (360, 170)):
        c.rectangle(740, y, w, 22)
        c.fill()
    for i in range(6):
        c.set_source_rgba(*hexc(["#3aa0ff", "#f2c84b", "#e5354d"][i % 3]))
        rounded(c, 80 + i * 105, 360, 80, 95, 10)
        c.fill()
    s.write_to_png(os.path.join(OUT, fname))


def interior_cafe(fname):
    W, H = 1024, 512
    s = cairo.ImageSurface(cairo.FORMAT_RGB24, W, H)
    c = cairo.Context(s)
    interior_base(c, W, H, "#5a3b28", "#3b2a1f", light=(1, 0.82, 0.55))
    # pendant lamps
    for i in range(5):
        x = 110 + i * 200
        c.set_source_rgba(0.1, 0.1, 0.1, 1)
        c.rectangle(x - 1, 40, 2, 90)
        c.fill()
        c.set_source_rgba(1, 0.8, 0.45, 1)
        c.move_to(x - 30, 150)
        c.line_to(x + 30, 150)
        c.line_to(x + 12, 125)
        c.line_to(x - 12, 125)
        c.close_path()
        c.fill()
    # shelves with jars and the counter
    for y in (190, 250):
        c.set_source_rgba(0.75, 0.6, 0.42, 1)
        c.rectangle(80, y, 860, 10)
        c.fill()
        for k in range(14):
            c.set_source_rgba(0.95, 0.92, 0.85, 1)
            rounded(c, 95 + k * 60, y - 38, 34, 38, 6)
            c.fill()
    c.set_source_rgba(0.2, 0.14, 0.1, 1)
    c.rectangle(60, 330, 900, 130)
    c.fill()
    c.set_source_rgba(0.85, 0.75, 0.6, 1)
    c.rectangle(50, 318, 920, 16)
    c.fill()
    c.set_source_rgba(0.75, 0.75, 0.78, 1)
    rounded(c, 640, 250, 140, 70, 8)
    c.fill()
    s.write_to_png(os.path.join(OUT, fname))


def interior_depot(fname):
    W, H = 1024, 512
    s = cairo.ImageSurface(cairo.FORMAT_RGB24, W, H)
    c = cairo.Context(s)
    interior_base(c, W, H, "#9aa1a8", "#6d7176")
    for i in range(4):
        x = 40 + i * 250
        c.set_source_rgba(0.15, 0.35, 0.7, 1)
        c.rectangle(x, 120, 10, 330)
        c.rectangle(x + 200, 120, 10, 330)
        c.fill()
        c.set_source_rgba(0.95, 0.55, 0.1, 1)
        for y in (200, 300, 400):
            c.rectangle(x, y, 210, 10)
            c.fill()
        rnd = random.Random(i)
        for y in (200, 300, 400):
            xx = x + 14
            while xx < x + 190:
                w = 30 + rnd.random() * 40
                h = 30 + rnd.random() * 45
                c.set_source_rgba(0.72 + rnd.random() * 0.1, 0.55 + rnd.random() * 0.08, 0.35, 1)
                c.rectangle(xx, y - h, w, h)
                c.fill()
                xx += w + 6
    s.write_to_png(os.path.join(OUT, fname))


# ------------------------------------------------------------------ logo

def logo(fname):
    W, H = 2048, 640
    s = cairo.ImageSurface(cairo.FORMAT_ARGB32, W, H)
    c = cairo.Context(s)
    title = "ELECTRIC RIDE"
    font(c, "Anton", cairo.FONT_WEIGHT_NORMAL)
    c.set_font_size(330)
    tw = text_w(c, title)
    x = (W - tw) / 2 + 30
    y = 400
    skew = cairo.Matrix(1, 0, -0.18, 1, 0, 0)
    # glow
    for r, a in ((26, 0.06), (18, 0.08), (11, 0.12), (6, 0.2)):
        c.save()
        c.translate(x, y)
        c.transform(skew)
        c.move_to(0, 0)
        c.text_path(title)
        c.restore()
        c.set_source_rgba(0.24, 0.86, 0.52, a)
        c.set_line_width(r * 2)
        c.set_line_join(cairo.LINE_JOIN_ROUND)
        c.stroke()
    # body with a white-to-mint gradient and dark outline
    c.save()
    c.translate(x, y)
    c.transform(skew)
    c.move_to(0, 0)
    c.text_path(title)
    c.restore()
    g = cairo.LinearGradient(0, y - 260, 0, y)
    g.add_color_stop_rgb(0, 1, 1, 1)
    g.add_color_stop_rgb(0.55, 0.9, 1, 0.95)
    g.add_color_stop_rgb(1, 0.45, 0.95, 0.68)
    c.set_source(g)
    c.fill_preserve()
    c.set_source_rgba(0.02, 0.08, 0.06, 0.9)
    c.set_line_width(6)
    c.stroke()
    # speed lines on the left
    c.set_source_rgba(0.24, 0.86, 0.52, 0.9)
    for i, (yy, ln) in enumerate(((180, 160), (250, 230), (320, 130))):
        rounded(c, x - 60 - ln, yy, ln, 16, 8)
        c.fill()
    # subtitle
    font(c, "Montserrat", cairo.FONT_WEIGHT_BOLD)
    c.set_font_size(84)
    sub = "S I M U L A T O R"
    sw = text_w(c, sub)
    c.set_source_rgba(1, 1, 1, 0.95)
    c.move_to((W - sw) / 2, 540)
    c.show_text(sub)
    c.set_source_rgba(0.24, 0.86, 0.52, 1)
    c.rectangle((W - sw) / 2 - 140, 512, 100, 8)
    c.rectangle((W + sw) / 2 + 40, 512, 100, 8)
    c.fill()
    s.write_to_png(os.path.join(OUT, fname))


# ------------------------------------------------------------------ fallback loading background

def loading_bg(fname):
    W, H = 1920, 1080
    s = cairo.ImageSurface(cairo.FORMAT_RGB24, W, H)
    c = cairo.Context(s)
    g = cairo.LinearGradient(0, 0, 0, H)
    g.add_color_stop_rgb(0, 0.05, 0.08, 0.2)
    g.add_color_stop_rgb(0.45, 0.32, 0.22, 0.42)
    g.add_color_stop_rgb(0.62, 0.95, 0.52, 0.3)
    g.add_color_stop_rgb(0.7, 1.0, 0.76, 0.45)
    g.add_color_stop_rgb(1, 0.06, 0.06, 0.08)
    c.set_source(g)
    c.rectangle(0, 0, W, H)
    c.fill()
    # sun
    rg = cairo.RadialGradient(W * 0.62, H * 0.66, 10, W * 0.62, H * 0.66, 420)
    rg.add_color_stop_rgba(0, 1, 0.95, 0.75, 1)
    rg.add_color_stop_rgba(0.15, 1, 0.8, 0.45, 0.9)
    rg.add_color_stop_rgba(1, 1, 0.6, 0.3, 0)
    c.set_source(rg)
    c.rectangle(0, 0, W, H)
    c.fill()
    rnd = random.Random(11)
    horizon = H * 0.72
    # far skyline then near buildings with lit windows
    for layer, (col, hmin, hmax, wmin, wmax) in enumerate(((0.32, 120, 380, 60, 140), (0.16, 80, 300, 90, 200))):
        x = -50
        while x < W + 50:
            w = rnd.uniform(wmin, wmax)
            h = rnd.uniform(hmin, hmax)
            c.set_source_rgba(col * 0.7, col * 0.55, col * 0.8, 1)
            c.rectangle(x, horizon - h, w, h)
            c.fill()
            if layer == 1:
                for wy in range(int(horizon - h + 20), int(horizon - 20), 26):
                    for wx in range(int(x + 10), int(x + w - 14), 22):
                        if rnd.random() < 0.35:
                            c.set_source_rgba(1, 0.82, 0.5, rnd.uniform(0.5, 0.95))
                            c.rectangle(wx, wy, 10, 12)
                            c.fill()
            x += w + rnd.uniform(4, 30)
    # tree line
    c.set_source_rgba(0.04, 0.08, 0.06, 1)
    for i in range(80):
        x = i * 26 + rnd.uniform(-10, 10)
        r = rnd.uniform(26, 50)
        c.arc(x, horizon - r * 0.4, r, 0, 2 * math.pi)
        c.fill()
    c.rectangle(0, horizon - 10, W, H - horizon + 10)
    c.fill()
    # road in perspective with light trails
    vx, vy = W * 0.62, horizon
    c.set_source_rgba(0.09, 0.09, 0.1, 1)
    c.move_to(vx - 20, vy)
    c.line_to(vx + 20, vy)
    c.line_to(W * 1.15, H)
    c.line_to(-W * 0.05, H)
    c.close_path()
    c.fill()
    for col, off in (((0.24, 0.86, 0.52), -0.18), ((1, 0.35, 0.3), 0.2)):
        c.set_source_rgba(col[0], col[1], col[2], 0.85)
        c.set_line_width(7)
        c.move_to(vx + off * 30, vy + 4)
        c.line_to(W * (0.5 + off * 1.4), H)
        c.stroke()
    s.write_to_png(os.path.join(OUT, fname))


def ui_icon(fname, kind, size=128):
    s = cairo.ImageSurface(cairo.FORMAT_ARGB32, size, size)
    c = cairo.Context(s)
    c.scale(size, size)
    c.set_source_rgba(1, 1, 1, 1)
    c.set_line_cap(cairo.LINE_CAP_ROUND)
    c.set_line_join(cairo.LINE_JOIN_ROUND)
    if kind == "profile":
        c.arc(0.5, 0.36, 0.17, 0, 2 * math.pi)
        c.fill()
        c.move_to(0.16, 0.86)
        c.curve_to(0.18, 0.6, 0.82, 0.6, 0.84, 0.86)
        c.close_path()
        c.fill()
    elif kind == "settings":
        c.translate(0.5, 0.5)
        for i in range(8):
            c.save()
            c.rotate(i * math.pi / 4)
            rounded(c, -0.07, -0.42, 0.14, 0.2, 0.03)
            c.fill()
            c.restore()
        c.arc(0, 0, 0.27, 0, 2 * math.pi)
        c.fill()
        c.set_operator(cairo.OPERATOR_CLEAR)
        c.arc(0, 0, 0.12, 0, 2 * math.pi)
        c.fill()
    elif kind == "phone":
        rounded(c, 0.27, 0.08, 0.46, 0.84, 0.08)
        c.fill()
        c.set_operator(cairo.OPERATOR_CLEAR)
        rounded(c, 0.33, 0.17, 0.34, 0.6, 0.03)
        c.fill()
        c.arc(0.5, 0.84, 0.035, 0, 2 * math.pi)
        c.fill()
    elif kind == "close":
        c.set_line_width(0.12)
        c.move_to(0.26, 0.26)
        c.line_to(0.74, 0.74)
        c.move_to(0.74, 0.26)
        c.line_to(0.26, 0.74)
        c.stroke()
    elif kind == "coin":
        c.arc(0.5, 0.5, 0.44, 0, 2 * math.pi)
        c.fill()
        c.set_source_rgba(0, 0, 0, 0.75)
        font(c, "Montserrat", cairo.FONT_WEIGHT_BOLD)
        c.set_font_size(0.62)
        w = text_w(c, "€")
        c.move_to(0.5 - w / 2, 0.72)
        c.show_text("€")
    elif kind == "battery":
        c.set_line_width(0.07)
        rounded(c, 0.1, 0.28, 0.72, 0.44, 0.07)
        c.stroke()
        c.rectangle(0.84, 0.4, 0.08, 0.2)
        c.fill()
        c.rectangle(0.19, 0.37, 0.34, 0.26)
        c.fill()
    elif kind == "arrow":
        # navigation arrow pointing up (rotated by the HUD towards the GPS destination)
        c.move_to(0.5, 0.1)
        c.line_to(0.84, 0.84)
        c.line_to(0.5, 0.66)
        c.line_to(0.16, 0.84)
        c.close_path()
        c.fill()
    elif kind == "sprint":
        # a runner in full stride, leaning forward, with speed lines
        c.set_line_width(0.085)
        c.arc(0.62, 0.17, 0.085, 0, 2 * math.pi)
        c.fill()
        c.move_to(0.57, 0.3)
        c.line_to(0.47, 0.55)                    # torso
        c.stroke()
        c.move_to(0.56, 0.34)
        c.line_to(0.72, 0.44)
        c.line_to(0.82, 0.34)                    # front arm
        c.move_to(0.55, 0.34)
        c.line_to(0.4, 0.38)
        c.line_to(0.32, 0.48)                    # back arm
        c.move_to(0.47, 0.55)
        c.line_to(0.62, 0.66)
        c.line_to(0.6, 0.86)                     # front leg
        c.move_to(0.47, 0.55)
        c.line_to(0.36, 0.7)
        c.line_to(0.2, 0.74)                     # back leg
        c.stroke()
        c.set_line_width(0.05)
        for y, x0 in ((0.32, 0.06), (0.47, 0.1), (0.62, 0.04)):
            c.move_to(x0, y)
            c.line_to(x0 + 0.16, y)
        c.stroke()
    elif kind == "garage":
        # open-end wrench across a scooter wheel silhouette
        c.set_line_width(0.07)
        c.arc(0.34, 0.66, 0.2, 0, 2 * math.pi)
        c.stroke()
        c.arc(0.34, 0.66, 0.05, 0, 2 * math.pi)
        c.fill()
        c.save()
        c.translate(0.6, 0.42)
        c.rotate(-math.pi / 4)
        rounded(c, -0.055, -0.06, 0.11, 0.42, 0.05)
        c.fill()
        c.arc(0, -0.08, 0.13, 0, 2 * math.pi)
        c.fill()
        c.set_operator(cairo.OPERATOR_CLEAR)
        c.rectangle(-0.045, -0.24, 0.09, 0.14)
        c.fill()
        c.restore()
    elif kind in ("man", "woman"):
        # bust silhouette: head, neck and shoulders (the woman with long hair and narrower shoulders)
        woman = kind == "woman"
        if woman:
            c.move_to(0.3, 0.52)
            c.curve_to(0.24, 0.2, 0.36, 0.08, 0.5, 0.08)
            c.curve_to(0.64, 0.08, 0.76, 0.2, 0.7, 0.52)
            c.close_path()
            c.fill()
        c.save()
        c.translate(0.5, 0.33)
        c.scale(0.15, 0.18)
        c.arc(0, 0, 1, 0, 2 * math.pi)
        c.restore()
        c.fill()
        c.rectangle(0.45, 0.45, 0.1, 0.1)
        c.fill()
        sh = 0.3 if woman else 0.36
        c.move_to(0.5 - sh, 0.92)
        c.curve_to(0.5 - sh, 0.62, 0.44, 0.56, 0.5, 0.56)
        c.curve_to(0.56, 0.56, 0.5 + sh, 0.62, 0.5 + sh, 0.92)
        c.close_path()
        c.fill()
    elif kind == "dice":
        rounded(c, 0.14, 0.14, 0.72, 0.72, 0.14)
        c.fill()
        c.set_operator(cairo.OPERATOR_CLEAR)
        for (x, y) in ((0.32, 0.32), (0.5, 0.5), (0.68, 0.68), (0.68, 0.32), (0.32, 0.68)):
            c.arc(x, y, 0.065, 0, 2 * math.pi)
            c.fill()
    elif kind == "check":
        c.set_line_width(0.14)
        c.move_to(0.2, 0.52)
        c.line_to(0.42, 0.74)
        c.line_to(0.82, 0.28)
        c.stroke()
    s.write_to_png(os.path.join(OUT, fname))


def road_sign(fname, kind, size=256):
    """Original road signs. The drawing fills the polygon used by the game mesh:
    circle / octagon / triangle / square inscribed in the unit square (y down here)."""
    s = cairo.ImageSurface(cairo.FORMAT_ARGB32, size, size)
    c = cairo.Context(s)
    c.scale(size, size)
    c.set_source_rgb(0.75, 0.76, 0.78)          # metal outside the sign shape
    c.paint()

    def poly(n, start_deg, r=0.5):
        c.new_path()
        for k in range(n):
            a = math.radians(start_deg + 360.0 * k / n)
            c.line_to(0.5 + r * math.cos(a), 0.5 - r * math.sin(a))
        c.close_path()

    def center_text(t, y, sz, rgb, family="Montserrat"):
        font(c, family, cairo.FONT_WEIGHT_BOLD)
        c.set_font_size(sz)
        c.set_source_rgb(*rgb)
        c.move_to(0.5 - text_w(c, t) / 2, y)
        c.show_text(t)
    if kind == "limit30":
        c.arc(0.5, 0.5, 0.5, 0, 2 * math.pi)
        c.set_source_rgb(0.8, 0.07, 0.09)
        c.fill()
        c.arc(0.5, 0.5, 0.38, 0, 2 * math.pi)
        c.set_source_rgb(0.97, 0.97, 0.96)
        c.fill()
        center_text("30", 0.66, 0.44, (0.05, 0.05, 0.06))
    elif kind == "cycle":
        c.arc(0.5, 0.5, 0.5, 0, 2 * math.pi)
        c.set_source_rgb(0.07, 0.3, 0.72)
        c.fill()
        c.arc(0.5, 0.5, 0.465, 0, 2 * math.pi)
        c.set_source_rgb(0.97, 0.97, 0.96)
        c.set_line_width(0.02)
        c.stroke()
        c.save()
        c.translate(0.2, 0.22)
        c.scale(0.6, 0.6)
        c.set_source_rgb(0.97, 0.97, 0.96)
        icon_scooter(c)
        c.restore()
    elif kind == "stop":
        poly(8, 22.5)
        c.set_source_rgb(0.97, 0.97, 0.96)
        c.fill()
        poly(8, 22.5, 0.46)
        c.set_source_rgb(0.78, 0.06, 0.08)
        c.fill()
        center_text("STOP", 0.6, 0.27, (0.97, 0.97, 0.96))
    elif kind == "yield":
        poly(3, 270)
        c.set_source_rgb(0.8, 0.07, 0.09)
        c.fill()
        poly(3, 270, 0.3)
        c.set_source_rgb(0.97, 0.97, 0.96)
        c.fill()
    elif kind == "parking":
        poly(4, 45, 0.7071)
        c.set_source_rgb(0.07, 0.3, 0.72)
        c.fill()
        rounded(c, 0.05, 0.05, 0.9, 0.9, 0.06)
        c.set_source_rgb(0.97, 0.97, 0.96)
        c.set_line_width(0.025)
        c.stroke()
        center_text("P", 0.56, 0.48, (0.97, 0.97, 0.96))
        c.save()
        c.translate(0.3, 0.6)
        c.scale(0.4, 0.4)
        c.set_source_rgb(0.97, 0.97, 0.96)
        icon_scooter(c)
        c.restore()
    s.write_to_png(os.path.join(OUT, fname))


APP_COLORS = {
    "scooter": ((0.16, 0.86, 0.55), (0.05, 0.55, 0.42)),
    "missions": ((1.0, 0.72, 0.2), (0.93, 0.42, 0.1)),
    "map": ((0.3, 0.72, 1.0), (0.12, 0.38, 0.9)),
    "profile": ((0.72, 0.5, 1.0), (0.45, 0.25, 0.85)),
    "shops": ((1.0, 0.42, 0.6), (0.85, 0.18, 0.38)),
    "settings": ((0.62, 0.66, 0.72), (0.32, 0.35, 0.42)),
    "admin": ((0.2, 0.17, 0.1), (0.05, 0.045, 0.04)),
}


def app_icon(fname, kind, size=192):
    """Phone app icon: rounded square with a vertical gradient, soft top light and a white glyph."""
    s = cairo.ImageSurface(cairo.FORMAT_ARGB32, size, size)
    c = cairo.Context(s)
    c.scale(size, size)
    top, bottom = APP_COLORS[kind]
    g = cairo.LinearGradient(0, 0, 0, 1)
    g.add_color_stop_rgb(0, *top)
    g.add_color_stop_rgb(1, *bottom)
    rounded(c, 0.02, 0.02, 0.96, 0.96, 0.24)
    c.set_source(g)
    c.fill_preserve()
    c.save()
    c.clip()
    hl = cairo.LinearGradient(0, 0, 0, 0.55)
    hl.add_color_stop_rgba(0, 1, 1, 1, 0.28)
    hl.add_color_stop_rgba(1, 1, 1, 1, 0.0)
    c.rectangle(0, 0, 1, 0.55)
    c.set_source(hl)
    c.fill()
    c.restore()
    c.set_source_rgb(1, 1, 1)
    c.set_line_cap(cairo.LINE_CAP_ROUND)
    c.set_line_join(cairo.LINE_JOIN_ROUND)
    c.save()
    c.translate(0.2, 0.2)
    c.scale(0.6, 0.6)
    if kind == "scooter":
        icon_scooter(c)
    elif kind == "missions":
        icon_box(c)
    elif kind == "map":
        c.set_line_width(0.07)
        c.move_to(0.08, 0.22); c.line_to(0.36, 0.12); c.line_to(0.64, 0.22); c.line_to(0.92, 0.12)
        c.line_to(0.92, 0.78); c.line_to(0.64, 0.88); c.line_to(0.36, 0.78); c.line_to(0.08, 0.88); c.close_path()
        c.stroke()
        c.move_to(0.36, 0.14); c.line_to(0.36, 0.78); c.move_to(0.64, 0.22); c.line_to(0.64, 0.86)
        c.stroke()
        c.arc(0.64, 0.42, 0.13, math.pi, 2 * math.pi)
        c.line_to(0.64, 0.68)
        c.close_path()
        c.fill()
        c.set_source_rgb(*bottom)
        c.arc(0.64, 0.42, 0.05, 0, 2 * math.pi)
        c.fill()
    elif kind == "profile":
        c.arc(0.5, 0.33, 0.19, 0, 2 * math.pi)
        c.fill()
        c.move_to(0.12, 0.9)
        c.curve_to(0.14, 0.58, 0.86, 0.58, 0.88, 0.9)
        c.close_path()
        c.fill()
    elif kind == "shops":
        c.set_line_width(0.07)
        rounded(c, 0.14, 0.32, 0.72, 0.6, 0.06)
        c.fill()
        c.move_to(0.32, 0.36); c.curve_to(0.32, 0.04, 0.68, 0.04, 0.68, 0.36)
        c.stroke()
        c.set_source_rgb(*bottom)
        c.arc(0.36, 0.48, 0.035, 0, 2 * math.pi); c.fill()
        c.arc(0.64, 0.48, 0.035, 0, 2 * math.pi); c.fill()
    elif kind == "admin":
        # gold crown with three jewels (only on the owner's phone)
        gold = cairo.LinearGradient(0, 0.15, 0, 0.9)
        gold.add_color_stop_rgb(0, 1.0, 0.86, 0.42)
        gold.add_color_stop_rgb(1, 0.83, 0.55, 0.12)
        c.set_source(gold)
        c.move_to(0.08, 0.3); c.line_to(0.3, 0.55); c.line_to(0.5, 0.18); c.line_to(0.7, 0.55); c.line_to(0.92, 0.3)
        c.line_to(0.82, 0.76); c.line_to(0.18, 0.76); c.close_path()
        c.fill()
        rounded(c, 0.16, 0.8, 0.68, 0.1, 0.03)
        c.fill()
        for (x, y) in ((0.08, 0.28), (0.5, 0.15), (0.92, 0.28)):
            c.arc(x, y, 0.06, 0, 2 * math.pi)
            c.fill()
        c.set_source_rgb(0.1, 0.08, 0.05)
        for x in (0.32, 0.5, 0.68):
            c.arc(x, 0.66, 0.04, 0, 2 * math.pi)
            c.fill()
    elif kind == "settings":
        c.translate(0.5, 0.5)
        for i in range(8):
            c.save()
            c.rotate(i * math.pi / 4)
            rounded(c, -0.07, -0.44, 0.14, 0.2, 0.03)
            c.fill()
            c.restore()
        c.arc(0, 0, 0.29, 0, 2 * math.pi)
        c.fill()
        c.set_source_rgb(*bottom)
        c.arc(0, 0, 0.12, 0, 2 * math.pi)
        c.fill()
    c.restore()
    s.write_to_png(os.path.join(OUT, fname))


def phone_wallpaper(fname, w=540, h=960):
    s = cairo.ImageSurface(cairo.FORMAT_ARGB32, w, h)
    c = cairo.Context(s)
    g = cairo.LinearGradient(0, 0, 0, h)
    g.add_color_stop_rgb(0, 0.04, 0.07, 0.16)
    g.add_color_stop_rgb(0.55, 0.05, 0.16, 0.24)
    g.add_color_stop_rgb(1, 0.03, 0.22, 0.2)
    c.rectangle(0, 0, w, h)
    c.set_source(g)
    c.fill()
    for (x, y, r, col) in ((0.2, 0.25, 0.55, (0.2, 0.5, 1.0)), (0.9, 0.7, 0.6, (0.15, 0.9, 0.6)), (0.5, 1.05, 0.5, (0.1, 0.6, 0.9))):
        rg = cairo.RadialGradient(x * w, y * h, 0, x * w, y * h, r * w)
        rg.add_color_stop_rgba(0, col[0], col[1], col[2], 0.35)
        rg.add_color_stop_rgba(1, col[0], col[1], col[2], 0.0)
        c.rectangle(0, 0, w, h)
        c.set_source(rg)
        c.fill()
    s.write_to_png(os.path.join(OUT, fname))


def box_print(fname, W=1024, H=384):
    """Side of a scooter shipping box: kraft board, the brand, a scooter drawing, a label."""
    s = cairo.ImageSurface(cairo.FORMAT_ARGB32, W, H)
    c = cairo.Context(s)
    c.set_source_rgb(0.69, 0.53, 0.35)
    c.rectangle(0, 0, W, H)
    c.fill()
    rnd = random.Random(7)
    for _ in range(900):   # board fibres
        g = rnd.uniform(-0.05, 0.05)
        c.set_source_rgba(0.69 + g, 0.53 + g, 0.35 + g, 0.5)
        x, y = rnd.uniform(0, W), rnd.uniform(0, H)
        c.rectangle(x, y, rnd.uniform(4, 22), 1.4)
        c.fill()
    # tape along the top, printed band at the bottom
    c.set_source_rgba(0.78, 0.63, 0.43, 1)
    c.rectangle(0, 0, W, 34)
    c.fill()
    c.set_source_rgba(0.12, 0.12, 0.13, 0.92)
    c.rectangle(0, H - 70, W, 70)
    c.fill()
    c.set_source_rgba(*hexc("#3ddc85"))
    c.rectangle(0, H - 76, W, 6)
    c.fill()
    # brand and model line
    font(c, "Montserrat", cairo.FONT_WEIGHT_BOLD)
    c.set_font_size(112)
    c.set_source_rgba(0.12, 0.12, 0.13, 0.9)
    c.move_to(60, 170)
    c.show_text("VOLT")
    c.set_font_size(34)
    c.move_to(64, 222)
    c.show_text("TROTTINETTE ÉLECTRIQUE")
    font(c, "Montserrat", cairo.FONT_WEIGHT_NORMAL)
    c.set_font_size(28)
    c.set_source_rgb(1, 1, 1)
    c.move_to(60, H - 26)
    c.show_text("Pliable · 25 km/h · Batterie lithium")
    # the scooter drawing, in ink
    draw_scooter_side(c, 640, 262, 210, (0.12, 0.12, 0.13, 0.9))
    # "this way up" arrows
    c.set_source_rgba(0.12, 0.12, 0.13, 0.85)
    for ax in (W - 120, W - 74):
        c.move_to(ax, 120)
        c.line_to(ax - 16, 148)
        c.line_to(ax + 16, 148)
        c.close_path()
        c.fill()
        c.rectangle(ax - 5, 146, 10, 46)
        c.fill()
    s.write_to_png(os.path.join(OUT, fname))


def floor_board(fname, title, sub, accent, W=768, H=384):
    """Standing sign in the workshop (waiting area, ready for pick-up)."""
    s = cairo.ImageSurface(cairo.FORMAT_ARGB32, W, H)
    c = cairo.Context(s)
    c.set_source_rgb(0.07, 0.08, 0.09)
    c.rectangle(0, 0, W, H)
    c.fill()
    c.set_source_rgba(*hexc(accent))
    c.rectangle(0, 0, W, 22)
    c.fill()
    c.rectangle(0, H - 22, W, 22)
    c.fill()
    size = fit_text(c, title, "Montserrat", cairo.FONT_WEIGHT_BOLD, W - 80, 110)
    c.set_font_size(size)
    font(c, "Montserrat", cairo.FONT_WEIGHT_BOLD)
    c.set_source_rgb(1, 1, 1)
    c.move_to((W - text_w(c, title)) / 2, H / 2 + size * 0.2)
    c.show_text(title)
    font(c, "Montserrat", cairo.FONT_WEIGHT_NORMAL)
    c.set_font_size(36)
    c.set_source_rgba(*hexc(accent))
    c.move_to((W - text_w(c, sub)) / 2, H / 2 + size * 0.2 + 70)
    c.show_text(sub)
    s.write_to_png(os.path.join(OUT, fname))


if __name__ == "__main__":
    box_print("box_scooter.png")
    floor_board("board_attente.png", "EN ATTENTE", "Diagnostic en cours", "#ff8a1f")
    floor_board("board_pretes.png", "PRÊTES", "À récupérer à l'accueil", "#3ddc85")
    for k in ("profile", "settings", "phone", "close", "coin", "battery", "garage", "sprint", "man", "woman", "dice", "check"):
        ui_icon("ui_" + k + ".png", k)
    for k in ("limit30", "cycle", "stop", "yield", "parking"):
        road_sign("road_" + k + ".png", k)
    for k in APP_COLORS:
        app_icon("app_" + k + ".png", k)
    phone_wallpaper("phone_wallpaper.png")
    sign("sign_showroom.png", "VOLT SHOWROOM", "Trottinettes électriques", "#3ddc85", "scooter")
    sign("sign_atelier.png", "L'ATELIER", "Réparation · Entretien", "#ff8a1f", "wrench")
    sign("sign_custom.png", "CUSTOM LAB", "Personnalisation", "#c04dff", "spray", bg="#0c0a12")
    depot_board("depot_board.png")
    poster("poster_showroom.png", "VOLT", "Roule plus loin", "#3ddc85", "scooter")
    poster("poster_atelier.png", "RÉVISION", "Freins · pneus · batterie", "#ff8a1f", "wrench")
    poster("poster_custom.png", "CUSTOM", "Rends-la unique", "#c04dff", "spray", bg="#0c0a12")
    poster("poster_clothes.png", "COLLECTION", "Hiver 2026", "#ff4f8b", "shirt")
    poster("poster_pets.png", "ADOPTEZ", "Ils n'attendent que vous", "#38b6ff", "paw")
    poster("poster_depot.png", "LIVREURS", "On recrute en ville", "#a5b4c4", "box")
    floor_texture("floor_tiles.png", "tiles")
    floor_texture("floor_planks.png", "planks")
    floor_texture("floor_concrete.png", "concrete")
    sign("sign_clothes.png", "URBAN WEAR", "Vêtements · Équipement", "#ff4f8b", "shirt")
    sign("sign_pets.png", "PATTES & CO", "Animalerie", "#38b6ff", "paw")
    sign("sign_cafe.png", "CAFÉ DU PARC", "Boissons · Pâtisseries", "#f2b45a", "cup", bg="#24150c")
    sign("sign_recharge.png", "RECHARGE +", "Station de recharge", "#ffd23f", "bolt")
    sign("sign_depot.png", "DÉPÔT LIVRAISONS", "Colis · Missions", "#a5b4c4", "box")
    interior_showroom("interior_showroom.png")
    interior_workshop("interior_atelier.png")
    interior_clothes("interior_clothes.png")
    interior_pets("interior_pets.png")
    interior_cafe("interior_cafe.png")
    interior_depot("interior_depot.png")
    # the game's logo now comes from the creator's artwork: tools/make_logo.py
    loading_bg("loading_fallback.png")
    print("art done")
