using System.IO.Compression;
using System.Text.RegularExpressions;
using Itachi.Core;
using Itachi.Core.Mind;

namespace Itachi.Service;

/// <summary>Agency Agents: a free library of expert worker profiles (MIT licence, github.com/msitarzewski/agency-agents). The Rinnegan loads one and works as that expert. The files are fetched once and kept in data/agency.</summary>
public static class Agency
{
    public const string Repo = "https://codeload.github.com/msitarzewski/agency-agents/zip/refs/heads/main";
    static readonly SemaphoreSlim Gate = new(1, 1); static readonly Lock Sync = new(); static List<Expert>? _known;
    static string Dir => Path.Combine(Paths.Data, "agency");
    static string Root => Path.Combine(Dir, "agents");

    /// <summary>The name, division and short note of one expert profile.</summary>
    public sealed record Expert(string Name, string Division, string Path, string About);

    static bool Ready => Directory.Exists(Root) && Directory.EnumerateFiles(Root, "*.md", SearchOption.AllDirectories).Any();

    /// <summary>Starts fetching the library in the background, so it is ready the moment the Rinnegan is on.</summary>
    public static void Warm()
    {
        if (Ready) return;
        _ = Task.Run(async () => { try { await Have(CancellationToken.None); } catch (Exception e) when (e is HttpRequestException or IOException or InvalidDataException or TaskCanceledException) { Log.Info("agency warm: " + e.Message); } });
    }

    /// <summary>Downloads and unpacks the library on first use. Safe to call from several requests at once.</summary>
    static async Task<string> Have(CancellationToken c)
    {
        if (Ready) return Root;
        await Gate.WaitAsync(c);
        try
        {
            if (Ready) return Root;
            Directory.CreateDirectory(Dir);
            var zip = await Web.Bytes(Repo, 40_000_000, c); var tmp = Path.Combine(Dir, "unpack-" + Guid.NewGuid().ToString("n")); Directory.CreateDirectory(tmp);
            try
            {
                using var z = new ZipArchive(new MemoryStream(zip), ZipArchiveMode.Read);
                foreach (var e in z.Entries)
                {
                    if (e.FullName.EndsWith('/') || e.Length > 1_000_000) continue;
                    var parts = e.FullName.Split('/', StringSplitOptions.RemoveEmptyEntries); if (parts.Length < 2) continue;
                    var rel = Path.Combine(parts[1..]); var to = Path.GetFullPath(Path.Combine(tmp, rel));
                    if (!to.StartsWith(tmp + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase)) continue;
                    Directory.CreateDirectory(Path.GetDirectoryName(to)!); e.ExtractToFile(to, true);
                }
                Directory.CreateDirectory(Dir); if (Directory.Exists(Root)) Directory.Delete(Root, true); Directory.Move(tmp, Root);
            }
            catch { try { Directory.Delete(tmp, true); } catch (IOException) { } throw; }
            lock (Sync) _known = null;
            return Root;
        }
        finally { Gate.Release(); }
    }

    static string Field(string text, string key) => Regex.Match(text, $@"(?m)^{key}:\s*(.+?)\s*$").Groups[1].Value.Trim().Trim('"', '\'');

    static List<Expert> Experts()
    {
        lock (Sync)
        {
            if (_known != null) return _known;
            var list = new List<Expert>();
            foreach (var f in Directory.EnumerateFiles(Root, "*.md", SearchOption.AllDirectories))
            {
                var n = Path.GetFileNameWithoutExtension(f); if (n.Equals("README", StringComparison.OrdinalIgnoreCase) || n.Equals("LICENSE", StringComparison.OrdinalIgnoreCase) || n.Equals("CONTRIBUTING", StringComparison.OrdinalIgnoreCase)) continue;
                var folder = Path.GetDirectoryName(f) ?? ""; if (folder.Contains("playbook", StringComparison.OrdinalIgnoreCase) || folder.Contains("example", StringComparison.OrdinalIgnoreCase) || folder.Contains("script", StringComparison.OrdinalIgnoreCase) || folder.EndsWith("runbook", StringComparison.OrdinalIgnoreCase) || n.StartsWith("phase-", StringComparison.OrdinalIgnoreCase)) continue;
                var head = ""; try { using var r = new StreamReader(f); var b = new char[900]; var k = r.ReadBlock(b, 0, b.Length); head = new string(b, 0, k); } catch (IOException) { continue; }
                var name = Field(head, "name") is { Length: > 0 } nm ? nm : Title(n); var about = Field(head, "description"); if (about.Length > 180) about = about[..178] + "…";
                list.Add(new Expert(name, Path.GetFileName(Path.GetDirectoryName(f)) ?? "", f, about));
            }
            _known = [.. list.OrderBy(x => x.Division).ThenBy(x => x.Name)];
            return _known;
        }
    }

    static string Title(string slug) => string.Join(' ', slug.Split(['-', '_'], StringSplitOptions.RemoveEmptyEntries).Select(w => w.Length == 0 ? w : char.ToUpperInvariant(w[0]) + w[1..]));
    static string Slug(string s) => Regex.Replace(s.ToLowerInvariant(), @"[^a-z0-9]+", "-").Trim('-');

    /// <summary>Lists the experts that fit the words and the division.</summary>
    public static async Task<string> List(string? query, string? division, CancellationToken c)
    {
        await Have(c); var all = Experts();
        IEnumerable<Expert> hits = all;
        if (division is { Length: > 0 } d) hits = hits.Where(x => x.Division.Contains(d.Trim(), StringComparison.OrdinalIgnoreCase) || x.Division.Replace('-', ' ').Contains(d.Trim(), StringComparison.OrdinalIgnoreCase));
        var words = (query ?? "").Split(' ', StringSplitOptions.RemoveEmptyEntries);
        if (words.Length > 0) hits = hits.Select(x => (X: x, S: Onscreen.Fits(query!, x.Name + " " + x.Division + " " + x.About))).Where(p => p.S >= .35 || words.All(w => (p.X.Name + " " + p.X.About + " " + p.X.Division).Contains(w, StringComparison.OrdinalIgnoreCase))).OrderByDescending(p => p.S).Select(p => p.X);
        var list = hits.ToList(); if (list.Count == 0) return $"No Agency expert matches “{query}”" + (division is { Length: > 0 } ? $" in {division}." : ".");
        return $"Agency Agents has {all.Count} experts. {list.Count} fit. Use action read with a name to load one.\n" + string.Join("\n", list.Take(60).Select(x => $"- {x.Name} ({x.Division}): {x.About}"));
    }

    /// <summary>Loads the best expert for a task in one step, so the Rinnegan's skill starts without the owner asking.</summary>
    public static async Task<string> For(string task, string? division, CancellationToken c)
    {
        await Have(c); var all = Experts(); IEnumerable<Expert> pool = all;
        if (division is { Length: > 0 } d) pool = pool.Where(x => x.Division.Contains(d.Trim(), StringComparison.OrdinalIgnoreCase) || x.Division.Replace('-', ' ').Contains(d.Trim(), StringComparison.OrdinalIgnoreCase));
        var words = task.ToLowerInvariant().Split([' ', ',', '.', ';', ':', '!', '?'], StringSplitOptions.RemoveEmptyEntries).Where(w => w.Length > 3 && w is not ("with" or "that" or "this" or "from" or "have" or "make" or "need" or "help" or "what" or "about" or "into" or "some" or "your" or "them" or "then" or "than" or "also" or "just" or "like" or "want" or "give" or "please" or "build" or "create" or "design" or "write" or "check" or "using" or "based" or "should" or "would" or "could" or "tell" or "show" or "work" or "plan")).Distinct().ToArray();
        double Score(Expert x) { var hay = (x.Name + " " + x.Division + " " + x.About).ToLowerInvariant(); return words.Count(w => hay.Contains(w)) + 3.0 * Onscreen.Fits(task, x.Name + " " + x.Division + " " + x.About); }
        var best = pool.Select(x => (X: x, S: Score(x))).OrderByDescending(p => p.S).FirstOrDefault();
        if (best.X == null || best.S < .5) return "No Agency expert fits this task closely." + await List(task, division, c);
        return await Read(best.X.Name, CancellationToken.None);
    }

    /// <summary>Loads a small team of up to three experts for a large task, best fit first.</summary>
    public static async Task<string> Team(string task, string? division, CancellationToken c)
    {
        await Have(c); var all = Experts(); IEnumerable<Expert> pool = all;
        if (division is { Length: > 0 } d) pool = pool.Where(x => x.Division.Contains(d.Trim(), StringComparison.OrdinalIgnoreCase) || x.Division.Replace('-', ' ').Contains(d.Trim(), StringComparison.OrdinalIgnoreCase));
        var words = task.ToLowerInvariant().Split([' ', ',', '.', ';', ':', '!', '?'], StringSplitOptions.RemoveEmptyEntries).Where(w => w.Length > 3 && w is not ("with" or "that" or "this" or "from" or "have" or "make" or "need" or "help" or "what" or "about" or "into" or "some" or "your" or "them" or "then" or "than" or "also" or "just" or "like" or "want" or "give" or "please" or "build" or "create" or "design" or "write" or "check" or "using" or "based" or "should" or "would" or "could" or "tell" or "show" or "work" or "plan")).Distinct().ToArray();
        double Score(Expert x) { var hay = (x.Name + " " + x.Division + " " + x.About).ToLowerInvariant(); return words.Count(w => hay.Contains(w)) + 3.0 * Onscreen.Fits(task, x.Name + " " + x.Division + " " + x.About); }
        var top = pool.Select(x => (X: x, S: Score(x))).OrderByDescending(p => p.S).Where(p => p.S >= 1.5).Take(3).Select(p => p.X).ToList();
        if (top.Count == 0) return await For(task, division, c);
        var parts = new List<string>();
        foreach (var x in top) { var text = await Read(x.Name, c); if (text.Length > 6500) text = text[..6500] + "\n… (shortened)"; parts.Add($"[Expert {parts.Count + 1} of {top.Count}: {x.Name} ({x.Division})]\n{text}"); }
        return $"[Rinnegan team from Agency Agents: {top.Count} experts work this request together.]\n" + string.Join("\n\n", parts);
    }

    /// <summary>Loads one expert's playbook, matched by name or by words the model used.</summary>
    public static async Task<string> Read(string agent, CancellationToken c)
    {
        await Have(c); var all = Experts(); var want = agent.Trim(); var slug = Slug(want);
        var hit = all.FirstOrDefault(x => x.Name.Equals(want, StringComparison.OrdinalIgnoreCase))
            ?? all.FirstOrDefault(x => x.Name.Replace("-", " ").Replace("_", " ").Equals(slug.Replace('-', ' '), StringComparison.OrdinalIgnoreCase))
            ?? all.Where(x => slug.Length > 2 && x.Path.Contains(slug, StringComparison.OrdinalIgnoreCase)).OrderByDescending(x => slug.Length).FirstOrDefault()
            ?? all.Select(x => (X: x, S: Onscreen.Fits(want, x.Name + " " + x.Division))).Where(p => p.S >= .65).OrderByDescending(p => p.S).Select(p => p.X).FirstOrDefault();
        if (hit == null) return $"No Agency expert matches “{want}”. Call agency_agent with action list and a few words to find the right one.";
        var text = await File.ReadAllTextAsync(hit.Path, c);
        // Drop the front matter block; the playbook is the body.
        if (text.StartsWith("---")) { var end = text.IndexOf("\n---", 3, StringComparison.Ordinal); if (end > 0) text = text[(end + 4)..].TrimStart(); }
        if (text.Length > 12000) text = text[..12000] + "\n… (profile shortened)";
        return $"[Agency Agents expert: {hit.Name} ({hit.Division}). Work as this expert for this request.]\n{text}";
    }
}
