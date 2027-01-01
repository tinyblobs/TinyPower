# TinyPower

FN+Q switches the power mode on the GIGABYTE AERO X16 1VH. C# for the .NET that comes with Windows.

- `TinyPower.cs`: everything. The comment at the top explains how it works.
- `TinyPower.manifest`: the request for administrator rights, which the firmware insists on.

## Build

Run `build.cmd`. It uses the compiler that comes with Windows.
The version is near the top of `TinyPower.cs`. Exit the running TinyPower first.

## Good to know

- "Start with Windows" is the scheduled task `TinyPower`, because the app needs administrator rights.
- 0xED is the only firmware command it may ever send. Some others are permanent.
