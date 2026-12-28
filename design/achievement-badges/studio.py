"""The Blender side: one paper object, one matte material per side, soft light, an orthographic camera."""
import math
import sys

import bpy
import numpy as np
from mathutils import Matrix, Vector

PIGMENT = {
    "clay": "#A8593C", "bronze": "#9A6B3F", "gold": "#C9A227", "silver": "#A8ABB0", "verdigris": "#1F6F68",
    "amber": "#93661F", "ink": "#3A3631", "cream": "#EFE8DA", "leaf": "#4F7A5B", "platinum": "#B9C4CC",
}


def linear(hexa):
    c = [int(hexa[i:i + 2], 16) / 255 for i in (1, 3, 5)]
    return [x / 12.92 if x <= 0.04045 else ((x + 0.055) / 1.055) ** 2.4 for x in c]


class Studio:
    def __init__(self, samples=16, size=(720, 720), threads=0):
        bpy.ops.wm.read_factory_settings(use_empty=True)
        s = self.scene = bpy.context.scene
        s.render.engine = "CYCLES"
        c = s.cycles
        c.device = "CPU"; c.samples = samples; c.use_adaptive_sampling = True; c.adaptive_threshold = 0.05
        c.use_denoising = True; c.denoiser = "OPENIMAGEDENOISE"; c.denoising_input_passes = "RGB_ALBEDO_NORMAL"; c.denoising_prefilter = "FAST"; c.denoising_quality = "BALANCED"
        c.max_bounces = 3; c.diffuse_bounces = 2; c.glossy_bounces = 1; c.transmission_bounces = 0
        c.caustics_reflective = c.caustics_refractive = False
        s.render.film_transparent = True; s.render.use_persistent_data = True
        s.render.resolution_x, s.render.resolution_y = size
        s.render.image_settings.file_format = "PNG"; s.render.image_settings.color_mode = "RGBA"
        s.render.image_settings.compression = 15
        s.view_settings.view_transform = "Standard"
        if threads:
            s.render.threads_mode = "FIXED"; s.render.threads = threads
        w = bpy.data.worlds.new("w"); s.world = w; w.use_nodes = True
        bg = w.node_tree.nodes.get("Background") or w.node_tree.nodes.new("ShaderNodeBackground")
        bg.inputs[0].default_value = (1.0, 0.985, 0.96, 1); bg.inputs[1].default_value = 0.42
        cam = bpy.data.cameras.new("cam"); cam.type = "ORTHO"; cam.clip_start = 0.01; cam.clip_end = 100
        self.cam = bpy.data.objects.new("cam", cam); s.collection.objects.link(self.cam); s.camera = self.cam
        self.rig = bpy.data.objects.new("rig", None); s.collection.objects.link(self.rig)
        for name, loc, power, size_ in (("key", (-3.4, 3.2, 5.2), 300, 2.0), ("fill", (4.5, -2.0, 4.0), 40, 5.0)):
            l = bpy.data.lights.new(name, "AREA"); l.energy = power; l.size = size_
            l.color = (1.0, 0.965, 0.91) if name == "key" else (0.93, 0.96, 1.0)
            o = bpy.data.objects.new(name, l); o.location = loc
            o.rotation_euler = (-Vector(loc)).to_track_quat("-Z", "Y").to_euler()
            o.parent = self.rig; s.collection.objects.link(o)
        self.objects = {}
        self.images = {}

    def rim(self, a, b):
        """The cut edge: white paper stock, tinted by the coloured side."""
        c = [np.array([int(PIGMENT.get(x, x)[i:i + 2], 16) for i in (1, 3, 5)]) for x in (a, b)]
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

    def sheet_image(self, name, marks, size=2048):
        """R: tint. G: height (grain, then every crease pressed so far as a groove). B: wear along the creases."""
        from PIL import Image, ImageDraw, ImageFilter
        cloud, height = self.grain(size)
        im = Image.new("L", (size, size), 0); d = ImageDraw.Draw(im)
        q = lambda p: ((p[0] / 2.4 + 0.5) * size, (0.5 - p[1] / 2.4) * size)
        for a, b in marks:
            d.line([q(a), q(b)], fill=255, width=4)
        im = im.filter(ImageFilter.GaussianBlur(2.2))
        c = np.clip(np.asarray(im, np.float32)[::-1] / 255 * 1.4, 0, 1)
        img = bpy.data.images.get(name)
        if img is None:
            img = bpy.data.images.new(name, size, size, alpha=False, float_buffer=False); img.colorspace_settings.name = "Non-Color"
        px = np.ones((size, size, 4), np.float32)
        px[..., 0] = cloud; px[..., 1] = np.clip(height * 0.5 + 0.5 * c, 0, 1); px[..., 2] = c
        img.pixels.foreach_set(px.ravel()); img.update()
        return img

    def material(self, name, colour, image=None):
        m = bpy.data.materials.new(name); m.use_nodes = True
        nt = m.node_tree; nt.nodes.clear()
        out = nt.nodes.new("ShaderNodeOutputMaterial"); b = nt.nodes.new("ShaderNodeBsdfPrincipled")
        nt.links.new(b.outputs[0], out.inputs[0])
        b.inputs["Roughness"].default_value = 0.8
        b.inputs["Specular IOR Level"].default_value = 0.25
        rgb = np.array(linear(PIGMENT.get(colour, colour)))
        if image is None:
            b.inputs["Base Color"].default_value = (*rgb, 1)
            return m
        uv = nt.nodes.new("ShaderNodeUVMap")
        img = nt.nodes.new("ShaderNodeTexImage"); img.image = image; img.extension = "EXTEND"
        nt.links.new(uv.outputs[0], img.inputs[0])
        sep = nt.nodes.new("ShaderNodeSeparateColor"); nt.links.new(img.outputs[0], sep.inputs[0])
        def mix(f, c0, c1):
            n = nt.nodes.new("ShaderNodeMix"); n.data_type = "RGBA"
            i = [x for x in n.inputs if x.type == "RGBA"]
            nt.links.new(f, n.inputs[0])
            for s, c in zip(i, (c0, c1)):
                if hasattr(c, "is_output"): nt.links.new(c, s)
                else: s.default_value = (*c, 1)
            return [x for x in n.outputs if x.type == "RGBA"][0]
        base = mix(sep.outputs[0], rgb * 0.84, np.minimum(rgb * 1.16 + 0.004, 1))
        fac = nt.nodes.new("ShaderNodeMath"); fac.operation = "MULTIPLY"; fac.inputs[1].default_value = 0.4
        nt.links.new(sep.outputs[2], fac.inputs[0])
        base = mix(fac.outputs[0], base, np.minimum(rgb * 1.35 + 0.03, 1))
        bump = nt.nodes.new("ShaderNodeBump"); bump.inputs["Strength"].default_value = 0.42; bump.inputs["Distance"].default_value = 0.014
        nt.links.new(sep.outputs[1], bump.inputs["Height"])
        nt.links.new(base, b.inputs["Base Color"]); nt.links.new(bump.outputs[0], b.inputs["Normal"])
        return m

    def paper(self, name, sheets, colours, marks, thickness=0.0030):
        """sheets: per polygon sheet number. colours: [(front, back)] per sheet."""
        old = self.objects.pop(name, None)
        if old:
            me = old.data; bpy.data.objects.remove(old); bpy.data.meshes.remove(me)
        for m in [m for m in bpy.data.materials if m.users == 0]:
            bpy.data.materials.remove(m)
        me = bpy.data.meshes.new(name); o = bpy.data.objects.new(name, me); self.scene.collection.objects.link(o)
        n = len(colours)
        fronts, backs, edges = [], [], []
        for s, (f, b) in enumerate(colours):
            img = self.sheet_image(f"{name}-sheet-{s}", marks[s])
            fronts.append(self.material(f"{name}-f{s}", f, img)); backs.append(self.material(f"{name}-b{s}", b, img))
            edges.append(self.material(f"{name}-e{s}", self.rim(f, b)))
        for m in fronts + backs + edges:
            me.materials.append(m)
        o["thickness"] = thickness
        self.objects[name] = o
        o["n"] = n
        return o

    def load(self, o, skin, P):
        polys = skin.polygons(); sheet = skin.sheets(polys)
        faces, side, source = skin.solid(polys, len(P))
        me = o.data
        me.clear_geometry()
        me.from_pydata([tuple(p) for p in skin.thick(P, o["thickness"])], [], faces)
        lay = me.uv_layers.new(name="paper"); uv = np.vstack([np.array(skin.uv)] * 2)
        loops = np.empty(len(me.loops), np.int32); me.loops.foreach_get("vertex_index", loops)
        lay.data.foreach_set("uv", (uv[loops] / 2.4 + 0.5).astype(np.float32).ravel())
        me.polygons.foreach_set("material_index", np.array([sheet[i] + o["n"] * k for k, i in zip(side, source)], np.int32))
        me.update()

    def move(self, o, skin, P):
        o.data.vertices.foreach_set("co", skin.thick(P, o["thickness"]).astype(np.float32).ravel()); o.data.update()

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
        self.rig.rotation_euler = (0, 0, y)
        self.basis = (np.array(right), np.array(up)); self.target = np.array(target, float); self.scale = scale
        return self.basis

    def render(self, path):
        self.scene.render.filepath = path
        bpy.ops.render.render(write_still=True)
