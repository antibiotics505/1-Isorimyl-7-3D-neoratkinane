# Native settings step round trip

Use the candidate fixture to replay the same buttons on both source trees. Python 3 and the .NET 9 SDK are required. Run the following from the Ratkin checkout.

```powershell
git worktree add --detach ../Ratkin-number-base 5126839fd92cb984569fc9a7d41723572f21e9ce
py -3 Tests/IX10NumberStep/run.py ../Ratkin-number-base
py -3 Tests/IX10NumberStep/run.py .
```

The incoming source reports three failures (exit 1). The fixed source passes all fourteen checks (exit 0). The fixture compiles SettingsBook.cs and the step-button and Apply-footer statements from BookView.cs. It supplies button activation and counts calls at the row writer and save callback. A value displayed as 10% remains a different float after the old 10 → 15 → 10 path, exposing Apply and writing a false change. The test also checks an off-grid initial value, explicit edits, Undo, a clamped end and an integer row.

## Windows native dialog

Use the paired UAT and candidate builds with the same settings. Open the native settings book through the official mod row in a configuration without the optional SettingsWeb renderer (a separate test install can omit its assets). Select the percentage step control. Type 10, press Enter and Apply, then press + and − once. Observe the 15% intermediate value and the final 10%. The candidate clears the pending badge, disables Apply and leaves the stored setting unchanged. Repeat with a genuine increase to confirm Apply still writes. This exercises the native book fallback; the browser-based settings page has its own controls.

## Native precision replay

`py -3 Tests/IX10NumberStep/run.py <source-checkout> --precision` compiles the selected source's native intensity row, normalization, text confirmation, step buttons and Apply gate. The host supplies the button click and records both writer callbacks. Against R11 `4697ab7c2b2d38744c1254f833a8b706efd9550b`, ten of the 21 checks fail (exit 1). Against the fix all 21 pass (exit 0).

On Windows open Visual → Intensity in the native book with the visual provider ready. Enter 45% and Apply. Click minus nine times to reach zero, then plus nine times to return. Capture the label, pending badge and settings-writer count. The original float is `0x3EE66666`; the corrected return has the same bits and only the initial write. Repeat with a copy of an old settings file holding a tiny positive intensity. Five increases and five decreases restore its exact stored value even though the initial label rounds to 0%.

For the opposite control, start with the neighboring saved float `0x3EE66667` (0.45000002). Confirm the text `45.0` in the native editor. Both values print as 45%; the typed grid value is one ULP lower. Repeat the trip to zero and back. Apply must remain enabled and write `0x3EE66666` exactly once.

## Native editor prefill

`py -3 Tests/IX10NumberStep/run.py <source-checkout> --editor` checks opening and confirming the editor separately from the button travel. The host delivers the primary press and release, models the selected textbox and sends the replacement characters and Return. BookView runs its own hit handling, field selection, commit, row switch and tooltip formatter. R11 and the button fix alone pass 9/18. With the edit prefill correction all 18 pass. On Windows load the adjacent float above 45%, open the field, select all and type exactly `45`, then confirm. The editor previously opened with `45` already in it. The corrected editable field initially shows `45.0000018` with the ordinary 100× scale. Typing `45` now changes the stored float by one ULP; opening and closing the field without edits leaves it untouched. The short label continues to show 45% in both cases. Repeat with a tiny nonzero legacy value and explicitly type `0`.
