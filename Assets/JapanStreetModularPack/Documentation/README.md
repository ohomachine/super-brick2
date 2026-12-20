# Japan Street Modular Pack Lite: Narrow Alley

The free Lite edition of Japan Street Modular Pack: Low Poly Town: one hand-dressed Japanese back alley, the narrow 3-storey house type it is built from, and the street kit around it. 372 meshes, 106,136 triangles, 394 prefabs, 1 scene. Every house in the scene is its own prefab, so you can drag one out and place it anywhere. Lots are sized on a 1 m grid (0.5 m sub-grid), so houses placed side by side on the grid line up with the right gap. Metres, Y-up.

## Requirements

- Unity 6000.5 or newer. Built and verified on 6000.5.9f1.
- URP or Built-in. The shader graph targets both; HDRP is not supported.
- Linear color space (Project Settings > Player). Lighting is tuned for it.
- `com.unity.shadergraph`. URP already depends on it. On a Built-in project install it from Package Manager BEFORE importing, otherwise `SH_Pack02_Lit` cannot compile and every material turns pink.

## Shader properties

`SH_Pack02_Lit` is one Shader Graph targeting Built-in and URP.

| Property | Reference | Default | What it does |
|---|---|---|---|
| Base Texture | `_BaseTexture` | palette atlas | Sampled on UV0, multiplied by Base Color. |
| Base Color | `_BaseColor` | 1, 1, 1, 1 | Tint; its alpha drives Alpha. |
| Use MR Texture | `_UseMRTexture` | on | On: metallic and smoothness from MR Texture; off: from the sliders. |
| MR Texture | `_MRTexture` | MR atlas | glTF layout: `g` roughness, `b` metallic. Linear, not sRGB. |
| Roughness | `_Roughness` | 0.65 | Used when Use MR Texture is off; reaches Smoothness as `1 - roughness`. |
| Metallic | `_Metallic` | 0.0 | Used when Use MR Texture is off. |
| Emission Texture | `_EmissionTexture` | black | Emission map on UV0; black means off. |
| Emission Strength | `_EmissionStrength` | 0 (day), 2.0 (night) | Multiplies the emission map. |

## Colliders and LOD

Floor, roof, building, ground and lot modules carry a MeshCollider; props carry a BoxCollider. Each assembled prefab has a one-level LOD Group that culls small fixtures (AC units, lamps, gutters, small awnings) at 200 m with LOD Bias 1.

## What is inside

Mesh prefabs, one per mesh, in `Prefabs/<group>/`:

- Fixture: 71
- Floor: 92
- Ground: 42
- Lot: 21
- Opening: 28
- Roof: 26
- Street: 92

The narrow-house floor and roof modules come in the White body colour, together with every window, door, balcony and fixture that the White houses of the full pack use, so you can stack your own houses floor by floor: ground floor, upper floors, roof, then fill the openings.

Assembled prefabs in `Prefabs/Assembled/<type>/`, each a nested prefab of the mesh prefabs above:

- Narrow: 20
- Shop: 2

`Documentation/asset_list.csv` lists every prefab with its triangle count, part count and materials.

Scene:

- `Scenes/Streets/AlleyScene.unity`: sample street, 646 meshes, 122,208 triangles

## Materials

- `M_Pack02_Atlas`: colour atlas plus a metallic-roughness atlas, most of the kit.
- `M_Pack02_Signage`, `M_Pack02_Signage2`: text sheets for signs, vending machines, posters and road paint. A mesh carries one sheet only, so each mesh is still one draw call.
- `M_Pack02_Sky`: panoramic skybox used by the scenes.

Atlas and MR textures use Point filtering on purpose: the palette is flat swatches and bilinear bleeds neighbouring colours across swatch edges. Signage sheets use Bilinear.

## Occlusion culling

The street scene ships with baked occlusion culling, and its objects are marked static in the scene, not in the prefabs. After you add, move or delete a static object in it, bake again: Window > Rendering > Occlusion Culling > Bake. Cars and bikes are not static.

## Getting the look of the screenshots (URP)

The scenes open with plain settings so they work in any project. The screenshots add these settings to your own URP asset and renderer, a global Volume and the scene lighting:

- Color space Linear (Project Settings > Player).
- Renderer: Post-processing enabled with Post-processing Data assigned, and a Screen Space Ambient Occlusion renderer feature (intensity 1.0, radius 0.5 m).
- URP asset: Soft Shadows (High), 4 shadow cascades, shadow resolution 4096, main light shadow distance at least 150 m.
- Day scenes: a global Volume with Tonemapping Neutral, Color Adjustments (Post Exposure +0.7, Contrast 30, Saturation 25) and White Balance (Temperature −10); the Sun light at intensity 1.3 with a white color, the three ambient colors (Lighting > Environment, Gradient) at 70 % and the skybox material Tint at RGB 117, 122, 153.

## Full version

Japan Street Modular Pack: Low Poly Town keeps the same folders, file names and GUIDs as this Lite edition. Import it into the same project and it upgrades in place: the Lite files are replaced by the full pack's copies, and your scenes that use the Lite prefabs keep working. It adds:

- 6,110 meshes and 9,523 prefabs in total (3,413 assembled prefabs in 23 families): narrow houses in five body colours, shop houses, a konbini, apartments, family mansions, drugstore, clinic, factories, offices and more.
- 43 scenes: 9 sample streets, the whole 360 × 240 m district by day and by night with a train and level crossing, and overview grids of every prefab.
- An optional toon look for URP.

## Licence

This package is licensed under the Unity Asset Store End User License Agreement (https://unity.com/legal/as-terms).

## Third-party notices

Text on the signage sheets is rasterized from Noto Sans JP, Shippori Mincho, Zen Maru Gothic, Yuji Syuku, Dela Gothic One, Mochiy Pop One (SIL Open Font License 1.1). Font files are not included. See `Third-Party Notices.txt`.
