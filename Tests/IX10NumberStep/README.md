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
