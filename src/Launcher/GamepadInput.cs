using System;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Diagnostics;

[assembly: DefaultDllImportSearchPaths(DllImportSearchPath.ApplicationDirectory | DllImportSearchPath.System32)]

namespace LegaiaReborn
{
    sealed class GamepadInput : IDisposable
    {
        const uint GamepadSubsystem = 0x2000;
        const string Library = "SDL3.dll";
        const int Start = 6, Up = 11, Down = 12, Left = 13, Right = 14;
        const int DeadZone = 14000;
        readonly Stopwatch discovery = Stopwatch.StartNew();
        IntPtr pad;
        IntPtr module;
        bool ready;
        bool previousStart = true;
        bool scan = true;
        public string Status { get; private set; }
        public string MappingError { get; private set; }
        public int CommunityMappings { get; private set; }
        public bool Ready { get { return ready; } }

        public GamepadInput(string folder, bool useLocalMappings = true)
        {
            const uint UseDllFolderAndSystem32 = 0x900;
            string path = Path.Combine(folder, Library);
            if (!File.Exists(path)) { Status = "Controller support requires SDL3.dll."; return; }
            module = LoadLibraryEx(path, IntPtr.Zero, UseDllFolderAndSystem32);
            if (module == IntPtr.Zero) { Status = "SDL3 could not be loaded."; return; }
            try
            {
                // SDL has no window to track. WinForms gates gameplay on its own focus.
                SDL_SetHint("SDL_JOYSTICK_ALLOW_BACKGROUND_EVENTS", "1");
                ready = SDL_InitSubSystem(GamepadSubsystem);
                Status = ready ? "Connect a mapped controller." : "SDL3 controller initialization failed.";
                if (!ready) return;
                CommunityMappings = LoadMappings(Path.Combine(folder, "gamecontrollerdb.txt"));
                if (useLocalMappings) LoadMappings(Path.Combine(folder, "gamecontrollerdb.local.txt"));
            }
            catch (EntryPointNotFoundException)
            {
                Dispose();
                Status = "The installed SDL3 version is incompatible.";
            }
        }

        int LoadMappings(string path)
        {
            if (!File.Exists(path)) return 0;
            int count = SDL_AddGamepadMappingsFromFile(Encoding.UTF8.GetBytes(path + "\0"));
            if (count < 0) MappingError = "Could not read " + Path.GetFileName(path) + ".";
            return count;
        }

        public Direction Poll(out bool restart)
        {
            restart = false;
            if (!ready) return Direction.None;
            SDL_PumpEvents();
            SDL_FlushEvents(0, 0xffff);
            if (pad != IntPtr.Zero && !SDL_GamepadConnected(pad)) ClosePad();
            if (pad == IntPtr.Zero && (scan || discovery.ElapsedMilliseconds >= 350))
            {
                scan = false;
                discovery.Restart();
                FindPad();
            }
            if (pad == IntPtr.Zero) return Direction.None;
            bool start = SDL_GetGamepadButton(pad, Start);
            restart = start && !previousStart;
            previousStart = start;
            return ResolveDirection(SDL_GetGamepadButton(pad, Up), SDL_GetGamepadButton(pad, Down),
                SDL_GetGamepadButton(pad, Left), SDL_GetGamepadButton(pad, Right),
                SDL_GetGamepadAxis(pad, 0), SDL_GetGamepadAxis(pad, 1));
        }

        internal static Direction ResolveDirection(bool up, bool down, bool left, bool right, int x, int y)
        {
            if (up != down) return up ? Direction.Up : Direction.Down;
            if (left != right) return left ? Direction.Left : Direction.Right;
            if (Math.Max(Math.Abs(x), Math.Abs(y)) < DeadZone) return Direction.None;
            if (Math.Abs(x) >= Math.Abs(y)) return x < 0 ? Direction.Left : Direction.Right;
            return y < 0 ? Direction.Up : Direction.Down;
        }

        void FindPad()
        {
            int count;
            IntPtr ids = SDL_GetGamepads(out count);
            if (ids == IntPtr.Zero) return;
            try
            {
                for (int i = 0; i < count; i++)
                {
                    pad = SDL_OpenGamepad((uint)Marshal.ReadInt32(ids, i * sizeof(uint)));
                    if (pad == IntPtr.Zero) continue;
                    previousStart = true;
                    IntPtr name = SDL_GetGamepadName(pad);
                    Status = "Controller: " + (name == IntPtr.Zero ? "Gamepad" : Marshal.PtrToStringAnsi(name));
                    break;
                }
            }
            finally { SDL_free(ids); }
        }

        public void ClosePad()
        {
            if (pad != IntPtr.Zero) SDL_CloseGamepad(pad);
            pad = IntPtr.Zero;
            scan = true;
            if (ready) Status = "Connect a mapped controller.";
        }

        public void Dispose()
        {
            ClosePad();
            if (ready) SDL_QuitSubSystem(GamepadSubsystem);
            ready = false;
            if (module != IntPtr.Zero) FreeLibrary(module);
            module = IntPtr.Zero;
        }

        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        static extern IntPtr LoadLibraryEx(string path, IntPtr reserved, uint flags);
        [DllImport("kernel32.dll")] static extern bool FreeLibrary(IntPtr module);
        [DllImport(Library, CallingConvention = CallingConvention.Cdecl)]
        [return: MarshalAs(UnmanagedType.I1)] static extern bool SDL_SetHint(string name, string value);
        [DllImport(Library, CallingConvention = CallingConvention.Cdecl)]
        [return: MarshalAs(UnmanagedType.I1)] static extern bool SDL_InitSubSystem(uint flags);
        [DllImport(Library, CallingConvention = CallingConvention.Cdecl)] static extern void SDL_QuitSubSystem(uint flags);
        [DllImport(Library, CallingConvention = CallingConvention.Cdecl)] static extern void SDL_PumpEvents();
        [DllImport(Library, CallingConvention = CallingConvention.Cdecl)] static extern void SDL_FlushEvents(uint min, uint max);
        [DllImport(Library, CallingConvention = CallingConvention.Cdecl)] static extern int SDL_AddGamepadMappingsFromFile(byte[] path);
        [DllImport(Library, CallingConvention = CallingConvention.Cdecl)] static extern IntPtr SDL_GetGamepads(out int count);
        [DllImport(Library, CallingConvention = CallingConvention.Cdecl)] static extern IntPtr SDL_OpenGamepad(uint id);
        [DllImport(Library, CallingConvention = CallingConvention.Cdecl)] static extern void SDL_CloseGamepad(IntPtr gamepad);
        [DllImport(Library, CallingConvention = CallingConvention.Cdecl)] static extern IntPtr SDL_GetGamepadName(IntPtr gamepad);
        [DllImport(Library, CallingConvention = CallingConvention.Cdecl)]
        [return: MarshalAs(UnmanagedType.I1)] static extern bool SDL_GamepadConnected(IntPtr gamepad);
        [DllImport(Library, CallingConvention = CallingConvention.Cdecl)]
        [return: MarshalAs(UnmanagedType.I1)] static extern bool SDL_GetGamepadButton(IntPtr gamepad, int button);
        [DllImport(Library, CallingConvention = CallingConvention.Cdecl)] static extern short SDL_GetGamepadAxis(IntPtr gamepad, int axis);
        [DllImport(Library, CallingConvention = CallingConvention.Cdecl)] static extern void SDL_free(IntPtr memory);
    }
}
