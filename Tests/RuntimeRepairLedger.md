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
