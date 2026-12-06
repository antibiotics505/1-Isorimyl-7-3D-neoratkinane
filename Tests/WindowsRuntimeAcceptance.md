# Windows paired acceptance for the runtime follow-up

Use the two source commits in the review receipt and the existing RimWorld 1.7 test build for each package. Build Stereoisomer, then Ratkin 3D against it. Use the same game build, renderer, assets, save and mod order for the previous pair and the candidate. Record the actual load order, both source SHAs and both loaded DLL SHA-256 hashes. The snapshot manifest identifies the earlier UAT binaries. The public projects under Tests build the fixtures only.

For the source checks, use Git, Python 3 and .NET 9. With sibling checkouts named Stereoisomer and Ratkin, run from their parent in PowerShell:

```powershell
git -C .\Stereoisomer rev-parse HEAD
git -C .\Ratkin rev-parse HEAD
py -3 .\Ratkin\Tests\run_paired.py .\Stereoisomer .\Ratkin
```

## Reload cancellation with the same object in hand

1. Start a reload with an actual visible carried round. At the first figure draw record pawn, primary and carried object identity, simulation tick, Unity frame, provider, phase and the visible bound part. Pause. Repaints with a live owner should keep its grip. A provider may report changing progress while still owning the same round.
2. Between sampling the pose and a carried/equipped draw, cancel while the pawn still holds that round. Record both clocks at both calls. The strict same-frame case requires equal Unity frame numbers as well as equal game ticks. If normal controls advance a frame, the read-only public reload provider can be driven from the existing test harness so its visual permission changes between reads on the same frame.
3. Inspect the return from CarriedPrefix, the hand weights, TryReadPopupWeapon and EquippedSubmit. Without a new pose, stale reload geometry must get zero new submissions and the carried hook must allow native drawing. On the next figure pass the old carried part must no longer be bound. Ordinary stance easing may still have a nonzero deploy amount. A modern capture that already submitted may reuse its receipt once for suppression. A new capture number must decide again.
4. Re-enable the live owner with the same primary/ammo object and no tick advance. The next eligible draw may reclaim the load. Repeat with the native driver and one optional reload provider where available. Retain the separate evidence for each host path.

## Prewarmed settings page

Use the normal interactive settings route with prewarming enabled. Leave the synthetic resize probe (RATKIN_WGC_RESIZE_QA) unset for this run because it bypasses live viewport admission.

1. Claim a prepared settings page. Break after ClaimOpening and before its first visible Chromium repaint. Exercise both a queued opening and one uploaded while parked. Record logical viewport, physical dimensions, UI scale, session/epoch, sequence, and whether any complete frame has already appeared.
2. Change from wide to narrow and back. Send the narrow resize request, then return to wide before its acknowledgement. Deliver an old wide frame while the narrow request is pending, then the delayed narrow frame. The already visible wide frame should keep its four corner marks and sequence through both arrivals. Repeat a DPI-only change, including a case with equal physical pixel dimensions. At the texture upload and draw boundaries, record which frame actually replaced the last complete image. A matching size alone must not approve the wrong DPI or a retired session.
3. Before the first repaint at the new size, try a click and a wheel event. Separately begin a drag before resizing, release during the transition, and check that the restored page and map receive no stray click or stuck drag. Record the guest and host input observations.
4. While the target settles, each repaint should retain any complete frame already shown. A matching replacement must eventually paint and accept input at its new coordinates. Close with Escape before the replacement arrives, reopen, and check that pending work from the closed session never paints or applies settings.
5. Repeat once at the main menu and once on a paused map. Record viewport dimensions, texture sequence and an image at each transition. Include one run with a native opening poster when the test installation provides it.

## Concurrent actors, load and optional mods

- With the display limit at one, let pawn A show an emote. Hide its head or carry it, then start an equal-priority emote on B before the frame advances. B should acquire the slot immediately. A live, visible and paused A should keep the slot on repaint. Check actual composition as well as budget ownership.
- Load a save containing a missing shoulder on one side and a missing eye on the other. On the first figure frame, check both hands, both eyes and an unrelated face mesh. After health changes, restoring the part should restore only its natural mesh. Include an unaffected pawn rendered by another race provider.
- Repeat the overlay checks with optional bubbles absent and with the installed bubble/nameplate providers. Record their versions and whether their layouts admit the hook. Native drawing should survive an unsupported layout. A synthetic ambiguous layout in the source test is independent of what a particular installed version implements.
- For two races sharing one body definition, try the same occupied slot under different race policies. Check the game's body-level wear decision and each pawn's actual rendering, then repeat with an explicit host race override.

For each run return the two commit and DLL identities, actual mod order, action sequence, tick/frame or viewport/sequence observations, observed result and any scenario the host could not produce. A screenshot alone cannot distinguish a new submission from a reused receipt.
