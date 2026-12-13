using System;
using VaumisDevLauncher;
internal static class PackageIdentityTests
{
    private static int Main()
    {
        if(PackageIdentity.Classify(15700)!=PackageChannel.Standalone) return 1;
        if(PackageIdentity.Classify(122)!=PackageChannel.Packaged) return 2;
        if(PackageIdentity.Classify(5)!=PackageChannel.Unknown) return 3;
        if(PackageIdentity.Classify(0)!=PackageChannel.Unknown) return 4;
        if(PackageIdentity.Detect()!=PackageChannel.Standalone) return 5;
        Console.WriteLine("PASS: 5 package-identity assertions"); return 0;
    }
}
