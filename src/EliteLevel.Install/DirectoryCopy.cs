namespace EliteLevel.Install;

public static class DirectoryCopy
{
    public static int Copy(string sourceDirectory, string destinationDirectory)
    {
        var source = InstallLayout.Normalize(sourceDirectory);
        var destination = InstallLayout.Normalize(destinationDirectory);
        if (string.Equals(source, destination, InstallLayout.Comparison())
            || InstallLayout.IsUnder(destination, source)
            || InstallLayout.IsUnder(source, destination))
        {
            throw new IOException("The destination must be outside the source.");
        }

        if (!Directory.Exists(source))
        {
            throw new DirectoryNotFoundException(source);
        }

        var copied = 0;
        CopyChildren(source, source, destination, ref copied);
        return copied;
    }

    private static void CopyChildren(string root, string source, string destination, ref int copied)
    {
        Directory.CreateDirectory(destination);
        foreach (var file in Directory.EnumerateFiles(source))
        {
            if (File.GetAttributes(file).HasFlag(FileAttributes.ReparsePoint))
            {
                continue;
            }

            var target = Path.Combine(destination, Path.GetFileName(file));
            using var input = new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
            using var output = new FileStream(target, FileMode.Create, FileAccess.Write, FileShare.None);
            input.CopyTo(output);
            copied++;
        }

        foreach (var directory in Directory.EnumerateDirectories(source))
        {
            if (File.GetAttributes(directory).HasFlag(FileAttributes.ReparsePoint))
            {
                var resolved = Path.GetFullPath(directory);
                if (!InstallLayout.IsUnder(resolved, root) && !string.Equals(InstallLayout.Normalize(resolved), root, InstallLayout.Comparison()))
                {
                    continue;
                }
            }

            CopyChildren(root, directory, Path.Combine(destination, Path.GetFileName(directory)), ref copied);
        }
    }
}
