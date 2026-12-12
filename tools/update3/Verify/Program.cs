using System;
using System.IO;
using System.Text;
using System.Reflection;
using WFAS.Update3;

internal static class Program
{
    static (string Name, Version Version) Identity(byte[] bytes)
    {
        string path = Path.Combine(Path.GetTempPath(), "wfas-update3-" + Guid.NewGuid().ToString("N") + ".dll");
        try
        {
            File.WriteAllBytes(path, bytes);
            var name = AssemblyName.GetAssemblyName(path);
            return (name.Name, name.Version);
        }
        finally
        {
            try { if (File.Exists(path)) File.Delete(path); } catch { }
        }
    }

    static int Main(string[] args)
    {
        try
        {
            bool nextStartTest = args.Length == 7 && args[5] == "--export-next-start-test";
            bool export = nextStartTest || (args.Length == 6 && args[5] == "--export-local-update");
            if (args.Length != 5 && !export) throw new ArgumentException("descriptor archive product year commit [export option]");
            var descriptor = UnifiedReleaseDescriptor.Decode(File.ReadAllBytes(args[0]));
            if (descriptor.Product != args[2] || descriptor.RevitYear != int.Parse(args[3]) || descriptor.Commit != args[4] || descriptor.Contract != 2)
                throw new InvalidDataException("Descriptor target/source mismatch");

            var layout = new PackageLayout("bootstrap/WFAS.Calculations.Bootstrap.dll", "version/WFAS.Calculations.Loader.dll", "version/WFAS.Calculations.Core.dll", "WFAS_Calculations.addin");
            var package = descriptor.Verify(File.ReadAllBytes(args[1]), layout);
            var loader = Identity(package.CopyFile(layout.LoaderPath));
            var core = Identity(package.CopyFile(layout.CorePath));
            var bootstrap = Identity(package.CopyFile(layout.BootstrapPath));
            if (!UnifiedAssemblyIdentity.Matches(descriptor, loader.Name, loader.Version, core.Name, core.Version))
                throw new InvalidDataException("Actual Loader/Core assembly identity mismatch");
            if (bootstrap.Name != "WFAS.Calculations.Bootstrap" || bootstrap.Version != new Version(3, 0, 1, 0))
                throw new InvalidDataException("Actual Bootstrap assembly identity mismatch");

            var github = new UnifiedUpdateSource("GitHub");
            var githubRoundTrip = UnifiedUpdateSource.Decode(github.Encode());
            var githubText = Encoding.UTF8.GetString(github.Encode());
            if (githubRoundTrip.Mode != "GitHub" || githubText.Contains("Alpha") || githubText.Contains("Stable"))
                throw new InvalidDataException("Update3 GitHub source settings are not channel-free");
            var folder = new UnifiedUpdateSource("Folder", Path.GetDirectoryName(Path.GetFullPath(args[0])));
            if (UnifiedUpdateSource.Decode(folder.Encode()).Folder != folder.Folder)
                throw new InvalidDataException("Update3 folder source settings did not round-trip");
            try { new UnifiedUpdateSource("Alpha"); throw new InvalidDataException("Legacy channel accepted as source mode"); }
            catch (ArgumentException) { }

            Console.WriteLine("PASS Update3 C# verifier: " + descriptor.Product + " " + descriptor.Version + " Revit " + descriptor.RevitYear);
            Console.WriteLine("PASS built-in assembly identity: Bootstrap " + bootstrap.Version + ", Loader " + loader.Version + ", Core " + core.Version);
            Console.WriteLine("PASS channel-free GitHub and Folder source settings");
            Console.WriteLine("Verified files: " + string.Join(", ", package.Paths));
            // Exercise the real packaged identity against a synthetic newer Core-only descriptor.
            var changedHash = descriptor.CoreHash == new string('a',64) ? new string('b',64) : new string('a',64);
            var candidate = new UnifiedReleaseDescriptor(descriptor.Product, descriptor.RevitYear,
                new Version(descriptor.Version.Major, descriptor.Version.Minor, descriptor.Version.Build+1),
                descriptor.Commit, changedHash, descriptor.LoaderHash, changedHash, descriptor.DependencyHash,
                descriptor.BootstrapHash, descriptor.Contract);
            if (UnifiedUpdatePolicy.Evaluate(descriptor,candidate,true,true)!=UpdateKind.Hot ||
                UnifiedUpdatePolicy.Evaluate(descriptor,candidate,true,false)!=UpdateKind.NextStart ||
                UnifiedUpdatePolicy.Evaluate(descriptor,candidate,false,true)!=UpdateKind.Reject)
                throw new InvalidDataException("Calculations hot policy regression");
            Console.WriteLine("PASS Calculations contract 2 permits compatible Core-only hot update");
            if (nextStartTest)
            {
                // A synthetic accepted state uses the real pinned non-hot identities.
                // This exercises policy with the actual candidate, not a mock candidate.
                using var json = System.Text.Json.JsonDocument.Parse(File.ReadAllText(args[6]));
                var pin = json.RootElement;
                string P(string key) => pin.GetProperty(key).GetString();
                if (descriptor.Version != new Version(0,7,3) || loader.Version != new Version(0,6,9,0) ||
                    P("product") != descriptor.Product || P("revit") != descriptor.RevitYear.ToString() ||
                    P("bootstrap_version") != "3.0.1" || P("loader_version") != "0.6.8" ||
                    P("bootstrap_sha256") != descriptor.BootstrapHash || P("non_hot_sha256") != descriptor.DependencyHash ||
                    P("contract") != descriptor.Contract.ToString() || P("loader_sha256") == descriptor.LoaderHash)
                    throw new InvalidDataException("Next-start test changed unexpected component");
                var accepted = new UnifiedReleaseDescriptor(descriptor.Product, descriptor.RevitYear,
                    new Version(0,7,2), P("source_commit"), changedHash, P("loader_sha256"),
                    changedHash, P("non_hot_sha256"), P("bootstrap_sha256"), descriptor.Contract);
                if (UnifiedUpdatePolicy.Evaluate(accepted,descriptor,true,true) != UpdateKind.NextStart)
                    throw new InvalidDataException("Changed Loader must require restart");
                var staged = new UnifiedVersionState(accepted).Stage(descriptor,true,true);
                if (staged.PendingKind != UpdateKind.NextStart || !staged.Active.Equals(accepted))
                    throw new InvalidDataException("Next-start stage changed accepted identity");
                bool denied=false;
                try { staged.BeginTrial(descriptor,true,true,false,true); }
                catch (InvalidOperationException) { denied=true; }
                if (!denied) throw new InvalidDataException("Changed Loader allowed hot trial");
                var confirmed=staged.BeginTrial(descriptor,true,true,true,false).Confirm(descriptor);
                denied=false;
                try { confirmed.Rollback(accepted,true,false,true); }
                catch (InvalidOperationException) { denied=true; }
                if (!denied) throw new InvalidDataException("Changed Loader allowed hot rollback");
                var rolled=confirmed.Rollback(accepted,true,true,false);
                var repeated=rolled.Stage(descriptor,true,true).BeginTrial(descriptor,true,true,true,false).Confirm(descriptor);
                if (!rolled.Active.Equals(accepted) || !repeated.Active.Equals(descriptor) || !repeated.Previous.Equals(accepted))
                    throw new InvalidDataException("Next-start rollback/reinstall state regression");
                Console.WriteLine("PASS actual 0.7.3 descriptor: NextStart, hot denied, restart, rollback, repeat (synthetic accepted state with pinned hashes)");
            }
            if (export) LocalUpdateExport.Create(descriptor, File.ReadAllBytes(args[1]), layout);
            return 0;
        }
        catch (Exception ex)
        {
            Console.Error.WriteLine("Update3 package rejected: " + ex.GetType().Name + ": " + ex.Message);
            return 1;
        }
    }
}
