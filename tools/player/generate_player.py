"""
Generates the player character of "Escape de la oscuridad": a young adventurer in an olive hooded jacket with a
backpack, holding a flashlight, as faceted low-poly meshes + small textures.
(Reference: docs/reference/player_reference.png)

It reuses the modeling helpers of tools/monster/generate_monster.py (lofts, spheres...) and writes:
  Assets/Models/Player/player_data.json   joints, parts and meshes (read by BuildPlayer.cs in Unity)
  Assets/Textures/Tex_Player*.png
and, with --preview, a rendering of the result (front, three-quarters, side, back).

Run:  python tools/player/generate_player.py [--preview out.png]

Unity coordinates (left-handed, Y up, the character faces +Z). Every limb hangs along -Y from its joint.
The model is about 1.8 units tall, standing on y = 0.
"""
import json
import math
import os
import sys

import numpy as np
from PIL import Image, ImageDraw, ImageFilter

HERE = os.path.dirname(os.path.abspath(__file__))
REPO = os.path.abspath(os.path.join(HERE, "..", ".."))
sys.path.insert(0, os.path.join(HERE, "..", "monster"))

import generate_monster as gm                                   # noqa: E402  (shared modeling helpers)
from generate_monster import (Mesh, loft, profile_loft, sphere, jitter, carve, bump, unit,   # noqa: E402
                              euler_matrix, world_transforms, fractal)

DATA_PATH = os.path.join(REPO, "Assets", "Models", "Player", "player_data.json")
TEX_DIR = os.path.join(REPO, "Assets", "Textures")

# Where the face features are (head space): the mesh is carved there and the texture is painted there.
FACE = {"eye_x": 0.034, "eye_y": 0.105, "brow_y": 0.131, "nose_y": 0.068, "mouth_y": 0.020}
FACE_BOUNDS = (-0.10, 0.10, -0.05, 0.23)    # x0, x1, y0, y1 of the front projection of the head
TRI_SCALE = 2.6
HEAD_SCALE = (1.22, 1.22, 1.22)   # the head is 22 % bigger than real: the face can be seen from far away


# ------------------------------------------------------------------ small helpers

def box(mesh, center, w, h, d, yaw=0.0):
    """An axis-aligned box (w along x, h along y, d along z) made as a 4-sided loft."""
    c = np.array(center, dtype=float)
    a = c - np.array([0.0, h / 2.0, 0.0])
    b = c + np.array([0.0, h / 2.0, 0.0])
    s = 1.0 / math.sqrt(2.0)
    loft(mesh, [a, b], [(w / 2.0 / s, d / 2.0 / s)] * 2, sides=4, start_angle=math.pi / 4.0)


def cut(mesh, predicate):
    """Removes the triangles whose center satisfies predicate(center)."""
    keep = []
    for tri in mesh.t:
        center = sum(mesh.v[i] for i in tri) / 3.0
        if not predicate(center):
            keep.append(tri)
    mesh.t = keep


def tuft(mesh, base, direction, length, width):
    """A pointed lock of hair from 'base' in 'direction'."""
    base = np.array(base, dtype=float)
    d = unit(np.array(direction, dtype=float))
    path = [base, base + d * length * 0.5, base + d * length]
    loft(mesh, path, [(width, width), (width * 0.7, width * 0.7), (0.002, 0.002)], sides=5, cap_start=False)


# ------------------------------------------------------------------ the parts

def build_meshes():
    meshes = {}

    def new(name, material, uv="tri"):
        m = Mesh(name, material, uv)
        meshes[name] = m
        return m

    # ---------------- head, face, ears, neck, hair
    m = new("Head", "face", uv="front")
    hk = [(0.00, 0.038, 0.042, 0, 0.044), (0.12, 0.068, 0.074, 0, 0.034), (0.30, 0.084, 0.090, 0, 0.022),
          (0.55, 0.087, 0.099, 0, 0.012), (0.78, 0.085, 0.097, 0, 0.008), (0.92, 0.066, 0.076, 0, 0.000),
          (1.00, 0.028, 0.034, 0, -0.005)]
    profile_loft(m, (0, -0.04, 0), (0, 0.22, 0), hk, 15, sides=16, start_angle=math.pi / 2,
                 start_pole=np.array([0.0, -0.045, 0.045]), end_pole=np.array([0.0, 0.225, -0.005]))
    for sx in (-1.0, 1.0):
        carve(m, (FACE["eye_x"] * sx, FACE["eye_y"], 0), 0.021, 0.014, 0.006, zmin=0.04)
        bump(m, (FACE["eye_x"] * sx, FACE["brow_y"], 0), 0.028, 0.008, 0.007, zmin=0.04)
    bump(m, (0.0, FACE["nose_y"], 0), 0.012, 0.030, 0.014, zmin=0.04)            # nose
    carve(m, (0.0, FACE["mouth_y"], 0), 0.030, 0.007, 0.004, zmin=0.04)            # mouth line
    sphere(m, (-0.088, 0.085, -0.002), 0.008, 0.026, 0.017, lat=3, sides=6)        # ears
    sphere(m, (0.088, 0.085, -0.002), 0.008, 0.026, 0.017, lat=3, sides=6)
    jitter(m, 0.0007, 21)

    # Eyeballs: a white sphere in each socket with a dark iris looking a little to the side, so the eyes are seen
    # even from far away (the painted face alone was too small).
    m = new("EyeWhite", "eyewhite")
    n = new("Iris", "iris")
    for sx in (-1.0, 1.0):
        sphere(m, (FACE["eye_x"] * sx, FACE["eye_y"], 0.099), 0.0150, 0.0112, 0.0125, lat=4, sides=8)
        sphere(n, (FACE["eye_x"] * sx + 0.0035, FACE["eye_y"], 0.1085), 0.0072, 0.0080, 0.0050, lat=3, sides=8)

    m = new("Neck", "skin")
    profile_loft(m, (0, -0.07, 0), (0, 0.08, 0.004), [(0.0, 0.050, 0.046, 0, 0), (1.0, 0.044, 0.042, 0, 0)], 4, sides=10)

    # Short, messy, dark brown hair: a cap that leaves the face free, and locks that stick out.
    m = new("Hair", "hair")
    hc = np.array([0.0, 0.113, 0.004])
    sphere(m, hc, 0.108, 0.146, 0.134, lat=5, sides=14)
    cut(m, lambda c: c[1] < 0.078 + 0.020 * math.sin(7.0 * math.atan2(c[0], c[2])) or (c[2] > 0.040 and c[1] < 0.148))
    rng = np.random.default_rng(3)
    for k in range(30):                                       # messy locks over the whole cap, lying down
        ang = rng.uniform(0, 2 * math.pi)
        phi = rng.uniform(0.25, 1.25)                         # angle from the top of the head
        base = hc + np.array([math.cos(ang) * 0.098 * math.sin(phi), 0.135 * math.cos(phi), math.sin(ang) * 0.122 * math.sin(phi)])
        normal = unit(base - hc)
        direction = normal + np.array([rng.uniform(-0.3, 0.3), rng.uniform(-0.45, -0.05), rng.uniform(-0.3, 0.3)])
        tuft(m, base, direction, rng.uniform(0.036, 0.060), rng.uniform(0.020, 0.028))
    for k, x in enumerate((-0.052, -0.018, 0.018, 0.053)):     # fringe over the forehead
        tuft(m, (x, 0.158, 0.112), (x * 1.6, -0.35, 0.9), 0.040 + 0.012 * (k % 2), 0.018)
    for sx in (-1.0, 1.0):                                     # sideburns
        tuft(m, (sx * 0.084, 0.13, 0.046), (sx * 0.25, -0.9, 0.25), 0.05, 0.011)
    jitter(m, 0.0008, 22)

    # ---------------- torso: a dark T-shirt, the open olive jacket with the hood down, the backpack
    m = new("Tee", "tee")
    profile_loft(m, (0, -0.22, 0), (0, 0.33, 0),
                 [(0.0, 0.135, 0.095, 0, 0), (0.30, 0.147, 0.100, 0, 0), (0.62, 0.168, 0.108, 0, 0),
                  (0.86, 0.172, 0.105, 0, 0), (1.0, 0.062, 0.052, 0, 0)], 12, sides=14)
    jitter(m, 0.0008, 23)

    m = new("Jacket", "jacket")
    profile_loft(m, (0, -0.30, 0), (0, 0.31, 0),
                 [(0.0, 0.160, 0.122, 0, 0), (0.30, 0.156, 0.118, 0, 0), (0.62, 0.190, 0.132, 0, 0),
                  (0.88, 0.198, 0.126, 0, 0), (1.0, 0.078, 0.072, 0, 0)], 14, sides=18, start_angle=math.pi / 18.0,
                 cap_start=False)
    cut(m, lambda c: c[2] > 0.02 and abs(c[0]) < 0.050 and c[1] < 0.27)        # the jacket is open at the front
    for sx in (-1.0, 1.0):                                    # the two edges of the opening
        profile_loft(m, (sx * 0.054, -0.30, 0.118), (sx * 0.060, 0.27, 0.124),
                     [(0.0, 0.011, 0.014, 0, 0), (1.0, 0.012, 0.015, 0, 0)], 6, sides=6)
        box(m, (sx * 0.108, -0.115, 0.131), 0.074, 0.032, 0.014)                 # pocket flaps
    profile_loft(m, (0, 0.265, 0), (0, 0.335, 0), [(0.0, 0.098, 0.088, 0, 0), (1.0, 0.080, 0.074, 0, 0)], 4, sides=14,
                 cap_start=False, cap_end=False)                                    # collar
    sphere(m, (0, 0.295, -0.075), 0.118, 0.085, 0.066, lat=4, sides=10)               # hood, down at the back
    jitter(m, 0.0012, 24)

    m = new("Pack", "pack")
    box(m, (0, 0.03, -0.180), 0.24, 0.31, 0.12)
    box(m, (0, 0.19, -0.185), 0.24, 0.075, 0.14)                                    # top flap
    for sx in (-1.0, 1.0):
        box(m, (sx * 0.135, -0.05, -0.165), 0.045, 0.15, 0.09)                         # side pockets
        box(m, (sx * 0.115, 0.285, 0.0), 0.042, 0.014, 0.25)                          # strap over the shoulder
        box(m, (sx * 0.112, 0.13, 0.138), 0.040, 0.22, 0.012)                         # strap on the chest
    jitter(m, 0.0012, 25)

    m = new("Pelvis", "pants")
    profile_loft(m, (0, -0.13, 0), (0, 0.12, 0), [(0.0, 0.148, 0.104, 0, 0), (0.5, 0.160, 0.108, 0, 0), (1.0, 0.150, 0.100, 0, 0)],
                 5, sides=12)
    profile_loft(m, (0, 0.105, 0), (0, 0.135, 0), [(0.0, 0.158, 0.110, 0, 0), (1.0, 0.158, 0.110, 0, 0)], 2, sides=12)   # belt
    jitter(m, 0.001, 26)

    # ---------------- arms (the sleeves, the hands) and the flashlight
    m = new("UpperArm", "jacket")
    sphere(m, (0, 0.010, 0), 0.056, 0.054, 0.055, lat=4, sides=10)
    profile_loft(m, (0, 0.03, 0), (0, -0.29, 0), [(0.0, 0.054, 0.053, 0, 0), (0.5, 0.052, 0.050, 0, 0), (1.0, 0.048, 0.046, 0, 0)],
                 5, sides=10)
    jitter(m, 0.001, 27)

    m = new("Forearm", "jacket")
    sphere(m, (0, 0.0, 0), 0.050, 0.046, 0.048, lat=3, sides=10)
    profile_loft(m, (0, 0.0, 0), (0, -0.26, 0), [(0.0, 0.050, 0.048, 0, 0), (0.55, 0.046, 0.044, 0, 0), (1.0, 0.043, 0.041, 0, 0)],
                 5, sides=10)
    profile_loft(m, (0, -0.235, 0), (0, -0.275, 0), [(0.0, 0.048, 0.046, 0, 0), (1.0, 0.048, 0.046, 0, 0)], 2, sides=10)   # cuff
    jitter(m, 0.001, 28)

    for side, sign in (("L", -1.0), ("R", 1.0)):
        m = new("Hand" + side, "skin")
        profile_loft(m, (0, 0.005, 0), (0, -0.085, 0),
                     [(0.0, 0.024, 0.016, 0, 0), (0.35, 0.034, 0.018, 0, 0), (1.0, 0.032, 0.017, 0, 0)], 4, sides=8)
        if side == "L":
            # relaxed: the four fingers hang a little curled, the thumb on the inner side
            for i in range(4):
                x = (i - 1.5) * 0.0175
                profile_loft(m, (x, -0.08, 0.0), (x, -0.165 + 0.004 * (i % 2), 0.028),
                             [(0.0, 0.0085, 0.0085, 0, 0), (0.5, 0.0075, 0.0075, 0, 0.004), (1.0, 0.0062, 0.0062, 0, 0.010)], 4, sides=6)
            profile_loft(m, (-sign * 0.03, -0.03, 0.012), (-sign * 0.038, -0.105, 0.036),
                         [(0.0, 0.010, 0.010, 0, 0), (1.0, 0.007, 0.007, 0, 0)], 3, sides=6)
        else:
            # gripping the flashlight: the fingers go across the front of the handle, the thumb along it
            for i in range(4):
                y = -0.022 - i * 0.0175
                loft(m, [np.array([-0.03, y, 0.030]), np.array([0.0, y, 0.037]), np.array([0.03, y, 0.030])],
                     [(0.0085, 0.0095)] * 3, sides=6)
            profile_loft(m, (-0.024, 0.0, 0.026), (-0.024, -0.075, 0.026),
                         [(0.0, 0.010, 0.010, 0, 0), (1.0, 0.0085, 0.0085, 0, 0)], 3, sides=6)
        jitter(m, 0.0006, 29 + int(sign))

    # The flashlight points along the forearm (-Y of the hand): handle, wide head, bright lens.
    m = new("Flashlight", "metal")
    profile_loft(m, (0, 0.045, 0), (0, -0.125, 0), [(0.0, 0.027, 0.027, 0, 0), (1.0, 0.027, 0.027, 0, 0)], 3, sides=10)
    profile_loft(m, (0, -0.125, 0), (0, -0.188, 0), [(0.0, 0.032, 0.032, 0, 0), (0.4, 0.040, 0.040, 0, 0), (1.0, 0.043, 0.043, 0, 0)],
                 3, sides=12)
    box(m, (0, -0.035, 0.0285), 0.012, 0.022, 0.008)                                  # button
    m = new("FlashlightLens", "lens")
    profile_loft(m, (0, -0.1875, 0), (0, -0.1925, 0), [(0.0, 0.036, 0.036, 0, 0), (1.0, 0.036, 0.036, 0, 0)], 2, sides=12)

    # ---------------- legs: dark grey cargo trousers, brown boots
    m = new("Thigh", "pants")
    profile_loft(m, (0, 0.03, 0), (0, -0.43, 0),
                 [(0.0, 0.094, 0.090, 0, 0), (0.25, 0.090, 0.086, 0, 0), (0.7, 0.070, 0.068, 0, 0), (1.0, 0.063, 0.062, 0, 0)],
                 6, sides=10)
    jitter(m, 0.0012, 31)
    m = new("PocketL", "pants")
    box(m, (-0.092, -0.19, 0.0), 0.030, 0.12, 0.092)
    m = new("PocketR", "pants")
    box(m, (0.092, -0.19, 0.0), 0.030, 0.12, 0.092)

    m = new("Shin", "pants")
    profile_loft(m, (0, 0.0, 0), (0, -0.37, 0), [(0.0, 0.063, 0.062, 0, 0), (0.5, 0.054, 0.054, 0, 0), (1.0, 0.060, 0.060, 0, 0)],
                 5, sides=10)
    jitter(m, 0.001, 32)
    m = new("Boot", "boots")
    profile_loft(m, (0, -0.22, 0), (0, -0.42, 0), [(0.0, 0.070, 0.070, 0, 0), (0.12, 0.066, 0.066, 0, 0), (1.0, 0.064, 0.066, 0, 0)],
                 5, sides=10, cap_end=False)
    profile_loft(m, (0, -0.225, 0), (0, -0.255, 0), [(0.0, 0.073, 0.073, 0, 0), (1.0, 0.073, 0.073, 0, 0)], 2, sides=10)   # lip
    jitter(m, 0.0012, 33)
    m = new("Foot", "boots")
    profile_loft(m, (0, -0.036, -0.060), (0, -0.048, 0.225),
                 [(0.0, 0.050, 0.058, 0, 0), (0.30, 0.044, 0.060, 0, 0), (0.7, 0.040, 0.062, 0, 0), (1.0, 0.030, 0.052, 0, 0)],
                 6, sides=10, start_pole=np.array([0.0, -0.036, -0.078]), end_pole=np.array([0.0, -0.048, 0.252]))
    jitter(m, 0.0010, 34)
    m = new("Sole", "sole")
    profile_loft(m, (0, -0.082, -0.064), (0, -0.086, 0.235), [(0.0, 0.011, 0.062, 0, 0), (0.5, 0.011, 0.066, 0, 0), (1.0, 0.011, 0.056, 0, 0)],
                 5, sides=10, start_pole=np.array([0.0, -0.082, -0.080]), end_pole=np.array([0.0, -0.086, 0.262]))

    return meshes


# ------------------------------------------------------------------ rig: joints and parts

def build_rig():
    joints = []
    parts = []

    def J(name, parent, pos, rot=(0, 0, 0)):
        joints.append({"name": name, "parent": parent, "pos": list(pos), "rot": list(rot)})

    def P(name, joint, mesh, material, pos=(0, 0, 0), rot=(0, 0, 0), scale=(1, 1, 1)):
        parts.append({"name": name, "joint": joint, "mesh": mesh, "material": material,
                      "pos": list(pos), "rot": list(rot), "scale": list(scale)})

    J("Body", "", (0, 0, 0))
    J("Hips", "Body", (0, 0.95, 0))
    J("Spine", "Hips", (0, 0, 0), (4, 0, 0))
    J("Chest", "Spine", (0, 0.20, 0), (3, 0, 0))
    J("Neck", "Chest", (0, 0.30, 0.0), (0, 0, 0))
    J("Head", "Neck", (0, 0.08, 0.0), (-4, 0, 0))

    P("Pelvis", "Hips", "Pelvis", "pants")
    P("Tee", "Chest", "Tee", "tee")
    P("Jacket", "Chest", "Jacket", "jacket")
    P("Pack", "Chest", "Pack", "pack")
    P("NeckMesh", "Neck", "Neck", "skin")
    P("HeadMesh", "Head", "Head", "face", scale=HEAD_SCALE)
    P("Hair", "Head", "Hair", "hair", scale=HEAD_SCALE)
    P("EyeWhite", "Head", "EyeWhite", "eyewhite", scale=HEAD_SCALE)
    P("Iris", "Head", "Iris", "iris", scale=HEAD_SCALE)

    for side, sign in (("L", -1.0), ("R", 1.0)):
        # the right arm holds the flashlight forward and low; the left one hangs relaxed
        shoulder_rot = (-5, 0, -3) if side == "L" else (-30, 0, 5)
        elbow_rot = (-12, 0, 0) if side == "L" else (-52, 0, 0)
        J("Shoulder" + side, "Chest", (0.186 * sign, 0.232, 0), shoulder_rot)
        J("Elbow" + side, "Shoulder" + side, (0, -0.29, 0), elbow_rot)
        J("Hand" + side, "Elbow" + side, (0, -0.27, 0), (0, 0, 0))
        P("UpperArm" + side, "Shoulder" + side, "UpperArm", "jacket")
        P("Forearm" + side, "Elbow" + side, "Forearm", "jacket")
        P("HandMesh" + side, "Hand" + side, "Hand" + side, "skin")

        J("Hip" + side, "Hips", (0.09 * sign, 0, 0), (-3, 0, 0))
        J("Knee" + side, "Hip" + side, (0, -0.43, 0), (6, 0, 0))
        J("Ankle" + side, "Knee" + side, (0, -0.40, 0), (-3, 0, 0))
        P("Thigh" + side, "Hip" + side, "Thigh", "pants")
        P("Pocket" + side, "Hip" + side, "Pocket" + side, "pants")
        P("Shin" + side, "Knee" + side, "Shin", "pants")
        P("Boot" + side, "Knee" + side, "Boot", "boots")
        P("Foot" + side, "Ankle" + side, "Foot", "boots")
        P("Sole" + side, "Ankle" + side, "Sole", "sole")

    P("Flashlight", "HandR", "Flashlight", "metal")
    P("FlashlightLens", "HandR", "FlashlightLens", "lens")
    return joints, parts


def ground(meshes, joints, parts):
    """Lowers the hips until the lowest point of the rest pose is exactly at y = 0."""
    world = world_transforms(joints)
    lowest = 1e9
    top = -1e9
    for part in parts:
        jr, jp = world[part["joint"]]
        for p in meshes[part["mesh"]].v:
            y = (jp + jr @ p)[1]
            lowest = min(lowest, y)
            top = max(top, y)
    for j in joints:
        if j["name"] == "Hips":
            j["pos"][1] -= lowest
            return j["pos"][1], top - lowest


# ------------------------------------------------------------------ export

def tri_uv(mesh, tri):
    a, b, c = (mesh.v[i] for i in tri)
    if mesh.uv == "front":
        x0, x1, y0, y1 = FACE_BOUNDS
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
        uv = tri_uv(mesh, tri)
        for k, i in enumerate(tri):
            verts += [float(round(x, 5)) for x in mesh.v[i]]
            uvs += [float(round(uv[k][0], 5)), float(round(uv[k][1], 5))]
            tris.append(len(tris))
    return {"name": mesh.name, "material": mesh.material, "v": verts, "uv": uvs, "t": tris}


# ------------------------------------------------------------------ textures

# material -> (file, base color, wear). Slightly desaturated, like the rest of the game.
CLOTH = {
    "jacket": ("Tex_PlayerJacket.png", (96, 106, 64), 0.7),
    "tee": ("Tex_PlayerTee.png", (58, 60, 70), 0.3),
    "pants": ("Tex_PlayerPants.png", (66, 66, 74), 0.6),
    "boots": ("Tex_PlayerBoots.png", (120, 82, 54), 0.6),
    "pack": ("Tex_PlayerPack.png", (92, 62, 42), 0.55),
    "hair": ("Tex_PlayerHair.png", (70, 46, 30), 0.3),
    "skin": ("Tex_PlayerSkin.png", (214, 168, 138), 0.12),
}
TEXTURE_FILES = {k: v[0] for k, v in CLOTH.items()}
TEXTURE_FILES["face"] = "Tex_PlayerFace.png"
FLAT = {"sole": (28, 24, 22), "metal": (44, 46, 52), "lens": (255, 236, 170), "eyewhite": (238, 232, 222), "iris": (46, 30, 22)}


def cloth_texture(size, color, wear, rng):
    n = fractal(size, rng)
    img = np.zeros((size, size, 3))
    img[:] = color
    img *= (0.82 + 0.36 * n)[:, :, None]
    creases = fractal(size, rng, (6, 12, 24), (0.4, 0.4, 0.2))
    dark = np.clip((0.42 - creases) * 5, 0, 1) * wear
    light = np.clip((creases - 0.62) * 5, 0, 1) * wear * 0.6
    img = img * (1 - 0.35 * dark[:, :, None]) + 255 * 0.0
    img = img * (1 + 0.22 * light[:, :, None])
    img += rng.normal(0, 2.5, img.shape)
    return np.clip(img, 0, 255)


def make_textures():
    os.makedirs(TEX_DIR, exist_ok=True)
    rng = np.random.default_rng(41)

    for material, (name, color, wear) in CLOTH.items():
        Image.fromarray(cloth_texture(256, color, wear, rng).astype(np.uint8)).save(os.path.join(TEX_DIR, name))

    # Face: warm skin with the features painted on the front projection of the head.
    sz = 256
    skin = cloth_texture(sz, (206, 160, 130), 0.1, rng)
    img = Image.fromarray(skin.astype(np.uint8)).convert("RGB")
    x0, x1, y0, y1 = FACE_BOUNDS

    def to_px(x, y):
        return ((x - x0) / (x1 - x0) * (sz - 1), (1.0 - (y - y0) / (y1 - y0)) * (sz - 1))

    shade = Image.new("L", (sz, sz), 0)
    sd = ImageDraw.Draw(shade)
    for sx in (-1, 1):                                              # shadow of the eye sockets and under the eyes
        cx, cy = to_px(FACE["eye_x"] * sx, FACE["eye_y"] - 0.004)
        sd.ellipse((cx - 22, cy - 15, cx + 22, cy + 20), fill=70)
        cx, cy = to_px(FACE["eye_x"] * sx * 1.1, FACE["eye_y"] - 0.026)
        sd.ellipse((cx - 17, cy - 6, cx + 17, cy + 8), fill=55)     # tired, worried
    cx, cy = to_px(0.0, FACE["nose_y"] - 0.012)
    sd.ellipse((cx - 14, cy - 10, cx + 14, cy + 10), fill=40)
    shade = shade.filter(ImageFilter.GaussianBlur(5))
    img = Image.composite(Image.new("RGB", (sz, sz), (92, 58, 44)), img, shade)

    d = ImageDraw.Draw(img)
    for sx in (-1, 1):
        ex, ey = to_px(FACE["eye_x"] * sx, FACE["eye_y"])
        d.ellipse((ex - 18, ey - 9, ex + 18, ey + 9), fill=(232, 224, 212))                    # the white of the eye
        gaze = -4                                                                              # looking to the left
        d.ellipse((ex + gaze - 8, ey - 8, ex + gaze + 8, ey + 8), fill=(58, 38, 26))           # iris
        d.ellipse((ex + gaze - 4, ey - 4, ex + gaze + 4, ey + 4), fill=(10, 8, 8))             # pupil
        d.arc((ex - 19, ey - 12, ex + 19, ey + 10), 195, 345, fill=(40, 24, 18), width=4)       # upper lid
        # Furrowed eyebrows: low and thick on the inside, rising to the outside.
        bx, by = to_px(FACE["eye_x"] * sx, FACE["brow_y"])
        inner = (bx - sx * 18, by + 9)
        outer = (bx + sx * 20, by - 8)
        d.line([inner, (bx, by - 1), outer], fill=(34, 22, 15), width=10)
    mx, my = to_px(0.0, FACE["mouth_y"])                                                       # a tight, worried mouth
    d.line([(mx - 20, my + 1), (mx, my + 4), (mx + 20, my + 1)], fill=(70, 34, 30), width=4)
    d.arc((mx - 12, my + 3, mx + 12, my + 12), 20, 160, fill=(150, 92, 80), width=2)           # lower lip
    nx, ny = to_px(0.0, FACE["nose_y"] - 0.012)
    for sx in (-1, 1):
        d.ellipse((nx + sx * 7 - 2, ny - 2, nx + sx * 7 + 2, ny + 2), fill=(70, 40, 32))        # nostrils
    # Saved at double size with smooth edges, so it does not look like big pixels when the head is close.
    img.resize((512, 512), Image.LANCZOS).save(os.path.join(TEX_DIR, TEXTURE_FILES["face"]))


# ------------------------------------------------------------------ preview (software renderer)

def load_texture(material):
    if material in TEXTURE_FILES:
        return np.asarray(Image.open(os.path.join(TEX_DIR, TEXTURE_FILES[material])).convert("RGB"), dtype=float)
    return None


def render_preview(meshes, joints, parts, path):
    world = world_transforms(joints)
    textures = {m: load_texture(m) for m in set(p["material"] for p in parts)}

    tris = []
    for part in parts:
        mesh = meshes[part["mesh"]]
        jr, jp = world[part["joint"]]
        pr = euler_matrix(part["rot"])
        for tri in mesh.t:
            uv = tri_uv(mesh, tri)
            pts = [jp + jr @ (pr @ mesh.v[i] + np.array(part["pos"])) for i in tri]
            tris.append((pts, uv, part["material"]))

    def view(yaw_deg, width=460, height=700, scale=370.0):
        r = euler_matrix((0, yaw_deg, 0))
        allp = np.array([r @ q for pts, _, _ in tris for q in pts])
        cam_x = (allp[:, 0].min() + allp[:, 0].max()) / 2
        cam_y = (allp[:, 1].min() + allp[:, 1].max()) / 2
        img = np.full((height, width, 3), 60.0)
        zbuf = np.full((height, width), -1e9)
        light = unit(np.array([0.4, 0.6, 0.8]))

        for pts, uv, material in tris:
            p = [r @ q for q in pts]
            n = np.cross(p[1] - p[0], p[2] - p[0])
            ln = np.linalg.norm(n)
            if ln < 1e-12:
                continue
            n = n / ln
            if n[2] <= 0:
                continue
            shade = 0.38 + 0.62 * max(0.0, float(np.dot(n, light)))
            sx = [width / 2 - (q[0] - cam_x) * scale for q in p]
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
                col = np.broadcast_to(np.array(FLAT.get(material, (120, 120, 120)), float), ok.shape + (3,))
            else:
                u = (w0 * uv[0][0] + w1 * uv[1][0] + w2 * uv[2][0]) % 1.0
                v = (w0 * uv[0][1] + w1 * uv[1][1] + w2 * uv[2][1]) % 1.0
                th, tw = tex.shape[:2]
                col = tex[((1 - v) * (th - 1)).astype(int) % th, (u * (tw - 1)).astype(int) % tw]
            region = img[miny:maxy + 1, minx:maxx + 1]
            region[ok] = col[ok] * (1.0 if material == "lens" else shade)
            sub[ok] = depth[ok]
        return Image.fromarray(np.clip(img, 0, 255).astype(np.uint8))

    views = [view(0), view(-35), view(-90), view(180)]
    sheet = Image.new("RGB", (sum(v.width for v in views), views[0].height))
    x = 0
    for v in views:
        sheet.paste(v, (x, 0))
        x += v.width
    sheet.save(path)

    # Close-up of the head and the flashlight hand.
    hr, hp = world["Head"]
    head_c = hp + hr @ np.array([0.0, 0.09, 0.03])

    def close(yaw, center, scale):
        r = euler_matrix((0, yaw, 0))
        c = r @ center
        sub_tris = tris
        return c

    # A simple second render focused on the head: scale up and recentre by re-rendering with a shifted camera.
    def focus_view(yaw_deg, center, scale, size=420):
        r = euler_matrix((0, yaw_deg, 0))
        c = r @ center
        img = np.full((size, size, 3), 60.0)
        zbuf = np.full((size, size), -1e9)
        light = unit(np.array([0.4, 0.6, 0.8]))
        for pts, uv, material in tris:
            p = [r @ q for q in pts]
            if abs(p[0][1] - c[1]) > 0.5 and abs(p[1][1] - c[1]) > 0.5:
                continue
            n = np.cross(p[1] - p[0], p[2] - p[0])
            ln = np.linalg.norm(n)
            if ln < 1e-12:
                continue
            n = n / ln
            if n[2] <= 0:
                continue
            shade = 0.38 + 0.62 * max(0.0, float(np.dot(n, light)))
            sx = [size / 2 - (q[0] - c[0]) * scale for q in p]
            sy = [size / 2 - (q[1] - c[1]) * scale for q in p]
            minx, maxx = int(max(0, min(sx))), int(min(size - 1, max(sx)))
            miny, maxy = int(max(0, min(sy))), int(min(size - 1, max(sy)))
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
                col = np.broadcast_to(np.array(FLAT.get(material, (120, 120, 120)), float), ok.shape + (3,))
            else:
                u = (w0 * uv[0][0] + w1 * uv[1][0] + w2 * uv[2][0]) % 1.0
                v = (w0 * uv[0][1] + w1 * uv[1][1] + w2 * uv[2][1]) % 1.0
                th, tw = tex.shape[:2]
                col = tex[((1 - v) * (th - 1)).astype(int) % th, (u * (tw - 1)).astype(int) % tw]
            region = img[miny:maxy + 1, minx:maxx + 1]
            region[ok] = col[ok] * (1.0 if material == "lens" else shade)
            sub[ok] = depth[ok]
        return Image.fromarray(np.clip(img, 0, 255).astype(np.uint8))

    heads = [focus_view(0, head_c, 1900), focus_view(-40, head_c, 1900), focus_view(-90, head_c, 1900)]
    head_sheet = Image.new("RGB", (420 * 3, 420))
    for i, h in enumerate(heads):
        head_sheet.paste(h, (i * 420, 0))
    head_sheet.save(path.replace(".png", "_head.png"))


# ------------------------------------------------------------------ main

def main():
    meshes = build_meshes()
    joints, parts = build_rig()
    hips_y, height = ground(meshes, joints, parts)
    print("hips height after grounding:", round(hips_y, 3), "| height of the model:", round(height, 3))
    make_textures()

    os.makedirs(os.path.dirname(DATA_PATH), exist_ok=True)
    data = {"joints": joints, "parts": parts, "meshes": [export_mesh(m) for m in meshes.values()],
            "textures": TEXTURE_FILES, "flat": {k: list(v) for k, v in FLAT.items()}}
    with open(DATA_PATH, "w") as f:
        json.dump(data, f, separators=(",", ":"))

    total = sum(len(meshes[p["mesh"]].t) for p in parts)
    print("meshes:", len(meshes), "| triangles in the whole character:", total)

    if "--preview" in sys.argv:
        out = sys.argv[sys.argv.index("--preview") + 1]
        render_preview(meshes, joints, parts, out)
        print("preview:", out)


if __name__ == "__main__":
    main()
