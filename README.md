# Paint Yourself

Hand-paint your own character in [Pratfall](https://store.steampowered.com/app/4244510/Pratfall/).

> Early development. Right now the mod ships only a diagnostic probe used to design the paint pipeline.

# Install

Drop the mod folder into:

```text
Pratfall/mods/
```

# Probe

Press **F8** in game with a character spawned. The mod dumps every body mesh — vertex and triangle counts, UV1 bounds and island overlap, whether UV2 exists, whether the surface is skinned — to the console and to:

```text
%APPDATA%/Pratfall/paintyourself_probe.log
```

It also tests whether `ArrayMesh.LightmapUnwrap` works at runtime, on a duplicate so the game's own meshes are never modified.

# Building from source

Requires the [.NET SDK](https://dotnet.microsoft.com/download) 8.0 or newer and Pratfall installed — the build references the game's assembly.

```sh
./deploy.ps1
```

`deploy.ps1` builds the project and copies the DLL and manifest into `mods/paint_yourself/`. Pass `-GameDir` if Pratfall is not at the default Steam path.

# Used assets

- [GPU Texture Painter](https://github.com/maantho/gpu-texture-painter) by Anton Hörig, MIT — reference for the GPU painting technique
- [GD Paint](https://godotengine.org/asset-library/asset/2768) — reference for the 2D tool panel

# See also

- [Pratfall VR](https://github.com/Andrey04o/PratfallVR) — full 6DOF VR support for Pratfall
- [Mirror in Park](https://github.com/Andrey04o/Pratfall-MirrorInPark) — a mirror in the park
