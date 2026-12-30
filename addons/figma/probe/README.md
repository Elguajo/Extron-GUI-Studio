# Figma Bridge Probe

This development experiment checks a loopback WebSocket connection between a Figma development plugin and the shared editor core. It does not modify the Figma document.

Run the server from the repository root:

```powershell
dotnet run --project addons/figma/probe/Probe.csproj
```

Import `addons/figma/probe/manifest.json` as a development plugin in Figma and run Studio Bridge Probe. The probe sends a sample button position to the core and checks the returned position and acknowledgement. The server listens on localhost port 38479.

In Figma Desktop, use Plugins → Development → Studio Bridge Probe. Expect
`PASS` with 48 → 72 px, then 32 → 56 px after clicking **Проверить ещё раз**.
Match the eight characters after ACK to the start of the server's `PASS ack=` value.
Stop the server with Ctrl+C. The plugin remains registered for future runs.

Use `ws://localhost:38479/probe`. Figma Desktop 126.13.7 rejected the numeric
loopback address in the manifest. The server binds only to IPv4 loopback.
The probe uses synthetic coordinates and the selection count. It has no pairing
and should only be used with test data. The Studio window is outside this test.

Run `node --test addons/figma/probe/probe.test.mjs` for the isolated message
filter check. The `bin` and `obj` directories are local build outputs.
