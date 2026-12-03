using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Security.Cryptography;
using WFAS.HotUpdate;

namespace WFAS.Calculations
{
    // Diagnostic candidate only; no public core activation or installer invocation.
    internal static class PublicCalculationsPackageAdapter
    {
        // Full-install receiver candidate only; never hot-execute Calculations.
        internal static ReceivedPublicPackage ReceiveFullCandidate(string zip,string year,string tag,string commit,
            ReleaseChannel channel,Version installedVersion)
        {
            var package=PublicSignedReceiver.Receive(zip,PublicProduct.Calculations,year,channel,tag,commit,installedVersion);
            string root=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "WFAS_Calculations","PublicInspection",year);
            using(var input=package.OpenRead())
                PublicPairPackageInspector.ValidateArchive(input,PublicProduct.Calculations,year,package.Version,root);
            return package;
        }

        internal static PublicUpdateRoute InspectSignedPackage(string zipPath, PublicRelease release,
            string year, ReleaseChannel selectedChannel, string approvedCommit, RSAParameters trustedPublicKey,
            ReleaseChannel installedChannel, bool revitOpen)
        {
            return PrepareSignedPackage(zipPath,release,year,selectedChannel,approvedCommit,trustedPublicKey,installedChannel,revitOpen).Route;
        }

        internal static PreparedPublicUpdate PrepareSignedPackage(string zipPath, PublicRelease release,
            string year, ReleaseChannel selectedChannel, string approvedCommit, RSAParameters trustedPublicKey,
            ReleaseChannel installedChannel, bool revitOpen)
        {
            var metadata=typeof(PublicCalculationsPackageAdapter).Assembly.GetCustomAttributes<AssemblyMetadataAttribute>()
                .Where(x=>x.Key=="RevitVersion").ToArray();
            if (metadata.Length!=1 || metadata[0].Value!=year) throw new InvalidDataException("Неверный год загрузчика.");
            var snapshot=VerifiedUpdateHandoff.ReverifyForHandoff(zipPath,release,PublicProduct.Calculations,
                year,selectedChannel,approvedCommit,trustedPublicKey);
            string root=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "WFAS_Calculations","PublicInspection",year);
            PublicPairPackageInspector.Validate(snapshot,PublicProduct.Calculations,year,root);
            var current=AssemblyName.GetAssemblyName(Dispatch.Active??Dispatch.Initial).Version;
            return VerifiedUpdateHandoff.PrepareDiagnostic(snapshot,PublicProduct.Calculations,year,
                installedChannel,current,true,revitOpen);
        }
    }
}
