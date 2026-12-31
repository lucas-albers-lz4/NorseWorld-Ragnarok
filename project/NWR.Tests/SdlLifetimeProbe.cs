using System;
using System.Runtime.CompilerServices;
using SDL2;
using ZRLib.Engine.sdl2;

namespace NWR.Tests
{
    // Opt in separately because the headless suite does not require native SDL.
    // SDL_VIDEODRIVER=dummy SDL_AUDIODRIVER=dummy dotnet NWR.Tests.dll --sdl-lifetime
    internal static class SdlLifetimeProbe
    {
        public static int Run()
        {
            // Install the desktop game's native library resolver.
            RuntimeHelpers.RunModuleConstructor(typeof(GUI.NWMainWindow).Module.ModuleHandle);
            for (int i = 0; i < 20; i++) {
                var system = new SDL2System(null, 160, 120, false);
                using (system) {
                    if (SDL.SDL_WasInit(SDL.SDL_INIT_VIDEO) == 0) {
                        throw new InvalidOperationException("SDL video failed to initialize");
                    }
                    system.Screen.BeginPaint();
                    system.Screen.Clear(0);
                    system.Screen.EndPaint();
                }
                system.Dispose();
                if (SDL.SDL_WasInit(0) != 0) {
                    throw new InvalidOperationException("SDL subsystems still active after shutdown");
                }
            }
            Console.WriteLine("OK  20 SDL render and repeated disposal cycles");
            return 0;
        }
    }
}
