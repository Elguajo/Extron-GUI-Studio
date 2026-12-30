# Figma Bridge Probe

This development experiment checks a loopback WebSocket connection between a Figma development plugin and the shared editor core. It does not modify the Figma document.

Run the server from the repository root:

```powershell
dotnet run --project addons/figma/probe/Probe.csproj
```

Import `addons/figma/probe/manifest.json` as a development plugin in Figma and run Studio Bridge Probe. The probe sends a sample button position to the core and checks the returned position and acknowledgement. The server listens on localhost port 38479.

The `bin` and `obj` directories are local build outputs.
