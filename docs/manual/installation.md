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

Run the installer of the new version. It removes the previous one first. To remove Studio, use the list of installed apps in Windows.

## Run from the source

You need Git and the .NET 10 SDK x64.

```powershell
git clone https://github.com/Elguajo/Extron-GUI-Studio.git
cd Extron-GUI-Studio
dotnet run --project desktop/Windows -c Release
```

[Getting started for developers](../development/GETTING_STARTED.md) shows how to run the tests as well.

## Language and theme

Press **Ctrl+,** to open **Settings**. In **General** you choose English or Russian and the dark or light theme. The theme changes the editor only, never your project.
