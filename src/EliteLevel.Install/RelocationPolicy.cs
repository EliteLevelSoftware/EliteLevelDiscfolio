namespace EliteLevel.Install;

public enum RelocationAction
{
    Copy,
    Retarget,
    Launch,
    Cleanup
}

public sealed record RelocationSnapshot(
    bool RunningFromLegacy,
    bool RunningFromNew,
    bool DestinationComplete,
    bool LegacyExists,
    string Phase,
    bool ExplicitComplete);

public sealed record ProcessRequest(string FileName, string Arguments);

/// <summary>
/// Decides how an existing Velopack folder moves to the new program directory.
/// The legacy Update.exe is never started, and its uninstall command is never issued.
/// </summary>
public static class RelocationPolicy
{
    public static IReadOnlyList<RelocationAction> Plan(RelocationSnapshot snapshot)
    {
        ArgumentNullException.ThrowIfNull(snapshot);
        var phase = snapshot.Phase ?? "";
        if (snapshot.ExplicitComplete || (snapshot.RunningFromNew && snapshot.LegacyExists && phase is "copied" or "launched"))
        {
            if (snapshot.RunningFromNew && snapshot.LegacyExists && snapshot.DestinationComplete && phase is not "copying" && phase.Length > 0)
            {
                return [RelocationAction.Cleanup];
            }

            return [];
        }

        if (!snapshot.RunningFromLegacy)
        {
            return [];
        }

        if (snapshot.DestinationComplete && phase is "copied" or "launched")
        {
            return [RelocationAction.Retarget, RelocationAction.Launch];
        }

        return [RelocationAction.Copy, RelocationAction.Retarget, RelocationAction.Launch];
    }

    public static ProcessRequest Launch(string newRoot, string mainExe, int waitForProcessId, bool noUi)
    {
        var file = Path.Combine(newRoot, "current", mainExe);
        var arguments = "--elitelevel-relocate-complete --elitelevel-wait-pid " + waitForProcessId.ToString(System.Globalization.CultureInfo.InvariantCulture);
        if (noUi)
        {
            arguments += " --elitelevel-no-ui";
        }

        var request = new ProcessRequest(file, arguments);
        RejectUninstall(request);
        return request;
    }

    public static void RejectUninstall(ProcessRequest request)
    {
        var name = Path.GetFileName(request.FileName);
        if (name.Equals("Update.exe", StringComparison.OrdinalIgnoreCase)
            || name.Equals("UpdateNix", StringComparison.OrdinalIgnoreCase)
            || request.Arguments.Contains("--uninstall", StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidOperationException("The legacy updater must not be started, and --uninstall must not be used to move an install.");
        }
    }
}
