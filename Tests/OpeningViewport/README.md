# Claimed opening viewport

With Python 3 and the .NET 9 SDK, run `python Tests/OpeningViewport/run.py` from the Ratkin source checkout. To compare two source trees, pass the other checkout as an argument to the same runner. The original review baseline is `2f9a52ccb39d1f57f48ec8dc81522514cf290257`.

The fixture compiles the selected checkout's settings window, opening geometry, texture presenter, pixel mount, frame queue and buffer pool. It also compiles the original capture block from Take through acceptance, upload and buffer return, plus the relevant window bounds and input gates. A queue observer can switch the receiving generation after Take but before the production admission check. A deterministic host drives window events, enqueues distinct pixel tokens, advances geometry settling and records the texture, draw rectangle, scaling mode and bounds of each draw. The parked producer can supply a single frame, including one already uploaded into its own presenter. Rejected baseline assertions produce exit code 1. A successful run exits with code 0.

Windows acceptance still covers actual Chromium capture and resize receipts, named-pipe cancellation, Waylith texture sampling, poster loading latency and the full opening animation. Exercise a drag that starts before resizing and ends during the transition to check the embedded browser's pointer-capture release. The fixture does not launch the game or renderer.

For `RK-SETTINGS-DISCONNECTED-ESCAPE`, run `python Tests/OpeningViewport/run.py PATH_TO_SOURCE disconnect`. Use the same fixture against `d02f62ede7033498508fd74a8a6e4c904a2ba3b1` and the candidate. Both runs claim a page through the settings window, inject a complete opening frame and target receipt, and wait for the ready notification. A local anonymous pipe closes its writing end while the production frame reader waits for another header. The live sender remains observable through its outgoing mailbox. The baseline retains the modal after both the normal IMGUI Escape event and Verse's window cancel binding. On the candidate each route dismisses it after EOF. The connected controls still enqueue one Escape and its release and keep their window open.

On Windows, repeat separately through the two UI callbacks with the world paused and the settings page ready. End the test renderer connection without issuing its ordinary Close message. Record the last complete frame, transport completion, which Escape callback ran, window removal, and return of input to the underlying game. With the renderer connected, verify the authored detail card or focused editor handles Escape normally. The managed replay supplies the capture and host UI. Real Chromium key delivery, Windows named-pipe timing, camera/input recovery and draft persistence require the paired host.

For the focus continuation of `RK-SETTINGS-POSTER-RELEASE`, run `python Tests/OpeningViewport/run.py PATH_TO_RATKIN poster-focus` against Ratkin `3b88522cfec467ae0985d8f7a3290f14d1a3fc1f` and the candidate, using the candidate's runner for both. The managed replay supplies Windows activation messages at the user32 boundary. It drives the settings window and the selected source's complete Draw and close paths. The main loss replay delivers no GUI or mouse event between deactivation and reactivation. When a host cannot register its native listener, a complete focused click still works. The next GUI call while unfocused or a new physical press retires the original gesture. In that fallback, a complete round trip between GUI calls followed by an isolated release has no observable focus edge.

On an interactive Windows desktop run `dotnet run --project Tests/OpeningViewport/WindowsFocus`. Two real windows exchange activation while the GUI focus property stays true throughout. The original press should retire and a new press should be valid. Exit code 2 means that the desktop could not activate the replay windows. Separately, open Ratkin settings with an exact opening raster in the paired game. Hold the left button on its close mark, Alt-Tab away, release there and return. Drag from the poster background to the close mark and release. The original window should stay open. Repeat while holding through both switches and release over the close mark after returning, both on the poster and after the first live upload. Keep the game focused for the comparison: drag out of the mark and back in while still holding, then release to close. Record the foreground HWND, activation and GUI mouse events, displayed frame and actual modal ownership.

### Poster press when registration fails

From a full Ratkin candidate checkout, create a detached R11 control and use the same harness against each source revision.

```powershell
git worktree add --detach ../Ratkin-r11-poster 4697ab7c2b2d38744c1254f833a8b706efd9550b
py -3 Tests/OpeningViewport/run.py ../Ratkin-r11-poster poster-registration
py -3 Tests/OpeningViewport/run.py . poster-registration
```

On an interactive Windows desktop repeat both commands with `poster-registration-desktop`. It creates two real top-level windows and switches activation away and back while the GUI does no work. The window stack and settings Draw consume a controlled down/up. The desktop run uses the actual native registration and deactivation callbacks, except where a specified registration result is deliberately replaced. `None` exercises normal registration. `NoThread` replaces the thread lookup result with zero, and `NoHook` replaces the primary hook result with zero. `NoForeground` supplies an empty foreground lookup. Each runs on the poster and after the first live frame. A stale release should produce zero Close calls and zero guest mouseUp packets. A continuously focused gesture should call Close once.

Recovery needs the poster to have an observable native window. When the game owns the UI thread's active window it can observe deactivation synchronously there, even after the primary observer failed. If neither observer is available the unverifiable press expires, and a fresh complete click can close as soon as observation returns. Foreign-process windows are excluded.

For a natural game capture, press the close mark, switch focus to another app, release outside, return and observe the first subsequent game input. Record the game tick, render frame, HWND, foreground-window thread, identity of the drawing thread, lookup result, hook/subclass installation result, and each Close call. Repeat with a continuously focused click and across the first web upload. Only a captured native API failure from the installed game establishes how often the corresponding failure arises naturally. The injected Windows runs isolate the response to such a failure.

### Recorded guest hover

Use the candidate runner against a detached R12 Ratkin checkout and the selected candidate.

```powershell
git worktree add --detach ../Ratkin-r12-hover 1ce2206ed05541f8bb63f90bbf76f1929bb825d9
py -3 Tests/OpeningViewport/run.py ../Ratkin-r12-hover hover-stall
py -3 Tests/OpeningViewport/run.py . hover-stall
```

The window receives ordinary input and repaint events. An OS pipe peer reads the outgoing guest coordinates. At a stable viewport, hover over A, drag to B, release and return to A before the next repaint. A normal pair of identical repaints sends the return position once. In a second run the peer pauses reads while the game sends normal drags. After release, two different hover locations are refused. Once the pipe drains, the parked cursor reaches the peer exactly once at its final location. The last case shrinks and restores the viewport during capture. The peer receives one cancelled release at (−12, −12), then receives the final coordinates relative to the actual painted page.

In the Windows game compare the outgoing local coordinates with the Chromium pointer event and the visible hover. Capture the physical pointer, IMGUI pointer, painted rect, frame and delivered move on both sides of a drag and a temporary resize. For the congestion case also record a stalled pipe writer, recovery and the next two identical repaints. The host supplies game-window geometry and reads the real transport in the source replay. The installed Chromium event and actual visual response require the paired game.
