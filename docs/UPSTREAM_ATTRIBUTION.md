# Upstream attribution

Extron GUI Studio is based on [PopkaStudio 3.4.1](https://github.com/PopaSpinka/PopkaStudio/tree/e2b1371194e19b9e769b7c5d6268d84c04ecf1fa) by PopaSpinka and contributors. The [MIT license](../LICENSE) and the original copyright notice are retained.

On 18.12.2026 the ESP32 firmware, boards, web editor and WASM engine were removed from this repository; they remain at [commit 6b369e8](https://github.com/Elguajo/Extron-GUI-Studio/tree/6b369e8cd4414bb119d4c65382b450206aab61eb). The credits below describe the inherited code, artwork, and dependencies. PopkaStudio's original README also documents the terms applicable to its upstream weather and radio integrations. [Original license notes](https://github.com/PopaSpinka/PopkaStudio/blob/e2b1371194e19b9e769b7c5d6268d84c04ecf1fa/README.md#license)

## Documentation site

The look of the [documentation site](../docs-site/README.md) follows [docs.orchestrator.inc](https://docs.orchestrator.inc/). Its styles are adapted from [Agent Orchestrator](https://github.com/OrchestratorInc/agent-orchestrator), Copyright 2026 Untrivial, [Apache License 2.0](../docs-site/src/styles/docs.LICENSE.txt). It uses the Geist and Geist Mono fonts by Vercel, [SIL OFL 1.1](../docs-site/src/assets/fonts/OFL.txt).

## Icons of the website and the documentation

Most interface icons of the [main website](../website/README.md) and the [documentation site](../docs-site/README.md) are from [Lucide](https://lucide.dev), Copyright Lucide Icons and Contributors, ISC License. Some of them come from Feather, Copyright Cole Bemis, MIT License. Each site publishes the [full text](../website/public/licenses/lucide.txt) as `licenses/lucide.txt`. The GitHub and Windows marks are trademarks of their owners and only name the services they link to.

## Fonts of the website

The [main website](../website/README.md) uses [Inter](https://github.com/rsms/inter), Copyright 2016 The Inter Project Authors, and [Caveat](https://github.com/googlefonts/caveat), Copyright 2014 The Caveat Project Authors. Both are under the SIL Open Font License 1.1. The site publishes the full texts as [`licenses/inter.txt`](../website/public/licenses/inter.txt) and [`licenses/caveat.txt`](../website/public/licenses/caveat.txt).

## Original PopkaStudio credits

![About](screenshots/about.png)

Made by **[PopaSpinka](https://github.com/PopaSpinka)** together with **Claude Opus 5.5** (Anthropic) — every screen,
every spring, every pixel. Thank you, Claude.

The WT32-SC01 Plus board — its Halo port, its passport and the screens laid out for its small display — is by
**[dimonmontana](https://github.com/dimonmontana)**, the first community board. The gallery that comes in from the
side started from his pull request too. Thank you!

The GUITION ESP32-4848S040 board — its Halo port and its passport — is by **[megane999](https://github.com/megane999)**,
who tried it on the board. Thank you!

The Waveshare ESP32-S3-Touch-AMOLED-1.8 (V2) board — its Halo port, its passport and the watch screens fitted to its
smaller display — is by **[khromov](https://github.com/khromov)**, who tried it on the board. Thank you! The round
ESP32-S3-Touch-AMOLED-1.43C — its place in the round watch's Halo port and its passport — is theirs as well.

The Music player's tracks from the microSD card on the AMOLED-1.75 are by **[YKatrechko](https://github.com/YKatrechko)**,
whose pull request also tried the screen, touch, sound, Recorder and Bluetooth on a 1.75 without the “C”. The
**Pomodoro** app is theirs too — its timer, its round screen and its settings. Thank you!

PopkaStudio on Windows — the installer, the launcher, COM ports and the update — is by
**[wufwufmakc](https://github.com/wufwufmakc)**. Thank you!

The code is written from scratch. The motion follows published open-source numbers, no firmware or app was
decompiled, and no code was taken from GPL projects:

| Source | License | What was used |
| --- | --- | --- |
| [androidx](https://github.com/androidx/androidx) — Compose for Wear OS | Apache 2.0 | spring stiffness and damping, durations and easing curves, how cards shrink at the edge, swipe back |
| [Horologist](https://github.com/google/horologist) | Apache 2.0 | the player: sizes, the progress ring, icon timing |
| [wear-os-samples](https://github.com/android/wear-os-samples) | Apache 2.0 | how a screen is put together from components |
| [PebbleOS](https://github.com/coredevices/PebbleOS) | Apache 2.0 | screen transitions on a microcontroller |
| [Material Components for Android](https://github.com/material-components/material-components-android) | Apache 2.0 | the 7″ board's transitions: the shared axis — its time, distance and easing |
| [Thinking Orbs](https://github.com/yogesharc/thinking-orbs) by [Yogesh](https://github.com/yogesharc) | MIT | the idea and look of the Agent's dot orb: a ball of dots tilted 20°, the far ones dimmer and smaller, a blink and a lighthouse beam among its moods (the code is our own) |

Third-party parts:

| What | Author | License |
| --- | --- | --- |
| Google Sans Flex font (downloaded by the installer; glyphs rendered into the firmware) | Google | [SIL OFL 1.1](https://openfontlicense.org) |
| Instrument Serif and JetBrains Mono fonts (the Serif and Terminal clocks; downloaded when first used, glyphs rendered into the firmware) | Instrument; JetBrains | [SIL OFL 1.1](https://openfontlicense.org) |
| Nunito font (Cyrillic letters in Radio; downloaded when first used, glyphs rendered into the firmware) | Vernon Adams, Jacques Le Bailly | [SIL OFL 1.1](https://openfontlicense.org) |
| Radio station catalog | [Radio Browser](https://www.radio-browser.info) community | free API, for free and non-free software |
| Helix MP3 decoder (Radio, and Music from a microSD card; part of the ESP32 Arduino core, not in this repository) | RealNetworks; [esp-libhelix-mp3](https://github.com/chmorgan/esp-libhelix-mp3) | RPSL 1.0 / RCSL |
| Font Awesome Free icons (downloaded by the installer; rendered into the firmware) | Fonticons, Inc. | [CC BY 4.0](https://fontawesome.com/license/free) |
| Weather data | [Open-Meteo.com](https://open-meteo.com) | [CC BY 4.0](https://creativecommons.org/licenses/by/4.0/) |
| US ZIP code lookup | [Zippopotam.us](https://zippopotam.us) | free API |
| ES8311 codec register sequence (`lib/Halo/src/halo_audio.cpp`) | based on Espressif's es8311 driver | Apache 2.0 |
| Board pins and display start-up sequence | based on Waveshare's examples ([AMOLED-1.75C](https://github.com/waveshareteam/ESP32-S3-Touch-AMOLED-1.75C), [AMOLED-1.75](https://github.com/waveshareteam/ESP32-S3-Touch-AMOLED-1.75), [AMOLED-1.43C](https://github.com/waveshareteam/ESP32-S3-Touch-AMOLED-1.43C), [LCD-4B](https://github.com/waveshareteam/ESP32-S3-Touch-LCD-4B) and its [board support package](https://github.com/waveshareteam/Waveshare-ESP32-components)) | Apache 2.0 |
| GUITION ESP32-4848S040 pins and display start-up table (`lib/Halo/src/ports/s3_guition4848`) | based on [Arduino_GFX](https://github.com/moononournation/Arduino_GFX)'s ST7701 type-9 table and its ESP32-4848S040 example | BSD |
| [ArduinoJson](https://arduinojson.org) (`lib/ArduinoJson`) | Benoît Blanchon | MIT |
| [Emscripten](https://emscripten.org) runtime (`studio/web/build`) | Emscripten authors | MIT |
| [Electron](https://www.electronjs.org) (the optional Mac app) | OpenJS Foundation | MIT |
| Music — 20-second excerpts of [Musopen](https://musopen.org) recordings | see [firmware/music](https://github.com/Elguajo/Extron-GUI-Studio/blob/6b369e8cd4414bb119d4c65382b450206aab61eb/firmware/music/README.md) | public domain, CC0 |
| The board photo | PopaSpinka | part of this repository |

PopkaStudio is an independent project, not affiliated with or endorsed by Google, Espressif, Waveshare or Wireless-Tag.
Wear OS and Android are trademarks of Google LLC; ESP32 is a trademark of Espressif Systems; Waveshare is a trademark of
Waveshare Electronics; Wireless-Tag is a trademark of its owner.
