using System;
using System.Runtime.InteropServices;
using System.Text;
namespace VaumisDevLauncher
{
    internal enum PackageChannel { Standalone, Packaged, Unknown }
    internal static class PackageIdentity
    {
        [DllImport("kernel32.dll",CharSet=CharSet.Unicode)]
        private static extern int GetCurrentPackageFullName(ref uint length, StringBuilder name);
        internal static PackageChannel Classify(int result)
        {
            if(result==15700)return PackageChannel.Standalone; // APPMODEL_ERROR_NO_PACKAGE
            if(result==122)return PackageChannel.Packaged; // ERROR_INSUFFICIENT_BUFFER on size query
            return PackageChannel.Unknown;
        }
        internal static PackageChannel Detect()
        {
            try { uint length=0; return Classify(GetCurrentPackageFullName(ref length,null)); }
            catch(EntryPointNotFoundException){return PackageChannel.Unknown;}
            catch(DllNotFoundException){return PackageChannel.Unknown;}
        }
    }
}
