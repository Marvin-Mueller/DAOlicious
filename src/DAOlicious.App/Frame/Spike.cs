#if IOS
#pragma warning disable
using System.Diagnostics;
using System.Runtime.InteropServices;
using Foundation;
using UIKit;
using WebKit;

namespace DAOlicious.App.Frame;

internal static class Spike
{
    private static readonly List<string> Lines = [];
    private static readonly List<byte[]> Shots = [];
    private static readonly Stopwatch Clock = new();
    private static TaskCompletionSource<long> _shown = new();
    public static string? Last;

    [DllImport("__Internal")] private static extern int proc_listallpids(int[] buffer, int size);
    [DllImport("__Internal")] private static extern int proc_name(int pid, byte[] buffer, uint size);
    [DllImport("__Internal")] private static extern int proc_pid_rusage(int pid, int flavor, byte[] buffer);

    public static void Shown(string path) { Last = path; _ = _shown.TrySetResult(Clock.ElapsedMilliseconds); }

    private static void Say(string text) => Lines.Add(text);

    public static async Task RunAsync(AppShell shell)
    {
        try
        {
            Clock.Restart();
            Say($"first page {await _shown.Task.WaitAsync(TimeSpan.FromSeconds(12))} ms after shell, {Last}");
            await Task.Delay(1300);
            State(shell, "list"); Memory("depth 1 + spare");
            var web = Web(shell);
            web.ScrollView.SetContentOffset(new CoreGraphics.CGPoint(0, web.ScrollView.ContentOffset.Y + 90), false);
            await Task.Delay(700);
            State(shell, "scrolled"); Shot();
            await Tap(shell, "document.querySelector('a.row').click()", "warm push 1", false);
            Memory("depth 2 + spare");
            await Tap(shell, Link("/recipe/demo-2"), "warm push 2", false);
            Memory("depth 3 + spare");
            await Tap(shell, Link("/recipe/demo-3"), "cold push", true);
            Memory("depth 4 + spare");
            await Tap(shell, Link("/week"), "tab switch", false);
            await Tap(shell, Link("/"), "back to recipes", false);
            Memory("after pop to root");
            Window.OverrideUserInterfaceStyle = UIUserInterfaceStyle.Dark;
            await Task.Delay(600);
            Shot();
            await Tap(shell, "document.querySelector('a.row').click()", "push before back", false);
            _ = await shell.Navigation.PopAsync();
            await Task.Delay(1500);
            Memory("after back");
            GC.Collect(); GC.WaitForPendingFinalizers(); GC.Collect();
            await Task.Delay(800);
            Memory("after GC");
        }
        catch (Exception e) { Say("FAILED " + e); }

        foreach (var line in Lines) { foreach (var part in line.Chunk(800)) { Log("SPIKE " + new string(part)); } }
        for (var i = 0; i < Shots.Count; i++)
        {
            var n = 0;
            foreach (var part in Convert.ToBase64String(Shots[i]).Chunk(900)) { Log($"SHOT{i}:{n++:000}:{new string(part)}"); await Task.Delay(8); }
        }
        await Task.Delay(1500);
        Environment.Exit(3);
    }

    private static void Log(string text) => Console.Error.WriteLine(text);

    private static string Link(string href) => $"(()=>{{const a=document.createElement('a');a.href='{href}';document.querySelector('main').append(a);a.click();}})()";
    private static WKWebView Web(AppShell shell) => (WKWebView)((FramePage)shell.CurrentPage).WebView.Handler!.PlatformView!;

    private static async Task Tap(AppShell shell, string js, string name, bool cold)
    {
        if (cold) { shell.DropSpare(); }
        var spare = shell.Spare; var before = spare?.Handler;
        _shown = new(); Clock.Restart();
        _ = Web(shell).EvaluateJavaScriptAsync(js);
        long ms = -1;
        try { ms = await _shown.Task.WaitAsync(TimeSpan.FromSeconds(3)); } catch (TimeoutException) { }
        await Task.Delay(1100);
        var kept = spare is not null && ReferenceEquals((shell.CurrentPage as FramePage)?.WebView, spare) && ReferenceEquals(before, spare.Handler);
        Say($"{name}: {ms} ms, spare used with same handler {kept}, stack {shell.Navigation.NavigationStack.Count}, tab {shell.CurrentItem?.CurrentItem?.CurrentItem?.Route}");
        State(shell, name);
    }

    private static void State(AppShell shell, string name)
    {
        var web = Web(shell); var c = ((IPlatformViewHandler)shell.CurrentPage.Handler!).ViewController!;
        while (c.ParentViewController is { } p and not UINavigationController) { c = p; }
        var nav = c.NavigationController;
        Say($"[{name}] controller {c.GetType().Name} nav bar {nav?.NavigationBar.Frame} translucent {nav?.NavigationBar.Translucent} large {c.NavigationItem.LargeTitleDisplayMode} title '{c.NavigationItem.Title}' web {web.ConvertRectToView(web.Bounds, null)} inset {web.ScrollView.AdjustedContentInset} offset {web.ScrollView.ContentOffset} size {web.ScrollView.ContentSize} url {web.Url}");
    }

    private static UIWindow Window => UIApplication.SharedApplication.ConnectedScenes.OfType<UIWindowScene>().First().Windows[0];

    private static void Shot()
    {
        var window = Window;
        var renderer = new UIGraphicsImageRenderer(window.Bounds.Size, new UIGraphicsImageRendererFormat { Scale = 1, Opaque = true });
        var image = renderer.CreateImage(_ => window.DrawViewHierarchy(window.Bounds, true));
        Shots.Add(image.AsJPEG(0.4f)!.ToArray());
    }

    private static void Memory(string name)
    {
        try
        {
            var pids = new int[8192]; var count = proc_listallpids(pids, pids.Length * 4);
            var parts = new List<string>();
            foreach (var pid in pids.Take(count))
            {
                var buffer = new byte[256];
                var length = proc_name(pid, buffer, 256); if (length <= 0) { continue; }
                var process = System.Text.Encoding.UTF8.GetString(buffer, 0, length);
                if (!process.Contains("WebContent", StringComparison.Ordinal) && !process.Contains("DAOlicious", StringComparison.Ordinal)) { continue; }
                var usage = new byte[512];
                if (proc_pid_rusage(pid, 0, usage) == 0) { parts.Add($"{process}#{pid} {BitConverter.ToUInt64(usage, 72) / 1048576.0:0}"); }
            }
            Say($"memory MB, {name}: {string.Join(", ", parts)}");
        }
        catch (Exception e) { Say("memory: " + e.Message); }
    }
}
#endif
