using System;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Text;

namespace NWR
{
    internal static class Platform
    {
        [ModuleInitializer]
        internal static void Initialize()
        {
            // StaticData and the original readers use Windows-1251 and DOS encodings.
            Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);

            // CoreCLR does not read the Mono dllmap in ZRLib.dll.config.
            // Resolve on first use so headless runs don't require SDL.
            if (OperatingSystem.IsLinux()) {
                NativeLibrary.SetDllImportResolver(typeof(ZRLib.Core.Logger).Assembly,
                    (name, assembly, searchPath) => {
                        string soname = name switch {
                            "SDL2.dll" => "libSDL2-2.0.so.0",
                            "SDL2_image.dll" => "libSDL2_image-2.0.so.0",
                            "SDL2_mixer.dll" => "libSDL2_mixer-2.0.so.0",
                            "SDL2_ttf.dll" => "libSDL2_ttf-2.0.so.0",
                            _ => null
                        };
                        return soname == null ? IntPtr.Zero : NativeLibrary.Load(soname, assembly, searchPath);
                    });
            }
        }
    }
}
