# Procedural medieval pickaxe with PBR textures: the peasants' pick for quarrying and building.
#   python3 SourceArt/pickaxe.py [seed]      (needs numpy and Pillow, no Blender)
# Writes the full model to SourceArt/Pickaxe.glb and a light one for the village to
# Assets/FoE/Resources: Pickaxe.bytes, PickaxeAlbedo.png, PickaxeSurface.png, PickaxeNormal.png.
# Geometry: every part is a loft of cross-section rings. Textures: one 1024 px atlas
# (base colour, normal, occlusion/roughness/metallic) built from tileable noise.
# Units are metres, Y is up, the head points along ±X. The haft butt sits at the origin.
import io, json, math, pathlib, struct, sys, uuid
import numpy as np
from PIL import Image

root = pathlib.Path(__file__).resolve().parent
seed = int(sys.argv[1]) if len(sys.argv) > 1 else 7
rng = np.random.default_rng(seed)
S = 1024  # atlas size in pixels

# Atlas rectangles (x0, y0, x1, y1) in UV space, origin at the top left as in glTF.
def px(x0, y0, x1, y1): return (x0 / S, y0 / S, x1 / S, y1 / S)
RECT = {
    'wood':    px(0, 0, 256, 1024),     # haft: ~0.1 m round, 0.9 m long
    'leather': px(256, 0, 512, 640),
    'fitting': px(256, 640, 512, 1024),
    'collar':  px(512, 0, 768, 384),
    'adze':    px(512, 384, 768, 1024),
    'pick':    px(768, 0, 1024, 1024),
}

# ---------------------------------------------------------------- geometry
TURNS = 13  # spiral turns of the leather strap, shared by the mesh and the texture
parts = []  # (positions, normals, uvs, triangles)

def loft(rings, rect, cap0=True, cap1=True):
    """rings: (M, N, 3) closed cross sections. u runs around a ring, v along the rings."""
    R = np.asarray(rings, float)
    M, N, _ = R.shape
    du = np.roll(R, -1, 1) - np.roll(R, 1, 1)
    dv = np.gradient(R, axis=0)
    nrm = np.cross(dv, du)
    centre = R.mean(1, keepdims=True)
    if np.sum(nrm * (R - centre)) < 0:
        nrm = -nrm; flip = True
    else:
        flip = False
    nrm /= np.linalg.norm(nrm, axis=2, keepdims=True) + 1e-12
    x0, y0, x1, y1 = rect
    P = np.concatenate([R, R[:, :1]], 1)          # duplicate the seam column
    Nn = np.concatenate([nrm, nrm[:, :1]], 1)
    u = np.linspace(0, 1, N + 1)
    v = np.linspace(0, 1, M)
    UV = np.stack(np.broadcast_arrays(x0 + u[None] * (x1 - x0), y0 + v[:, None] * (y1 - y0)), -1)
    idx = np.arange(M * (N + 1)).reshape(M, N + 1)
    a, b, c, d = idx[:-1, :-1], idx[:-1, 1:], idx[1:, 1:], idx[1:, :-1]
    tris = np.concatenate([np.stack([a, b, c], -1).reshape(-1, 3), np.stack([a, c, d], -1).reshape(-1, 3)])
    if not flip: tris = tris[:, ::-1]   # (i,j),(i,j+1),(i+1,j+1) winds against cross(dv, du)
    pos, nor, uv, tri = [P.reshape(-1, 3)], [Nn.reshape(-1, 3)], [UV.reshape(-1, 2)], [tris]
    base = M * (N + 1)
    for end, ring in ((cap0, 0), (cap1, M - 1)):
        if not end: continue
        r = R[ring]; cen = r.mean(0)
        axis = R[min(ring + 1, M - 1)].mean(0) - R[max(ring - 1, 0)].mean(0)
        axis /= np.linalg.norm(axis)
        n = -axis if ring == 0 else axis
        ang = np.linspace(0, 2 * np.pi, N, endpoint=False)
        cu, cv = (x0 + x1) / 2, (y0 + y1) / 2
        ru, rv = (x1 - x0) * .2, min(y1 - y0, x1 - x0) * .2
        pos.append(np.vstack([cen, r])); nor.append(np.tile(n, (N + 1, 1)))
        uv.append(np.vstack([[cu, cv], np.c_[cu + ru * np.cos(ang), cv + rv * np.sin(ang)]]))
        j = np.arange(N)
        t = np.c_[np.full(N, base), base + 1 + j, base + 1 + (j + 1) % N]
        if np.dot(np.cross(r[1] - cen, r[2] - cen), n) < 0: t = t[:, ::-1]
        tri.append(t); base += N + 1
    parts.append((np.vstack(pos), np.vstack(nor), np.vstack(uv), np.vstack(tri)))

def superellipse(N, e, phase=0.0):
    t = np.linspace(0, 2 * np.pi, N, endpoint=False) + phase
    c, s = np.cos(t), np.sin(t)
    return np.c_[np.sign(c) * np.abs(c) ** (2 / e), np.sign(s) * np.abs(s) ** (2 / e)], t

def frames(path, ref):
    T = np.gradient(path, axis=0); T /= np.linalg.norm(T, axis=1, keepdims=True)
    A = np.cross(ref, T); A /= np.linalg.norm(A, axis=1, keepdims=True)
    return A, np.cross(T, A)

def sweep(path, ha, hb, profile, ref=(0, 0, 1)):
    A, B = frames(np.asarray(path, float), np.asarray(ref, float))
    return path[:, None] + A[:, None] * (ha[:, None, None] * profile[None, :, :1]) \
                         + B[:, None] * (hb[:, None, None] * profile[None, :, 1:])

def smooth(x, a, b): t = np.clip((x - a) / (b - a), 0, 1); return t * t * (3 - 2 * t)

wobble = np.cumsum(rng.normal(0, 1, 200)); wobble = (wobble - np.linspace(wobble[0], wobble[-1], 200)) / 60
def haft_radius(y):
    """Oval haft: wider in the swing plane (X), swelling at the butt and under the head."""
    w = np.interp(y, np.linspace(0, .9, 200), wobble) * .0006
    rx = .0175 + .0035 * smooth(y, .55, .76) + .003 * (1 - smooth(y, .0, .06)) + w
    rz = .0140 + .0025 * smooth(y, .55, .76) + .0025 * (1 - smooth(y, .0, .06)) + w
    return rx, rz

def around_haft(y, offset, N, e=2.2, bump=None):
    prof, t = superellipse(N, e)
    rx, rz = haft_radius(y)
    rings = []
    for i, yy in enumerate(y):
        o = offset[i] + (bump(i, t) if bump else 0)
        rings.append(np.c_[prof[:, 0] * (rx[i] + o), np.full(N, yy), prof[:, 1] * (rz[i] + o)])
    return np.array(rings)

def build(lod):
    """Every part of the pickaxe; lod 0 is the full model, lod 1 the light one used in the village."""
    global parts
    parts = []
    q = lambda full, game: game if lod else full
    # Haft: ash wood, 0.9 m, pokes 4 mm out of the eye.
    y = np.linspace(0.004, .897, q(90, 12))
    loft(around_haft(y, np.zeros_like(y), q(40, 10)), RECT['wood'], cap0=False)

    # Leather grip wrapped as a spiral strap: 13 turns, ridges where the turns overlap.
    y = np.linspace(.055, .315, q(160, 8))
    v = (y - y[0]) / (y[-1] - y[0])
    def strap(i, t):
        f = (t / (2 * np.pi) + v[i] * TURNS) % 1
        return .0011 * smooth(f, 0, .12) - .0006 * smooth(f, .85, 1)
    off = .0012 + .0016 * smooth(v, 0, .03) * (1 - smooth(v, .97, 1))
    loft(around_haft(y, off, q(56, 10), bump=None if lod else strap), RECT['leather'])

    # Iron butt ferrule.
    y = np.linspace(0, .032, q(14, 3))
    off = .0018 + .0006 * np.sin(np.pi * y / .032)
    loft(around_haft(y, off, q(40, 10)), RECT['fitting'], cap1=False)

    # Langets: riveted straps running down both faces of the haft (±Z) from the eye.
    def langet(side):
        y = np.linspace(.585, .775, q(30, 3))
        N = q(24, 6)
        prof, _ = superellipse(N, 6)
        rings = []
        for i, yy in enumerate(y):
            rx, rz = haft_radius(np.array([yy]))
            half = .0075 * (.75 + .25 * smooth(yy, .585, .64))
            x = prof[:, 0] * half
            surf = rz[0] * np.sqrt(np.clip(1 - (np.abs(x) / rx[0]) ** 2.2, 0, 1) ** (1 / 1.1))
            z = surf + .0003 + (prof[:, 1] + 1) * .0012
            rings.append(np.c_[x, np.full(N, yy), side * z])
        loft(rings, RECT['fitting'])
        for yy in (.61, .70) if not lod else ():
            rx, rz = haft_radius(np.array([yy]))
            rivet(np.array([0, yy, side * (rz[0] + .0027)]), np.array([0., 0., side]), .0033)

    def rivet(c, n, r):
        prof, _ = superellipse(16, 2)
        a = np.cross(n, [0, 1, 0] if abs(n[1]) < .9 else [1, 0, 0]); a /= np.linalg.norm(a); b = np.cross(n, a)
        th = np.linspace(0, np.pi / 2, 8)
        rings = [c + n * (r * .6 * np.sin(q) - .0008) + r * np.cos(q) * (prof[:, :1] * a + prof[:, 1:] * b) for q in th[:-1]]
        rings.append(c + n * (r * .6 - .0008) + .00015 * (prof[:, :1] * a + prof[:, 1:] * b))
        loft(rings, RECT['fitting'], cap0=False)

    langet(1); langet(-1)

    # Eye socket collar wrapped around the top of the haft.
    y = np.linspace(.765, .893, q(28, 5))
    t = (y - y[0]) / (y[-1] - y[0])
    flare = .0022 * (1 - smooth(t, 0, .18)) + .0016 * smooth(t, .85, 1)
    prof, _ = superellipse(q(44, 12), 4.5)
    rings = [np.c_[prof[:, 0] * (.0295 + f), np.full(len(prof), yy), prof[:, 1] * (.0245 + f)] for yy, f in zip(y, flare)]
    loft(rings, RECT['collar'])

    # Iron wedge split into the haft top.
    y = np.array([.8968, .8995]); rx, rz = haft_radius(y)
    prof, _ = superellipse(q(16, 6), 8)
    loft([np.c_[prof[:, 0] * rx[0] * .92, np.full(len(prof), yy), prof[:, 1] * .0022] for yy in y], RECT['fitting'])

    # Pick arm: square-ish section tapering to a point, drooping toward the tip.
    M = q(48, 10)
    s = np.linspace(0, 1, M)
    path = np.c_[.0 + .30 * s, .835 - .075 * s ** 1.7, np.zeros(M)]
    hv = .024 * (1 - s) ** .85 + .0012 + .003 * (1 - smooth(s, 0, .12))
    hz = .019 * (1 - s) ** .95 + .0010 + .002 * (1 - smooth(s, 0, .12))
    prof, _ = superellipse(q(36, 8), 2.8)
    loft(sweep(path, hv, hz, prof), RECT['pick'], cap0=False)

    # Adze arm: flattens and widens into a horizontal chisel edge.
    M = q(40, 8)
    s = np.linspace(0, 1, M)
    path = np.c_[-.0 - .215 * s, .835 - .05 * s ** 2, np.zeros(M)]
    hv = .022 * (1 - s) ** 1.1 + .0026 + .003 * (1 - smooth(s, 0, .12))
    hz = .0195 + .019 * s ** 2.2
    prof, _ = superellipse(q(40, 8), 5)
    loft(sweep(path, hv, hz, prof), RECT['adze'], cap0=False)
    return parts

# ---------------------------------------------------------------- textures
def noise(h, w, fy, fx, octaves=5, gain=.5, seed_off=0):
    """Tileable fractal value noise in [0, 1]."""
    r = np.random.default_rng(seed * 1000 + seed_off)
    out = np.zeros((h, w)); amp = 1; tot = 0
    for o in range(octaves):
        gy, gx = fy * 2 ** o, fx * 2 ** o
        lat = r.random((gy, gx))
        yy = np.arange(h) * gy / h; xx = np.arange(w) * gx / w
        y0 = yy.astype(int); x0 = xx.astype(int)
        ty = yy - y0; tx = xx - x0
        ty = ty * ty * (3 - 2 * ty); tx = tx * tx * (3 - 2 * tx)
        y1, x1 = (y0 + 1) % gy, (x0 + 1) % gx
        a = lat[y0][:, x0]; b = lat[y0][:, x1]; c = lat[y1][:, x0]; d = lat[y1][:, x1]
        top = a + (b - a) * tx; bot = c + (d - c) * tx
        out += amp * (top + (bot - top) * ty[:, None]); tot += amp; amp *= gain
    return out / tot

def cells(h, w, ny, nx, seed_off=0):
    """Tileable Worley distance to the nearest of ny*nx jittered points, 0 at a point."""
    r = np.random.default_rng(seed * 1000 + seed_off)
    gy, gx = np.mgrid[0:h, 0:w]; cy = gy * ny / h; cx = gx * nx / w
    iy, ix = cy.astype(int), cx.astype(int)
    best = np.full((h, w), 9.)
    jitter = r.random((ny, nx, 2))
    for dy in (-1, 0, 1):
        for dx in (-1, 0, 1):
            y_, x_ = iy + dy, ix + dx
            j = jitter[y_ % ny, x_ % nx]
            best = np.minimum(best, np.hypot(y_ + j[..., 0] - cy, x_ + j[..., 1] - cx))
    return best

# Colours below are sRGB; roughness, metalness, occlusion and height are linear.
albedo = np.zeros((S, S, 3)); rough = np.ones((S, S)); metal = np.zeros((S, S))
height = np.zeros((S, S)); ao = np.ones((S, S)); bump_scale = np.ones((S, S))

def region(name):
    x0, y0, x1, y1 = (np.array(RECT[name]) * S).round().astype(int)
    h, w = y1 - y0, x1 - x0
    # Frequencies are given per 256 px so features keep their size in every rectangle.
    nz = lambda fy, fx, *a, **k: noise(h, w, max(1, round(fy * h / 256)), max(1, round(fx * w / 256)), *a, **k)
    return (slice(y0, y1), slice(x0, x1)), h, w, nz

def lerp(a, b, t): return a + (b - a) * t[..., None]
def rgb(hexs): return np.array([int(hexs[i:i + 2], 16) / 255 for i in (0, 2, 4)])

# Wood: straight ash grain running along the haft, grime and hand polish.
sl, h, w, nz = region('wood')
warp = nz(2, 2, 4, seed_off=1)
grain = nz(1, 12, 4, gain=.6, seed_off=2)
rings_ = np.sin((np.arange(w)[None] / w * 11 + warp * 3 + grain * 1.5) * 2 * np.pi) * .5 + .5
fibres = nz(24, 96, 2, seed_off=3)
t = np.clip(rings_ ** 3 * .8 + grain * .5 - .25, 0, 1)
col = lerp(rgb('8c7256'), rgb('56402d'), t)
v = np.linspace(0, 1, h)[:, None]                              # 0 at the butt, 1 under the head
grime = np.clip(nz(3, 3, 4, seed_off=5) * 1.5 - .45, 0, 1)
wear = smooth(v, .3, .42) * (1 - smooth(v, .62, .75))          # hands polish the bare haft
col = lerp(col, rgb('3f2a19'), grime * (.55 - .35 * wear))
col = lerp(col, rgb('2e2119'), .55 * smooth(v, .82, 1) * np.ones_like(t))   # sweat and soot under the eye
col *= (.9 + .2 * fibres)[..., None]
albedo[sl] = col
rough[sl] = np.clip(.74 - .25 * wear - .08 * t + .1 * grime + .06 * fibres, .3, 1)
height[sl] = .6 * rings_ + .35 * fibres + .2 * grain
bump_scale[sl] = 1.4

# Leather: dark oiled hide, spiral strap seams aligned with the geometry, pores, worn gloss.
sl, h, w, nz = region('leather')
vv, uu = np.mgrid[0:h, 0:w]; vv = vv / h; uu = uu / w
f = (uu + vv * TURNS) % 1
seam = smooth(f, 0, .06) * (1 - smooth(f, .9, 1))
pore = nz(90, 90, 2, seed_off=6)
crease = nz(5, 5, 5, seed_off=7)
wornl = np.clip(nz(3, 3, 3, seed_off=8) * 1.6 - .5, 0, 1)
k = (uu * 40 - f * 0) % 1
stitch = ((k < .45) & (np.abs(f - .5) > .39) & (np.abs(f - .5) < .43)) * 1.0
col = lerp(rgb('5c3520'), rgb('2e1a10'), np.clip(crease * 1.4 - .35, 0, 1))
col = lerp(col, rgb('7a4f31'), wornl * .45)
col *= (.6 + .4 * seam)[..., None]
col = lerp(col, rgb('b39f7f'), stitch * .85)
albedo[sl] = col
rough[sl] = np.clip(.66 - .25 * wornl + .12 * pore + .1 * stitch, .3, .95)
height[sl] = .8 * seam + .2 * pore + .3 * crease + .35 * stitch
ao[sl] = .6 + .4 * seam
bump_scale[sl] = 1.2

# Iron: hammer-forged with dents, pits, patches of rust and black scale; edges honed bright.
def iron(name, k, tip=None):
    sl, h, w, nz = region(name)
    dents = cells(h, w, max(2, round(7 * h / 256)), max(2, round(7 * w / 256)), seed_off=11 + 10 * k)
    hammer = 1 - np.clip(1 - dents, 0, 1) ** 2
    pits = smooth(nz(40, 40, 2, seed_off=12 + 10 * k), .68, .8)
    mot = nz(3, 3, 5, seed_off=14 + 10 * k)
    rustm = smooth(nz(2.5, 2.5, 6, gain=.55, seed_off=15 + 10 * k) + .15 * pits, .6, .75)
    scale = smooth(nz(3, 3, 4, seed_off=16 + 10 * k), .5, .62) * (1 - rustm)
    hone = np.zeros((h, w))
    if tip is not None:
        hone = smooth(np.linspace(0, 1, h)[:, None] * np.ones((1, w)), tip, 1)
        rustm *= 1 - hone; scale *= 1 - hone
    col = lerp(rgb('8d8a86'), rgb('5f5c59'), mot)
    col = lerp(col, rgb('2a2826'), scale * .85)
    rust = lerp(rgb('6e3f27'), rgb('40251a'), nz(12, 12, 3, seed_off=17))
    col = lerp(col, rust, rustm)
    col = lerp(col, rgb('b8b6b2'), hone)
    albedo[sl] = col
    metal[sl] = np.clip(1 - rustm - scale * .3, 0, 1)
    rough[sl] = np.clip(.45 + .22 * mot + .4 * rustm + .2 * scale - .3 * hone + .1 * pits, .18, 1)
    height[sl] = .7 * hammer + .35 * rustm * nz(24, 24, 2, seed_off=18) - .35 * pits
    ao[sl] = 1 - .3 * pits
    bump_scale[sl] = 1.0

iron('collar', 1); iron('fitting', 2); iron('adze', 3, tip=.86); iron('pick', 4, tip=.78)

# Normal map from the height field (glTF/OpenGL: +X right, +Y up in the image).
def blur(a):
    return (np.roll(a, 1, 0) + np.roll(a, -1, 0) + np.roll(a, 1, 1) + np.roll(a, -1, 1) + 4 * a) / 8
# Each rectangle wraps onto itself, so its edges never sample a neighbouring material.
n = np.zeros((S, S, 3))
for name in RECT:
    sl = region(name)[0]
    hb = blur(height[sl]); k = bump_scale[sl] * 2.5
    dx = (np.roll(hb, -1, 1) - np.roll(hb, 1, 1)) * k
    dy = (np.roll(hb, 1, 0) - np.roll(hb, -1, 0)) * k
    nn = np.dstack([-dx, -dy, np.ones_like(dx)]); n[sl] = nn / np.linalg.norm(nn, axis=2, keepdims=True)
    # Cavity occlusion: pixels below their neighbourhood get darker.
    ao[sl] = np.clip(ao[sl] * (1 + 2.5 * np.minimum(hb - blur(blur(blur(hb))), 0)), 0, 1)

def png(a):
    b = io.BytesIO(); Image.fromarray(np.clip(a * 255 + .5, 0, 255).astype(np.uint8)).save(b, 'PNG', optimize=True); return b.getvalue()
tex_base = png(albedo)                                                 # sRGB
tex_orm = png(np.dstack([ao, rough, metal]))                           # linear
tex_nrm = png(n * .5 + .5)

# ---------------------------------------------------------------- glTF binary
build(0)
P = np.vstack([p[0] for p in parts]).astype(np.float32)
N_ = np.vstack([p[1] for p in parts]); N_ /= np.linalg.norm(N_, axis=1, keepdims=True)
UV = np.vstack([p[2] for p in parts]).astype(np.float32)
offs = np.cumsum([0] + [len(p[0]) for p in parts])
I = np.vstack([p[3] + o for p, o in zip(parts, offs)]).astype(np.uint32)

# Per-vertex tangents from the UV layout (accumulated per triangle, then orthogonalised).
tan = np.zeros((len(P), 3)); bit = np.zeros((len(P), 3))
p0, p1, p2 = P[I[:, 0]], P[I[:, 1]], P[I[:, 2]]
w0, w1, w2 = UV[I[:, 0]], UV[I[:, 1]], UV[I[:, 2]]
e1, e2 = p1 - p0, p2 - p0; d1, d2 = w1 - w0, w2 - w0
r = d1[:, 0] * d2[:, 1] - d2[:, 0] * d1[:, 1]; r = np.where(np.abs(r) < 1e-12, 1e-12, r)
sd = (e1 * d2[:, 1:] - e2 * d1[:, 1:]) / r[:, None]
td = (e2 * d1[:, :1] - e1 * d2[:, :1]) / r[:, None]
for k in range(3): np.add.at(tan, I[:, k], sd); np.add.at(bit, I[:, k], td)
tan -= N_ * np.sum(N_ * tan, 1, keepdims=True)
bad = np.linalg.norm(tan, axis=1) < 1e-9
tan[bad] = np.cross(N_[bad], [0, 1, 0.001]); tan /= np.linalg.norm(tan, axis=1, keepdims=True)
# glTF bitangent = cross(N, T) * w must point to image-up, which is -v.
wsign = np.where(np.sum(np.cross(N_, tan) * -bit, 1) < 0, -1.0, 1.0)
TAN = np.c_[tan, wsign].astype(np.float32)
N_ = N_.astype(np.float32)

blobs, views, accs = [], [], []
def add(data, target=None):
    while sum(len(b) for b in blobs) % 4: blobs.append(b'\0')
    off = sum(len(b) for b in blobs); blobs.append(data)
    views.append({'buffer': 0, 'byteOffset': off, 'byteLength': len(data), **({'target': target} if target else {})})
    return len(views) - 1
def accessor(a, typ, comp=5126, target=34962, minmax=False):
    accs.append({'bufferView': add(a.tobytes(), target), 'componentType': comp, 'count': len(a), 'type': typ,
                 **({'min': a.min(0).tolist(), 'max': a.max(0).tolist()} if minmax else {})})
    return len(accs) - 1
attr = {'POSITION': accessor(P, 'VEC3', minmax=True), 'NORMAL': accessor(N_, 'VEC3'),
        'TANGENT': accessor(TAN, 'VEC4'), 'TEXCOORD_0': accessor(UV, 'VEC2')}
ind = accessor(I.reshape(-1), 'SCALAR', 5125, 34963)
imgs = [{'bufferView': add(t), 'mimeType': 'image/png'} for t in (tex_base, tex_orm, tex_nrm)]
gltf = {
    'asset': {'version': '2.0', 'generator': 'The Fall of Empires pickaxe.py'},
    'scene': 0, 'scenes': [{'nodes': [0]}],
    'nodes': [{'name': 'Pickaxe', 'mesh': 0}],
    'meshes': [{'name': 'Pickaxe', 'primitives': [{'attributes': attr, 'indices': ind, 'material': 0}]}],
    'materials': [{'name': 'Pickaxe', 'pbrMetallicRoughness': {
        'baseColorTexture': {'index': 0}, 'metallicRoughnessTexture': {'index': 1},
        'metallicFactor': 1, 'roughnessFactor': 1},
        'normalTexture': {'index': 2}, 'occlusionTexture': {'index': 1}}],
    'samplers': [{'magFilter': 9729, 'minFilter': 9987, 'wrapS': 33071, 'wrapT': 33071}],
    'images': imgs,
    'textures': [{'sampler': 0, 'source': i} for i in range(3)],
    'accessors': accs, 'bufferViews': views,
}
bin_ = b''.join(blobs); bin_ += b'\0' * (-len(bin_) % 4)
gltf['buffers'] = [{'byteLength': len(bin_)}]
js = json.dumps(gltf, separators=(',', ':')).encode(); js += b' ' * (-len(js) % 4)
out = root / 'Pickaxe.glb'
out.write_bytes(struct.pack('<III', 0x46546C67, 2, 12 + 8 + len(js) + 8 + len(bin_))
                + struct.pack('<II', len(js), 0x4E4F534A) + js + struct.pack('<II', len(bin_), 0x004E4942) + bin_)
print(f'{out.name}: {len(P)} vertices, {len(I)} triangles, {out.stat().st_size / 1e6:.2f} MB')

# ---------------------------------------------------------------- Unity resources
# The village draws the light model. Pickaxe.bytes has the layout VillageScene.LoadTextured reads:
# vertex and index counts, position, normal and uv per vertex, then the indices.
res = root.parent / 'Assets' / 'FoE' / 'Resources'
game = build(1)
P = np.vstack([p[0] for p in game]); N_ = np.vstack([p[1] for p in game])
N_ /= np.linalg.norm(N_, axis=1, keepdims=True)
UV = np.vstack([p[2] for p in game])
offs = np.cumsum([0] + [len(p[0]) for p in game])
I = np.vstack([p[3] + o for p, o in zip(game, offs)])
# glTF is right-handed and Unity left-handed: mirror Z, reverse the winding, start v at the bottom.
P = P * [1, 1, -1]; N_ = N_ * [1, 1, -1]; I = I[:, ::-1]; UV = np.c_[UV[:, 0], 1 - UV[:, 1]]
face = np.cross(P[I[:, 1]] - P[I[:, 0]], P[I[:, 2]] - P[I[:, 0]])
assert np.mean(np.sum(face * N_[I].sum(1), 1) > 0) > .99, 'triangles face inward'
data = struct.pack('<ii', len(P), I.size) + np.hstack([P, N_, UV]).astype('<f4').tobytes() + I.astype('<i4').tobytes()
(res / 'Pickaxe.bytes').write_bytes(data)
for name, png_ in (('PickaxeAlbedo', tex_base), ('PickaxeSurface', tex_orm), ('PickaxeNormal', tex_nrm)):
    (res / (name + '.png')).write_bytes(png_)
    meta = res / (name + '.png.meta')
    if not meta.exists():  # keep the GUID of an existing import
        m = (res / 'SpearmanSkin.png.meta').read_text()
        m = m.replace(m.split('guid: ')[1].split('\n')[0], uuid.uuid4().hex)
        if name != 'PickaxeAlbedo': m = m.replace('sRGBTexture: 1', 'sRGBTexture: 0')
        if name == 'PickaxeNormal': m = m.replace('  textureType: 0', '  textureType: 1')
        m = m.replace('maxTextureSize: 2048', 'maxTextureSize: 1024')
        meta.write_text(m)
meta = res / 'Pickaxe.bytes.meta'
if not meta.exists():
    meta.write_text((res / 'Spearman.bytes.meta').read_text().replace('c244bbefad51414a901e934a442c3a80', uuid.uuid4().hex))
print(f'Pickaxe.bytes: {len(P)} vertices, {len(I)} triangles')
