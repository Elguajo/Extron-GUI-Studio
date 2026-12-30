# Studio Rectangle

Windows development experiment with Figma Desktop, .NET 10 SDK and the Studio editor window.
The installed release is unchanged. Close the older Probe server first. Both use port 38479.

1. From the repository root run `dotnet run --project addons/figma/rectangle`. Keep this window open. It uses isolated settings and a fresh 1280 × 800 document.
2. In Figma Desktop import this folder's manifest.json under Plugins → Development. Run Studio Rectangle on an empty Design page and click **Create test rectangle**.
3. Enter the eight digits from the terminal in **Pairing code**, then **Send rectangle**. The server accepts one pair per launch. Use only test data on a trusted machine. The local connection has no server authentication.
4. In Studio check the blue rectangle at (380, 280), size 240 × 120. Change X to 500 and W to 320 in the inspector. Press Enter after each edit.
5. Within five minutes click **Return to Figma**. Check PASS, the same ID, one layer, and the new X and W in Figma's own inspector. Close Studio to stop the listener. Restart both the host and plugin for another run.

Only one direct child of the page is supported. Use an unlocked, unrotated rectangle with opaque solid fill and whole pixels within the canvas. Only geometry goes back. No persistent mapping, automatic sync, frame transforms, effects, or style updates. If the original geometry changes, the plugin refuses to overwrite it.

Run `node --test addons/figma/rectangle/rectangle.test.mjs` for isolated plugin tests with a simulated Figma API.
