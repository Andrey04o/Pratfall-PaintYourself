# Paint Yourself

Hand-paint your own character.

<p align="center">
  <img src=".source/Preview.jpg" alt="Paint Yourself" width="420">
</p>

# Install

Subscribe on the Steam Workshop, or drop the mod folder into:

```text
Pratfall/mods/
```

# Painting

Open the Character Editor and pick the brush tab. Point at your character and hold the left mouse button to paint.

| Action | Control |
| --- | --- |
| Paint | Left mouse button |
| Erase | Hold **Shift**, or the eraser button |
| Orbit the camera | Middle mouse button, or **Space** + left mouse button |
| Clear all paint | The bin button, or **F7** |

Skin, shirt, pants, shoes, hats, the pickaxe, and every face part — nose, ears, eyes, eyebrows, eyelids, teeth and the tongue — can all be painted.

# Multiplayer

Paint syncs to everyone else in the lobby while you draw, and players who join later receive whatever you have already painted. Everyone needs the mod installed to see it.

# Saving

Your paint is saved when you close the Character Editor, and comes back the next time you play.

It also rides the game's own costume presets. Adding a preset stores the paint you are wearing along with the outfit, and selecting that preset paints you back the way you were. Deleting a preset deletes its paint too.

# Building from source

Requires the [.NET SDK](https://dotnet.microsoft.com/download) 8.0 or newer and Pratfall installed — the build references the game's assembly.

```sh
git clone https://github.com/Andrey04o/Pratfall-PaintYourself.git
cd Pratfall-PaintYourself
./deploy.ps1
```

`deploy.ps1` builds the project and copies `PaintYourself.dll`, `manifest.json` and `Assets/` into the game's `mods/paint_yourself/` folder. Pass `-GameDir` if Pratfall is not at the default Steam path.

# Used assets

- [GPU Texture Painter](https://github.com/maantho/gpu-texture-painter) by Anton Hörig, MIT — reference for the GPU painting technique
- [GD Paint](https://godotengine.org/asset-library/asset/2768) — reference for the 2D tool panel

# See also

- [Pratfall VR](https://github.com/Andrey04o/PratfallVR) — full 6DOF VR support for Pratfall
- [Mirror in Park](https://github.com/Andrey04o/Pratfall-MirrorInPark) — a mirror in the park
