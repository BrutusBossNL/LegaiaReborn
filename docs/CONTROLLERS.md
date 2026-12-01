# Controllers on Windows

Build the launcher with controller support:

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File tools/build.ps1 -Test -WithControllers
```

In **Play runtime trial**, use the D-pad or left stick to move and the mapped
Start button to restart. Keyboard input remains available. The trial uses the
first mapped gamepad it can open and will reconnect when a gamepad returns.
Its status line shows the active device or the reason input is unavailable.

SDL combines built-in mappings with
[SDL_GameControllerDB](https://github.com/mdqinc/SDL_GameControllerDB), covering
many Xbox, PlayStation, Nintendo, and third-party controllers. Windows must be
able to see the controller over USB, Bluetooth, or its wireless receiver.
Device revisions and adapters can report different GUIDs, and unmapped devices
need an SDL mapping. Physical compatibility varies by hardware and driver.

For a custom layout, enter your controller in an SDL-compatible mapping tool
and save its mapping line in **gamecontrollerdb.local.txt** next to
`LegaiaReborn.exe`. Use the device GUID and `platform:Windows,`. Restart the
launcher to load the custom file. It takes precedence over the community
database for matching GUIDs. For example, to assign a different physical button
to restart, change the logical `start:` binding in the mapping. See the
[community mapping format and instructions](https://github.com/mdqinc/SDL_GameControllerDB#mapping-guide).

If a controller is unrecognized, check that it appears in Windows and obtain a
mapping for its GUID in the connection mode you use. Keyboard mode also works
with accessibility devices that emit WASD or arrow keys.
