# Installation

Install the Dev version of Studio on Windows, or run it from the source.

You need Windows x64. A panel, GUI Designer and Extron license files are not needed.

## Use the installer

<!-- steps -->

### Download it

Open the [Download page](https://elguajo.github.io/Extron-GUI-Studio/download/) and take the Dev installer. The release page has its SHA-256 checksum.

### Run it

The installer is unsigned, so Windows may warn you before it starts. It puts Studio in your own user folder and adds a shortcut to the Start menu. The .NET Desktop Runtime is included.

### Open an example

Start Studio. The first start shows four examples. Open **Home** or **Audio** to begin. Later you find them under **Examples** on the [Home page](projects.md#the-home-page). Continue with [your first project](first-project.md).

<!-- /steps -->

## Update or remove

Studio 0.5.1 and earlier require a manual update. Save your work, close Studio and run the new installer. Do this once: 0.5.2 and later update themselves.

### Built-in updates

In versions with built-in updates, Studio checks GitHub for a newer version on your channel at startup and every six hours. You can keep working offline. When there is a newer version, a download icon with a dot appears on the Home page, across from the version at the bottom left. Point at it, and it opens into **Update**.

![The Home page: at the bottom of the left side stand the version and, across from it, the open Update button](../screenshots/studio-update-home-light.png)

1. Click **Update** to download the installer. You can keep working, also in an open project.
2. Wait for the dot to come back: Studio has then downloaded and verified the update. Close any other instances of Studio and click **Update** again to restart and install it.
3. Save changes when prompted. **Cancel** keeps the editor open and stops installation. If you close Studio normally, you will need to download the update again.

The button shows how far the update is:

![The button in three states, at rest and under the mouse: an icon with a dot and a blue Update, a ring and Update over a growing line, then the icon with a dot and the blue Update again](../screenshots/studio-update-states-light.png)

| State | What a click does |
| --- | --- |
| Update found | Downloads the installer |
| Downloading | Nothing, the ring and the line show how much is done |
| Ready to install | Restarts Studio and installs the update |

The first and the last state look the same. Keep the mouse on the button for a moment: the tooltip names the new version and says what a click will do. While the button is open, only the number of your version stands beside it. With the keyboard, move to the button with **Tab** and press **Enter**.

In Studio 0.5.5 and earlier the button is in the title bar: **Update available**, then **Update and restart**.

Studio reopens saved project files that are still available. If an update fails, you can download the installer manually. Builds run directly from the source do not check for updates.

To remove Studio, use the list of installed apps in Windows.

## Run from the source

You need Git and the .NET 10 SDK x64.

```powershell
git clone https://github.com/Elguajo/Extron-GUI-Studio.git
cd Extron-GUI-Studio
dotnet run --project desktop/Windows -c Release
```

[Getting started for developers](../development/GETTING_STARTED.md) shows how to run the tests as well.

## Language and theme

Press **Ctrl+,** to open **Settings**. In **General** you choose English or Russian and the dark or light theme. The theme changes the editor only, never your project. Point at a tool to see its name and key. Turn on **Tool descriptions** there to read what it does as well. **Control ID in the Layers list** shows or hides those numbers beside the names of buttons and sliders.
