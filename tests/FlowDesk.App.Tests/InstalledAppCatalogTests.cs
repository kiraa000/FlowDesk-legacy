using FlowDesk.App.Services;
using FlowDesk.Core.Model;
using FlowDesk.Core.Restore;
using FlowDesk.Core.Windows;

namespace FlowDesk.App.Tests;

public sealed class InstalledAppCatalogTests
{
    [Fact]
    public void BuildChoices_reserves_aumid_for_store_apps_and_keeps_exe_for_desktop_shortcuts()
    {
        var entries = new AppsFolderEntry[]
        {
            new("MSEdge", "Microsoft Edge", "shell:AppsFolder\\MSEdge", "MSEdge", @"C:\Program Files (x86)\Microsoft\Edge\Application\msedge.exe"),
            new("{1AC14E77-02E7-4E5D-B744-2EB1AE5198B7}\\cmd.exe", "Command Prompt", "shell:AppsFolder\\{1AC14E77-02E7-4E5D-B744-2EB1AE5198B7}\\cmd.exe",
                "{1AC14E77-02E7-4E5D-B744-2EB1AE5198B7}\\cmd.exe", @"C:\WINDOWS\system32\cmd.exe"),
            new("Microsoft.WindowsCalculator_8wekyb3d8bbwe!App", "Calculator", "shell:AppsFolder\\Microsoft.WindowsCalculator_8wekyb3d8bbwe!App",
                "Microsoft.WindowsCalculator_8wekyb3d8bbwe!App", null),
            new("Microsoft.WindowsCalculator_8wekyb3d8bbwe!App", "Calculator", "shell:AppsFolder\\Microsoft.WindowsCalculator_8wekyb3d8bbwe!App",
                "Microsoft.WindowsCalculator_8wekyb3d8bbwe!App", null),
            new("VirtualOnly", "NonPackage", "shell:AppsFolder\\VirtualOnly", "VirtualOnly", null),
            new("BlankName", "   ", "shell:AppsFolder\\BlankName", "Pkg_1!App", null),
        };

        var choices = InstalledAppCatalog.BuildChoices(entries);

        Assert.Equal(["Calculator", "Command Prompt", "Microsoft Edge"], choices.Select(c => c.Name).ToArray());

        var calc = choices[0];
        Assert.True(calc.IsStoreApp);
        Assert.Equal("Microsoft.WindowsCalculator_8wekyb3d8bbwe!App", calc.Aumid);
        Assert.Null(calc.ExePath);

        var cmd = choices[1];
        Assert.False(cmd.IsStoreApp);
        Assert.Null(cmd.Aumid);
        Assert.Equal(@"C:\WINDOWS\system32\cmd.exe", cmd.ExePath);

        var edge = choices[2];
        Assert.False(edge.IsStoreApp);
        Assert.Null(edge.Aumid);
        Assert.Equal(@"C:\Program Files (x86)\Microsoft\Edge\Application\msedge.exe", edge.ExePath);
    }

    [Fact]
    public void ToWorkspaceItem_produces_item_that_matches_packaged_window_by_aumid()
    {
        var choice = new InstalledAppChoice("Calculator", null, "Microsoft.WindowsCalculator_8wekyb3d8bbwe!App");
        var item = InstalledAppCatalog.ToWorkspaceItem(choice);

        Assert.Equal(ItemKind.App, item.Kind);
        Assert.Equal("Calculator", item.Name);
        Assert.Equal("Microsoft.WindowsCalculator_8wekyb3d8bbwe!App", item.App?.Aumid);
        Assert.Equal("", item.App?.ExePath);

        var spec = MatchSpec.For(item);
        var window = new WindowInfo
        {
            Handle = 101,
            ProcessId = 4242,
            ExePath = @"C:\Program Files\WindowsApps\Microsoft.WindowsCalculator\CalculatorApp.exe",
            Aumid = "Microsoft.WindowsCalculator_8wekyb3d8bbwe!App",
            Title = "Calculator",
            ClassName = "ApplicationFrameWindow",
            NormalRect = new(100, 100, 420, 620),
            Show = WindowShow.Normal,
        };

        Assert.True(WindowMatcher.Score(window, spec) >= WindowMatcher.Threshold);
    }

    [Fact]
    public void Filter_matches_name_exe_or_aumid()
    {
        var choices = new InstalledAppChoice[]
        {
            new("Calculator", null, "Microsoft.WindowsCalculator_8wekyb3d8bbwe!App"),
            new("Notepad", null, "Microsoft.WindowsNotepad_8wekyb3d8bbwe!App"),
            new("Microsoft Edge", @"C:\Program Files (x86)\Microsoft\Edge\Application\msedge.exe", null),
        };

        Assert.Equal(3, InstalledAppCatalog.Filter(choices, " ").Count);
        Assert.Single(InstalledAppCatalog.Filter(choices, "calc"));
        Assert.Single(InstalledAppCatalog.Filter(choices, "msedge"));
        Assert.Single(InstalledAppCatalog.Filter(choices, "windowsnotepad"));
    }

    [Fact]
    public void Live_apps_folder_includes_calculator_as_store_app()
    {
        var entries = AppsFolderReader.ReadEntriesSta();
        var choices = InstalledAppCatalog.BuildChoices(entries);
        var calc = choices.FirstOrDefault(c => string.Equals(c.Name, "Calculator", StringComparison.OrdinalIgnoreCase));

        Assert.NotNull(calc);
        Assert.True(calc!.IsStoreApp);
        Assert.Contains("!", calc.Aumid);
    }
}
