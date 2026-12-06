# Windows acceptance for two R10 game paths

With a full Ratkin checkout, Python 3 and .NET 9, run either command from the directory containing Ratkin. Each checks one input sequence against the apparel UAT, R10 and the checked-out candidate. Exit 0 requires the known UAT failures and all subsequent passes. The commands compile production code against a small host and work without game assets.

```powershell
py -3 Ratkin/Tests/IX11Acceptance/run.py number
py -3 Ratkin/Tests/IX11Acceptance/run.py bed
```

* **Native number field** — UAT 3/5, R10 5/5. The same two buttons and Apply footer run against the selected settings model. Type 10 and apply once, step to 15 and back to 10. Count row writes and save callbacks after the second Apply attempt. The correct total is still one.
* **Caregiver first draw after transfer** — UAT 4/6, R10 6/6. Warm two same-style caregivers to the same contact phase on bed A. Freeze the world tick, move the patient to B, then draw the caregiver once before the patient draws. For the matched control, use a patient already at B without a published body and the same caregiver phase. Compare both submitted hand centres in all three axes. A second frozen pass must hold the result. Let the patient draw once and the next caregiver pass must follow the published body. The two action variants use feeding and tending. No exception injection or simulation tick between transfer and observation is needed.

## In the paired Windows game

Build Stereoisomer then Ratkin in the existing Windows configuration. Repeat separately with the UAT pair and candidate pair, keeping game version and load order fixed.

1. **Number.** In a test configuration using the native settings book (optional authored web surface absent), open the mod's settings. On Visual → Intensity (five-point steps, visual provider ready), type 10, press Enter and Apply. Click + then − once. Capture 15% then 10%. At 10% the pending badge should clear, Apply should be disabled and the saved value should remain unchanged. A genuine increment should enable Apply again. A tracepoint on the settings writer can confirm the absence of an extra save.
2. **Bed.** Use a patient moved from a previously drawn bed A to bed B with care active. Pause at the transfer and record the first caregiver draw with B as the current bed before the patient provider publishes at B. Capture both hand submissions and the world tick; compare with the same caregiver phase against native B contacts. Keep the tick frozen for a repeat, then capture the first caregiver draw after the patient's successful takeover. Repeat once with the other feeding/tending action. If draw order in the capture shows the patient published first, repeat the transfer for this case.

Record both source SHAs, loaded DLL hashes, mod order, world tick and render-frame order. The managed commands exercise hand submission geometry and settings callbacks. The actual game, optional assets, Windows input and Waylith output require the installed pair.

The other R10 fixes keep their independent selectors:

```powershell
py -3 Ratkin/Tests/run_ix10.py Stereoisomer Ratkin --case RK-SETTINGS-POSTER-RELEASE --desktop
py -3 Ratkin/Tests/run_ix10.py Stereoisomer Ratkin --case RK-SETTINGS-INPUT-BACKPRESSURE-RELEASE
```
