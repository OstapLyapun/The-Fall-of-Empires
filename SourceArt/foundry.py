"""
ПРОЦЕДУРНА СЕРЕДНЬОВІЧНА ЛИВАРНЯ для Blender 4.x / 5.x  (ігровий асет + PBR)

Як запустити:
  1. Blender → вкладка Scripting → New → вставити цей файл (або Open).
  2. За бажанням змінити налаштування нижче (SEED — інша ливарня).
  3. Run Script (Alt+P). Генерація займає ~20–60 с (текстури рахує numpy).

Що створюється (колекція "Foundry"):
  - будівля: кам'яний цоколь і стіни, дубовий каркас, ферми, дах з ґонти,
    фахверкові фронтони; шахтна піч з димарем, міхи з важелем, ливарна яма з
    формою дзвона, тигельна піч, бронзовий дзвін на рамі, пропси.
  - 13 PBR-матеріалів (BaseColor / Roughness / Metallic / Normal(OpenGL) /
    AO / Height / Emissive), безшовні, UV у метрах світу — однакова щільність
    текселів. Текстури запаковуються в .blend.
  - Кожна частина — окремий об'єкт з origin біля основи (зручно для рушія).

Експорт у гру: File → Export → glTF 2.0 (.glb) або FBX,
або вкажіть EXPORT_GLB нижче.
"""

# ======================== НАЛАШТУВАННЯ ========================
SEED = 7              # зерно генерації: інше число → інша ливарня
TEX_SIZE = 1024       # 512 / 1024 / 2048 — розмір текстур
TEXTURE_DIR = ""      # напр. "//textures" — зберегти PNG поруч із .blend
EXPORT_GLB = ""       # напр. "//foundry.glb" — одразу експортувати
# ===============================================================

# ============================================================================
#  ЧАСТИНА 1: процедурні PBR-текстури (numpy)
# ============================================================================
import numpy as np

# ----------------------------------------------------------------------------
# Базові шуми
# ----------------------------------------------------------------------------

def _smooth(t):
    return t * t * t * (t * (t * 6 - 15) + 10)


def value_noise(size, fx, fy, rng):
    """Періодичний value-noise з частотою fx по X та fy по Y (цілі)."""
    fx, fy = int(max(1, fx)), int(max(1, fy))
    grid = rng.random((fy, fx)).astype(np.float32)
    x = np.arange(size, dtype=np.float32) * fx / size
    y = np.arange(size, dtype=np.float32) * fy / size
    x0 = np.floor(x).astype(int); y0 = np.floor(y).astype(int)
    tx = _smooth(x - x0); ty = _smooth(y - y0)
    x1 = (x0 + 1) % fx; y1 = (y0 + 1) % fy
    x0 %= fx; y0 %= fy
    a = grid[np.ix_(y0, x0)]; b = grid[np.ix_(y0, x1)]
    c = grid[np.ix_(y1, x0)]; d = grid[np.ix_(y1, x1)]
    tx = tx[None, :]; ty = ty[:, None]
    top = a + (b - a) * tx
    bot = c + (d - c) * tx
    return top + (bot - top) * ty


def fbm(size, freq, rng, octaves=5, gain=0.5, aspect=(1, 1)):
    out = np.zeros((size, size), np.float32)
    amp, tot = 1.0, 0.0
    f = freq
    for _ in range(octaves):
        out += amp * value_noise(size, f * aspect[0], f * aspect[1], rng)
        tot += amp
        amp *= gain
        f *= 2
        if f * max(aspect) > size // 2:
            break
    return out / tot


def ridged(size, freq, rng, octaves=4):
    n = fbm(size, freq, rng, octaves)
    return 1.0 - np.abs(n * 2 - 1)


def voronoi(size, n_points, rng, jitter=1.0):
    """Періодичний Вороной. Повертає F1, F2 (у частках тайла) та id клітинки."""
    g = int(np.ceil(np.sqrt(n_points)))
    gx, gy = np.meshgrid(np.arange(g), np.arange(g))
    pts = np.stack([(gx.ravel() + 0.5 + (rng.random(g * g) - 0.5) * jitter) / g,
                    (gy.ravel() + 0.5 + (rng.random(g * g) - 0.5) * jitter) / g], 1) % 1.0
    F1 = np.full((size, size), 9.0, np.float32)
    F2 = np.full((size, size), 9.0, np.float32)
    ID = np.zeros((size, size), np.int32)
    coords = (np.arange(size, dtype=np.float32) + 0.5) / size
    chunk = max(1, 65536 // size)
    for r0 in range(0, size, chunk):
        ys = coords[r0:r0 + chunk]
        X, Y = np.meshgrid(coords, ys)
        dx = np.abs(X[..., None] - pts[None, None, :, 0]); dx = np.minimum(dx, 1 - dx)
        dy = np.abs(Y[..., None] - pts[None, None, :, 1]); dy = np.minimum(dy, 1 - dy)
        d = np.sqrt(dx * dx + dy * dy)
        idx = np.argpartition(d, 1, axis=2)[..., :2]
        d0 = np.take_along_axis(d, idx[..., :1], 2)[..., 0]
        d1 = np.take_along_axis(d, idx[..., 1:2], 2)[..., 0]
        swap = d1 < d0
        f1 = np.where(swap, d1, d0); f2 = np.where(swap, d0, d1)
        i1 = np.where(swap, idx[..., 1], idx[..., 0])
        F1[r0:r0 + chunk] = f1; F2[r0:r0 + chunk] = f2; ID[r0:r0 + chunk] = i1
    return F1 * g, F2 * g, ID


def blur(img, radius):
    """Періодичне box-розмиття (3 проходи ≈ гаус)."""
    r = max(1, int(radius))
    out = img.astype(np.float32)
    for _ in range(3):
        for ax in (0, 1):
            c = np.cumsum(np.concatenate([out.take(range(-r - 1, 0), axis=ax), out,
                                          out.take(range(0, r), axis=ax)], axis=ax), axis=ax)
            n = out.shape[ax]
            hi = c.take(range(2 * r + 1, 2 * r + 1 + n), axis=ax)
            lo = c.take(range(0, n), axis=ax)
            out = (hi - lo) / (2 * r + 1)
    return out


def norm01(a):
    lo, hi = float(a.min()), float(a.max())
    return (a - lo) / (hi - lo + 1e-8)


def mix_col(c0, c1, t):
    c0 = np.asarray(c0, np.float32); c1 = np.asarray(c1, np.float32)
    return c0 + (c1 - c0) * t[..., None]


def srgb(hexstr):
    h = hexstr.lstrip('#')
    return np.array([int(h[i:i + 2], 16) / 255.0 for i in (0, 2, 4)], np.float32)


# ----------------------------------------------------------------------------
# Похідні карти
# ----------------------------------------------------------------------------

def height_to_normal(h, strength):
    """Tangent-space normal у конвенції OpenGL (glTF): +Y = вгору по текстурі."""
    dx = (np.roll(h, -1, 1) - np.roll(h, 1, 1)) * 0.5
    dy = (np.roll(h, -1, 0) - np.roll(h, 1, 0)) * 0.5   # вниз по рядках
    s = strength * h.shape[0] / 512.0
    nx = -dx * s
    ny = dy * s            # рядки ростуть униз, а +Y нормалі — вгору
    nz = np.ones_like(h)
    l = np.sqrt(nx * nx + ny * ny + nz * nz)
    return np.stack([nx / l, ny / l, nz / l], -1) * 0.5 + 0.5


def height_to_ao(h, radius, power=1.0):
    size = h.shape[0]
    ao = np.ones_like(h)
    for r, w in ((radius * 0.25, 0.5), (radius, 0.35), (radius * 3, 0.15)):
        b = blur(h, max(1, r * size / 512))
        ao -= np.clip((b - h), 0, 1) * 2.5 * w
    return np.clip(ao, 0, 1) ** power


def finish(albedo, height, rough, metal, nstrength, ao_radius=6, emissive=None):
    out = dict(
        albedo=np.clip(albedo, 0, 1).astype(np.float32),
        height=norm01(height).astype(np.float32),
        normal=height_to_normal(height, nstrength).astype(np.float32),
        roughness=np.clip(rough, 0.02, 1).astype(np.float32),
        metallic=np.clip(metal, 0, 1).astype(np.float32),
        ao=height_to_ao(height, ao_radius).astype(np.float32),
    )
    # запікаємо легкий AO в альбедо для глибини (як у більшості ігрових пайплайнів)
    out['albedo'] = out['albedo'] * (0.55 + 0.45 * out['ao'][..., None])
    if emissive is not None:
        out['emissive'] = np.clip(emissive, 0, 1).astype(np.float32)
    return out


# ----------------------------------------------------------------------------
# Візерунок кладки (цегла / тесаний камінь)
# ----------------------------------------------------------------------------

def masonry(size, rows, cols_range, mortar, rng, bevel=0.35, jag=0.0):
    """Кладка з рядами різної кількості блоків. Повертає (height_блоку, mask_шву, id)."""
    v = (np.arange(size) + 0.5) / size
    u = (np.arange(size) + 0.5) / size
    U, V = np.meshgrid(u, v)
    if jag > 0:
        U = (U + (fbm(size, 8, rng, 4) - 0.5) * jag) % 1.0
        V = (V + (fbm(size, 8, rng, 4) - 0.5) * jag) % 1.0
    row = np.floor(V * rows).astype(int) % rows
    fv = V * rows - np.floor(V * rows)
    cols_per_row = rng.integers(cols_range[0], cols_range[1] + 1, rows)
    shift = rng.random(rows)
    cols = cols_per_row[row]
    cu = U * cols + shift[row]
    col = np.floor(cu).astype(int) % cols
    fu = cu - np.floor(cu)
    # відстань до краю в "метрах тайла" (нормалізовано за висотою ряду)
    du = np.minimum(fu, 1 - fu) / cols * rows
    dv = np.minimum(fv, 1 - fv)
    d = np.minimum(du, dv)
    bid = row * 97 + col
    m = mortar * 0.5
    edge = np.clip((d - m) / max(1e-4, bevel * 0.5), 0, 1)
    h = np.sqrt(edge)  # округлений фаска
    mask = (d < m).astype(np.float32)
    return h.astype(np.float32), mask, bid


def per_id_random(ids, rng, n=1):
    mx = int(ids.max()) + 1
    tab = rng.random((mx, n)).astype(np.float32)
    return tab[ids]


# ----------------------------------------------------------------------------
# Матеріали
# ----------------------------------------------------------------------------

def mat_stone(size, rng):
    """Тесаний вапняк / пісковик з вапняним розчином."""
    hb, mortar, bid = masonry(size, 6, (2, 4), 0.07, rng, bevel=0.5, jag=0.012)
    r = per_id_random(bid, rng, 3)
    chips = fbm(size, 6, rng, 6)
    pores = ridged(size, 24, rng, 3)
    h = hb * (0.75 + 0.25 * r[..., 0]) + (chips - 0.5) * 0.35 * hb + pores * 0.05
    h = np.where(mortar > 0, 0.05 + fbm(size, 64, rng, 2) * 0.05, h)
    base = mix_col(srgb('#8a8170'), srgb('#a89c86'), r[..., 1])
    tint = mix_col(srgb('#7d7567'), srgb('#b3a88f'), r[..., 2])
    base = base * 0.5 + tint * 0.5
    grime = fbm(size, 3, rng, 5)
    moss = np.clip((fbm(size, 5, rng, 5) - 0.62) * 5, 0, 1) * (1 - hb) ** 0.5
    alb = base * (0.8 + 0.35 * chips[..., None])
    alb = mix_col(alb, srgb('#3e3a33'), np.clip(grime - 0.55, 0, 1) * 1.5)
    alb = np.where(mortar[..., None] > 0, mix_col(srgb('#b9b2a2'), srgb('#8d8778'), fbm(size, 40, rng, 3)), alb)
    alb = mix_col(alb, srgb('#4a5030'), moss * 0.6)
    rough = 0.78 + 0.18 * chips - 0.08 * r[..., 0]
    rough = np.where(mortar > 0, 0.95, rough)
    return finish(alb, h, rough, np.zeros_like(h), 5.0, 8)


def mat_brick(size, rng):
    """Випалена цегла печі з кіптявою та вапняним розчином."""
    hb, mortar, bid = masonry(size, 12, (4, 4), 0.11, rng, bevel=0.25, jag=0.004)
    r = per_id_random(bid, rng, 4)
    n = fbm(size, 16, rng, 5)
    h = hb * (0.85 + 0.15 * r[..., 0]) + (n - 0.5) * 0.18 * hb
    h = np.where(mortar > 0, 0.08 + fbm(size, 80, rng, 2) * 0.06, h)
    c = mix_col(srgb('#7a3222'), srgb('#a55438'), r[..., 1])
    c = mix_col(c, srgb('#4a2218'), (r[..., 2] > 0.85).astype(np.float32) * 0.7)  # пережжені
    c = c * (0.8 + 0.35 * n[..., None])
    soot = np.clip(fbm(size, 3, rng, 6) * 1.6 - 0.55, 0, 1)
    c = mix_col(c, srgb('#1c1714'), soot * 0.75)
    mort = mix_col(srgb('#9b948a'), srgb('#5a544d'), soot)
    alb = np.where(mortar[..., None] > 0, mort, c)
    rough = np.where(mortar > 0, 0.95, 0.82 + 0.1 * n + 0.08 * soot)
    return finish(alb, h, rough, np.zeros_like(h), 6.0, 5)


def _wood_grain(size, rng, rings=14, along=1):
    warp = fbm(size, 2, rng, 4, aspect=(2, 1)) - 0.5
    fine = fbm(size, 4, rng, 4, aspect=(16, 1))
    u = (np.arange(size) + 0.5) / size
    U = np.broadcast_to(u[None, :], (size, size))
    g = np.sin((U * rings + warp * 3.0 + fine * 0.6) * np.pi * 2) * 0.5 + 0.5
    g = g ** 3
    return g.astype(np.float32), fine


def mat_wood(size, rng):
    """Старі дубові балки/дошки: вздовж V, тріщини, зношення."""
    g, fine = _wood_grain(size, rng, 10)
    cn = fbm(size, 3, rng, 4, aspect=(6, 1))
    cracks = np.clip(1 - np.abs(cn - 0.5) * 70, 0, 1) * (value_noise(size, 1, 3, rng) > 0.55)
    h = 0.6 + g * 0.25 + fine * 0.15 - cracks * 0.6
    c = mix_col(srgb('#5a3d24'), srgb('#8a6340'), fine)
    c = mix_col(c, srgb('#3a2616'), g * 0.55)
    dirt = fbm(size, 2, rng, 5)
    c = mix_col(c, srgb('#2b2119'), np.clip(dirt - 0.5, 0, 1) * 1.2)
    c = c * (1 - cracks[..., None] * 0.7)
    rough = 0.72 + 0.2 * g - 0.08 * fine
    return finish(c, h, rough, np.zeros_like(h), 3.5, 4)


def mat_planks(size, rng):
    """Дошки (бочки, ящики, міхи) — 4 дошки на тайл з шипами-цвяхами."""
    g, fine = _wood_grain(size, rng, 22)
    n_pl = 4
    u = (np.arange(size) + 0.5) / size
    U = np.broadcast_to(u[None, :], (size, size))
    pid = np.floor(U * n_pl).astype(int)
    fu = U * n_pl - pid
    gap = np.clip(np.minimum(fu, 1 - fu) / 0.03, 0, 1) ** 0.5
    r = per_id_random(pid, rng, 2)
    h = gap * (0.7 + g * 0.2 + fine * 0.1)
    c = mix_col(srgb('#6b4a2c'), srgb('#93714a'), r[..., 0])
    c = mix_col(c, srgb('#3d2a18'), g * 0.5) * (0.85 + 0.3 * fine[..., None])
    c = c * (0.35 + 0.65 * gap[..., None])
    rough = 0.7 + 0.2 * g
    return finish(c, h, rough, np.zeros_like(h), 4.0, 5)


def mat_shingles(size, rng):
    """Дерев'яна ґонта (дах), що перекривається рядами; лишайник і почорніння."""
    rows = 8
    v = (np.arange(size) + 0.5) / size
    u = (np.arange(size) + 0.5) / size
    U, V = np.meshgrid(u, v)
    row = np.floor(V * rows).astype(int)
    fv = V * rows - row
    cols = 6
    shift = (row % 2) * 0.5 + rng.random(rows)[row % rows] * 0.2
    cu = U * cols + shift
    col = np.floor(cu).astype(int) % cols
    fu = cu - np.floor(cu)
    wob = (value_noise(size, cols * 3, rows, rng) - 0.5) * 0.25
    gap = np.clip(np.minimum(fu + wob * 0.2, 1 - fu - wob * 0.2) / 0.05, 0, 1)
    bid = (row % rows) * 31 + col
    r = per_id_random(bid, rng, 3)
    g, fine = _wood_grain(size, rng, 60)
    # ряд товстішає донизу (нижній край лежить поверх наступного ряду)
    wedge = fv ** 0.8
    h = (0.25 + 0.75 * wedge) * gap * (0.9 + 0.1 * r[..., 0]) + g * 0.06
    c = mix_col(srgb('#5e5347'), srgb('#7f6e58'), r[..., 1])
    c = c * (0.75 + 0.35 * fine[..., None])
    weather = fbm(size, 4, rng, 5)
    lichen = np.clip((fbm(size, 10, rng, 4) - 0.6) * 6, 0, 1) * wedge
    c = mix_col(c, srgb('#2e2a25'), np.clip(weather - 0.45, 0, 1) * 1.3)
    c = mix_col(c, srgb('#8f9460'), lichen * 0.55)
    c = c * (0.3 + 0.7 * gap[..., None]) * (0.55 + 0.45 * wedge[..., None])
    rough = 0.85 + 0.1 * g
    return finish(c, h, rough, np.zeros_like(h), 7.0, 6)


def mat_iron(size, rng):
    """Кване залізо: ковані вм'ятини, окалина, іржа в заглибинах."""
    F1, F2, _ = voronoi(size, 90, rng)
    dents = np.clip(F1 * 1.3, 0, 1) ** 0.6
    n = fbm(size, 8, rng, 6)
    h = dents * 0.5 + n * 0.5
    rust_m = np.clip((fbm(size, 4, rng, 6) + (1 - h) * 0.5 - 0.78) * 4, 0, 1)
    scale = np.clip((fbm(size, 20, rng, 3) - 0.55) * 4, 0, 1)
    metal_c = mix_col(srgb('#3a3936'), srgb('#5d5c58'), n)
    rust_c = mix_col(srgb('#5a2a12'), srgb('#9a4e22'), fbm(size, 30, rng, 3))
    alb = mix_col(metal_c, srgb('#1e1d1c'), scale * 0.6)
    alb = mix_col(alb, rust_c, rust_m)
    h = h + rust_m * 0.15 * fbm(size, 60, rng, 2)
    metal = (1 - rust_m) * (1 - scale * 0.5)
    rough = 0.45 + 0.25 * n + 0.35 * rust_m + 0.15 * scale
    return finish(alb, h, rough, metal, 3.0, 5)


def mat_bronze(size, rng):
    """Дзвонова бронза: полірування, патина (ярь-мідянка) у заглибинах."""
    n = fbm(size, 6, rng, 6)
    scratches = np.clip(value_noise(size, 2, 200, rng) - 0.7, 0, 1) * 2
    h = n * 0.6 + scratches * 0.1
    cav = 1 - height_to_ao(h, 12)
    pat = np.clip((fbm(size, 5, rng, 6) * 0.8 + cav * 1.5 - 0.62) * 4, 0, 1)
    bz = mix_col(srgb('#8c6232'), srgb('#c49454'), n)
    bz = mix_col(bz, srgb('#5a3a1c'), np.clip(fbm(size, 3, rng, 4) - 0.5, 0, 1) * 1.5)
    pat_c = mix_col(srgb('#3f7a62'), srgb('#6fa38a'), fbm(size, 40, rng, 3))
    alb = mix_col(bz, pat_c, pat)
    metal = 1 - pat
    rough = 0.28 + 0.2 * n + 0.55 * pat - scratches * 0.1
    return finish(alb, h + pat * 0.08, rough, metal, 2.0, 6)


def mat_ground(size, rng):
    """Утоптана земля з вугільним пилом, галькою та шлаком."""
    F1, F2, ID = voronoi(size, 220, rng)
    pebble = np.clip(1 - F1 * 3.2, 0, 1) ** 0.7
    rp = per_id_random(ID, rng, 2)
    pebble = pebble * (rp[..., 0] > 0.78)
    n = fbm(size, 6, rng, 7)
    h = n * 0.6 + pebble * 0.4
    c = mix_col(srgb('#4a3c2c'), srgb('#6b5840'), n)
    soot = np.clip(fbm(size, 3, rng, 6) * 1.5 - 0.45, 0, 1)
    c = mix_col(c, srgb('#1f1b17'), soot * 0.8)
    peb_c = mix_col(srgb('#5a5349'), srgb('#746c5f'), rp[..., 1])
    slag = (rp[..., 1] > 0.8) * pebble
    peb_c = mix_col(peb_c, srgb('#25262a'), slag.astype(np.float32))
    c = mix_col(c, peb_c, np.clip(pebble * 2.5, 0, 1))
    rough = 0.9 + 0.08 * n - 0.25 * slag
    metal = slag * 0.3
    return finish(c, h, rough, metal, 4.0, 6)


def mat_plaster(size, rng):
    """Глиняно-вапняна мазанка (фахверкові заповнення), тріщини."""
    F1, F2, _ = voronoi(size, 30, rng)
    crack = np.clip(1 - (F2 - F1) * 30, 0, 1) ** 2
    crack *= np.clip((fbm(size, 4, rng, 4) - 0.45) * 4, 0, 1)
    n = fbm(size, 5, rng, 7)
    h = n * 0.5 - crack * 0.4 + fbm(size, 40, rng, 3) * 0.1
    c = mix_col(srgb('#b3a58a'), srgb('#d6ccb5'), n)
    dirt = np.clip(fbm(size, 2, rng, 5) - 0.45, 0, 1)
    c = mix_col(c, srgb('#6b5d48'), dirt * 1.2)
    c = c * (1 - crack[..., None] * 0.6)
    rough = 0.9 + 0.08 * n
    return finish(c, h, rough, np.zeros_like(h), 3.0, 5)


def mat_clay(size, rng):
    """Формувальна глина/суглинок для ливарних форм (дзвонова форма)."""
    n = fbm(size, 5, rng, 7)
    strokes = fbm(size, 3, rng, 4, aspect=(6, 1))
    F1, F2, _ = voronoi(size, 40, rng)
    crack = np.clip(1 - (F2 - F1) * 40, 0, 1) ** 3
    h = n * 0.5 + strokes * 0.3 - crack * 0.3
    c = mix_col(srgb('#6e4a30'), srgb('#9a7048'), n)
    c = mix_col(c, srgb('#4a3020'), strokes * 0.4)
    burnt = np.clip(fbm(size, 3, rng, 5) - 0.5, 0, 1) * 1.6
    c = mix_col(c, srgb('#2b2019'), burnt * 0.6) * (1 - crack[..., None] * 0.5)
    rough = 0.88 + 0.1 * n
    return finish(c, h, rough, np.zeros_like(h), 3.0, 5)


def mat_leather(size, rng):
    """Шкіра ковальських міхів: зморшки, потертості."""
    F1, F2, _ = voronoi(size, 400, rng)
    grain = np.clip((F2 - F1) * 3, 0, 1) ** 0.5
    folds = fbm(size, 3, rng, 4, aspect=(1, 5))
    n = fbm(size, 12, rng, 5)
    h = grain * 0.3 + folds * 0.6 + n * 0.1
    c = mix_col(srgb('#3b2416'), srgb('#6b4226'), folds)
    c = c * (0.8 + 0.3 * grain[..., None])
    wear = np.clip((folds - 0.6) * 4, 0, 1)
    c = mix_col(c, srgb('#8a6a4a'), wear * 0.4)
    rough = 0.6 + 0.25 * grain - wear * 0.2
    return finish(c, h, rough, np.zeros_like(h), 3.0, 4)


def mat_molten(size, rng):
    """Розплавлений метал / жар: емісія + темна кірка шлаку."""
    F1, F2, _ = voronoi(size, 60, rng)
    crust = np.clip((F2 - F1) * 10, 0, 1)
    n = fbm(size, 6, rng, 6)
    hot = np.clip(1 - crust * 1.3 + (n - 0.5) * 0.5, 0, 1) ** 1.5
    h = crust * 0.7 + n * 0.3
    alb = mix_col(srgb('#1a1412'), srgb('#5a2a10'), hot)
    emis = mix_col(srgb('#6a1000'), srgb('#ffb347'), hot ** 1.5) * (hot[..., None] ** 0.8)
    rough = 0.9 - hot * 0.6
    return finish(alb, h, rough, np.zeros_like(h), 3.0, 4, emissive=emis)


def mat_charcoal(size, rng):
    """Деревне вугілля: уламки з блиском на зламах."""
    F1, F2, ID = voronoi(size, 160, rng)
    r = per_id_random(ID, rng, 2)
    edge = np.clip((F2 - F1) * 5, 0, 1)
    n = fbm(size, 20, rng, 4, aspect=(1, 3))
    h = edge ** 0.5 * (0.6 + 0.4 * r[..., 0]) + n * 0.15
    c = mix_col(srgb('#141312'), srgb('#2c2a28'), r[..., 1]) * (0.7 + 0.5 * n[..., None])
    rough = 0.45 + 0.4 * (1 - r[..., 1]) + 0.1 * n
    return finish(c, h, rough, np.zeros_like(h), 5.0, 5)


MATERIALS = {
    # ім'я: (генератор, tile_meters — скільки метрів світу покриває один тайл)
    'stone':    (mat_stone, 2.4),
    'brick':    (mat_brick, 1.2),
    'wood':     (mat_wood, 1.0),
    'planks':   (mat_planks, 0.8),
    'shingles': (mat_shingles, 1.6),
    'iron':     (mat_iron, 0.6),
    'bronze':   (mat_bronze, 1.0),
    'ground':   (mat_ground, 4.0),
    'plaster':  (mat_plaster, 2.0),
    'clay':     (mat_clay, 1.2),
    'leather':  (mat_leather, 0.6),
    'molten':   (mat_molten, 0.8),
    'charcoal': (mat_charcoal, 0.8),
}


# ============================================================================
#  ЧАСТИНА 2: геометрія ливарні, матеріали Blender, збирання сцени
# ============================================================================
import bpy
import math
import random
import time
import os
from mathutils import Matrix, Euler, Vector

DEG = math.pi / 180.0

# ----------------------------------------------------------------------------
# Збирач мешів: кожна «частина» стає окремим об'єктом Blender
# ----------------------------------------------------------------------------

class Part:
    def __init__(self, name, origin):
        self.name = name
        self.origin = origin
        self.v = []       # вершини (світові координати)
        self.f = []       # полігони (індекси)
        self.uv = []      # uv для кожного кута полігона
        self.mat = []     # ім'я матеріалу для кожного полігона
        self.smooth = []


PARTS = {}
_CUR = None
_STACK = [Matrix.Identity(4)]
UV_RNG = random.Random(0)


class part:
    """with part('Name', origin): ... — усі примітиви всередині підуть в один об'єкт."""
    def __init__(self, name, origin=(0, 0, 0)):
        self.name, self.origin = name, origin

    def __enter__(self):
        global _CUR
        self.prev = _CUR
        if self.name not in PARTS:
            PARTS[self.name] = Part(self.name, self.origin)
        _CUR = PARTS[self.name]
        return _CUR

    def __exit__(self, *a):
        global _CUR
        _CUR = self.prev


class frame:
    """with frame(loc, rot_z): ... — локальна система координат для пропсів."""
    def __init__(self, loc=(0, 0, 0), rot=(0, 0, 0)):
        self.m = xf(loc, rot)

    def __enter__(self):
        _STACK.append(_STACK[-1] @ self.m)

    def __exit__(self, *a):
        _STACK.pop()


def xf(loc, rot=(0, 0, 0)):
    return Matrix.Translation(loc) @ Euler([r * DEG for r in rot], 'XYZ').to_matrix().to_4x4()


def _emit(verts_world, faces, uvs, mat, smooth):
    p = _CUR
    base = len(p.v)
    p.v.extend(verts_world)
    for f, fuv in zip(faces, uvs):
        p.f.append([base + i for i in f])
        p.uv.append(fuv)
        p.mat.append(mat)
        p.smooth.append(smooth)


# ----------------------------------------------------------------------------
# Примітиви
# ----------------------------------------------------------------------------

def box(mat, size, loc, rot=(0, 0, 0), uv='auto', flip_v=False):
    """Паралелепіпед. uv='auto' — довша сторона грані йде по V (волокна деревини
    вздовж балки); uv='roof' — верх/низ: U=x, V=y (ряди ґонти горизонтальні)."""
    M = _STACK[-1] @ xf(loc, rot)
    tile = TILE[mat]
    s = [max(1e-4, c) for c in size]
    h = [c * 0.5 for c in s]
    ou, ov = UV_RNG.random() * 7, UV_RNG.random() * 7
    verts, faces, uvs = [], [], []
    for k in range(3):
        a, b = {0: (1, 2), 1: (2, 0), 2: (0, 1)}[k]
        for sign in (1, -1):
            quad2d = [(-1, -1), (1, -1), (1, 1), (-1, 1)]
            if sign < 0:
                quad2d = quad2d[::-1]
            idx = []
            fuv = []
            for (ca, cb) in quad2d:
                p = [0.0, 0.0, 0.0]
                p[k] = sign * h[k]
                p[a] = ca * h[a]
                p[b] = cb * h[b]
                idx.append(len(verts))
                verts.append(tuple(M @ Vector(p)))
                la, lb = p[a] + h[a], p[b] + h[b]
                if uv == 'roof' and k == 2:
                    uu, vv = p[0], (-p[1] if flip_v else p[1])
                elif s[a] >= s[b]:
                    uu, vv = lb, la
                else:
                    uu, vv = la, lb
                fuv.append((uu / tile + ou, vv / tile + ov))
            faces.append(idx)
            uvs.append(fuv)
    _emit(verts, faces, uvs, mat, False)


def lathe(mat, profile, loc=(0, 0, 0), rot=(0, 0, 0), seg=16, crease=40,
          scale=(1, 1, 1), smooth=True, phase=0.0):
    """Тіло обертання навколо локальної осі Z. profile = [(r, z), ...],
    обхід: від низу до верху по зовнішній поверхні (нормалі назовні)."""
    M = _STACK[-1] @ xf(loc, rot)
    tile = TILE[mat]
    n = len(profile)
    # довжина профілю для V
    s = [0.0]
    for i in range(1, n):
        dr = profile[i][0] - profile[i - 1][0]
        dz = profile[i][1] - profile[i - 1][1]
        s.append(s[-1] + math.hypot(dr, dz))
    rmax = max(p[0] for p in profile) or 0.1
    # розриви нормалей на гострих кутах профілю
    split = [False] * n
    for i in range(1, n - 1):
        d0 = (profile[i][0] - profile[i - 1][0], profile[i][1] - profile[i - 1][1])
        d1 = (profile[i + 1][0] - profile[i][0], profile[i + 1][1] - profile[i][1])
        l0, l1 = math.hypot(*d0), math.hypot(*d1)
        if l0 < 1e-9 or l1 < 1e-9:
            continue
        c = (d0[0] * d1[0] + d0[1] * d1[1]) / (l0 * l1)
        if math.degrees(math.acos(max(-1, min(1, c)))) > crease:
            split[i] = True
    Vec = Vector
    verts = []

    def ring(i):
        r, z = profile[i]
        if r < 1e-6:
            verts.append(tuple(M @ Vec((0, 0, z))))
            return [len(verts) - 1]
        out = []
        for j in range(seg):
            t = 2 * math.pi * j / seg + phase
            verts.append(tuple(M @ Vec((r * math.cos(t) * scale[0], r * math.sin(t) * scale[1], z * scale[2]))))
            out.append(len(verts) - 1)
        return out

    rings_in, rings_out = [None] * n, [None] * n
    for i in range(n):
        rg = ring(i)
        rings_in[i] = rg
        rings_out[i] = ring(i) if split[i] else rg
    faces, uvs = [], []
    for i in range(n - 1):
        A, B = rings_out[i], rings_in[i + 1]
        (r0, z0), (r1, z1) = profile[i], profile[i + 1]
        flat = abs(z1 - z0) < 0.35 * abs(r1 - r0)

        def uvf(r, z, j):
            t = 2 * math.pi * j / seg + phase
            if flat:
                return (r * math.cos(t) / tile, r * math.sin(t) / tile)
            return (j / seg * 2 * math.pi * rmax / tile, 0)

        for j in range(seg):
            j2 = (j + 1) % seg
            ja, jb = j, j + 1
            if flat:
                ua = [uvf(r0, z0, ja), uvf(r0, z0, jb), uvf(r1, z1, jb), uvf(r1, z1, ja)]
            else:
                va, vb = s[i] / tile, s[i + 1] / tile
                ua = [(uvf(0, 0, ja)[0], va), (uvf(0, 0, jb)[0], va),
                      (uvf(0, 0, jb)[0], vb), (uvf(0, 0, ja)[0], vb)]
            if len(A) == 1 and len(B) == 1:
                continue
            if len(A) == 1:
                faces.append([A[0], B[j2], B[j]]); uvs.append([((ua[0][0] + ua[1][0]) / 2, ua[0][1]), ua[2], ua[3]])
            elif len(B) == 1:
                faces.append([A[j], A[j2], B[0]]); uvs.append([ua[0], ua[1], ((ua[2][0] + ua[3][0]) / 2, ua[2][1])])
            else:
                faces.append([A[j], A[j2], B[j2], B[j]]); uvs.append(ua)
    _emit(verts, faces, uvs, mat, smooth)


def cyl(mat, r0, r1, h, loc, rot=(0, 0, 0), seg=16, caps=True, phase=0.0):
    prof = ([(0, 0)] if caps else []) + [(r0, 0), (r1, h)] + ([(0, h)] if caps else [])
    lathe(mat, prof, loc, rot, seg=seg, phase=phase)


def band(mat, r, z0, z1, t, loc, rot=(0, 0, 0), seg=16, phase=0.0, r_top=None):
    """Тонкий обруч (обручі бочок, бандажі печі)."""
    rt = r if r_top is None else r_top
    lathe(mat, [(r, z0), (r + t, z0), (rt + t, z1), (rt, z1)], loc, rot, seg=seg, phase=phase)


def prism(mat, pts, depth, loc, rot=(0, 0, 0), smooth=False):
    """Видавлений по локальній Y багатокутник, pts задані в площині XZ."""
    Vec = Vector
    M = _STACK[-1] @ xf(loc, rot)
    tile = TILE[mat]
    area = sum(pts[i][0] * pts[(i + 1) % len(pts)][1] - pts[(i + 1) % len(pts)][0] * pts[i][1]
               for i in range(len(pts)))
    if area < 0:
        pts = pts[::-1]
    n = len(pts)
    d = depth * 0.5
    verts, faces, uvs = [], [], []
    front = [len(verts) + i for i in range(n)]
    verts += [tuple(M @ Vec((x, -d, z))) for x, z in pts]
    back = [len(verts) + i for i in range(n)]
    verts += [tuple(M @ Vec((x, d, z))) for x, z in pts]
    faces.append(front); uvs.append([(x / tile, z / tile) for x, z in pts])
    faces.append(back[::-1]); uvs.append([(-x / tile, z / tile) for x, z in pts[::-1]])
    acc = 0.0
    for i in range(n):
        i1 = (i + 1) % n
        L = math.hypot(pts[i1][0] - pts[i][0], pts[i1][1] - pts[i][1])
        # окремі вершини для бічних граней (жорсткі ребра)
        b = len(verts)
        verts += [verts[front[i]], verts[back[i]], verts[back[i1]], verts[front[i1]]]
        faces.append([b, b + 1, b + 2, b + 3])
        uvs.append([(acc / tile, 0), (acc / tile, depth / tile),
                    ((acc + L) / tile, depth / tile), ((acc + L) / tile, 0)])
        acc += L
    _emit(verts, faces, uvs, mat, smooth)


def beam(mat, p0, p1, w, h, roll=0.0):
    """Балка між двома точками (світові/локальні координати кадру)."""
    dx, dy, dz = (p1[0] - p0[0], p1[1] - p0[1], p1[2] - p0[2])
    L = math.sqrt(dx * dx + dy * dy + dz * dz)
    yaw = math.degrees(math.atan2(dy, dx))
    pitch = -math.degrees(math.atan2(dz, math.hypot(dx, dy)))
    c = ((p0[0] + p1[0]) / 2, (p0[1] + p1[1]) / 2, (p0[2] + p1[2]) / 2)
    M = xf(c) @ Euler((0, 0, yaw * DEG)).to_matrix().to_4x4() @ \
        Euler((0, pitch * DEG, 0)).to_matrix().to_4x4() @ Euler((roll * DEG, 0, 0)).to_matrix().to_4x4()
    _STACK.append(_STACK[-1] @ M)
    box(mat, (L, w, h), (0, 0, 0))
    _STACK.pop()


# ----------------------------------------------------------------------------
# Профілі
# ----------------------------------------------------------------------------

BELL = [(0, 0.90), (0.20, 0.885), (0.25, 0.80), (0.27, 0.62), (0.31, 0.40), (0.38, 0.20),
        (0.45, 0.07), (0.50, 0.0), (0.565, 0.025), (0.575, 0.075), (0.53, 0.15), (0.44, 0.30),
        (0.37, 0.50), (0.335, 0.72), (0.315, 0.88), (0.27, 0.965), (0.18, 1.0), (0, 1.0)]

BELL_MOLD = [(0, 0), (0.78, 0), (0.80, 0.12), (0.72, 0.30), (0.58, 0.60), (0.50, 0.90),
             (0.44, 1.12), (0.30, 1.26), (0.10, 1.32), (0, 1.32)]


def scaled(profile, k):
    return [(r * k, z * k) for r, z in profile]


# ----------------------------------------------------------------------------
# Розміщення пропсів без перетинів
# ----------------------------------------------------------------------------

class Placer:
    def __init__(self, R):
        self.R = R
        self.rects = []

    def block(self, x0, x1, y0, y1):
        self.rects.append((x0, x1, y0, y1))

    def free(self, x0, x1, y0, y1):
        return all(x1 < a or x0 > b or y1 < c or y0 > d for a, b, c, d in self.rects)

    def place(self, w, d, region, pad=0.15, tries=300):
        rx0, rx1, ry0, ry1 = region
        for _ in range(tries):
            x = self.R.uniform(rx0 + w / 2, rx1 - w / 2)
            y = self.R.uniform(ry0 + d / 2, ry1 - d / 2)
            r = (x - w / 2 - pad, x + w / 2 + pad, y - d / 2 - pad, y + d / 2 + pad)
            if self.free(*r):
                self.rects.append(r)
                return x, y
        return None


# ----------------------------------------------------------------------------
# Пропси
# ----------------------------------------------------------------------------

def prop_barrel(R, name, loc, rz):
    h = R.uniform(0.8, 1.0)
    rb = R.uniform(0.27, 0.32)
    with part(name, loc), frame(loc, (0, 0, rz)):
        prof = [(0, 0), (rb, 0), (rb * 1.12, h * 0.25), (rb * 1.17, h * 0.5),
                (rb * 1.12, h * 0.75), (rb, h), (rb * 0.93, h), (rb * 0.93, h * 0.97), (0, h * 0.97)]
        lathe('planks', prof, seg=20)
        for zz in (0.08, 0.3, 0.7, 0.92):
            z = h * zz
            k = 1 + 0.17 * math.sin(math.pi * zz) ** 1.2
            band('iron', rb * k, z - 0.03, z + 0.03, 0.012, (0, 0, 0), seg=20)


def prop_crate(R, name, loc, rz, s=None):
    s = s or R.uniform(0.55, 0.8)
    with part(name, loc), frame(loc, (0, 0, rz)):
        box('planks', (s, s, s), (0, 0, s / 2))
        e = 0.06
        for sx in (-1, 1):
            for sy in (-1, 1):
                box('wood', (e, e, s + 0.01), (sx * (s / 2 - e / 2 + 0.01), sy * (s / 2 - e / 2 + 0.01), s / 2))
        for z in (e / 2, s - e / 2):
            for sx in (-1, 1):
                box('wood', (e, s, e), (sx * (s / 2 + 0.005), 0, z))
                box('wood', (s, e, e), (0, sx * (s / 2 + 0.005), z))


def prop_anvil(R, name, loc, rz):
    with part(name, loc), frame(loc, (0, 0, rz)):
        lathe('wood', [(0, 0), (0.38, 0), (0.36, 0.55), (0.34, 0.6), (0, 0.6)], seg=14)
        with frame((0, 0, 0.6)):
            box('iron', (0.34, 0.26, 0.08), (0, 0, 0.04))
            box('iron', (0.2, 0.14, 0.14), (0, 0, 0.15))
            box('iron', (0.5, 0.16, 0.1), (0, 0, 0.27))
            lathe('iron', [(0, 0), (0.075, 0), (0.0, 0.32)], (0.25, 0, 0.27), (0, 90, 0), seg=10)
            box('iron', (0.08, 0.16, 0.1), (-0.27, 0, 0.27))
        # молот на ковадлі
        with frame((0.05, 0.02, 0.98), (0, 0, 30)):
            box('iron', (0.14, 0.06, 0.06), (0, 0, 0.03))
            box('wood', (0.05, 0.45, 0.035), (0, 0.22, 0.03))


def prop_trough(R, name, loc, rz):
    L, W, H, t = R.uniform(1.4, 1.9), 0.6, 0.55, 0.06
    with part(name, loc), frame(loc, (0, 0, rz)):
        box('planks', (L, W, t), (0, 0, t / 2 + 0.08))
        for s in (-1, 1):
            box('planks', (L, t, H), (0, s * (W / 2 - t / 2), H / 2 + 0.08))
            box('planks', (t, W - 2 * t, H), (s * (L / 2 - t / 2), 0, H / 2 + 0.08))
            box('wood', (0.1, W + 0.1, 0.08), (s * (L / 2 - 0.2), 0, 0.04))
        box('water', (L - 2 * t, W - 2 * t, 0.02), (0, 0, H - 0.04))


def prop_ingots(R, name, loc, rz):
    with part(name, loc), frame(loc, (0, 0, rz)):
        layers = R.randint(3, 6)
        for k in range(layers):
            rot = 90 * (k % 2)
            with frame((0, 0, k * 0.07), (0, 0, rot)):
                for i in range(4):
                    lathe('bronze', [(0, 0), (0.07, 0), (0.06, 0.065), (0, 0.065)],
                          ((i - 1.5) * 0.09, 0, 0), seg=4, phase=math.pi / 4, scale=(2.6, 0.75, 1))


def prop_molds(R, name, loc, rz):
    n = R.randint(3, 5)
    with part(name, loc), frame(loc, (0, 0, rz)):
        for i in range(n):
            x = (i - (n - 1) / 2) * 0.55
            box('clay', (0.48, 0.38, 0.22), (x, 0, 0.11))
            if R.random() < 0.6:
                box('molten', (0.3, 0.2, 0.012), (x, 0, 0.221))
            else:
                box('iron', (0.3, 0.2, 0.01), (x, 0, 0.222))


def prop_ladle(R, name, loc, rz):
    with part(name, loc), frame(loc, (0, 0, rz)):
        with frame((0, 0, 0.12)):
            lathe('iron', [(0, -0.12), (0.12, -0.1), (0.16, 0.0), (0.15, 0.0), (0.1, -0.08), (0, -0.09)], seg=14)
            beam('iron', (0.15, 0, 0), (1.3, 0, 0.35), 0.03, 0.03)
            beam('wood', (1.0, 0, 0.27), (1.5, 0, 0.42), 0.05, 0.05)


def prop_tongs(R, name, loc, rz):
    with part(name, loc), frame(loc, (0, 0, rz)):
        with frame((0, 0, 0.02)):
            beam('iron', (0, -0.03, 0), (0.9, 0.05, 0), 0.025, 0.02)
            beam('iron', (0, 0.03, 0.01), (0.9, -0.05, 0.01), 0.025, 0.02)


def prop_logpile(R, name, loc, rz, length=2.0, rows=4):
    with part(name, loc), frame(loc, (0, 0, rz)):
        r = 0.11
        for row in range(rows):
            cnt = int(length / (2 * r)) - row
            for i in range(cnt):
                if R.random() < 0.08:
                    continue
                rr = r * R.uniform(0.8, 1.1)
                x = (i - (cnt - 1) / 2) * 2 * r
                z = r + row * r * 1.75
                lg = R.uniform(0.9, 1.05)
                cyl('wood', rr, rr, lg, (x, -lg / 2 + R.uniform(-0.05, 0.05), z), (-90, 0, 0), seg=8,
                    phase=R.random())


def prop_mound(R, name, loc, mat, chunks_mat, n_chunks=14, rad=1.0, hgt=0.6):
    with part(name, loc), frame(loc):
        prof = [(0, 0)] + [(rad * (1 - t) ** 0.9 * (1 + R.uniform(-0.03, 0.03)),
                           hgt * (1 - (1 - t) ** 1.8)) for t in (0.0, 0.2, 0.4, 0.6, 0.8, 0.95)] + [(0, hgt)]
        lathe(mat, prof, seg=18, crease=80)
        for _ in range(n_chunks):
            a = R.uniform(0, 2 * math.pi)
            d = R.uniform(0.1, rad * 0.95)
            z = hgt * (1 - (d / rad) ** 1.6)
            s = R.uniform(0.08, 0.2)
            box(chunks_mat, (s, s * R.uniform(0.6, 1), s * R.uniform(0.5, 0.9)),
                (d * math.cos(a), d * math.sin(a), z), (R.uniform(0, 60), R.uniform(0, 60), R.uniform(0, 360)))


def prop_rack(R, name, loc, rz):
    """Стійка з інструментами: ковші, кліщі, жердини."""
    with part(name, loc), frame(loc, (0, 0, rz)):
        for x in (-0.8, 0.8):
            box('wood', (0.12, 0.12, 1.7), (x, 0, 0.85))
        box('wood', (1.9, 0.1, 0.1), (0, 0, 1.55))
        box('wood', (1.9, 0.1, 0.1), (0, 0, 0.35))
        for i in range(R.randint(3, 5)):
            x = -0.6 + i * 0.32
            beam('iron', (x, 0.07, 1.6), (x + R.uniform(-0.1, 0.1), 0.25, 0.05), 0.025, 0.025)
            if i % 2 == 0:
                lathe('iron', [(0, -0.1), (0.1, -0.08), (0.12, 0), (0.11, 0), (0, -0.07)],
                      (x + 0.02, 0.27, 0.12), (0, 0, 0), seg=10)


# ----------------------------------------------------------------------------
# Головний генератор ливарні
# ----------------------------------------------------------------------------

def generate(R):
    info = {}
    bays = R.randint(3, 5)
    bay = R.uniform(2.9, 3.4)
    L = bays * bay
    W = R.uniform(7.0, 8.4)
    H = R.uniform(3.5, 4.0)
    pitch = R.uniform(38, 48)
    T = 0.6            # товщина кам'яних стін
    PL = 0.3           # висота цоколя
    zt = PL + H        # верх стін
    zb = zt + 0.3      # верх стропильних затяжок (основа крокв)
    rise = math.tan(pitch * DEG) * W / 2
    zr = zb + rise     # гребінь
    info.update(L=L, W=W, H=H, pitch=pitch, bays=bays)
    P = Placer(R)

    # --- Ґрунт, цоколь, підлога ------------------------------------------------
    with part('Ground'):
        box('ground', (L + 18, W + 18, 0.3), (0, 0, -0.15))
    with part('Foundation'):
        box('stone', (L + 0.4, W + 0.4, PL), (0, 0, PL / 2))
        box('ground', (L - 2 * T + 0.02, W - T + 0.02, 0.02), (0, -T / 2, PL + 0.005))
        for i, (w, d) in enumerate(((2.6, 0.5), (2.2, 0.35))):
            box('stone', (w, d, PL * (2 - i) / 2), (R.uniform(-1, 1), -W / 2 - 0.2 - d / 2, PL * (2 - i) / 4))

    # --- Стіни ----------------------------------------------------------------
    def wall_x(x0, x1, y, openings, h=H):
        """Стіна вздовж X з прорізами [(cx, w, sill, top)]."""
        cur = x0
        for cx, w, sill, top in sorted(openings):
            a, b = cx - w / 2, cx + w / 2
            if a > cur:
                box('stone', (a - cur, T, h), ((a + cur) / 2, y, PL + h / 2))
            if sill > 0:
                box('stone', (w, T, sill), (cx, y, PL + sill / 2))
                box('stone', (w + 0.2, T + 0.12, 0.08), (cx, y, PL + sill))
            box('stone', (w, T, h - top), (cx, y, PL + top + (h - top) / 2))
            box('wood', (w + 0.5, T + 0.06, 0.22), (cx, y, PL + top + 0.11))
            cur = b
        if x1 > cur:
            box('stone', (x1 - cur, T, h), ((x1 + cur) / 2, y, PL + h / 2))

    def wall_y(y0, y1, x, openings, h=H):
        with frame((x, 0, 0), (0, 0, 90)):
            # у локальній системі стіна йде вздовж X
            wall_x(y0, y1, 0, openings, h)

    windows = []
    with part('Walls'):
        furnace_bay = 0
        for i in range(bays):
            cx = -L / 2 + (i + 0.5) * bay
            if i != furnace_bay and R.random() < 0.85:
                windows.append(('back', cx))
        wall_x(-L / 2, L / 2, W / 2 - T / 2,
               [(cx, 0.8, 1.4, 2.5) for side, cx in windows])
        door_y = R.uniform(-1.6, -0.2)
        wall_y(-W / 2, W / 2 - T, L / 2 - T / 2, [(door_y, 1.8, 0, 2.7)])
        wall_y(-W / 2, W / 2 - T, -L / 2 + T / 2, [(R.uniform(-2.0, -0.8), 0.7, 1.5, 2.4)])
        info['door_y'] = door_y
        # кутові контрфорси
        for sx in (-1, 1):
            box('stone', (0.9, 0.9, 1.4), (sx * (L / 2 + 0.05), W / 2 + 0.05, PL + 0.7), (0, 0, 0))
            box('stone', (0.9, 0.5, 0.5), (sx * (L / 2 + 0.05), W / 2 + 0.05, PL + 1.5), (0, 0, 0))

    # віконниці та двері
    with part('Shutters_Door'):
        for side, cx in windows:
            if R.random() < 0.7:
                ang = -R.uniform(10, 70)
                with frame((cx - 0.4, W / 2 + 0.02, PL + 1.95), (0, 0, ang)):
                    box('planks', (0.42, 0.05, 1.08), (-0.21, 0.03, 0))
                    box('iron', (0.35, 0.06, 0.04), (-0.18, 0.04, 0.35))
                    box('iron', (0.35, 0.06, 0.04), (-0.18, 0.04, -0.35))
        with frame((L / 2 - T / 2 + 0.3, door_y - 0.9, PL), (0, 0, -R.uniform(30, 80))):
            box('planks', (0.06, 1.78, 2.65), (0, 0.89, 1.325))
            for z in (0.4, 1.3, 2.2):
                box('iron', (0.02, 1.2, 0.06), (0.04, 0.6, z))
            box('wood', (0.08, 1.6, 0.14), (0.06, 0.89, 1.0), (45, 0, 0))

    # --- Відкритий фасад: стовпи, підкоси, обв'язка ---------------------------
    with part('Timber_Frame'):
        yf = -W / 2 + 0.2
        posts = [-L / 2 + i * bay for i in range(1, bays)]
        for x in posts:
            box('stone', (0.5, 0.5, 0.25), (x, yf, PL + 0.125))
            box('wood', (0.3, 0.3, H - 0.25), (x, yf, PL + 0.25 + (H - 0.25) / 2))
            for s in (-1, 1):
                beam('wood', (x + s * 0.15, yf, zt - 0.9), (x + s * 0.85, yf, zt - 0.2), 0.16, 0.16)
        box('wood', (L, 0.34, 0.32), (0, yf, zt + 0.16))
        box('wood', (L - 0.1, 0.34, 0.3), (0, W / 2 - T / 2, zt + 0.15))
        # низький парапет у випадкових прольотах
        for i in range(bays):
            if R.random() < 0.35:
                a = -L / 2 + i * bay + (0.6 if i == 0 else 0.15)
                b = -L / 2 + (i + 1) * bay - (0.6 if i == bays - 1 else 0.15)
                box('stone', (b - a, 0.45, 0.9), ((a + b) / 2, yf, PL + 0.45))

        # --- Ферми даху ---------------------------------------------------------
        sl = math.hypot(W / 2, rise)
        truss_x = [-L / 2 + 0.15] + [-L / 2 + i * bay for i in range(1, bays)] + [L / 2 - 0.15]
        for k, x in enumerate(truss_x):
            box('wood', (0.28, W + 0.3, 0.3), (x, 0, zt + 0.15))
            box('wood', (0.24, 0.24, rise), (x, 0, zb + rise / 2))
            for s in (-1, 1):
                beam('wood', (x, s * (W / 2 + 0.15), zb - 0.05), (x, 0, zr - 0.05), 0.24, 0.26)
                # підкоси від бабки до крокв
                beam('wood', (x, s * 0.12, zb + rise * 0.25), (x, s * W / 4.2, zb + rise * 0.52), 0.14, 0.14)
            if k in (0, len(truss_x) - 1):
                for s in (-1, 1):
                    # стояки фахверку на фронтоні
                    hh = rise * 0.5
                    box('wood', (0.2, 0.2, hh), (x, s * W / 4, zb + hh / 2))
        # прогони
        nrm = (math.sin(pitch * DEG), math.cos(pitch * DEG))
        for s in (-1, 1):
            for t in (0.35, 0.72):
                y = s * (W / 2) * (1 - t)
                z = zb + rise * t
                box('wood', (L + 0.9, 0.2, 0.2), (0, y + s * nrm[0] * 0.23, z + nrm[1] * 0.23), (-s * pitch, 0, 0))

    # фронтони: мазанка за фахверком
    with part('Gables'):
        for sx in (-1, 1):
            x = sx * (L / 2 - 0.36)
            pts = [(-W / 2, zt), (W / 2, zt), (0, zr + 0.05)]
            prism('plaster', pts, 0.2, (x, 0, 0), (0, 0, 90))

    # --- Дах ----------------------------------------------------------------------
    with part('Roof'):
        ovh, og, rt = 0.75, 0.55, 0.14
        off = 0.13 + 0.2 + 0.03 + rt / 2      # кроква + прогін + зазор
        c, s_ = math.cos(pitch * DEG), math.sin(pitch * DEG)
        slab_len = math.hypot(W / 2, rise) + ovh + 0.1
        for side in (-1, 1):
            # центр схилу: від гребеня вниз уздовж схилу на половину довжини
            d_y, d_z = side * c, -s_           # напрям униз по схилу
            mid = slab_len / 2 - 0.1
            cy = 0 + d_y * mid - side * s_ * off * 0
            cz = zr + d_z * mid
            ny, nz = side * s_, c              # нормаль схилу
            cy += ny * off
            cz += nz * off
            box('shingles', (L + 2 * og, slab_len, rt), (0, cy, cz), (-side * pitch, 0, 0),
                uv='roof', flip_v=(side > 0))
            # вітрові дошки по краю фронтонів
            for sx in (-1, 1):
                box('wood', (0.06, slab_len, 0.3), (sx * (L / 2 + og + 0.03), cy, cz - 0.05), (-side * pitch, 0, 0))
        # коник
        box('wood', (L + 2 * og + 0.1, 0.32, 0.32), (0, 0, zr + off / c + 0.02), (45, 0, 0))

    # --- Доменна (шахтна) піч з димарем ------------------------------------------
    fx, fy = -L / 2 + T + 1.55, W / 2 - T - 1.55
    hs = R.uniform(1.6, 2.2)
    chim_top = zr + R.uniform(1.4, 2.2)
    with part('Furnace', (fx, fy, PL)), frame((fx, fy, PL)):
        box('stone', (3.0, 3.0, 0.4), (0, 0, 0.2))
        box('brick', (2.6, 2.6, 1.3), (0, 0, 1.05))
        # кам'яні кути-опори
        for sx in (-1, 1):
            for sy in (-1, 1):
                box('stone', (0.45, 0.45, 1.5), (sx * 1.2, sy * 1.2, 1.1))
        z0 = 1.7
        r0, r1 = 1.25 * math.sqrt(2), 0.85 * math.sqrt(2)
        cyl('brick', r0, r1, hs, (0, 0, z0), seg=4, caps=True, phase=math.pi / 4)
        for t in (0.15, 0.55, 0.9):
            rr = r0 + (r1 - r0) * t
            band('iron', rr, z0 + hs * t - 0.06, z0 + hs * t + 0.06, 0.03, (0, 0, 0), seg=4,
                 phase=math.pi / 4)
        zc = z0 + hs
        cht = chim_top - PL - zc
        lathe('brick', [(0, 0), (0.75, 0), (0.62, cht * 0.5), (0.55, cht), (0, cht)], (0, 0, zc), seg=18)
        for t in (0.25, 0.55, 0.85):
            rr = 0.75 + (0.55 - 0.75) * t
            band('iron', rr - 0.01, zc + cht * t - 0.05, zc + cht * t + 0.05, 0.03, (0, 0, 0), seg=18)
        lathe('stone', [(0.45, cht), (0.72, cht), (0.72, cht + 0.18), (0.45, cht + 0.18)], (0, 0, zc), seg=18)
        lathe('molten', [(0.46, cht + 0.02), (0, cht + 0.02)], (0, 0, zc), seg=18)
        # пащa печі (до -Y)
        box('molten', (0.75, 0.1, 0.65), (0, -1.27, 0.85))
        box('iron', (1.2, 0.18, 0.14), (0, -1.33, 1.24))
        for sx in (-1, 1):
            box('iron', (0.14, 0.18, 0.75), (sx * 0.45, -1.33, 0.82))
        box('stone', (1.3, 0.35, 0.12), (0, -1.4, 0.44))
        # льотка / жолоб до ливарної ями
        for sx in (-1, 1):
            box('clay', (0.1, 1.9, 0.2), (sx * 0.2, -2.35, 0.32), (-6, 0, 0))
        box('clay', (0.5, 1.9, 0.08), (0, -2.35, 0.2), (-6, 0, 0))
        box('molten', (0.3, 1.85, 0.02), (0, -2.35, 0.26), (-6, 0, 0))
        # фурма з боку міхів (+X)
        lathe('iron', [(0, 0), (0.11, 0), (0.06, 0.6), (0, 0.6)], (1.25, 0, 0.9), (0, 90, 0), seg=10)
    info['furnace'] = (fx, fy)
    P.block(fx - 1.6, fx + 1.6, fy - 1.6, fy + 1.6)

    # --- Міхи з важелем -----------------------------------------------------------
    bx = fx + 1.85
    with part('Bellows', (bx, fy, PL)), frame((bx, fy, PL)):
        for yy in (-0.45, 0.45):
            with frame((0, yy, 0.9)):
                open_a = R.uniform(0.35, 0.6)
                pts = [(0.15, 0.02), (1.7, -0.13), (1.8, 0.15), (1.7, open_a), (0.15, 0.1)]
                prism('leather', pts, 0.74, (0, 0, 0))
                ab = math.degrees(math.atan2(0.15, 1.8))
                box('planks', (1.9, 0.86, 0.05), (0.95, 0, -0.06), (0, ab, 0))
                at = -math.degrees(math.atan2(open_a - 0.06, 1.75))
                box('planks', (1.9, 0.86, 0.05), (0.95, 0, (open_a + 0.08) / 2 + 0.03), (0, at, 0))
                lathe('iron', [(0, 0), (0.09, 0), (0.04, 0.42), (0, 0.42)], (0.2, 0, 0.05), (0, -90, 0), seg=10)
                # ланцюг до важеля
                box('iron', (0.03, 0.03, 2.55 - 0.9 - open_a), (1.55, 0, open_a + (2.55 - 0.9 - open_a) / 2))
        # підставка
        for xx in (0.4, 1.5):
            box('wood', (0.18, 1.9, 0.18), (xx, 0, 0.55))
            for yy in (-0.8, 0.8):
                box('wood', (0.16, 0.16, 0.5), (xx, yy, 0.25))
        # рама важеля
        for yy in (-1.05, 1.05):
            box('wood', (0.2, 0.2, 2.6), (2.35, yy, 1.3))
        box('wood', (0.22, 2.4, 0.22), (2.35, 0, 2.5))
        beam('wood', (1.0, 0, 2.55), (3.3, 0, 2.62), 0.16, 0.16)
        for yy in (-0.45, 0.45):
            beam('wood', (1.55, yy, 2.55), (1.55, 0, 2.55), 0.1, 0.1)
    P.block(bx - 0.2, bx + 3.5, fy - 1.2, fy + 1.2)

    # --- Ливарна яма з формою дзвона ----------------------------------------------
    px, py = fx, fy - 1.55 - 2.2
    with part('Casting_Pit', (px, py, PL)), frame((px, py, PL)):
        a = 1.35
        for s in (-1, 1):
            box('stone', (2 * a + 0.35, 0.35, 0.28), (0, s * a, 0.14))
            box('stone', (0.35, 2 * a - 0.35, 0.28), (s * a, 0, 0.14))
        box('ground', (2 * a - 0.3, 2 * a - 0.3, 0.02), (0, 0, 0.015))
        k = R.uniform(0.85, 1.05)
        lathe('clay', scaled(BELL_MOLD, k), (0, 0, -0.1), seg=24)
        for t in (0.15, 0.45, 0.75):
            z = t * 1.32 * k - 0.1
            rr = 0.78 * k - (0.78 - 0.44) * k * t
            band('iron', rr, z - 0.03, z + 0.03, 0.02, (0, 0, 0), seg=24)
        cyl('molten', 0.09, 0.09, 0.05, (0.0, 0, 1.32 * k - 0.1), seg=10)
        cyl('clay', 0.14, 0.11, 0.25, (0.22 * k, 0, 1.2 * k - 0.1), seg=10)
        cyl('molten', 0.1, 0.1, 0.01, (0.22 * k, 0, 1.2 * k + 0.15), seg=10)
    P.block(px - 1.6, px + 1.6, py - 1.6, py + 1.6)
    info['pit'] = (px, py, 1.32 * R.uniform(0.85, 1.05))

    # --- Тигельна піч -------------------------------------------------------------
    cx, cy = L / 2 - T - 1.15, W / 2 - T - 1.15
    with part('Crucible_Furnace', (cx, cy, PL)), frame((cx, cy, PL)):
        lathe('brick', [(0, 0), (0.85, 0), (0.85, 0.95), (0.55, 0.95), (0.55, 0.6), (0, 0.6)], seg=20)
        band('iron', 0.85, 0.4, 0.52, 0.03, (0, 0, 0), seg=20)
        band('iron', 0.85, 0.8, 0.92, 0.03, (0, 0, 0), seg=20)
        lathe('molten', [(0.545, 0.62), (0, 0.62)], seg=16)
        lathe('clay', [(0, 0.66), (0.2, 0.66), (0.3, 1.0), (0.32, 1.12), (0.28, 1.12), (0.25, 1.0), (0.19, 0.74), (0, 0.74)], seg=16)
        lathe('molten', [(0.265, 1.02), (0, 1.02)], seg=16)
        # отвір піддуву
        box('molten', (0.35, 0.05, 0.25), (0, -0.84, 0.25))
        box('iron', (0.5, 0.06, 0.06), (0, -0.86, 0.42))
    P.block(cx - 1.0, cx + 1.0, cy - 1.0, cy + 1.0)
    info['crucible'] = (cx, cy)

    # --- Готовий бронзовий дзвін на рамі -----------------------------------------
    hb = R.uniform(1.0, 1.35)
    fr_x, fr_y = L / 2 - T - 2.1, -W / 2 + 2.3
    with part('Bell_Frame', (fr_x, fr_y, PL)), frame((fr_x, fr_y, PL)):
        top = 3.05
        for s in (-1, 1):
            box('wood', (0.24, 0.24, top), (s * 1.15, 0, top / 2))
            box('wood', (0.24, 1.5, 0.22), (s * 1.15, 0, 0.11))
            for t in (-1, 1):
                beam('wood', (s * 1.15, t * 0.7, 0.2), (s * 1.15, 0, 1.2), 0.14, 0.14)
            beam('wood', (s * 1.15, 0, top - 0.75), (s * 0.45, 0, top - 0.1), 0.15, 0.15)
        box('wood', (2.6, 0.28, 0.3), (0, 0, top + 0.03))
    with part('Bronze_Bell', (fr_x, fr_y, PL + 0.55)), frame((fr_x, fr_y, PL + 0.55)):
        lathe('bronze', scaled(BELL, hb), seg=32, crease=50)
        for rr in (0, 90):
            with frame((0, 0, hb), (0, 0, rr)):
                box('bronze', (0.26 * hb, 0.07 * hb, 0.18 * hb), (0, 0, 0.08 * hb))
        box('iron', (0.06, 0.08, 3.05 - 0.55 - hb - 0.05), (0, 0, hb + (3.05 - 0.55 - hb) / 2 + 0.02))
        # серце дзвона
        cyl('iron', 0.025, 0.025, hb * 0.75, (0, 0, hb * 0.12), seg=8)
        lathe('iron', [(0, 0), (0.06 * hb, 0.02), (0.08 * hb, 0.1 * hb), (0.05 * hb, 0.18 * hb), (0, 0.2 * hb)],
              (0, 0, hb * 0.02), seg=12)
        # декоративні пояски
        for zz, rr in ((0.2, 0.385), (0.75, 0.33)):
            band('bronze', rr * hb, zz * hb - 0.012, zz * hb + 0.012, 0.012, (0, 0, 0), seg=32,
                 r_top=(rr - 0.003) * hb)
    P.block(fr_x - 1.5, fr_x + 1.5, fr_y - 0.9, fr_y + 0.9)

    # --- Пропси всередині -----------------------------------------------------------
    inside = (-L / 2 + T + 0.2, L / 2 - T - 0.2, -W / 2 + 0.5, W / 2 - T - 0.2)
    P.block(L / 2 - T - 0.5, L / 2, info['door_y'] - 1.2, info['door_y'] + 1.2)   # прохід до дверей
    placed = []

    def put(fn, name, w, d, region):
        pos = P.place(w, d, region)
        if pos:
            fn(R, name, (pos[0], pos[1], PL), R.uniform(0, 360))
            placed.append(name)

    put(prop_anvil, 'Anvil', 1.0, 1.0, inside)
    put(prop_trough, 'Quench_Trough', 2.0, 2.0, inside)
    put(prop_ingots, 'Bronze_Ingots', 0.7, 0.7, inside)
    put(prop_molds, 'Sand_Molds', 2.8, 2.8, inside)
    put(prop_ladle, 'Ladle', 1.6, 1.6, inside)
    put(prop_tongs, 'Tongs', 1.0, 1.0, inside)
    pos = P.place(2.0, 0.5, (inside[0] + 3.5, inside[1], inside[3] - 0.6, inside[3]))
    if pos:
        prop_rack(R, 'Tool_Rack', (pos[0], pos[1], PL), 0)
    for i in range(R.randint(2, 4)):
        put(prop_barrel, f'Barrel_In_{i}', 0.8, 0.8, inside)
    for i in range(R.randint(1, 3)):
        put(prop_crate, f'Crate_In_{i}', 0.9, 0.9, inside)

    # --- Зовні ----------------------------------------------------------------------
    P.block(-L / 2 - 0.5, L / 2 + 0.5, -W / 2 - 0.5, W / 2 + 0.5)
    P.block(-1.6, 1.6, -W / 2 - 1.2, -W / 2)
    prop_logpile(R, 'Woodpile_West', (-L / 2 - 0.9, R.uniform(-1.5, 1.0), 0), 90,
                 length=R.uniform(2.2, 3.4), rows=R.randint(3, 5))
    P.block(-L / 2 - 1.5, -L / 2 - 0.3, -3, 2.5)
    out = (-L / 2 - 6, L / 2 + 6, -W / 2 - 6, W / 2 + 5)
    pos = P.place(2.2, 2.2, out)
    if pos:
        prop_mound(R, 'Charcoal_Pile', (pos[0], pos[1], 0), 'charcoal', 'charcoal', 18, 1.1, 0.7)
    pos = P.place(2.0, 2.0, out)
    if pos:
        prop_mound(R, 'Ore_Pile', (pos[0], pos[1], 0), 'ground', 'stone', 22, 0.95, 0.55)
    for i in range(R.randint(3, 5)):
        pos = P.place(0.8, 0.8, (-L / 2 - 3, L / 2 + 3, -W / 2 - 3, -W / 2 - 0.2))
        if pos:
            prop_barrel(R, f'Barrel_Out_{i}', (pos[0], pos[1], 0), R.uniform(0, 360))
    for i in range(R.randint(2, 4)):
        pos = P.place(0.9, 0.9, out)
        if pos:
            prop_crate(R, f'Crate_Out_{i}', (pos[0], pos[1], 0), R.uniform(0, 360))
    info['lights'] = [
        ((fx, fy - 2.3, PL + 1.0), 220, (1.0, 0.45, 0.12)),
        ((cx, cy, PL + 1.5), 250, (1.0, 0.5, 0.15)),
        ((px, py, PL + 1.6), 120, (1.0, 0.45, 0.12)),
    ]
    info['chim_top'] = chim_top
    return info


# ----------------------------------------------------------------------------
# Текстури → зображення Blender, матеріали
# ----------------------------------------------------------------------------

def np_to_image(name, arr, noncolor, size):
    import numpy as np
    if arr.ndim == 2:
        arr = np.repeat(arr[..., None], 3, -1)
    rgba = np.ones((size, size, 4), np.float32)
    rgba[..., :3] = arr
    rgba = np.flipud(rgba)    # у Blender перший рядок — знизу
    old = bpy.data.images.get(name)
    if old:
        bpy.data.images.remove(old)
    img = bpy.data.images.new(name, size, size, alpha=False)
    img.colorspace_settings.name = 'Non-Color' if noncolor else 'sRGB'
    img.pixels.foreach_set(rgba.ravel())
    if TEXTURE_DIR:
        os.makedirs(bpy.path.abspath(TEXTURE_DIR), exist_ok=True)
        img.filepath_raw = os.path.join(bpy.path.abspath(TEXTURE_DIR), name + '.png')
        img.file_format = 'PNG'
        img.save()
    img.pack()
    return img


def _set_input(bsdf, names, value):
    for n in names:
        if n in bsdf.inputs:
            bsdf.inputs[n].default_value = value
            return bsdf.inputs[n]
    return None


def _inp(bsdf, names):
    for n in names:
        if n in bsdf.inputs:
            return bsdf.inputs[n]
    return None


def make_material(name, maps):
    mname = 'FD_' + name
    m = bpy.data.materials.get(mname) or bpy.data.materials.new(mname)
    if bpy.app.version < (5, 0, 0):
        m.use_nodes = True
    nt = m.node_tree
    nt.nodes.clear()
    out = nt.nodes.new('ShaderNodeOutputMaterial'); out.location = (600, 0)
    bsdf = nt.nodes.new('ShaderNodeBsdfPrincipled'); bsdf.location = (250, 0)
    nt.links.new(bsdf.outputs[0], out.inputs['Surface'])
    if maps is None:   # вода
        _set_input(bsdf, ['Base Color'], (0.03, 0.05, 0.045, 1))
        _set_input(bsdf, ['Roughness'], 0.04)
        return m
    y = 400

    def tex(key, label, noncolor):
        nonlocal y
        img = np_to_image(f'FD_{name}_{label}', maps[key], noncolor, maps[key].shape[0])
        n = nt.nodes.new('ShaderNodeTexImage'); n.image = img; n.location = (-400, y)
        n.interpolation = 'Linear'
        y -= 280
        return n

    t = tex('albedo', 'BaseColor', False)
    nt.links.new(t.outputs['Color'], _inp(bsdf, ['Base Color']))
    t = tex('roughness', 'Roughness', True)
    nt.links.new(t.outputs['Color'], _inp(bsdf, ['Roughness']))
    if float(maps['metallic'].max()) > 0.01:
        t = tex('metallic', 'Metallic', True)
        nt.links.new(t.outputs['Color'], _inp(bsdf, ['Metallic']))
    else:
        _set_input(bsdf, ['Metallic'], 0.0)
    t = tex('normal', 'Normal', True)
    nm = nt.nodes.new('ShaderNodeNormalMap'); nm.location = (-50, -500)
    nt.links.new(t.outputs['Color'], nm.inputs['Color'])
    nt.links.new(nm.outputs['Normal'], _inp(bsdf, ['Normal']))
    # AO та висоту теж зберігаємо (для рушія / експорту), але не підключаємо
    tex('ao', 'AO', True)
    tex('height', 'Height', True)
    if 'emissive' in maps:
        t = tex('emissive', 'Emissive', False)
        nt.links.new(t.outputs['Color'], _inp(bsdf, ['Emission Color', 'Emission']))
        _set_input(bsdf, ['Emission Strength'], 4.0)
    return m


# ----------------------------------------------------------------------------
# Збирання об'єктів
# ----------------------------------------------------------------------------

def build_objects(coll, materials):
    objs = []
    for name, p in PARTS.items():
        if not p.f:
            continue
        ox, oy, oz = p.origin
        verts = [(x - ox, y - oy, z - oz) for x, y, z in p.v]
        me = bpy.data.meshes.new('FD_' + name)
        me.from_pydata(verts, [], p.f)
        mats = sorted(set(p.mat))
        for mn in mats:
            me.materials.append(materials[mn])
        me.polygons.foreach_set('material_index', [mats.index(m) for m in p.mat])
        me.polygons.foreach_set('use_smooth', p.smooth)
        uvl = me.uv_layers.new(name='UVMap')
        flat = [c for fuv in p.uv for uv in fuv for c in uv]
        uvl.data.foreach_set('uv', flat)
        me.update()
        ob = bpy.data.objects.new('FD_' + name, me)
        ob.location = (ox, oy, oz)
        coll.objects.link(ob)
        objs.append(ob)
    return objs


def clear_previous():
    coll = bpy.data.collections.get('Foundry')
    if coll:
        for ob in list(coll.objects):
            bpy.data.objects.remove(ob, do_unlink=True)
        bpy.data.collections.remove(coll)
    for block in (bpy.data.meshes, bpy.data.materials, bpy.data.images, bpy.data.lights):
        for d in list(block):
            if d.name.startswith('FD_') and d.users == 0:
                block.remove(d)


def setup_scene(coll, info):
    sc = bpy.context.scene
    for pos, power, col in info['lights']:
        ld = bpy.data.lights.new('FD_Glow', 'POINT')
        ld.energy = power; ld.color = col; ld.shadow_soft_size = 0.4
        ob = bpy.data.objects.new('FD_Glow', ld); ob.location = pos
        coll.objects.link(ob)
    ld = bpy.data.lights.new('FD_Sun', 'SUN')
    ld.energy = 3.5; ld.color = (1.0, 0.9, 0.78); ld.angle = 0.02
    ob = bpy.data.objects.new('FD_Sun', ld)
    ob.rotation_euler = (52 * DEG, 0, -35 * DEG)
    coll.objects.link(ob)
    if sc.world is None:
        sc.world = bpy.data.worlds.new('World')
    if bpy.app.version < (5, 0, 0):
        sc.world.use_nodes = True
    bg = sc.world.node_tree.nodes.get('Background')
    if bg:
        bg.inputs[0].default_value = (0.42, 0.5, 0.62, 1)
        bg.inputs[1].default_value = 0.8
    cam_d = bpy.data.cameras.new('FD_Camera'); cam_d.lens = 26
    cam = bpy.data.objects.new('FD_Camera', cam_d)
    L, W = info['L'], info['W']
    cam.location = (L * 0.6 + 7, -W - 11, 8.0)
    coll.objects.link(cam)
    tgt = bpy.data.objects.new('FD_CamTarget', None)
    tgt.location = (0, 0, 3.2)
    coll.objects.link(tgt)
    c = cam.constraints.new('TRACK_TO'); c.target = tgt
    c.track_axis = 'TRACK_NEGATIVE_Z'; c.up_axis = 'UP_Y'
    sc.camera = cam
    try:
        sc.view_settings.view_transform = 'AgX'
    except Exception:
        pass
    # перемкнути 3D-в'юпорт у режим Material Preview
    try:
        for area in bpy.context.screen.areas:
            if area.type == 'VIEW_3D':
                for sp in area.spaces:
                    if sp.type == 'VIEW_3D':
                        sp.shading.type = 'MATERIAL'
    except Exception:
        pass


def main():
    t0 = time.time()
    import numpy as np
    PARTS.clear()
    UV_RNG.seed(SEED)
    clear_previous()
    coll = bpy.data.collections.new('Foundry')
    bpy.context.scene.collection.children.link(coll)

    print(f'[Foundry] seed={SEED}: генерую текстури {TEX_SIZE}px ...')
    materials = {}
    for i, (name, (fn, tile)) in enumerate(MATERIALS.items()):
        t = time.time()
        maps = fn(TEX_SIZE, np.random.default_rng([SEED, i]))
        materials[name] = make_material(name, maps)
        print(f'   {name:9s} {time.time() - t:5.1f}s')
    materials['water'] = make_material('water', None)

    print('[Foundry] будую геометрію ...')
    info = generate(random.Random(SEED))
    objs = build_objects(coll, materials)
    setup_scene(coll, info)
    nverts = sum(len(o.data.vertices) for o in objs)
    ntris = sum(len(p.vertices) - 2 for o in objs for p in o.data.polygons)
    print(f'[Foundry] готово: {len(objs)} об\'єктів, {nverts} вершин, {ntris} трикутників, '
          f'{info["bays"]} прольоти {info["L"]:.1f}×{info["W"]:.1f} м, {time.time() - t0:.1f}s')

    if EXPORT_GLB:
        path = bpy.path.abspath(EXPORT_GLB)
        bpy.context.view_layer.update()
        names = {o.name for o in coll.all_objects if o.type == 'MESH'}
        for o in bpy.context.view_layer.objects:
            o.select_set(o.name in names)
        bpy.ops.export_scene.gltf(filepath=path, export_format='GLB', use_selection=True)
        print('[Foundry] експортовано:', path)
    return info


# ширина тайла текстур (м) для UV
TILE = {k: v[1] for k, v in MATERIALS.items()}
TILE['water'] = 1.0


if __name__ == '__main__':
    main()
