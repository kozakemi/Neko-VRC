# Neko-VRC architecture

## Boundaries

| Area | Owner | Responsibilities |
| --- | --- | --- |
| Composition and compatibility | `shocking_vrchat.py` | Flask routes, runtime/service lifecycle, legacy entry points |
| Avatar input | `srv/oscquery.py`, `srv/ogb_parameters.py`, `srv/sps_depth.py` | Discovery, input freshness, readable zones, OGB/VFH/TPS signals |
| Channel input selection | `srv/handler/shock_handler.py` | Source switches, winner selection, depth mapping, motion tracking |
| SoundPad input | `srv/soundpad.py` | Typed OSC edges, per-button actions, held fire/release, no device I/O |
| Parallel source mixing | `srv/source_mixer.py` | Independent envelopes, depth-only additions, maximum merge and hard deadlines |
| Time response | `srv/strength_response.py` | Per-channel motion estimation and T90 envelope |
| Output planning | `srv/output_control.py` | Four 25 ms samples, carrier headroom, waveform scaling, hard limits; no I/O |
| Device routing | `srv/device_router.py` | Transport selection, host generation, dispatch, pause/clear |
| Transport adapters | `srv/connector/` | App V3/V4 and BLE wire formats, acknowledgements, device feedback |
| Connection projection | `srv/device_state.py` | Normalize legacy connection snapshots once for API and router |
| Runtime projection | `srv/runtime_snapshot.py` | Device/channel snapshot for UI/API; no output writes |
| Desktop business API | `srv/desktop_backend.py` | Configuration transactions, waveform operations, service commands |
| Desktop transport | `srv/desktop_ipc.py` | Bounded newline JSON, private Windows pipe, EOF/heartbeat cleanup, stop monitor |
| Persistence | `srv/persistence.py` | Unique staging file, UTF-8, fsync, atomic replacement, failure cleanup |
| Desktop client | `desktop/NekoVRC.Desktop/BackendClient.cs` | Shared IPC client, backend process ownership, idempotent disposal |
| WinUI presentation | `desktop/NekoVRC.WinUI/ViewModels/` | Observable/Command, shared models, channel/device/main ViewModels |

The WPF and Win32 frontends remain compatibility clients. They are not removed
as part of module extraction. The existing `srv` connection registry and
`shocking_vrchat` configuration globals remain compatibility boundaries; new
calculation and IPC modules do not import the application entry point.

## Contracts retained

- Existing configuration schema, IPC method names and JSON snapshot keys remain compatible.
- Coyote/Opossum and A/B channels retain independent source selection, curves and response state.
- Feedback intensity is not measured stimulus and cannot initialize the depth input.
- Pause, disconnect, invalid input and host replacement clear output; lower user caps apply immediately.
- Atomic persistence publishes complete documents. Concurrent saves are last-writer-wins, not a merge transaction.
- Importing transport, projection or calculation modules does not start application services.
- WinUI shutdown hides the window immediately and completes device cleanup in the background.

## Optimization and failure fixes

- Avatar catalog discovery classifies all usable zones in one pass instead of rescanning each zone.
- OSC input reuses existing depth calculators instead of eagerly constructing discarded defaults on each packet.
- Output routing indexes App connections once per broadcast and reuses envelopes.
- A snapshot samples each motion tracker once, keeping frequency, stroke and gain from the same instant.
- Settings, waveform and SteamVR writes share one implementation with independent temporary filenames.
- The desktop client detects early backend exit, disposes failed startup resources, and shares one disposal task.
- IPC rejects invalid IDs, methods and data; rejected shutdown requests leave the session available.

## Validation

The WinUI `SteamVR/` module owns the OpenVR dashboard on a dedicated worker;
`MainWindow.SteamVR.cs` dispatches edits into the same desktop view models.
`AppliedSteamVR` enables the overlay only after a successful configuration save.
The launch-only native provider in `native/steamvr-launcher/` starts the frontend
when SteamVR loads it. `srv/steamvr_launcher.py` publishes a per-user UTF-16 INI
and registers the external driver offline using the official `vrpathreg` tool;
it does not initialize OpenVR. The installer invokes the backend's dedicated
`--steamvr-setup` entry point without importing the device/OSC runtime. No new
network listener or intensity algorithm is introduced.

Run `powershell -ExecutionPolicy Bypass -File tools/check-project.ps1` for Python
compilation, all backend tests, and both desktop builds. `-SkipDesktop` runs only
the backend checks. Tests require local loopback communication.

`build-winui.ps1` additionally exercises the packaged GUI using isolated profiles
and disabled game discovery, then generates the portable archive and installer.
An existing installation is preserved; installer compilation is distinct from
an install/upgrade/uninstall roundtrip.

The pre-refactor working source archive is
`.validation/pre-refactor-20261104.zip`. This archive includes the uncommitted
source changes that preceded this refactor; user avatar and video assets remain
in place. No Git publication is implied by local refactoring.

The reported stationary Plug signal around 50% remains pending live reproduction.
Parameter provenance and raw Self/Others values are available in the current
diagnostic build. Source extraction and regression tests do not resolve that
avatar-specific issue or establish physical hardware behavior.

## 2026-11-20 optimization

- `srv/app_paths.py` owns current/legacy per-user path and configuration names.
  Re-exports in `config_manager` keep the compatibility frontends working.
- `srv/steamvr_setup.py` owns installer transactions without loading the device
  runtime. Rollback restores original bytes, including BOM/newline conventions.
  Malformed owned registration/INI/YAML files are retained and reported for repair.
  A previously selected SteamVR runtime is reused when global metadata changes.
- Failed hot-apply attempts restore the previous live configuration. A failed
  restore attempts pause while still compensating the external autostart change.
  Timed-out configuration futures are cancelled instead of silently applying later.
- Opossum screen notifications coalesce into one latest-value GATT task; duplicate
  frames are skipped and pending screen I/O is cancelled before closing/zeroing.
  Device output encoding, intervals and intensity calculations are unchanged.
- OGB address metadata uses a bounded 8192-entry immutable parse cache. Live values,
  timestamps and calibration are not cached. A local repeated-address microbenchmark
  measured about 5.2x faster parsing; this is not an end-to-end application benchmark.
- The SteamVR panel uses typed visible-frame keys and suppresses uploads for changes
  to the unselected device. Disposal is idempotent and late enables are ignored.
- Shared desktop IPC reserves startup ownership, rejects concurrent opens and cancels
  connection waits on disposal. EOF is detected independently of the bounded queue's
  sentinel, avoiding a full heartbeat wait after input closes.
- WinUI packaged validation helpers live under `Validation/`, separate from the
  production main-window flow, and remain available to packaged integration checks.
- `desktop/Version.props` is the common frontend/backend/installer version source.
  WPF packaging also includes the offline SteamVR launcher payload and credits.

The source snapshot before this optimization is
`.validation/pre-project-optimization-20261120-215959.zip`. No commit or remote
publication is part of this optimization request. Validation uses isolated profiles,
passive process fixtures and simulated hardware; it does not prove real BLE/App,
VRChat avatar or SteamVR headset behavior.
