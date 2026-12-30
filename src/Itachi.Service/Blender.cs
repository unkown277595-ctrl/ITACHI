using System.Diagnostics;
using System.Globalization;
using System.Text;
using System.Text.Json;

namespace Itachi.Service;

/// <summary>
/// Runs a model script inside Blender in the background, then saves a .blend file and exports a .glb file.
/// The script is Blender Python (bpy). Nothing from the script is run outside Blender.
/// </summary>
public static class Blender
{
    sealed record Info(string[] Objects, int Vertices, double[] Size, bool Glb, string? GlbError, string? Error);
    public sealed record Result(bool Ok, string Message, string[] Objects, int Vertices, double[] Size);

    static string? _exe; static bool _looked;

    public static bool Installed { get { Look(); return _exe != null; } }
    public static string Exe => (_looked ? _exe : null) ?? "not found";

    static void Look()
    {
        if (_looked) return; _looked = true;
        var name = OperatingSystem.IsWindows() ? "blender.exe" : "blender";
        if (Environment.GetEnvironmentVariable("BLENDER_EXE") is { Length: > 0 } set && File.Exists(set)) { _exe = set; return; }
        foreach (var d in (Environment.GetEnvironmentVariable("PATH") ?? "").Split(Path.PathSeparator, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
            try { var p = Path.Combine(d, name); if (File.Exists(p)) { _exe = p; return; } } catch (ArgumentException) { }
        var roots = new List<string>
        {
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Programs", "Blender"),
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Apps", "Blender"),
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "Blender Foundation"),
        };
        foreach (var root in roots)
        {
            if (!Directory.Exists(root)) continue;
            if (File.Exists(Path.Combine(root, name))) { _exe = Path.Combine(root, name); return; }
            try
            {
                foreach (var dir in Directory.EnumerateDirectories(root).OrderByDescending(d => d, StringComparer.OrdinalIgnoreCase))
                {
                    var p = Path.Combine(dir, name); if (File.Exists(p)) { _exe = p; return; }
                }
            }
            catch (IOException) { } catch (UnauthorizedAccessException) { }
        }
    }

    /// <summary>A file name from a short title. No folders, no dots, no characters Windows refuses.</summary>
    internal static string SafeName(string? name)
    {
        var s = new StringBuilder(); var space = false;
        foreach (var ch in (name ?? "").Trim())
        {
            var bad = Path.GetInvalidFileNameChars().Contains(ch) || ch is '.' or '/' or '\\';
            if (bad || char.IsWhiteSpace(ch)) { space = s.Length > 0; continue; }
            if (char.IsLetterOrDigit(ch) || ch is '_' or '-') { if (space) s.Append(' '); space = false; s.Append(ch); }
        }
        var r = s.ToString().Trim(); return r.Length == 0 ? "model" : r.Length > 60 ? r[..60].Trim() : r;
    }

    /// <summary>Where models go: an "ITACHI Models" folder in the owner's Documents, or in the first folder ITACHI may use.</summary>
    internal static string OutputDir(Kernel k)
    {
        var roots = Files.Roots(k).ToList(); if (roots.Count == 0) throw new InvalidOperationException("I have no folder where I can save the model.");
        var docs = Path.GetFullPath(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments));
        var root = roots.FirstOrDefault(r => Path.GetFullPath(r).Equals(docs, StringComparison.OrdinalIgnoreCase)) ?? roots[0];
        var dir = Path.Combine(root, "ITACHI Models"); Directory.CreateDirectory(dir); return dir;
    }

    /// <summary>Runs the script in Blender, saves the scene and exports it. Returns what was made, or what went wrong.</summary>
    public static async Task<Result> Run(string script, string blendPath, string glbPath, CancellationToken c = default)
    {
        if (!Installed) throw new InvalidOperationException("Blender is not installed on this PC. Install Blender 4.5 LTS, then try again.");
        if (File.Exists(blendPath)) blendPath = Path.Combine(Path.GetDirectoryName(blendPath)!, Path.GetFileNameWithoutExtension(blendPath) + " " + DateTime.Now.ToString("HHmmss", CultureInfo.InvariantCulture) + Path.GetExtension(blendPath));
        if (File.Exists(glbPath)) glbPath = Path.ChangeExtension(blendPath, ".glb");
        Directory.CreateDirectory(Path.GetDirectoryName(blendPath)!);

        var temp = Path.Combine(Path.GetTempPath(), "itachi-blender-" + Guid.NewGuid().ToString("N")[..10]); Directory.CreateDirectory(temp);
        var py = Path.Combine(temp, "run.py");
        // The script builds the model. The trailer is ours: it saves and exports, and reports what is in the scene.
        var full = $$"""
            import bpy, json, os, traceback
            from mathutils import Vector
            _blend_path = os.environ["ITACHI_BLEND_OUT"]
            _glb_path = os.environ["ITACHI_GLB_OUT"]
            {{script}}
            _meshes = [o for o in bpy.data.objects if o.type == 'MESH']
            _lo = [1e18, 1e18, 1e18]
            _hi = [-1e18, -1e18, -1e18]
            for _o in _meshes:
                for _c in _o.bound_box:
                    _v = _o.matrix_world @ Vector(_c)
                    for _i in range(3):
                        _lo[_i] = min(_lo[_i], _v[_i]); _hi[_i] = max(_hi[_i], _v[_i])
            _dims = [round(_hi[_i] - _lo[_i], 3) for _i in range(3)] if _meshes else []
            _info = {"objects": [o.name for o in _meshes][:30], "vertices": sum(len(o.data.vertices) for o in _meshes), "size": _dims}
            bpy.ops.wm.save_as_mainfile(filepath=_blend_path)
            try:
                bpy.ops.export_scene.gltf(filepath=_glb_path, export_format='GLB', use_selection=False)
                _info["glb"] = True
            except Exception as _e:
                _info["glb"] = False; _info["glb_error"] = str(_e)
            print("ITACHI_JSON:" + json.dumps(_info))
            """;
        await File.WriteAllTextAsync(py, full, new UTF8Encoding(false), c);

        var psi = new ProcessStartInfo(_exe!) { UseShellExecute = false, RedirectStandardOutput = true, RedirectStandardError = true, CreateNoWindow = true, StandardOutputEncoding = Encoding.UTF8, StandardErrorEncoding = Encoding.UTF8 };
        foreach (var a in new[] { "--background", "--factory-startup", "--python-exit-code", "1", "--python", py }) psi.ArgumentList.Add(a);
        psi.Environment["ITACHI_BLEND_OUT"] = blendPath; psi.Environment["ITACHI_GLB_OUT"] = glbPath;
        try
        {
            using var p = Process.Start(psi) ?? throw new InvalidOperationException("Could not start Blender.");
            var stdout = p.StandardOutput.ReadToEndAsync(CancellationToken.None); var stderr = p.StandardError.ReadToEndAsync(CancellationToken.None);
            using var wait = CancellationTokenSource.CreateLinkedTokenSource(c); wait.CancelAfter(TimeSpan.FromMinutes(5));
            try { await p.WaitForExitAsync(wait.Token); }
            catch (OperationCanceledException)
            {
                try { if (!p.HasExited) p.Kill(true); } catch (InvalidOperationException) { }
                if (c.IsCancellationRequested) throw;
                throw new TimeoutException("Blender took too long, so I stopped it.");
            }
            var o = await stdout; var e = await stderr; var line = o.Split('\n').LastOrDefault(x => x.StartsWith("ITACHI_JSON:", StringComparison.Ordinal));
            if (p.ExitCode != 0 || line == null)
            {
                var why = string.Join(" ", e.Split('\n').Select(x => x.Trim()).Where(x => x.Length > 0 && !x.StartsWith("Blender ", StringComparison.OrdinalIgnoreCase)).TakeLast(6));
                if (why.Length == 0) why = $"Blender exited with code {p.ExitCode}.";
                if (why.Length > 700) why = why[^700..];
                return new Result(false, $"Blender could not build the model: {why}", [], 0, []);
            }
            var info = JsonSerializer.Deserialize<Info>(line["ITACHI_JSON:".Length..].Trim(), new JsonSerializerOptions { PropertyNameCaseInsensitive = true });
            if (info == null) return new Result(false, "Blender finished but did not report the model.", [], 0, []);
            var folder = Path.GetDirectoryName(blendPath)!; var names = string.Join(", ", info.Objects.Take(6)); if (info.Objects.Length > 6) names += ", …";
            var size = info.Size.Length == 3 ? string.Create(CultureInfo.InvariantCulture, $"{info.Size[0]:0.##} × {info.Size[1]:0.##} × {info.Size[2]:0.##}") : "";
            var made = info.Glb && File.Exists(glbPath) ? $"{Path.GetFileName(blendPath)} and {Path.GetFileName(glbPath)}" : Path.GetFileName(blendPath);
            var msg = $"Created {made} in {folder}. {(info.Objects.Length == 0 ? "The scene has no mesh objects." : $"{info.Objects.Length} mesh{(info.Objects.Length == 1 ? "" : "es")} ({names}), {info.Vertices} vertices{(size.Length > 0 ? $", size {size}" : "")}.")}{(info.Glb ? "" : $" The .glb export failed: {info.GlbError}")}";
            return new Result(true, msg, info.Objects, info.Vertices, info.Size);
        }
        finally { try { Directory.Delete(temp, true); } catch (IOException) { } catch (UnauthorizedAccessException) { } }
    }
}
