# ArtPacks - third-party CC0 assets

All content in this folder is licensed **CC0 1.0 (public domain)** and may be redistributed with the project.

| Folder | Source | Licence |
|---|---|---|
| `PolyHaven_Textures` | https://polyhaven.com/textures (asphalt_02, plastered_wall_02, concrete_floor_02, painted_concrete_02, sand_01, corrugated_iron_02, cobblestone_floor_08; 1k diffuse + normal) | CC0 |
| `PolyHaven_Models` | https://polyhaven.com/models (utility_box_01, power_box_01, street_lamp_01, covered_car, large_iron_gate, crates, tyre, trash, chairs, planter, fire_alarm, manhole; FBX + 1k textures) | CC0 |
| `Quaternius_*` | https://quaternius.com (Ultimate Nature, Cars, Animated Women/Men, Modular Streets, Survival; FBX) | CC0 |

`_GeneratedMaterials` is created automatically by `Assets/Editor/ArtPackPostprocessor.cs` on import.
The scene builder (`Assets/Editor/SceneBuilder.cs`) looks models up by file name through `ArtLibrary` and falls back to primitives when a model is missing, so the project still builds without this folder.
