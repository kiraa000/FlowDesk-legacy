using FlowDesk.Core.Model;

namespace FlowDesk.App.Services;

/// <summary>An installed desktop or Store/MSIX app offered by the "Installed app" picker.</summary>
public sealed record InstalledAppChoice(string Name, string? ExePath, string? Aumid)
{
    public bool IsStoreApp => !string.IsNullOrEmpty(Aumid);
}

/// <summary>Turns shell:AppsFolder entries into launchable, deduplicated workspace app choices.</summary>
public static class InstalledAppCatalog
{
    public static IReadOnlyList<InstalledAppChoice> BuildChoices(IEnumerable<AppsFolderEntry> entries)
    {
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var list = new List<InstalledAppChoice>();
        foreach (var entry in entries)
        {
            if (string.IsNullOrWhiteSpace(entry.Name)) continue;
            bool hasTarget = !string.IsNullOrWhiteSpace(entry.TargetPath) && Path.IsPathFullyQualified(entry.TargetPath);

            // Desktop shortcuts in AppsFolder often carry a shell-generated AUMID (e.g. "MSEdge" or
            // "{GUID}\cmd.exe"), while unpackaged processes expose no AUMID at runtime. Keep ExePath for
            // desktop targets and reserve Aumid for true packaged Store/MSIX apps ("Family!AppId").
            string? exePath = hasTarget ? entry.TargetPath : null;
            string? aumid = !hasTarget && !string.IsNullOrWhiteSpace(entry.Aumid) && entry.Aumid.Contains('!')
                ? entry.Aumid
                : null;
            if (exePath is null && aumid is null) continue;

            string key = AppKeys.For(exePath, aumid);
            if (string.IsNullOrEmpty(key) || !seen.Add(key)) continue;
            list.Add(new(entry.Name.Trim(), exePath, aumid));
        }

        return list
            .OrderBy(c => c.Name, StringComparer.CurrentCultureIgnoreCase)
            .ThenBy(c => c.IsStoreApp ? 1 : 0)
            .ToArray();
    }

    public static IReadOnlyList<InstalledAppChoice> Filter(IReadOnlyList<InstalledAppChoice> choices, string? query)
    {
        if (string.IsNullOrWhiteSpace(query)) return choices;
        string q = query.Trim();
        return choices.Where(c =>
            c.Name.Contains(q, StringComparison.OrdinalIgnoreCase)
            || (c.ExePath?.Contains(q, StringComparison.OrdinalIgnoreCase) ?? false)
            || (c.Aumid?.Contains(q, StringComparison.OrdinalIgnoreCase) ?? false))
            .ToArray();
    }

    public static WorkspaceItem ToWorkspaceItem(InstalledAppChoice choice) => new()
    {
        Kind = ItemKind.App,
        Name = choice.Name,
        App = new AppRef
        {
            ExePath = choice.ExePath ?? "",
            Aumid = choice.Aumid,
        },
    };
}
