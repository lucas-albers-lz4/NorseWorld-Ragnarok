using System.Runtime.CompilerServices;
using System.Text;

// The existing desktop host uses internal item and targeting helpers.
[assembly: InternalsVisibleTo("NWR")]

namespace NWR
{
    internal static class LegacyEncoding
    {
        [ModuleInitializer]
        internal static void Initialize()
        {
            // StaticData and the original readers use Windows-1251 and DOS encodings.
            Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
        }
    }
}
