# World port discovery (protocol 1)

Neko-VRC and `ShockingManager.cs` share these IPv4 loopback candidates, in order:
`8800`, `18800`, `18801`, `18802`. The configured web port is still tried first.
If it is occupied/reserved, the server binds the next candidate directly, without
a probe/bind race. Saved settings are unchanged. After all candidates fail,
the desktop UI can still run on an OS-selected port, but the world cannot discover
that port. `runtime.web_server.world_discoverable` reports this condition.
For automatic world discovery use listen host `127.0.0.1` (or `0.0.0.0`) and a
configured port from the candidate list. A custom port outside the list remains
supported by the desktop app, but is not discoverable by this prefab.

`GET /api/v1/world/handshake` is loopback-only, read-only and uncached. It returns
`service_id: "Neko-VRC"`, `protocol_version: 1`, a per-start `session_id`,
`world_trigger: true`, `healthy: "ok"`, and the legacy `devices` snapshot.
Unavailable services respond with 503; non-loopback callers use the existing
401 access rejection. The marker identifies the protocol; it is not authentication.
No handshake or heartbeat submits a device operation.

`GET /api/v1/world/shock/<A|B|all>/<seconds>` uses the existing local VRChat map
access policy, validates arguments and dispatches to the same map-event handler
as the legacy API. That handler retains the existing per-device map switches,
output pause and local limits. Acknowledgements include the same identity/session
and status fields. The existing `/api/v1/status` and `/api/v1/shock/...` remain
compatible with older worlds.

The Udon prefab contains all URLs before upload; it never constructs a local URL
at runtime. Each client discovers its own port, checks the complete handshake,
and heartbeats after 15 idle seconds. Requests time out after 20 seconds. Failed
scans try again after 10 seconds. Requests are serialized and spaced by at least
5.25 seconds because VRChat's string downloader has a shared five-second limit.
Other world downloaders can add latency. Enable Allow Untrusted URLs in VRChat.

Disconnected, busy or rate-limited gameplay triggers are dropped, never queued or
replayed after reconnect. A failed trigger is not retried. Timeouts destroy
the per-request receiver. Each new receiver has a new ticket, so even a late
callback using the same URL cannot complete a newer request. Retries do not wait
for an old callback to arrive. Acknowledgements from a different service session
are rejected. Use `ConnectedPort` (zero means disconnected) for optional local UI.

Import both `ShockingManager.cs` and `NekoVrcDownloadReceiver.cs` if copying the
reference sources to another world. The supplied world prefab already includes
an inactive local receiver template; copying the manager source alone is not
sufficient to create that template.

The Unity prefab retains its GUID, legacy URL fields, state-change callbacks,
`JustShock`, `JustShock1`, and `LocalShocking`. Status persistence waits for
`OnPlayerRestored`. `ShockingTime` counts acknowledged requested duration, not
verified physical output. The Coyote indicator reads only Coyote device entries;
the shared map API may also operate enabled Opossum channels.

Optional UdonChips integration references its backing `UdonBehaviour`; `money`
may be a double or float. The optional notification receiver responds to
`OnShockAllNotification` and reads `LatestShockAllMessage` from the manager.
Neither third-party package is required to compile this world. Existing TMP
announcement/ranking fields remain optional. No new gameplay/mahjong triggers
are added by discovery itself.

Validation must distinguish backend HTTP tests, standalone state-machine tests,
Unity C#/Udon compilation, and actual VRChat/hardware testing. The first three
do not establish physical device output or VRChat-client URL behavior.
