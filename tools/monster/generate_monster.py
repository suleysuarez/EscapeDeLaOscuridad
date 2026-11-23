"""
Generates the low-poly monster of "Escape de la oscuridad" (organic faceted meshes + textures).

It writes:
  Assets/Models/Monster/monster_data.json   joints, parts and meshes (read by BuildMonster.cs in Unity)
  Assets/Textures/Tex_MonsterSkin.png, Tex_MonsterHead.png, Tex_MonsterCloth.png
and, with --preview, a rendering of the result to check the silhouette without opening Unity.

Run:  python tools/monster/generate_monster.py [--preview out.png]

Coordinates are Unity's (left-handed, Y up, the monster faces +Z). A triangle is front-facing when its
vertices go clockwise seen from outside, i.e. numpy.cross(b - a, c - a) points outwards.
Every limb hangs along -Y from its joint, like in the Unity hierarchy.
"""
import json
import math
import os
import sys

import numpy as np
from PIL import Image, ImageDraw, ImageFilter

HERE = os.path.dirname(os.path.abspath(__file__))
REPO = os.path.abspath(os.path.join(HERE, "..", ".."))
DATA_PATH = os.path.join(REPO, "Assets", "Models", "Monster", "monster_data.json")
TEX_DIR = os.path.join(REPO, "Assets", "Textures")

RNG = np.random.default_rng(7)

# Where the face features are (head space). The mesh is carved there and the texture is painted there.
FACE = {"eye_x": 0.054, "eye_y": 0.225, "brow_y": 0.272, "cheek_x": 0.072, "cheek_y": 0.135,
        "nose_y": 0.165, "mouth_y": 0.072}


# ------------------------------------------------------------------ mesh building

class Mesh:
    def __init__(self, name, material, uv="tri"):
        self.name = name
        self.material = material
        self.uv = uv                 # "tri" = triplanar by face direction, "front" = projection on XY
        self.v = []
        self.t = []

    def vertex(self, p):
        self.v.append(np.array(p, dtype=float))
        return len(self.v) - 1


def unit(a):
    return a / np.linalg.norm(a)


def frames(path):
    out = []
    n = len(path)
    for i, p in enumerate(path):
        if i == 0:
            t = path[1] - p
        elif i == n - 1:
            t = p - path[i - 1]
        else:
            t = path[i + 1] - path[i - 1]
        t = unit(t)
        ref = np.array([0.0, 0.0, 1.0])
        if abs(np.dot(t, ref)) > 0.9:
            ref = np.array([1.0, 0.0, 0.0])
        u = unit(np.cross(ref, t))
        v = np.cross(t, u)
        out.append((t, u, v))
    return out


def loft(mesh, path, radii, sides=8, start_angle=0.0, start_pole=None, end_pole=None,
         cap_start=True, cap_end=True):
    """Skin of elliptical rings along a path. radii[i] = (radius along u, radius along v)."""
    path = [np.array(p, dtype=float) for p in path]
    fr = frames(path)
    rings = []
    for p, (t, u, v), (ru, rv) in zip(path, fr, radii):
        ring = []
        for k in range(sides):
            a = start_angle + 2.0 * math.pi * k / sides
            ring.append(mesh.vertex(p + u * math.cos(a) * ru + v * math.sin(a) * rv))
        rings.append(ring)

    tris = []
    score = 0.0
    for i in range(len(rings) - 1):
        axis = (path[i] + path[i + 1]) / 2.0
        for k in range(sides):
            k2 = (k + 1) % sides
            a, b = rings[i][k], rings[i][k2]
            c, d = rings[i + 1][k2], rings[i + 1][k]
            tris.append((a, b, c))
            tris.append((a, c, d))
            n = np.cross(mesh.v[b] - mesh.v[a], mesh.v[c] - mesh.v[a])
            center = (mesh.v[a] + mesh.v[b] + mesh.v[c] + mesh.v[d]) / 4.0
            score += float(np.dot(n, center - axis))
    if score < 0:
        tris = [(a, c, b) for a, b, c in tris]

    def cap(ring, center_point, outward):
        c = mesh.vertex(center_point)
        for k in range(sides):
            k2 = (k + 1) % sides
            a, b = ring[k], ring[k2]
            n = np.cross(mesh.v[b] - mesh.v[c], mesh.v[a] - mesh.v[c])
            tri = (c, b, a) if np.dot(n, outward) >= 0 else (c, a, b)
            tris.append(tri)

    if cap_start:
        cap(rings[0], start_pole if start_pole is not None else path[0], -fr[0][0])
    if cap_end:
        cap(rings[-1], end_pole if end_pole is not None else path[-1], fr[-1][0])
    mesh.t += tris


def profile_loft(mesh, a, b, keys, count, sides=8, **kw):
    """Loft from point a to point b. keys = [(t, ru, rv, xoff, zoff), ...] sorted by t in 0..1."""
    a = np.array(a, dtype=float)
    b = np.array(b, dtype=float)
    ts = np.linspace(0.0, 1.0, count)
    kt = [k[0] for k in keys]
    path, radii = [], []
    for t in ts:
        vals = [np.interp(t, kt, [k[i] for k in keys]) for i in range(1, 5)]
        p = a + (b - a) * t + np.array([vals[2], 0.0, vals[3]])
        path.append(p)
        radii.append((vals[0], vals[1]))
    loft(mesh, path, radii, sides, **kw)


def sphere(mesh, center, rx, ry, rz, lat=4, sides=8):
    center = np.array(center, dtype=float)
    path, radii = [], []
    for j in range(1, lat):
        ang = math.pi * j / lat
        path.append(center + np.array([0.0, -math.cos(ang) * ry, 0.0]))
        s = math.sin(ang)
        radii.append((rx * s, rz * s))
    loft(mesh, path, radii, sides,
         start_pole=center + np.array([0.0, -ry, 0.0]), end_pole=center + np.array([0.0, ry, 0.0]))


def jitter(mesh, amount, seed):
    rng = np.random.default_rng(seed)
    for i in range(len(mesh.v)):
        mesh.v[i] = mesh.v[i] + rng.normal(0.0, amount, 3)


def carve(mesh, center, rx, ry, depth, zmin=0.0):
    """Pushes the front of the surface inwards (-Z) inside an ellipse: eye sockets, mouth."""
    for i, p in enumerate(mesh.v):
        if p[2] < zmin:
            continue
        d = math.sqrt(((p[0] - center[0]) / rx) ** 2 + ((p[1] - center[1]) / ry) ** 2)
        if d < 1.0:
            p[2] -= depth * (0.5 + 0.5 * math.cos(d * math.pi))


def bump(mesh, center, rx, ry, height, zmin=0.0):
    carve(mesh, center, rx, ry, -height, zmin)


# ------------------------------------------------------------------ the monster's parts

def build_meshes():
    meshes = {}

    def new(name, material, uv="tri"):
        m = Mesh(name, material, uv)
        meshes[name] = m
        return m

    # ---- torso (Spine joint, y up from the waist): sunken belly, ribcage with ribs, wide sloped shoulders
    m = new("Torso", "skin")
    keys = [(0.00, 0.150, 0.110, 0, 0), (0.12, 0.125, 0.092, 0, 0), (0.30, 0.122, 0.082, 0, -0.004),
            (0.46, 0.165, 0.108, 0, 0), (0.62, 0.218, 0.132, 0, 0.004), (0.78, 0.230, 0.138, 0, 0.004),
            (0.90, 0.200, 0.118, 0, 0), (0.99, 0.100, 0.080, 0, 0)]
    # keys use t in 0..1 along the height, so rescale them
    keys = [(k[0] / 0.99, k[1], k[2], k[3], k[4]) for k in keys]
    profile_loft(m, (0, 0, 0), (0, 0.99, 0), keys, 30, sides=14, start_angle=math.pi / 2 / 14 * 0)
    for i, p in enumerate(m.v):
        y = p[1]
        if 0.44 <= y <= 0.80:
            ridge = max(0.0, math.sin((y - 0.44) / 0.072 * math.pi))
            w = min(1.0, max(0.0, (p[2] - 0.02) / 0.09))
            r = np.array([p[0], 0.0, p[2]])
            if np.linalg.norm(r) > 1e-6:
                m.v[i] = p + unit(r) * 0.011 * ridge * w
    # pectorals and the yoke of the shoulders (trapezius)
    sphere(m, (-0.105, 0.69, 0.095), 0.092, 0.07, 0.055, lat=4, sides=8)
    sphere(m, (0.105, 0.69, 0.095), 0.092, 0.07, 0.055, lat=4, sides=8)
    yoke_x = [-0.34, -0.21, 0.0, 0.21, 0.34]
    yoke_y = [0.745, 0.80, 0.865, 0.80, 0.745]
    yoke_r = [(0.062, 0.070), (0.070, 0.082), (0.080, 0.090), (0.070, 0.082), (0.062, 0.070)]
    loft(m, [np.array([x, y, -0.005]) for x, y in zip(yoke_x, yoke_y)], yoke_r, sides=10)
    # rounded shoulders that the arms hang from
    sphere(m, (-0.37, 0.80, 0.0), 0.092, 0.088, 0.088, lat=4, sides=10)
    sphere(m, (0.37, 0.80, 0.0), 0.092, 0.088, 0.088, lat=4, sides=10)
    jitter(m, 0.0035, 1)

    # ---- pelvis and shorts waist (Hips joint)
    m = new("Pelvis", "skin")
    profile_loft(m, (0, -0.13, 0), (0, 0.10, 0),
                 [(0.0, 0.130, 0.095, 0, 0), (0.45, 0.165, 0.115, 0, 0), (1.0, 0.150, 0.100, 0, 0)], 5, sides=10)
    jitter(m, 0.003, 2)
    m = new("ShortsWaist", "cloth")
    profile_loft(m, (0, -0.15, 0), (0, 0.11, 0),
                 [(0.0, 0.185, 0.135, 0, 0), (0.5, 0.195, 0.14, 0, 0), (1.0, 0.180, 0.128, 0, 0)], 5, sides=10,
                 cap_start=False)
    jitter(m, 0.004, 3)

    # ---- neck (moderate length) and head (elongated skull, hollow eyes, wide dark mouth)
    m = new("Neck", "skin")
    profile_loft(m, (0, -0.06, 0), (0, 0.14, 0.01),
                 [(0.0, 0.092, 0.085, 0, 0), (0.5, 0.068, 0.064, 0, 0), (1.0, 0.066, 0.064, 0, 0)], 5, sides=10)
    jitter(m, 0.002, 4)

    m = new("Head", "head", uv="front")
    hk = [(0.00, 0.040, 0.045, 0, 0.020), (0.08, 0.066, 0.074, 0, 0.060), (0.22, 0.098, 0.106, 0, 0.045),
          (0.40, 0.116, 0.126, 0, 0.028), (0.58, 0.124, 0.138, 0, 0.016), (0.74, 0.122, 0.136, 0, 0.010),
          (0.88, 0.100, 0.116, 0, 0.000), (0.96, 0.062, 0.074, 0, -0.005), (1.00, 0.030, 0.040, 0, -0.008)]
    profile_loft(m, (0, -0.02, 0), (0, 0.40, 0), hk, 18, sides=18, start_angle=math.pi / 2,
                 start_pole=np.array([0.0, -0.03, 0.025]), end_pole=np.array([0.0, 0.41, -0.01]))
    # eye sockets, nose, open mouth, brow ridge and cheek hollows (see FACE: texture uses the same spots)
    for sx in (-1.0, 1.0):
        carve(m, (FACE["eye_x"] * sx, FACE["eye_y"], 0), 0.040, 0.050, 0.032, zmin=0.05)
        bump(m, (FACE["eye_x"] * sx, FACE["brow_y"], 0), 0.052, 0.014, 0.012, zmin=0.05)
        carve(m, (FACE["cheek_x"] * sx, FACE["cheek_y"], 0), 0.040, 0.048, 0.014, zmin=0.05)
    bump(m, (0.0, FACE["nose_y"], 0), 0.020, 0.048, 0.022, zmin=0.05)
    carve(m, (0.0, FACE["mouth_y"], 0), 0.066, 0.034, 0.036, zmin=0.05)
    sphere(m, (-0.125, 0.19, 0.0), 0.012, 0.040, 0.026, lat=3, sides=6)
    sphere(m, (0.125, 0.19, 0.0), 0.012, 0.040, 0.026, lat=3, sides=6)
    jitter(m, 0.0018, 5)

    # ---- arm (Shoulder joint): upper arm with deltoid and biceps, elbow ball
    m = new("UpperArm", "skin")
    profile_loft(m, (0, 0.0, 0), (0, -0.68, 0),
                 [(0.0, 0.082, 0.078, 0, 0), (0.15, 0.080, 0.076, 0, 0), (0.38, 0.066, 0.064, 0, 0.006),
                  (0.70, 0.052, 0.052, 0, 0), (1.0, 0.050, 0.050, 0, 0)], 8, sides=8, cap_start=False)
    sphere(m, (0, -0.68, 0), 0.058, 0.060, 0.058, lat=4, sides=8)
    jitter(m, 0.0025, 6)

    m = new("Forearm", "skin")
    profile_loft(m, (0, 0.0, 0), (0, -0.72, 0),
                 [(0.0, 0.054, 0.052, 0, 0), (0.16, 0.058, 0.054, 0, 0), (0.45, 0.044, 0.042, 0, 0),
                  (0.80, 0.032, 0.034, 0, 0), (1.0, 0.036, 0.034, 0, 0)], 8, sides=8, cap_start=False)
    sphere(m, (0, -0.72, 0), 0.034, 0.030, 0.032, lat=3, sides=8)
    jitter(m, 0.002, 7)

    # ---- hand: wide palm and thumb. Fingers hang from their own joints.
    m = new("Hand", "skin")
    profile_loft(m, (0, 0.0, 0), (0, -0.25, 0),
                 [(0.0, 0.036, 0.028, 0, 0), (0.25, 0.076, 0.034, 0, 0), (0.7, 0.074, 0.029, 0, 0.002),
                  (1.0, 0.068, 0.026, 0, 0.004)], 5, sides=8)
    profile_loft(m, (0.05, -0.05, 0.014), (0.10, -0.26, 0.09),
                 [(0.0, 0.024, 0.021, 0, 0), (0.5, 0.019, 0.017, 0, 0), (1.0, 0.009, 0.009, 0, 0)], 4, sides=6)
    jitter(m, 0.0018, 8)

    m = new("FingerBase", "skin")
    sphere(m, (0, 0, 0), 0.026, 0.026, 0.024, lat=3, sides=6)
    profile_loft(m, (0, 0, 0), (0, -0.28, 0),
                 [(0.0, 0.022, 0.021, 0, 0), (1.0, 0.015, 0.015, 0, 0)], 3, sides=6, cap_start=False)
    m = new("FingerTip", "skin")
    sphere(m, (0, 0, 0), 0.018, 0.018, 0.018, lat=3, sides=6)
    profile_loft(m, (0, 0, 0), (0, -0.24, 0),
                 [(0.0, 0.015, 0.015, 0, 0), (1.0, 0.010, 0.010, 0, 0)], 3, sides=6, cap_start=False)
    m = new("Claw", "claw")
    profile_loft(m, (0, 0, 0), (0, -0.22, 0),
                 [(0.0, 0.010, 0.010, 0, 0.0), (0.4, 0.0075, 0.0075, 0, 0.016), (0.75, 0.0042, 0.0042, 0, 0.052),
                  (1.0, 0.0006, 0.0006, 0, 0.10)], 6, sides=5, cap_start=False)

    # ---- leg (Hip joint): long, thin, with knee cap; shorts leg with a ragged hem
    m = new("Thigh", "skin")
    profile_loft(m, (0, 0.0, 0), (0, -0.7, 0),
                 [(0.0, 0.108, 0.104, 0, 0), (0.2, 0.102, 0.100, 0, 0), (0.55, 0.083, 0.082, 0, 0.002),
                  (0.9, 0.066, 0.068, 0, 0), (1.0, 0.066, 0.068, 0, 0)], 8, sides=8, cap_start=False)
    sphere(m, (0, -0.7, 0), 0.07, 0.074, 0.072, lat=4, sides=8)
    sphere(m, (0, -0.7, 0.05), 0.036, 0.040, 0.030, lat=3, sides=6)
    jitter(m, 0.0025, 9)

    m = new("ShortsLeg", "cloth")
    top, bottom = 0.08, -0.46
    path, radii = [], []
    for j in range(5):
        t = j / 4.0
        path.append(np.array([0.0, top + (bottom - top) * t, 0.0]))
        r = 0.130 + 0.075 * t * t
        radii.append((r, r * 0.95))
    loft(m, path, radii, sides=12, cap_start=False, cap_end=False)
    last = len(m.v) - 12
    teeth = [0.02, 0.17, 0.05, 0.20, 0.08, 0.14, 0.01, 0.19, 0.06, 0.16, 0.03, 0.12]
    for k in range(12):                           # torn hem: uneven teeth
        m.v[last + k][1] -= teeth[k]
        m.v[last + k][0] *= 0.92 + 0.14 * ((k * 0.37) % 1.0)
    jitter(m, 0.006, 10)

    m = new("Shin", "skin")
    profile_loft(m, (0, 0.0, 0), (0, -0.66, 0),
                 [(0.0, 0.064, 0.066, 0, 0), (0.15, 0.068, 0.078, 0, -0.012), (0.4, 0.050, 0.052, 0, -0.004),
                  (0.8, 0.040, 0.042, 0, 0), (1.0, 0.044, 0.044, 0, 0)], 8, sides=8, cap_start=False)
    sphere(m, (0, -0.66, 0), 0.042, 0.040, 0.042, lat=3, sides=8)
    jitter(m, 0.002, 11)

    m = new("Boot", "cloth")
    profile_loft(m, (0, -0.3, 0), (0, -0.64, 0),
                 [(0.0, 0.082, 0.084, 0, 0), (0.5, 0.075, 0.082, 0, 0), (1.0, 0.07, 0.078, 0, 0.004)], 4, sides=10,
                 cap_start=False)
    jitter(m, 0.003, 12)

    m = new("Foot", "cloth")
    profile_loft(m, (0, -0.61, -0.06), (0, -0.665, 0.33),
                 [(0.0, 0.055, 0.060, 0, 0), (0.25, 0.050, 0.066, 0, 0), (0.7, 0.042, 0.080, 0, 0),
                  (1.0, 0.030, 0.064, 0, 0)], 6, sides=8,
                 end_pole=np.array([0.0, -0.665, 0.37]), start_pole=np.array([0.0, -0.61, -0.12]))
    jitter(m, 0.003, 13)

    return meshes


# ------------------------------------------------------------------ rig: joints and parts

def build_rig():
    joints = []

    def J(name, parent, pos, rot=(0, 0, 0)):
        joints.append({"name": name, "parent": parent, "pos": list(pos), "rot": list(rot)})

    J("Body", "", (0, 0, 0))
    J("Hips", "Body", (0, 1.3, 0))
    J("Spine", "Hips", (0, 0, 0), (26, 0, 0))
    J("Neck", "Spine", (0, 0.9, 0.03), (18, 0, 0))
    J("Head", "Neck", (0, 0.11, 0), (-24, 0, 0))
    parts = []

    def P(name, joint, mesh, material, pos=(0, 0, 0), rot=(0, 0, 0), scale=(1, 1, 1)):
        parts.append({"name": name, "joint": joint, "mesh": mesh, "material": material,
                      "pos": list(pos), "rot": list(rot), "scale": list(scale)})

    P("Pelvis", "Hips", "Pelvis", "skin")
    P("ShortsWaist", "Hips", "ShortsWaist", "cloth")
    P("Torso", "Spine", "Torso", "skin")
    P("NeckMesh", "Neck", "Neck", "skin")
    P("HeadMesh", "Head", "Head", "head")

    for side, sign in (("L", -1.0), ("R", 1.0)):
        J("Shoulder" + side, "Spine", (0.37 * sign, 0.82, 0), (-14, 0, 16 * sign))
        J("Elbow" + side, "Shoulder" + side, (0, -0.68, 0), (-34, 0, -20 * sign))
        J("Hand" + side, "Elbow" + side, (0, -0.72, 0), (-6, 0, 0))
        P("UpperArm" + side, "Shoulder" + side, "UpperArm", "skin")
        P("Forearm" + side, "Elbow" + side, "Forearm", "skin")
        P("Palm" + side, "Hand" + side, "Hand", "skin")
        for i in range(1, 5):
            f = "Finger" + side + str(i)
            J(f, "Hand" + side, ((i - 2.5) * 0.04, -0.24, 0))
            J("FingerTip" + side + str(i), f, (0, -0.28, 0), (-34, 0, 0))
            J("Claw" + side + str(i), "FingerTip" + side + str(i), (0, -0.24, 0), (-30, 0, 0))
            P("FingerBase" + side + str(i), f, "FingerBase", "skin")
            P("FingerTipMesh" + side + str(i), "FingerTip" + side + str(i), "FingerTip", "skin")
            P("ClawMesh" + side + str(i), "Claw" + side + str(i), "Claw", "claw")

        J("Hip" + side, "Hips", (0.17 * sign, 0, 0), (-22, 0, 0))
        J("Knee" + side, "Hip" + side, (0, -0.7, 0), (42, 0, 0))
        P("Thigh" + side, "Hip" + side, "Thigh", "skin")
        P("ShortsLeg" + side, "Hip" + side, "ShortsLeg", "cloth")
        P("Shin" + side, "Knee" + side, "Shin", "skin")
        P("Boot" + side, "Knee" + side, "Boot", "cloth")
        P("Foot" + side, "Knee" + side, "Foot", "cloth")
    return joints, parts


def ground(meshes, joints, parts):
    """Shifts the hips so that the lowest vertex of the rest pose is exactly at y = 0."""
    world = world_transforms(joints)
    lowest = 1e9
    for part in parts:
        jr, jp = world[part["joint"]]
        mesh = meshes[part["mesh"]]
        for p in mesh.v:
            lowest = min(lowest, (jp + jr @ p)[1])
    for j in joints:
        if j["name"] == "Hips":
            j["pos"][1] -= lowest
            return j["pos"][1]


# ------------------------------------------------------------------ export

HEAD_BOUNDS = (-0.15, 0.15, -0.04, 0.44)   # x0, x1, y0, y1 of the front projection of the head
TRI_SCALE = 2.2


def triangle_uvs(mesh, tri):
    a, b, c = (mesh.v[i] for i in tri)
    if mesh.uv == "front":
        x0, x1, y0, y1 = HEAD_BOUNDS
        return [((p[0] - x0) / (x1 - x0), (p[1] - y0) / (y1 - y0)) for p in (a, b, c)]
    n = np.abs(np.cross(b - a, c - a))
    axis = int(np.argmax(n))
    out = []
    for p in (a, b, c):
        if axis == 1:
            out.append((p[0] * TRI_SCALE, p[2] * TRI_SCALE))
        elif axis == 2:
            out.append((p[0] * TRI_SCALE, p[1] * TRI_SCALE))
        else:
            out.append((p[2] * TRI_SCALE, p[1] * TRI_SCALE))
    return out


def export_mesh(mesh):
    verts, uvs, tris = [], [], []
    for tri in mesh.t:
        uv = triangle_uvs(mesh, tri)
        for k, i in enumerate(tri):
            verts += [float(round(x, 5)) for x in mesh.v[i]]
            uvs += [float(round(uv[k][0], 5)), float(round(uv[k][1], 5))]
            tris.append(len(tris))
    return {"name": mesh.name, "material": mesh.material, "v": verts, "uv": uvs, "t": tris}


# ------------------------------------------------------------------ textures

def tile_noise(size, grid, rng):
    g = rng.random((grid, grid))
    xs = np.arange(size) * grid / size
    i0 = np.floor(xs).astype(int) % grid
    i1 = (i0 + 1) % grid
    f = xs - np.floor(xs)
    f = f * f * (3 - 2 * f)
    top = g[np.ix_(i0, i0)] * (1 - f)[None, :] + g[np.ix_(i0, i1)] * f[None, :]
    bot = g[np.ix_(i1, i0)] * (1 - f)[None, :] + g[np.ix_(i1, i1)] * f[None, :]
    return top * (1 - f)[:, None] + bot * f[:, None]


def fractal(size, rng, octaves=(4, 8, 16, 32), weights=(0.5, 0.3, 0.15, 0.05)):
    out = np.zeros((size, size))
    for g, w in zip(octaves, weights):
        out += w * tile_noise(size, g, rng)
    return out


def skin_base(size, rng, blood_threshold=0.62):
    n = fractal(size, rng)
    base = np.array([158, 138, 132], dtype=float)           # grey, pale, a little pink
    img = np.zeros((size, size, 3))
    img[:] = base
    img *= (0.80 + 0.40 * n)[:, :, None]
    cold = fractal(size, rng, (3, 6), (0.7, 0.3))
    img[:, :, 0] -= 14 * np.clip(cold - 0.5, 0, 1) * 4       # bluish bruises
    img[:, :, 2] += 10 * np.clip(cold - 0.5, 0, 1) * 4
    blood = fractal(size, rng, (4, 9, 18), (0.5, 0.35, 0.15))
    mask = np.clip((blood - blood_threshold) * 6, 0, 1)                  # dried blood patches
    img = img * (1 - mask[:, :, None]) + np.array([96, 34, 32]) * mask[:, :, None]
    img += rng.normal(0, 3.0, img.shape)
    return np.clip(img, 0, 255)


def make_textures():
    os.makedirs(TEX_DIR, exist_ok=True)
    rng = np.random.default_rng(11)

    skin = skin_base(256, rng)
    Image.fromarray(skin.astype(np.uint8)).save(os.path.join(TEX_DIR, "Tex_MonsterSkin.png"))

    # Head: same skin, with the face painted on top (front projection, see HEAD_BOUNDS).
    head = skin_base(256, rng, blood_threshold=0.74)
    img = Image.fromarray(head.astype(np.uint8)).convert("RGB")
    x0, x1, y0, y1 = HEAD_BOUNDS
    sz = 256

    def to_px(x, y):
        return ((x - x0) / (x1 - x0) * (sz - 1), (1.0 - (y - y0) / (y1 - y0)) * (sz - 1))

    shade = Image.new("L", (sz, sz), 0)
    sd = ImageDraw.Draw(shade)
    for sx in (-1, 1):                                          # deep shadow around the sockets
        cx, cy = to_px(FACE["eye_x"] * sx, FACE["eye_y"])
        sd.ellipse((cx - 30, cy - 36, cx + 30, cy + 36), fill=150)
        cx, cy = to_px(FACE["cheek_x"] * sx, FACE["cheek_y"])
        sd.ellipse((cx - 20, cy - 26, cx + 20, cy + 26), fill=70)
    cx, cy = to_px(0.0, FACE["mouth_y"])
    sd.ellipse((cx - 40, cy - 28, cx + 40, cy + 28), fill=110)
    shade = shade.filter(ImageFilter.GaussianBlur(7))
    img = Image.composite(Image.new("RGB", (sz, sz), (28, 24, 26)), img, shade)

    d = ImageDraw.Draw(img)
    for sx in (-1, 1):                                          # eyes: completely black
        cx, cy = to_px(FACE["eye_x"] * sx, FACE["eye_y"])
        d.ellipse((cx - 17, cy - 24, cx + 17, cy + 24), fill=(3, 3, 4))
    cx, cy = to_px(0.0, FACE["mouth_y"])                        # mouth: wide, dark, few uneven teeth
    d.ellipse((cx - 35, cy - 20, cx + 35, cy + 20), fill=(14, 3, 5))
    for tx, length in ((-24, 6), (-14, 11), (-5, 7), (6, 10), (15, 6), (24, 9)):
        d.polygon([(cx + tx - 2.4, cy - 16), (cx + tx + 2.4, cy - 16), (cx + tx, cy - 16 + length)],
                  fill=(150, 140, 120))
    for sx in (-1, 1):                                          # nostrils
        nx, ny = to_px(0.012 * sx, FACE["nose_y"] - 0.012)
        d.ellipse((nx - 3, ny - 4, nx + 3, ny + 4), fill=(30, 12, 12))
    img.save(os.path.join(TEX_DIR, "Tex_MonsterHead.png"))

    # Cloth: ragged, dark, stained.
    n = fractal(128, rng, (4, 8, 16), (0.5, 0.35, 0.15))
    cloth = np.zeros((128, 128, 3))
    cloth[:] = (30, 29, 33)
    cloth *= (0.55 + 0.9 * n)[:, :, None]
    stain = np.clip((fractal(128, rng, (3, 7)) - 0.65) * 6, 0, 1)
    cloth = cloth * (1 - stain[:, :, None]) + np.array([62, 26, 24]) * stain[:, :, None]
    cloth += rng.normal(0, 2.0, cloth.shape)
    Image.fromarray(np.clip(cloth, 0, 255).astype(np.uint8)).save(os.path.join(TEX_DIR, "Tex_MonsterCloth.png"))


# ------------------------------------------------------------------ preview (software renderer)

def euler_matrix(rot):
    x, y, z = (math.radians(a) for a in rot)
    cx, sx, cy, sy, cz, sz = math.cos(x), math.sin(x), math.cos(y), math.sin(y), math.cos(z), math.sin(z)
    rx = np.array([[1, 0, 0], [0, cx, -sx], [0, sx, cx]])
    ry = np.array([[cy, 0, sy], [0, 1, 0], [-sy, 0, cy]])
    rz = np.array([[cz, -sz, 0], [sz, cz, 0], [0, 0, 1]])
    return ry @ rx @ rz


def world_transforms(joints):
    world = {"": (np.eye(3), np.zeros(3))}
    for j in joints:
        pr, pp = world[j["parent"]]
        r = pr @ euler_matrix(j["rot"])
        p = pp + pr @ np.array(j["pos"])
        world[j["name"]] = (r, p)
    return world


def load_texture(name):
    return np.asarray(Image.open(os.path.join(TEX_DIR, name)).convert("RGB"), dtype=float)


def render_preview(meshes, joints, parts, path):
    world = world_transforms(joints)
    textures = {"skin": load_texture("Tex_MonsterSkin.png"), "head": load_texture("Tex_MonsterHead.png"),
                "cloth": load_texture("Tex_MonsterCloth.png"), "claw": None}
    flat = {"claw": np.array([40, 28, 28], float)}

    tris = []   # world-space triangles with uv and material
    for part in parts:
        mesh = meshes[part["mesh"]]
        jr, jp = world[part["joint"]]
        pr = euler_matrix(part["rot"])
        scale = np.array(part["scale"])
        for tri in mesh.t:
            uv = triangle_uvs(mesh, tri)
            pts = []
            for i in tri:
                local = pr @ (mesh.v[i] * scale) + np.array(part["pos"])
                pts.append(jp + jr @ local)
            tris.append((pts, uv, part["material"]))

    def view(yaw_deg, width=520, height=760, scale=235.0, center=None):
        r = euler_matrix((0, yaw_deg, 0))
        if center is None:
            allp = np.array([r @ q for pts, _, _ in tris for q in pts])
            center = ((allp[:, 0].min() + allp[:, 0].max()) / 2, (allp[:, 1].min() + allp[:, 1].max()) / 2)
        cam_x, cam_y = center
        img = np.full((height, width, 3), 235.0)
        zbuf = np.full((height, width), -1e9)
        light = unit(np.array([0.35, 0.55, 0.8]))
        for pts, uv, material in tris:
            p = [r @ q for q in pts]
            n = np.cross(p[1] - p[0], p[2] - p[0])
            ln = np.linalg.norm(n)
            if ln < 1e-12:
                continue
            n = n / ln
            if n[2] <= 0:           # back-facing seen from +Z: Unity would not draw it
                continue
            shade = 0.30 + 0.70 * max(0.0, float(np.dot(n, light)))
            sx = [width / 2 - (q[0] - cam_x) * scale for q in p]     # camera at +Z looks to -Z: right = -X
            sy = [height / 2 - (q[1] - cam_y) * scale for q in p]
            minx, maxx = int(max(0, min(sx))), int(min(width - 1, max(sx)))
            miny, maxy = int(max(0, min(sy))), int(min(height - 1, max(sy)))
            if minx > maxx or miny > maxy:
                continue
            xs, ys = np.meshgrid(np.arange(minx, maxx + 1) + 0.5, np.arange(miny, maxy + 1) + 0.5)
            d = (sy[1] - sy[2]) * (sx[0] - sx[2]) + (sx[2] - sx[1]) * (sy[0] - sy[2])
            if abs(d) < 1e-9:
                continue
            w0 = ((sy[1] - sy[2]) * (xs - sx[2]) + (sx[2] - sx[1]) * (ys - sy[2])) / d
            w1 = ((sy[2] - sy[0]) * (xs - sx[2]) + (sx[0] - sx[2]) * (ys - sy[2])) / d
            w2 = 1 - w0 - w1
            inside = (w0 >= 0) & (w1 >= 0) & (w2 >= 0)
            if not inside.any():
                continue
            depth = w0 * p[0][2] + w1 * p[1][2] + w2 * p[2][2]
            sub = zbuf[miny:maxy + 1, minx:maxx + 1]
            ok = inside & (depth > sub)
            if not ok.any():
                continue
            tex = textures.get(material)
            if tex is None:
                col = np.broadcast_to(flat["claw"], ok.shape + (3,))
            else:
                u = (w0 * uv[0][0] + w1 * uv[1][0] + w2 * uv[2][0]) % 1.0
                v = (w0 * uv[0][1] + w1 * uv[1][1] + w2 * uv[2][1]) % 1.0
                th, tw = tex.shape[:2]
                col = tex[((1 - v) * (th - 1)).astype(int) % th, (u * (tw - 1)).astype(int) % tw]
            region = img[miny:maxy + 1, minx:maxx + 1]
            region[ok] = col[ok] * shade
            sub[ok] = depth[ok]
        return Image.fromarray(np.clip(img, 0, 255).astype(np.uint8))

    # front, three-quarters and side views (the side view is the front rotated 90 degrees)
    hr, hp = world["Head"]
    head_c = hp + hr @ np.array([0.0, 0.24, 0.03])
    views = [view(0), view(-35), view(-90)]
    heads = [view(0, 400, 400, 900.0, (head_c[0], head_c[1])),
             view(-35, 400, 400, 900.0, ((euler_matrix((0, -35, 0)) @ head_c)[0], head_c[1])),
             view(-90, 400, 400, 900.0, ((euler_matrix((0, -90, 0)) @ head_c)[0], head_c[1]))]
    head_sheet = Image.new("RGB", (1200, 400))
    for i, h in enumerate(heads):
        head_sheet.paste(h, (i * 400, 0))
    head_sheet.save(path.replace(".png", "_head.png"))
    sheet = Image.new("RGB", (sum(v.width for v in views), views[0].height))
    x = 0
    for v in views:
        sheet.paste(v, (x, 0))
        x += v.width
    sheet.save(path)


# ------------------------------------------------------------------ main

def main():
    meshes = build_meshes()
    joints, parts = build_rig()
    hips_y = ground(meshes, joints, parts)
    print("hips height after grounding:", round(hips_y, 3))
    world = world_transforms(joints)
    top = -1e9
    for part in parts:
        jr, jp = world[part["joint"]]
        for p in meshes[part["mesh"]].v:
            top = max(top, (jp + jr @ p)[1])
    print("height of the rest pose (head top):", round(top, 3))
    make_textures()

    os.makedirs(os.path.dirname(DATA_PATH), exist_ok=True)
    data = {"joints": joints, "parts": parts, "meshes": [export_mesh(m) for m in meshes.values()]}
    with open(DATA_PATH, "w") as f:
        json.dump(data, f, separators=(",", ":"))

    triangles = sum(len(m.t) for m in meshes.values())
    print("meshes:", len(meshes), "triangles in unique meshes:", triangles)
    total = 0
    for p in parts:
        total += len(meshes[p["mesh"]].t)
    print("triangles in the whole monster:", total)

    if "--preview" in sys.argv:
        out = sys.argv[sys.argv.index("--preview") + 1]
        render_preview(meshes, joints, parts, out)
        print("preview:", out)


if __name__ == "__main__":
    main()
