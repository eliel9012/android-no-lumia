// The phone, in memory. © Eliel 2026
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using Droid;

sealed class FakeHost : IHost
{
    sealed class Job { public long At; public int Order; public Action Work; }

    public readonly Dictionary<string, byte[]> Files = new Dictionary<string, byte[]>();
    public readonly List<string> Toasts = new List<string>(), Urls = new List<string>();
    public readonly List<DialogModel> Dialogs = new List<DialogModel>();
    public readonly List<string> Touched = new List<string>();
    public Activity Shown;
    public bool Exited;
    readonly List<Job> jobs = new List<Job>();
    long now; int order;

    public void Show(Activity top) { Shown = top; }
    public void Exit() { Exited = true; }
    public void Toast(string text) { Toasts.Add(text); }
    public void Dialog(DialogModel dialog) { Dialogs.Add(dialog); }
    public Action Post(Action work, long delayMs)
    {
        var job = new Job { At = now + delayMs, Order = order++, Work = work };
        jobs.Add(job);
        return () => jobs.Remove(job);
    }
    public void OpenUrl(string url) { Urls.Add(url); }
    public byte[] ApkFile(string path) { return null; }
    public byte[] Load(string name) { byte[] d; return Files.TryGetValue(name, out d) ? d : null; }
    public void Save(string name, byte[] data) { if (data == null) Files.Remove(name); else Files[name] = data; }
    public double Width { get { return 360; } }
    public double Height { get { return 640; } }
    public string Language { get; set; }

    /// <summary>Lets the posted work of the next ms happen, in order.</summary>
    public void Wait(long ms)
    {
        long until = now + ms;
        for (int i = 0; i < 10000; i++)
        {
            var next = jobs.Where(j => j.At <= until).OrderBy(j => j.At).ThenBy(j => j.Order).FirstOrDefault();
            if (next == null) break;
            jobs.Remove(next);
            now = Math.Max(now, next.At);
            next.Work();
        }
        now = until;
    }

    // ---- reading the screen ----

    public static IEnumerable<View> All(View v)
    {
        if (v == null) yield break;
        yield return v;
        foreach (View k in v.Kids) foreach (View d in All(k)) yield return d;
    }

    public static string Tree(View v, int depth = 0)
    {
        if (v == null) return "(sem conteúdo)\n";
        var s = new StringBuilder();
        s.Append(' ', depth * 2).Append(v.Kind);
        if (v.Id != 0) s.Append(" #").Append(v.Id.ToString("x8"));
        s.Append(" [").Append(v.Width).Append('x').Append(v.Height).Append(']');
        if (v.Text != "") s.Append(" \"").Append(v.Text.Replace("\n", "\\n")).Append('"');
        if (v.Hint != "") s.Append(" hint=\"").Append(v.Hint).Append('"');
        if (v.Visibility != 0) s.Append(v.Visibility == 8 ? " gone" : " invisible");
        if (v.Image != null) s.Append(" image=").Append(v.Image.Length).Append('B');
        if (v.Draw != null) s.Append(" canvas");
        if (v.Count != null) s.Append(" rows=").Append(v.Count());
        s.Append('\n');
        foreach (View k in v.Kids) s.Append(Tree(k, depth + 1));
        if (v.Count != null) for (int i = 0; i < Math.Min(v.Count(), 8); i++) s.Append(Tree(v.Row(i), depth + 1));
        return s.ToString();
    }
}
