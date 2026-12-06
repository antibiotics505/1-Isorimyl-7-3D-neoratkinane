# Melee trail across two render frames

From the Ratkin checkout, run these separately with Python 3 and .NET 9.
Both commands drive the same production swing and fade. The first fixture
copies the submitted values. The second deliberately holds the two references.

```powershell
py -3 Tests/IX4EquipmentRoot/run.py . --frame-copy
py -3 Tests/IX4EquipmentRoot/run.py . --frame-retain
```

Expect exit 0 and exit 1 respectively. In both cases the mesh and heat block
are reused and heat alpha changes from 0.900 to 0.733. A delayed read of the
copied values agrees with the original vertex colours and heat parameters.
A delayed read of the borrowed references disagrees with both. These are
alternatives at the absent IsoRim submission boundary.

## Windows game capture

1. Build Stereoisomer then Ratkin against it with the established Windows
   configuration. Record both loaded DLL hashes, source commits, game and
   renderer versions and mod order. Enable weapon effects and a 3D world view.
   Draft a supported pawn, equip a melee weapon that displays a swept trail,
   and order an ordinary melee attack. Run at normal speed.
2. Identify adjacent render frames of that one swing. Use the regular
   debugger or capture setup with the paired build. At
   `WeaponEquipment59.DrawCombatRibbon`, observe the two calls to
   `Api.SubmitFigureMesh` and their frame, pawn, game tick, mesh identity,
   vertex colours, matrix and heat block's `_Color.a`. The mesh name is
   `Ratkin combat trail`. The two materials are `Ratkin swept refraction`
   and `Ratkin VRLabs slash`. Pick N and N+1 with different vertex alphas
   and a real reuse of the mesh. If heat alpha stays equal during sampling,
   use the fading part of the swing. Pause and repaint as a same-clock control.
3. Follow the actual submission for N to the first copy or read of the vertex
   data and the material values. Record when each happens relative to the
   slot rewrite in N+1. If the installed renderer provides Vulkan capture,
   compare the bound per-draw vertex colours and shader values of that draw
   with both submission samples. Match the draw, layer, camera and matrix.
   GPU execution may happen later even when the engine already owns a copy
   of N's data. A mismatched N command must be traced to the N+1 rewrite
   to establish late reference consumption. A screenshot or repeated mesh
   identity alone cannot establish the read order.
4. Record matched N values, mismatched N+1 values, or unobserved for each
   of mesh and material. If the installed tooling cannot identify the
   actual read or draw, the backend question remains open.
