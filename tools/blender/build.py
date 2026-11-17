"""Build every scripted model: FBX into Assets/_Project/Art/Models/<group>/ and a preview PNG into docs/screenshots/art/.

    blender -b --python tools/blender/build.py                        # everything
    blender -b --python tools/blender/build.py -- --only generator,wrench
    blender -b --python tools/blender/build.py -- --no-render          # FBX only
    blender -b --python tools/blender/build.py -- --no-export          # previews only (look before importing)

The models are the output of these scripts (source of truth): never edit the FBX files by hand.
"""
import importlib
import os
import sys

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
ROOT = os.path.normpath(os.path.join(HERE, "..", ".."))

import common  # noqa: E402

MODULES = ["props", "street", "characters"]


def main():
    args = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
    only = set()
    if "--only" in args:
        only = set(args[args.index("--only") + 1].split(","))
    render, export = "--no-render" not in args, "--no-export" not in args
    palette = os.path.join(ROOT, "Assets", "_Project", "Art", "Textures", "palette.png")
    common.write_palette_png(palette)
    count = 0
    for name in MODULES:
        if not os.path.exists(os.path.join(HERE, name + ".py")):
            continue
        module = importlib.import_module(name)
        for group, builders in module.MODELS.items():
            for build in builders:
                if only and build.__name__ not in only:
                    continue
                common.reset_scene()
                model = build()
                objects = common.realize(model, palette)
                lo, hi = common.bounds(objects)
                size = hi - lo
                tris = sum(len(p.vertices) - 2 for o in objects if o.type == "MESH" for p in o.data.polygons)
                # report in Unity axes: x, y (up), z
                print(f"[model] {group}/{model.name}: {size.x:.2f} x {size.z:.2f} x {size.y:.2f} m, {tris} tris, {len(objects)} objects")
                if export:
                    common.export_fbx(objects, os.path.join(ROOT, "Assets", "_Project", "Art", "Models", group, model.name + ".fbx"))
                if render:
                    view = getattr(build, "view", (35.0, 20.0))
                    common.render_preview(objects, os.path.join(ROOT, "docs", "screenshots", "art", model.name + ".png"), view=view)
                count += 1
    print(f"[model] built {count} models")


if __name__ == "__main__":
    main()
