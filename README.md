# Spider-Man Water Reminder

A Windows desktop widget that drops an upside-down Spider-Man into the top-left corner every two hours. Pull the web or the character down and let go to watch them spring back. The comic bubble says **DRINK WATER BOI** for 20 seconds before Spider-Man swings out.

## Run it

1. Download **Spider-Man-Water-Reminder.exe** from the [latest release](../../releases/latest).
2. Open it for an immediate reminder. It stays in the Windows notification area between appearances.
3. Right-click its tray icon to show or dismiss the reminder, see the next reminder time, start it with Windows, or exit. Double-click the icon for a quick preview.

Works on Windows 10 and 11 with the built-in .NET Framework. The default web length is about 10 cm at standard display scaling. It scales down on smaller displays to leave space for the character and bubble. The widget runs locally and needs no account or internet connection.

## Build from source

Run `powershell -ExecutionPolicy Bypass -File .\build.ps1` from the project folder. The build uses the Windows .NET Framework compiler and writes the self-contained widget to `dist\Spider-Man Water Reminder.exe`. The comic sprite is embedded in the executable.

Unofficial fan project. Spider-Man belongs to Marvel.
