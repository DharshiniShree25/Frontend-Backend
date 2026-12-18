Drop your downloaded Sketchfab 3D character models here to replace the built-in procedural Eleven and Hopper guides:

- Eleven.fbx  (or Eleven.prefab)
- Hopper.fbx  (or Hopper.prefab)

Recommended download format from Sketchfab:
- Preferred: FBX (Original format) + its textures folder
- Alternative: GLB (1k texture resolution) converted to FBX (2k is heavier for mobile AR)

ARWorldGuide automatically loads `Resources/Models/Guides/Eleven` and `Resources/Models/Guides/Hopper`, normalizes height to ~1.60 m, places them on the glowing floor ring, and falls back to the built-in 3D procedural characters if a file is not present.
