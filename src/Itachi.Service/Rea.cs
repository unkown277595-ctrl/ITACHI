using System.Diagnostics;
using System.Text;
using System.Text.Json;
using Itachi.Core;

namespace Itachi.Service;

/// <summary>
/// Runs REA (Reverse Engineer Anything) from this PC through its CLI. Every command only reads the target.
/// Long evidence is saved under data/rea and only the short summary is returned.
/// </summary>
public static class Rea
{
    /// <summary>Commands ITACHI may run. The first group works without extra tools; the last group needs Ghidra or IDA.</summary>
    public static readonly string[] Commands =
    [
        "inspect-artifact", "inspect-managed-artifact", "inspect-managed-members", "inspect-go-binary", "inspect-sqlite-database", "analyze-javascript-application",
        "analyze", "search", "function", "decompile", "xrefs", "instructions", "trace",
    ];
    /// <summary>Commands whose last argument is a name, address or search text.</summary>
    static readonly HashSet<string> Query = ["search", "function", "decompile", "xrefs", "instructions", "trace"];
    /// <summary>Commands that can answer with a short summary while the full result goes to an evidence file.</summary>
    static readonly HashSet<string> Summary = ["inspect-artifact", "inspect-managed-artifact", "inspect-managed-members"];

    static string? _node, _script; static bool _looked;

    public static bool Installed { get { Look(); return _node != null && _script != null; } }

    static void Look()
    {
        if (_looked) return; _looked = true;
        var exe = OperatingSystem.IsWindows() ? "node.exe" : "node";
        foreach (var d in (Environment.GetEnvironmentVariable("PATH") ?? "").Split(Path.PathSeparator, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
            try { var p = Path.Combine(d, exe); if (File.Exists(p)) { _node = p; break; } } catch (ArgumentException) { }
        var roots = new List<string>();
        var app = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
        if (app.Length > 0) roots.Add(Path.Combine(app, "npm", "node_modules"));
        if (_node != null) { var dir = Path.GetDirectoryName(_node); if (dir != null) roots.Add(Path.Combine(dir, "node_modules")); }
        foreach (var r in roots) { var s = Path.Combine(r, "rea-agents", "scripts", "rea.mjs"); if (File.Exists(s)) { _script = s; break; } }
    }

    /// <summary>Runs one REA command on a path and returns a short text result. Never runs the target file.</summary>
    public static async Task<string> Run(string command, string path, string? query, CancellationToken c = default, string? evidence = null)
    {
        command = command.Trim().ToLowerInvariant();
        if (!Commands.Contains(command)) throw new ArgumentException($"REA has no command “{command}” that ITACHI can use.");
        if (Query.Contains(command) && string.IsNullOrWhiteSpace(query)) throw new ArgumentException($"REA {command} needs a name, address or search text.");
        if (!Installed) throw new InvalidOperationException("REA is not installed on this PC. Run “npm install -g rea-agents” once, then try again.");

        var args = new List<string> { _script!, command, path };
        if (command == "inspect-managed-members" && !string.IsNullOrWhiteSpace(query)) { args.Add("--type"); args.Add(query.Trim()); }
        else if (Query.Contains(command)) args.Add(query!.Trim());
        if (Summary.Contains(command))
        {
            // A summary always keeps the complete result in an evidence file, so nothing is lost.
            var file = evidence ?? Paths.In("rea", $"{command}-{DateTime.UtcNow:yyyyMMdd-HHmmss}-{Guid.NewGuid().ToString("N")[..6]}.json");
            args.Add("--detail"); args.Add("summary"); args.Add("--evidence_output"); args.Add(file);
        }
        args.Add("--json");

        var psi = new ProcessStartInfo(_node!) { UseShellExecute = false, RedirectStandardOutput = true, RedirectStandardError = true, CreateNoWindow = true, StandardOutputEncoding = Encoding.UTF8, StandardErrorEncoding = Encoding.UTF8 };
        foreach (var a in args) psi.ArgumentList.Add(a);
        using var p = Process.Start(psi) ?? throw new InvalidOperationException("Could not start REA.");
        var stdout = p.StandardOutput.ReadToEndAsync(CancellationToken.None); var stderr = p.StandardError.ReadToEndAsync(CancellationToken.None);
        using var wait = CancellationTokenSource.CreateLinkedTokenSource(c); wait.CancelAfter(TimeSpan.FromMinutes(4));
        try { await p.WaitForExitAsync(wait.Token); }
        catch (OperationCanceledException)
        {
            try { if (!p.HasExited) p.Kill(true); } catch (InvalidOperationException) { }
            if (c.IsCancellationRequested) throw;
            throw new TimeoutException("REA took too long, so I stopped it.");
        }
        var o = (await stdout).Trim(); var e = (await stderr).Trim(); var raw = o.Length > 0 ? o : e;
        return raw.Length == 0 ? $"REA {command} returned nothing (exit code {p.ExitCode})." : Compact(raw, command);
    }

    /// <summary>Turns REA's JSON into a short plain result: an error message, or only the useful result part.</summary>
    internal static string Compact(string raw, string command)
    {
        try
        {
            using var doc = JsonDocument.Parse(raw); var r = doc.RootElement;
            if (r.ValueKind == JsonValueKind.Object && r.TryGetProperty("code", out var code) && code.ValueKind == JsonValueKind.String)
            {
                var msg = r.TryGetProperty("message", out var m) ? m.GetString() : "REA could not finish.";
                var how = r.TryGetProperty("remediation", out var rem) && rem.ValueKind == JsonValueKind.Object && rem.TryGetProperty("action", out var a) ? a.GetString() : null;
                var text = $"REA {command} could not finish ({(code.GetString() ?? "error")}): {msg}{(how != null ? " " + how : "")}";
                return text.Length <= 6000 ? text : text[..6000] + " …(shortened)";
            }
            var body = r;
            if (r.ValueKind == JsonValueKind.Object && r.TryGetProperty("normalized_result", out var nr)) body = nr;
            else if (r.ValueKind == JsonValueKind.Object && r.TryGetProperty("summary", out var s) && s.ValueKind == JsonValueKind.Object && s.TryGetProperty("normalized_result", out var nr2)) body = nr2;
            var shown = body.ValueKind is JsonValueKind.Object or JsonValueKind.Array ? JsonSerializer.Serialize(body) : raw.Trim();
            return shown.Length <= 6000 ? shown : shown[..6000] + " …(shortened)";
        }
        catch (JsonException) { return raw.Length <= 6000 ? raw.Trim() : raw[..6000] + " …(shortened)"; }
    }
}
