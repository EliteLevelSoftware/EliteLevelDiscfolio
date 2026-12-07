namespace EliteLevel.Install;

public sealed record ShortcutLink(string Path, string Target, string WorkingDirectory);

public sealed record ShortcutChange(string SourcePath, string DestinationPath, string Target, string WorkingDirectory);

public static class ShortcutPlan
{
    public static IReadOnlyList<ShortcutChange> Retarget(
        IReadOnlyList<ShortcutLink> links,
        string legacyRoot,
        string newRoot,
        string programsDirectory,
        string startMenuFolder)
    {
        ArgumentNullException.ThrowIfNull(links);
        var programs = InstallLayout.Normalize(programsDirectory);
        var changes = new List<ShortcutChange>();
        foreach (var link in links)
        {
            var targetUnder = InstallLayout.IsUnder(link.Target, legacyRoot) || InstallLayout.Normalize(link.Target).Equals(InstallLayout.Normalize(legacyRoot), InstallLayout.Comparison());
            var workUnder = !string.IsNullOrWhiteSpace(link.WorkingDirectory) && InstallLayout.IsUnder(link.WorkingDirectory, legacyRoot);
            if (!targetUnder && !workUnder)
            {
                continue;
            }

            var target = targetUnder ? InstallLayout.ReplaceRoot(link.Target, legacyRoot, newRoot) : link.Target;
            var work = workUnder ? InstallLayout.ReplaceRoot(link.WorkingDirectory, legacyRoot, newRoot) : link.WorkingDirectory;
            var destination = link.Path;
            var parent = Path.GetDirectoryName(InstallLayout.Normalize(link.Path));
            if (parent is not null && string.Equals(parent, programs, InstallLayout.Comparison()))
            {
                destination = Path.Combine(programs, startMenuFolder, Path.GetFileName(link.Path));
            }

            changes.Add(new ShortcutChange(link.Path, destination, target, work));
        }

        return changes;
    }
}
