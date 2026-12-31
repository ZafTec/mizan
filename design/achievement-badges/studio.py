"""The Blender side: one paper object, one matte material per side, soft light, an orthographic camera."""
import math
import os
import sys

import bpy
import numpy as np
from mathutils import Matrix, Vector

PIGMENT = {
    "clay": "#A8593C", "bronze": "#9A6B3F", "gold": "#C9A227", "silver": "#A8ABB0", "verdigris": "#1F6F68",
    "amber": "#93661F",
    # a name with "foil" is metal leaf on paper: it mirrors the room instead of scattering the light
    "bronze-foil": "#C98A55", "silver-foil": "#D5D9DE", "gold-foil": "#EDBE4A", "platinum-foil": "#A7B9C9", "ink": "#3A3631", "cream": "#EFE8DA", "leaf": "#4F7A5B", "slate": "#727A84", "platinum": "#B9C4CC",
}


def linear(hexa):
    c = [int(hexa[i:i + 2], 16) / 255 for i in (1, 3, 5)]
    return [x / 12.92 if x <= 0.04045 else ((x + 0.055) / 1.055) ** 2.4 for x in c]


def graphics_card():
    """Turn on the graphics card when there is one. BADGE_DEVICE=CPU keeps to the processor; BADGE_DEVICE=CUDA picks one interface."""
    want = os.environ.get("BADGE_DEVICE", "").upper()
    if want == "CPU": print("cycles: processor"); return False
    prefs = bpy.context.preferences.addons["cycles"].preferences
    for kind in [want] if want else ["OPTIX", "CUDA", "HIP", "ONEAPI", "METAL"]:
        try: prefs.compute_device_type = kind
        except TypeError: continue          # this build of Blender does not know the interface
        prefs.get_devices(); found = [d for d in prefs.devices if d.type == kind]
        if not found: continue
        for d in prefs.devices: d.use = d.type == kind
        print("cycles:", kind, ", ".join(d.name for d in found), flush=True); return True
    print("cycles: no graphics card found, using the processor", flush=True); return False


class Studio:
    def __init__(self, samples=16, size=(720, 720), threads=0):
        bpy.ops.wm.read_factory_settings(use_empty=True)
        s = self.scene = bpy.context.scene
        s.render.engine = "CYCLES"
        c = s.cycles
        c.device = "GPU" if graphics_card() else "CPU"; c.samples = samples; c.use_adaptive_sampling = True; c.adaptive_threshold = 0.05
        c.use_denoising = True; c.denoiser = "OPENIMAGEDENOISE"; c.denoising_input_passes = "RGB_ALBEDO_NORMAL"; c.denoising_prefilter = "FAST"; c.denoising_quality = "BALANCED"
        c.max_bounces = 6; c.diffuse_bounces = 4; c.glossy_bounces = 3; c.transmission_bounces = 2
        c.caustics_reflective = c.caustics_refractive = False
        s.render.film_transparent = True; s.render.use_persistent_data = True
        s.render.resolution_x, s.render.resolution_y = size
        s.render.image_settings.file_format = "PNG"; s.render.image_settings.color_mode = "RGBA"
        s.render.image_settings.compression = 15
        s.view_settings.view_transform = "Standard"
        if threads:
            s.render.threads_mode = "FIXED"; s.render.threads = threads
        self._room()
        cam = bpy.data.cameras.new("cam"); cam.type = "ORTHO"; cam.clip_start = 0.01; cam.clip_end = 100
        self.cam = bpy.data.objects.new("cam", cam); s.collection.objects.link(self.cam); s.camera = self.cam
        self.rig = bpy.data.objects.new("rig", None); s.collection.objects.link(self.rig)
        # key: upper left, small enough for a clear shadow. fill: lower right, cool. rim: behind, draws the far edges.
        for name, loc, power, size_, tint in (("key", (-3.9, 2.6, 3.9), 400, 1.1, (1.0, 0.955, 0.89)), ("fill", (4.5, -3.0, 3.0), 60, 5.0, (0.88, 0.94, 1.0)),
                                              ("rim", (3.0, 5.0, 1.6), 90, 2.0, (1.0, 0.97, 0.93))):
            l = bpy.data.lights.new(name, "AREA"); l.energy = power; l.size = size_
            l.color = tint
            o = bpy.data.objects.new(name, l); o.location = loc
            o.rotation_euler = (-Vector(loc)).to_track_quat("-Z", "Y").to_euler()
            o.parent = self.rig; o.visible_glossy = False; s.collection.objects.link(o)
        self.objects = {}
        self.images = {}

    def _room(self):
        """What the paper sees around it: a dim warm room with a window at the upper left, a strip at the right and a dark floor.
        Foil lives from the edges in this picture; matte paper only takes its mean."""
        W, H = 512, 256
        az = (np.arange(W) + .5) / W * 2 * np.pi - np.pi; el = (np.arange(H) + .5) / H * np.pi - np.pi / 2
        A, E = np.meshgrid(az, el); x, y, z = np.cos(E) * np.sin(A), np.cos(E) * np.cos(A), np.sin(E)      # x right, y away, z up
        px = np.ones((H, W, 4), np.float32); base = .16 + .34 * np.clip(z, 0, 1) ** .7
        px[..., :3] = base[..., None] * np.array([1.0, .975, .94])
        px[z < 0, :3] = (.10 + .10 * (1 + z[z < 0]))[:, None] * np.array([1.0, .93, .84])
        soft = lambda t: np.clip(t, 0, 1) ** 2 * (3 - 2 * np.clip(t, 0, 1))
        def panel(c, half, power, tint, edge=.10):
            c = np.array(c, float); c /= np.linalg.norm(c); u = np.cross((0, 0, 1), c); u = u / np.linalg.norm(u) if np.linalg.norm(u) > 1e-6 else np.array([1., 0, 0]); v = np.cross(c, u)
            d = x * c[0] + y * c[1] + z * c[2]; d1 = np.where(d > 1e-3, d, 1e-3); p, q = (x * u[0] + y * u[1] + z * u[2]) / d1, (x * v[0] + y * v[1] + z * v[2]) / d1
            m = soft((half[0] - np.abs(p)) / edge) * soft((half[1] - np.abs(q)) / edge) * (d > 0)
            px[..., :3] += (m * power)[..., None] * np.array(tint)
        panel((-.55, .75, .75), (.55, .42), .70, (1, .97, .92)); panel((.95, .35, .35), (.16, .8), .60, (.92, .96, 1)); panel((.25, .5, 1.1), (.10, .5), .40, (1, .98, .95)); panel((-.9, -.5, .5), (.2, .5), .45, (1, .95, .88))
        img = bpy.data.images.new("room", W, H, float_buffer=True); img.colorspace_settings.name = "Non-Color"; img.pixels.foreach_set(px.ravel()); img.update()
        w = bpy.data.worlds.new("w"); self.scene.world = w; w.use_nodes = True; nt = w.node_tree; nt.nodes.clear()
        out = nt.nodes.new("ShaderNodeOutputWorld"); bg = nt.nodes.new("ShaderNodeBackground"); path = nt.nodes.new("ShaderNodeLightPath"); k = nt.nodes.new("ShaderNodeMapRange"); k.inputs[3].default_value, k.inputs[4].default_value = .50, 1.45; nt.links.new(path.outputs["Is Glossy Ray"], k.inputs[0]); nt.links.new(k.outputs[0], bg.inputs[1])      # brighter in the foil, which has no lamp to mirror
        env = nt.nodes.new("ShaderNodeTexEnvironment"); env.image = img; mp = self.turn = nt.nodes.new("ShaderNodeMapping"); tc = nt.nodes.new("ShaderNodeTexCoord")
        nt.links.new(tc.outputs["Generated"], mp.inputs[0]); nt.links.new(mp.outputs[0], env.inputs[0]); nt.links.new(env.outputs[0], bg.inputs[0]); nt.links.new(bg.outputs[0], out.inputs[0])

    def rim(self, a, b):
        """The cut edge: white paper stock, tinted by the coloured side."""
        c = [np.array([int(PIGMENT.get(x, x)[i:i + 2], 16) for i in (1, 3, 5)]) for x in (a.replace("-foil", ""), b.replace("-foil", ""))]
        c = min(c, key=lambda x: x.sum()) * 0.7 + np.array([233, 224, 207]) * 0.3
        return "#" + "".join(f"{int(v):02X}" for v in c)

    # ---- paper
    def grain(self, size=2048):
        """One tile of paper: R = pulp clouds, G = tooth and fibres. Drawn once, then shared by every sheet."""
        if hasattr(self, "_grain"):
            return self._grain
        from scipy.ndimage import gaussian_filter, rotate
        r = np.random.default_rng(7)
        def n(sig):
            a = gaussian_filter(r.standard_normal((size, size)).astype(np.float32), sig, mode="wrap")
            return (a - a.mean()) / a.std()
        cloud = 0.6 * n(60) + 0.3 * n(18) + 0.2 * n(5)
        tooth = 0.7 * n(1.1) + 0.5 * n(2.6)
        fib = np.zeros((size, size), np.float32)
        for sig in ((1.0, 22), (24, 1.1), (0.9, 14)):
            f = r.standard_normal((size, size)).astype(np.float32)
            f = gaussian_filter(np.where(f > 2.6, f, 0), sig, mode="wrap"); fib += f / f.std()
        fib += rotate(fib, 37, reshape=False, mode="wrap", order=1)
        height = 0.55 * tooth + 0.5 * fib / fib.std()
        self._grain = (np.clip(0.5 + cloud * 0.16, 0, 1), np.clip(0.5 + height * 0.15, 0, 1))
        return self._grain

    def sheet_image(self, name, marks, ink=(), size=2048):
        """R: tint. G: height (grain, then every crease pressed so far as a groove). B: wear along the creases. Alpha: drawn ink."""
        from PIL import Image, ImageDraw, ImageFilter
        cloud, height = self.grain(size)
        im = Image.new("L", (size, size), 0); d = ImageDraw.Draw(im)
        q = lambda p: ((p[0] / 2.4 + 0.5) * size, (0.5 - p[1] / 2.4) * size)
        for a, b in marks:
            d.line([q(a), q(b)], fill=255, width=3)
        im = im.filter(ImageFilter.GaussianBlur(1.7))
        c = np.clip(np.asarray(im, np.float32)[::-1] / 255 * 1.4, 0, 1)
        # always a new one: Cycles goes on drawing the first pixels of an image that is filled again, and the creases and the ink would never show
        img = bpy.data.images.new(name, size, size, alpha=True, float_buffer=False); img.alpha_mode = "CHANNEL_PACKED"; img.colorspace_settings.name = "Non-Color"
        px = np.ones((size, size, 4), np.float32)
        px[..., 0] = cloud; px[..., 1] = np.clip(height * 0.5 + 0.5 * c, 0, 1); px[..., 2] = c
        im = Image.new("L", (size, size), 0); d = ImageDraw.Draw(im)
        for p, r in ink:
            if r is None: d.polygon([q(x) for x in p], fill=255); continue
            (x, y), k = q(p), r / 2.4 * size; d.ellipse([x - k, y - k, x + k, y + k], fill=255)
        px[..., 3] = np.asarray(im.filter(ImageFilter.GaussianBlur(1.2)), np.float32)[::-1] / 255
        img.pixels.foreach_set(px.ravel()); img.update()
        return img

    def material(self, name, colour, image=None, ink=False):
        """image: R clouds, G height, B wear along the creases, alpha drawn ink."""
        m = bpy.data.materials.new(name); m.use_nodes = True
        nt = m.node_tree; nt.nodes.clear(); N, link = nt.nodes.new, nt.links.new
        out = N("ShaderNodeOutputMaterial"); b = N("ShaderNodeBsdfPrincipled"); foil = "foil" in colour
        rgb = np.array(linear(PIGMENT.get(colour, colour)))
        b.inputs["Roughness"].default_value = .25 if foil else .72
        b.inputs["Specular IOR Level"].default_value = .5 if foil else .3
        b.inputs["Metallic"].default_value = 1.0 if foil else 0.0
        if image is None:
            b.inputs["Base Color"].default_value = (*rgb, 1); link(b.outputs[0], out.inputs[0]); return m
        uv = N("ShaderNodeUVMap"); img = N("ShaderNodeTexImage"); img.image = image; img.extension = "EXTEND"; img.interpolation = "Cubic"
        link(uv.outputs[0], img.inputs[0]); sep = N("ShaderNodeSeparateColor"); link(img.outputs[0], sep.inputs[0])
        def mix(f, c0, c1):
            n = N("ShaderNodeMix"); n.data_type = "RGBA"; i = [x for x in n.inputs if x.type == "RGBA"]; link(f, n.inputs[0])
            for s, c in zip(i, (c0, c1)):
                if hasattr(c, "is_output"): link(c, s)
                else: s.default_value = (*c, 1)
            return [x for x in n.outputs if x.type == "RGBA"][0]
        def times(o, k):
            f = N("ShaderNodeMath"); f.operation = "MULTIPLY"; f.inputs[1].default_value = k; link(o, f.inputs[0]); return f.outputs[0]
        base = mix(sep.outputs[0], rgb * (.94 if foil else .86), np.minimum(rgb * (1.05 if foil else 1.13) + .003, 1))
        base = mix(times(sep.outputs[2], .30 if foil else .38), base, rgb * .55 if not foil and rgb.min() > .5 else np.minimum(rgb * 1.25 + .05, 1))      # a crease wears light, but on light paper only a dark line shows
        if ink:
            f = N("ShaderNodeMath"); f.operation = "MULTIPLY"; f.inputs[1].default_value = 1; link(img.outputs[1], f.inputs[0]); self.inks.append(f)
            base = mix(f.outputs[0], base, np.array(linear("#2A2522")))
        bump = N("ShaderNodeBump"); bump.inputs["Strength"].default_value = .085 if foil else .34; bump.inputs["Distance"].default_value = .010
        link(sep.outputs[1], bump.inputs["Height"]); link(base, b.inputs["Base Color"]); link(bump.outputs[0], b.inputs["Normal"])
        if foil:
            link(b.outputs[0], out.inputs[0]); return m
        b.inputs["Sheen Weight"].default_value = .22; b.inputs["Sheen Roughness"].default_value = .45
        # a sheet lets a little light through, so a flap in front of the window glows
        t = N("ShaderNodeBsdfTranslucent"); link(base, t.inputs[0]); link(bump.outputs[0], t.inputs["Normal"]); mx = N("ShaderNodeMixShader"); mx.inputs[0].default_value = .16
        link(b.outputs[0], mx.inputs[1]); link(t.outputs[0], mx.inputs[2]); link(mx.outputs[0], out.inputs[0])
        return m

    def paper(self, name, sheets, colours, marks, ink=(), thickness=0.0034):
        """sheets: per polygon sheet number. colours: [(front, back)] per sheet."""
        old = self.objects.pop(name, None)
        if old:
            me = old.data; bpy.data.objects.remove(old); bpy.data.meshes.remove(me)
        for m in [m for m in bpy.data.materials if m.users == 0]:
            bpy.data.materials.remove(m)
        for i in [i for i in bpy.data.images if i.users == 0 and "-sheet-" in i.name]:
            bpy.data.images.remove(i)
        me = bpy.data.meshes.new(name); o = bpy.data.objects.new(name, me); self.scene.collection.objects.link(o)
        n = len(colours)
        self.inks = []; fronts, backs, edges = [], [], []
        for s, (f, b) in enumerate(colours):
            dots = [[(p, r) for sh, sd, p, r in ink if sh == s and sd == k] for k in (0, 1)]
            imgs = [self.sheet_image(f"{name}-sheet-{s}-{k}", marks[s], dots[k]) if dots[k] or not k else None for k in (0, 1)]
            if dots[0] and not dots[1]: imgs[1] = self.sheet_image(f"{name}-sheet-{s}-1", marks[s])
            fronts.append(self.material(f"{name}-f{s}", f, imgs[0], bool(dots[0]))); backs.append(self.material(f"{name}-b{s}", b, imgs[1] or imgs[0], bool(dots[1])))
            edges.append(self.material(f"{name}-e{s}", self.rim(f, b)))
        for m in fronts + backs + edges:
            me.materials.append(m)
        o["thickness"] = thickness
        self.objects[name] = o
        o["n"] = n
        return o

    def load(self, o, skin, P):
        polys = skin.polygons(); sheet = skin.sheets()
        faces, side, source = skin.solid(polys, len(P))
        me = o.data
        me.clear_geometry()
        me.from_pydata([tuple(p) for p in skin.thick(P, o["thickness"])], [], faces)
        lay = me.uv_layers.new(name="paper"); uv = np.vstack([skin.fuv] * 2)
        loops = np.empty(len(me.loops), np.int32); me.loops.foreach_get("vertex_index", loops)
        lay.data.foreach_set("uv", (uv[loops] / 2.4 + 0.5).astype(np.float32).ravel())
        me.polygons.foreach_set("material_index", np.array([sheet[i] + o["n"] * k for k, i in zip(side, source)], np.int32))
        o["edge"] = side.index(2) if 2 in side else len(side)
        me.polygons.foreach_set("use_smooth", np.array([k < 2 for k in side]))
        me.update(); self._shade(o, skin)

    def _shade(self, o, skin):
        """The corner directions of both sides; the cut edge stays flat."""
        me = o.data; n = skin.last; V = np.vstack([n, -n]); e = o["edge"]
        loops = np.empty(len(me.loops), np.int32); me.loops.foreach_get("vertex_index", loops)
        L = V[loops].astype(np.float32); L[3 * e:] = 0      # zero keeps Blender's own direction
        me.normals_split_custom_set(L)

    def move(self, o, skin, P):
        o.data.vertices.foreach_set("co", skin.thick(P, o["thickness"]).astype(np.float32).ravel()); o.data.update(); self._shade(o, skin)

    # ---- camera
    def aim(self, elev, yaw, scale, target=(0, 0, 0), roll=0.0):
        """elev 90 looks straight down. yaw turns the camera around the model."""
        e, y = math.radians(elev), math.radians(yaw)
        d = Vector((math.sin(y) * math.cos(e), -math.cos(y) * math.cos(e), math.sin(e)))
        up = Vector((-math.sin(y) * math.sin(e), math.cos(y) * math.sin(e), math.cos(e)))
        right = up.cross(d)
        if roll:
            r = Matrix.Rotation(math.radians(roll), 3, d); up, right = r @ up, r @ right
        R = Matrix((right, up, d)).transposed()
        self.cam.matrix_world = Matrix.Translation(Vector(target) + d * 12) @ R.to_4x4()
        self.cam.data.ortho_scale = scale
        # the light stays at the upper left of the picture
        # seen from a low place, the lamps come round to the front with it, or a model that stands would have its back to them
        self.rig.rotation_euler = (math.radians(min(45, max(0, 62 - elev) * .8)), 0, y); self.turn.inputs["Rotation"].default_value = (0, 0, -y - math.pi / 2 + math.pi)
        self.basis = (np.array(right), np.array(up)); self.target = np.array(target, float); self.scale = scale
        return self.basis

    def render(self, path):
        self.scene.render.filepath = path
        bpy.ops.render.render(write_still=True)
