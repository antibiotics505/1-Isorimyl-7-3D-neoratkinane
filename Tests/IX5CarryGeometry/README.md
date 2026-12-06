# Ground pickup on long saves

From the parent of the Ratkin checkout, run this fixture with Python 3 and .NET 9. To compare revisions, keep the test script at the candidate and pass a second checkout as its source argument.

```powershell
py -3 Ratkin/Tests/IX5CarryGeometry/run.py Ratkin --long-save
```

A moving HaulToCell pawn has an ordinary graphic item within reach on the floor and an empty carry tracker. The fixture sends real HandPoses.Draw calls through CarryWearHands.Apply, the actual hand transitions, and both hand mesh submissions. It reads the public game clock source using an integer tick manager and a fractional render clock. The host supplies idle-hand centres, job/geometry data and the graphics sink. All timelines use the same relative times and the same source/destination geometry. At half, one and two ticks the repaired contact weights are 0.058333337, 0.116666675 and 0.23333335. The floor item has no carry anchor. Native pickup on that render frame commits both hands and publishes the anchor immediately.

For Windows, build Stereoisomer first, then Ratkin in the existing game configuration. Use one young and one long save with matching pawn style, ordinary ground haul and travel direction. Capture the final approach with the carry tracker still empty, followed by transfer on the native tick. Record the integer tick, fractional game sample, map identity, per-hand submitted matrix centres, observed carry weight and the hold point. Compare at matched fractional times across saves. Hold a pause through multiple repaints, resume, then cancel a paused carry. On a transfer to another map record which draws first, the item or the hands, and the original native hold point. An item draw preceding a fresh hand sample must keep that point. Actual scheduling on load, clock rollback and map travel requires a game capture.
