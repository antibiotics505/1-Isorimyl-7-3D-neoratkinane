# IX author handoff, round 4

Both repositories use `fix/runtime-architecture-regressions`. The incoming public pair is Stereoisomer `a8b9f35f90e7c936c079893556ec5feecaaa5f1d` and Ratkin `bcaae4960764fb77ee6237d287d81dc4b2b00ee3`. Pair every Ratkin commit below with that same [Stereoisomer commit](https://github.com/antibiotics505/Stereoisomer/commit/a8b9f35f90e7c936c079893556ec5feecaaa5f1d). For the combined candidate, use the Ratkin revision containing this ledger from the review receipt. Neither shared V1 manifest changed.

From the parent of full checkouts named `Stereoisomer` and `Ratkin`, use Git, Python 3.9+ and the .NET 9 SDK. Use the same test files for the old and new sources. The runner checks the exact failed assertions and process exit code for the incoming pair, then checks the individual fixing revision and final checkout. The default also replays all three previous rounds.

```powershell
py -3 Ratkin/Tests/run_ix4.py Stereoisomer Ratkin
py -3 Ratkin/Tests/run_ix4.py Stereoisomer Ratkin --case RK-LABEL-SNAPSHOT-MAP
```

Each table row has its own `--case` key. All product changes are in Ratkin. The counts below describe managed source replay with host substitutes. Independent review, deduplication for IX, and Windows paired acceptance are pending.

| Root-cause key and Ratkin fix | Failing baseline → passing fix | Windows frame evidence to capture |
| --- | --- | --- |
| `RK-HAR-EAR-SOURCE-OWNERSHIP` · `5becef5da856d6078d3bf392c4622892fff9213b` | 8/12 → 12/12. A visible HAR worker on an already-resolved tree replaces an ear graphic. Previously the mapped ear could still draw, or the map callback could mask the native addons despite classifying their source as unknown. The callback now leaves the host mask intact. Hidden, absent, restored, headless and lazy-graphic controls distinguish these paths. | On the first frame after load, record the native render mode, worker result, graphic path, hide flags and the actual visible meshes. On a paused repaint swap one visible addon, hide just that side, restore it and switch back to its original graphic. A visible unknown source should keep host ownership; a hidden replacement alongside a supported visible ear should retain the fit. The existing host mode still determines what appears on screen. |
| `RK-LABEL-SNAPSHOT-MAP` · `f76dbc4ce7822f91fe2740b017b5049a6fe92ddc` | 6/24 → 24/24. An optional bubble or nameplate could consume screen rectangles from another map. Switching between native capture and the GUI callback now leaves the destination coordinates alone until its own labels are available. Includes an interrupted callback, map-to-world, A→B→A, the optional layout alone and the paired layout. | Pause with A and B labels at the same screen coordinate. Record map identity, Unity frame, callback order and raw/final rectangles. Before B captures labels, late callbacks from A must add no obstacle. After B captures labels its speaker must avoid its own nameplate. Repeat with the optional provider absent. |
| `RK-EQUIPMENT-FIGURE-TAKEOVER` · `27e8ad6b0bf4627aee94cc9717880b227167c990` | 6/14 → 14/14. A second figure that declines the body could still suppress the native main item and sheath with the first figure’s receipt. Equipment now receives this callback’s own body claim. A different pawn, a measurement capture and a fault after the host body has already been hidden are covered. | On the same paused frame draw A (body accepted), B (body declined, including a foreign hide), then C (body accepted again). Record body flags before/after each callback and both native/owned submissions by figure and item. B should keep its native item and sheath. C should draw one replacement; a second native callback in C must not draw it twice. |
| `RK-NAMEPLATE-REPAINT-SNAPSHOT` · `e512f2994e94b4a74f1edae6237fff32bce5aeb2` | 7/24 → 24/24. With the map held constant, the second complete label pass could push a stationary nameplate or a speech bubble away from its own old footprint. The preceding map fix alone still fails the same 17 checks. Current obstacles now come from that repaint and row easing carries over once per engine frame. Failed and late bubble callbacks cannot leave obstacles for the next pawn. | Record two complete GUI repaints in the same Unity frame. Start with one label and one bubble, then place two neighbors on the same nominal row. The single stays put; the neighbors occupy two distinct, repeatable rows. Move a pawn out of view, repeat with a failed bubble draw, then advance one render frame and check easing. Record whether the installed renderer actually issues both repaints. |
| `RK-EQUIPMENT-POSE-FIGURE-ROOT` · `1262db0aab893ebc96272c7c57947b3f9842c6cd` | 11/24 → 24/24. Two accepted passes for the same pawn, frame, item and asset reused a local grip with an obsolete world transform. In the translation control the submitted mesh stayed at (3.6, 0, 7) instead of (23.6, 3, -4). The grip, submitted mesh, queried socket and reported muzzle now follow the current root without sampling the animation twice. The body-takeover fix alone still fails the same 13 checks. | On a paused frame compare two accepted draws. Record the two body matrices, posed grip, submitted mesh and reported muzzle. Change the figure origin, then the profile scale alone. With active world-directed aim, pure translation should follow the new root; changing the aim basis retains its prior sample until the next normal aim solve. Confirm the next frame’s direction with the installed aim provider. |

### Boundaries tested separately

- The five root suites have 98 candidate assertions and 60 named failures on the incoming pair. The default runner also exercises 11 passing boundary assertions and replays the previous 250. These are test counts only.
- Ratkin’s settings portrait adapter calls Stereoisomer’s `PreviewCaptureV1`. Five paired controls cover a spawned actor, a second capture in the same session, a different portrait session under an active capture, the outer command list, and recovery after a draw interruption. These pass on both versions. The provided portrait uses a dedicated unspawned pawn. The public snapshot supplies no ordinary portrait-to-map same-pawn recursion trace.
- Six controls exercise the actual `UnsupportedParts` implementation with an original label and translated display labels, including a changed language, a health-set invalidation, and the first read of a new health set. All six pass on both versions. The snapshots omit Verse’s save loader and the optional source body definitions. Establish which fields a real older save and installed language pack supply before changing anatomical side selection.
- The remaining host replay includes a WebView drag release across a resize, genuine nested map-provider callbacks if observed, and the ownership and visibility cases in the table. For native chat, distinguish the optional provider’s callback, the managed label bounds and the final composited image. Same-frame projection of an offscreen target after label-only movement is a follow-up question, with no fix credit here.

For Windows, build Stereoisomer first and Ratkin against it in the existing RimWorld 1.7 test configuration. The public checkouts provide source fixtures and omit the complete mod build, host assemblies and art. Record the game and renderer versions, load order, both source SHAs, hashes of the actually loaded DLLs, world tick, Unity frame and pass order. Keep any private save, host binaries or art in the tester’s environment. See the [previous Windows acceptance cases](WindowsRuntimeAcceptance.md).

---

# IX author handoff, round 3

Both branch names are `fix/runtime-architecture-regressions`. The incoming pair is Stereoisomer `a8b9f35f90e7c936c079893556ec5feecaaa5f1d` and Ratkin `8823452c1d91fbbfda3466ede23c2abb6d6fadba`. The same engine accompanies every Ratkin fix below. The final production tree ends at Ratkin `a88b640821f9f51fd188a91d04a0499f40de6571`. The subsequent test/ledger commit is the checkout to use for all replay commands. Its exact SHA is the Ratkin HEAD in the review receipt and in the immutable URL for this file.

**Accounting status.** The five keys below have author-side failing controls and passing fixes. The independent integration reviewer owns deduplication and acceptance for the cumulative IX total. Windows package and presentation evidence is pending for each row. A baseline assertion, a different camera angle, a second trigger or a rerun of a prior fix adds no separate root to this table.

From the parent of sibling checkouts named `Stereoisomer` and `Ratkin`, use Python 3, git and .NET 9:

```powershell
py -3 Ratkin/Tests/run_ix3.py Stereoisomer Ratkin
py -3 Ratkin/Tests/run_ix3.py Stereoisomer Ratkin --case RK-BED-PASS-PLACEMENT
```

Substitute any key from the first column in the second command. Each case executes the same named checks on the previous public pair, its individual fix, and the selected candidate. The tool-source case also runs against the tool-offer fix alone. The full command runs the original 191 checks as well. Use the existing RimWorld 1.7 build configuration for a Windows game run, first building the engine and then Ratkin against it. Record the actual loaded DLL hashes, both source commits, mod versions and load order.

| Key | Ratkin fixing commit | Failing input at 8823452 | Successful control / candidate | Remaining Windows observation |
| --- | --- | --- | --- | --- |
| RK-BED-PASS-PLACEMENT | `fbee068ece063b737fc129222e5bd42771811b1c` | A second figure for the same pawn enters a carried, non-bed, unassigned multi-slot or ineligible pass. Its old pillow root, sleeping head and blanket/measurement receipts are still active. 6/18 passed. | 18/18. Return to the valid bed without changing either clock and the same sleep roll is recovered. | During a paused rescue or bed exit, compare both figure passes and the native blanket draw. The departing pawn must follow its new root and head; a valid sleeper keeps its pillow and roll. |
| RK-WORK-TOOL-OFFER-PASS | `5493aea213ec0ca54aa1ce9f45cb65d1d291e8fa` | A completed tool attachment suppresses a later native draw while the new grip is approaching; withdrawal can reattach the previous model. 6/10 passed. | 10/10. A witnessed attachment takes over once. A partial grip falls back and a different pawn keeps its own offer. | Trace Animate, figure attachment, and native tool draw for the same pawn and frame. Verify exactly one visible tool on both sides of the handoff. |
| RK-LOOSE-WORN-FLAT-AXIS | `9a4c2c460caddf114275f36e8154fbac3ab4a38a` | Restoring worn dimensions on an authored mesh with area but zero extent on one axis divides by zero. The ground transform and carried contacts become nonfinite. 7/13 passed. | 13/13. Each orientation preserves its two fitted dimensions. Volumetric, never-worn, and legacy records without dimension fields retain their prior results. | Wear, drop, carry and reload with a supported planar model. Verify actual Waylith bounds, submitted triangles and both contacts on first draw. No shipped mesh geometry is present in the public snapshot. |
| RK-WORK-TOOL-SOURCE-REBIND | `5cd73cf5a1e78885882c64e9936677de870a80bd` | The driver and target continue, but the host supplies a different model object with the same name. The attachment and fitted shaft still belong to its predecessor. 3/5 passed at both 8823452 and 5493aea. | 5/5. The new source is fitted, the same object keeps its fit, and the stroke retains its original start time. | With an animation provider that swaps models mid-toil, record source identity, actual drawn model, shaft fit and stroke phase. Installed extension availability is host-dependent. |
| RK-EMOTE-COMPOSITE-REPAINT | `a88b640821f9f51fd188a91d04a0499f40de6571` | After a slot transfers, its render texture can still contain the predecessor while the new owner receives the presentation acknowledgement. A changed camera or added occluder can also leave the previous composite visible. 6/13 passed. | 13/13. Changed slots or changed projection/depth inputs are redrawn. An identical repeat reuses the target, and a new map excludes the old generation. | Repaint a claimed slot twice in one engine frame. Compare identity, screen position and visible occlusion after replacement and camera movement. Check actual Waylith render/depth callback order. |

## Earlier repair history for deduplication

All entries below are historical author fixes replayed by `Tests/run_paired.py`. Registration, harness and compatibility-control-only commits are excluded. The keys describe the earlier defect for lookup; they do not assign independent IX credit. The original pair was `fdf4a97b6d4ebdb55750febb2e572f7ccc9a2b70` / `28897972895844a982899e5947fd648567548b44`, then `90ca54dfb5262357835aa3fbd833cd453fb33751` / `2f9a52ccb39d1f57f48ec8dc81522514cf290257`, then the incoming pair above. Suite names are printed by `py -3 Ratkin/Tests/run_paired.py Stereoisomer Ratkin`.

| Earlier root description / lookup key | Repository and commit | Replay suite |
| --- | --- | --- |
| ENGINE-IDLE-FROZEN-EDGE | Stereoisomer 031731e | IdleMotion, PairedIdle |
| ENGINE-IDLE-FADE-DEADLINE | Stereoisomer 90ca54d | IdleMotion |
| RK-CARRIED-HOLD-ACTOR-STATE | Ratkin 6f77d3e | DailyHands |
| RK-CARRIED-ANCHOR-BLENDED-POSE | Ratkin d8c2bfe | DailyHands |
| RK-MOTION-PAUSE-CLOCK | Ratkin 89c9d5b | MotionClock |
| RK-APPAREL-LAYERLESS-SLOT | Ratkin 910e7b9 | ApparelLayers |
| RK-ABILITY-COOLDOWN-CASTER | Ratkin 28963bf | AbilityHandoff |
| RK-MOUNT-NEIGHBOURS-BY-AREA | Ratkin 36270b8 | MountComposition |
| RK-EMOTE-EPISODE-RESERVATION | Ratkin 9cb06df | EmoteEpisodes |
| RK-MENU-LANGUAGE-ON-OPEN | Ratkin 48fc2f6 | VefMenuLanguage |
| RK-CARRIED-ANCHOR-SUBMITTED-HANDS | Ratkin f008544 | DailyHands |
| RK-RELOAD-DAILY-GRIP-ORDER | Ratkin a299844 | ReloadHandoff |
| RK-EMOTE-RELEASE-INACTIVE-TICKET | Ratkin ea10bca | EmoteOwnership |
| RK-MISSING-ANATOMY-NATURAL-MESH | Ratkin 301bb67 | AnatomyVisibility |
| RK-RELOAD-WITHDRAWN-AUTHORITY | Ratkin 9065340 | ReloadCancellation |
| RK-OPTIONAL-OVERLAY-LAYOUT | Ratkin 5a0b032 | OptionalOverlay |
| RK-OPENING-VIEWPORT-HANDOFF | Ratkin b17692c | OpeningViewport |

## Open evidence and next scope

- Host replay still needs to establish whether a browser drag that starts before a viewport transition releases cleanly in the guest. The previous round also awaits real loaded-save first draws and visible native photo recovery. See [WindowsRuntimeAcceptance.md](WindowsRuntimeAcceptance.md).
- New hypotheses for an independent next batch include nested capture/return for the same pawn, a scene switch between native label capture and GUI composition, and a legacy body definition whose translated part labels differ from its stable identifiers. Begin each at the regular host entry, show a named red result and compare the cause against this ledger before editing. These items have no fix credit.
- Keep host callback order, asset presence, and screen presentation separate from the managed traces. The fixtures use deterministic host substitutes for those boundaries. Keep the independent apparel-fit storage work on its own branch.
