using System.Diagnostics;
using EliteLevel.Install;

if (args.Length != 1 || !File.Exists(args[0]))
{
    Console.Error.WriteLine("usage: EliteLevel.MacPackage <package.pkg>");
    return 1;
}

var package = Path.GetFullPath(args[0]);
var expanded = Path.Combine(Path.GetTempPath(), "elitelevel-pkg-" + Guid.NewGuid().ToString("N"));
var flattened = package + ".choice.pkg";
Directory.CreateDirectory(expanded);
if (Run("pkgutil", "--expand " + Quote(package) + " " + Quote(expanded)) != 0)
{
    return 1;
}

var distribution = Path.Combine(expanded, "Distribution");
if (!File.Exists(distribution))
{
    Console.Error.WriteLine("The package has no Distribution file.");
    return 1;
}

File.WriteAllText(distribution, InstallAudienceChoice.Distribution(File.ReadAllText(distribution)));
if (Run("pkgutil", "--flatten " + Quote(expanded) + " " + Quote(flattened)) != 0)
{
    return 1;
}

File.Move(flattened, package, overwrite: true);
return 0;

static int Run(string file, string arguments)
{
    using var process = Process.Start(new ProcessStartInfo
    {
        FileName = file,
        Arguments = arguments,
        UseShellExecute = false
    });
    if (process is null)
    {
        return 1;
    }

    process.WaitForExit();
    return process.ExitCode;
}

static string Quote(string value) => "\"" + value + "\"";
