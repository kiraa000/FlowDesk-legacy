using System.Runtime.InteropServices;

namespace FlowDesk.App.Services;

/// <summary>One installed item from Windows' shell:AppsFolder.</summary>
public sealed record AppsFolderEntry(string Id, string Name, string Identity, string? Aumid, string? TargetPath);

/// <summary>Reads shell:AppsFolder entries on an STA thread with COM cleanup.</summary>
internal static class AppsFolderReader
{
    public static IReadOnlyList<AppsFolderEntry> ReadEntries(Action<Exception>? onError = null)
    {
        object? shell = null, folder = null, entries = null;
        try
        {
            shell = Activator.CreateInstance(Type.GetTypeFromProgID("Shell.Application")!);
            folder = ((dynamic)shell!).NameSpace("shell:AppsFolder");
            if (folder is null) throw new InvalidOperationException("AppsFolder unavailable.");
            entries = ((dynamic)folder).Items();
            var result = new List<AppsFolderEntry>();
            int count = ((dynamic)entries).Count;
            for (int i = 0; i < count; i++)
            {
                object? entry = null;
                try
                {
                    entry = ((dynamic)entries).Item(i);
                    string name = ((dynamic)entry).Name;
                    string? path = ((dynamic)entry).Path as string;
                    string? aumid = Property(entry, "System.AppUserModel.ID", onError);
                    string id = !string.IsNullOrWhiteSpace(aumid) ? aumid : path ?? "";
                    if (string.IsNullOrWhiteSpace(id) || string.IsNullOrWhiteSpace(name)) continue;
                    string identity = !string.IsNullOrWhiteSpace(aumid) ? "shell:AppsFolder\\" + aumid :
                        Path.IsPathFullyQualified(id) || id.StartsWith("shell:", StringComparison.OrdinalIgnoreCase) ? id : "shell:AppsFolder\\" + id;
                    string? target = Property(entry, "System.Link.TargetParsingPath", onError);
                    if (string.IsNullOrWhiteSpace(target) && Path.IsPathFullyQualified(id)) target = id;
                    result.Add(new(
                        id,
                        name.Trim(),
                        identity,
                        string.IsNullOrWhiteSpace(aumid) ? null : aumid.Trim(),
                        string.IsNullOrWhiteSpace(target) ? null : target.Trim()));
                }
                catch (Exception ex) { onError?.Invoke(ex); }
                finally { Release(entry); }
            }
            return result;
        }
        finally { Release(entries); Release(folder); Release(shell); }
    }

    public static IReadOnlyList<AppsFolderEntry> ReadEntriesSta(Action<Exception>? onError = null)
    {
        if (Thread.CurrentThread.GetApartmentState() == ApartmentState.STA)
            return ReadEntries(onError);

        IReadOnlyList<AppsFolderEntry> entries = [];
        Exception? error = null;
        var thread = new Thread(() =>
        {
            OleInitialize(0);
            try { entries = ReadEntries(onError); }
            catch (Exception ex) { error = ex; }
            finally { OleUninitialize(); }
        })
        { IsBackground = true, Name = "FlowDesk AppsFolder reader" };
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        thread.Join();
        if (error is not null) throw error;
        return entries;
    }

    private static string? Property(object entry, string name, Action<Exception>? onError)
    {
        try { return ((dynamic)entry).ExtendedProperty(name) as string; }
        catch (Exception ex) { onError?.Invoke(ex); return null; }
    }

    private static void Release(object? value) { if (value is not null && Marshal.IsComObject(value)) Marshal.ReleaseComObject(value); }

    [DllImport("ole32.dll")] private static extern int OleInitialize(nint reserved);
    [DllImport("ole32.dll")] private static extern void OleUninitialize();
}
