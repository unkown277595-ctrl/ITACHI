using System.Reflection.Metadata;
using System.Reflection.PortableExecutable;
using System.Security.Cryptography;
using System.Text;

namespace Itachi.Service;

/// <summary>
/// Reads a file the way a reverse engineer starts out, without running it: what kind of file it is, its SHA-256,
/// PE headers, sections, imports, exports, .NET types and methods, and readable text. Nothing is executed or kept.
/// </summary>
public static class Reverse
{
    public sealed record Result(string Name, string Summary, string Text, (string Label, string Value)[] Facts, string[] Highlights);

    const int FullLimit = 256 * 1024 * 1024, HeadLimit = 16 * 1024 * 1024, TextLimit = 16 * 1024 * 1024;

    public static async Task<Result> Analyze(string path, CancellationToken c = default)
    {
        var f = new FileInfo(path); if (!f.Exists) throw new FileNotFoundException("No such file.", path);
        byte[] bytes; string sha; var cut = false;
        if (f.Length <= FullLimit) { bytes = await File.ReadAllBytesAsync(path, c); sha = Convert.ToHexStringLower(SHA256.HashData(bytes)); }
        else
        {
            await using (var fs = File.OpenRead(path)) sha = Convert.ToHexStringLower(await SHA256.HashDataAsync(fs, c));
            bytes = new byte[HeadLimit]; await using (var fs = File.OpenRead(path)) { var n = await fs.ReadAtLeastAsync(bytes, HeadLimit, false, c); if (n < bytes.Length) Array.Resize(ref bytes, n); }
            cut = true;
        }
        return Discover(f, bytes, sha, cut);
    }

    static Result Discover(FileInfo f, byte[] b, string sha, bool cut)
    {
        var lines = new List<string>(); var facts = new List<(string Label, string Value)>(); var notes = new List<string>();
        var type = Magic(b); var isPe = false;
        lines.Add($"File: {f.Name}"); lines.Add($"Path: {f.FullName}"); lines.Add($"Size: {f.Length:N0} bytes"); lines.Add($"Modified: {f.LastWriteTime:yyyy-MM-dd HH:mm}");
        lines.Add($"SHA-256: {sha}"); lines.Add($"Type: {type}");
        if (cut) lines.Add("Note: the file is large, so only the first 16 MB was read for headers, sections and text.");

        int sections = 0, dllCount = 0, fnCount = 0, exCount = 0; var dlls = new List<string>(); var typeCount = 0; int methodCount = 0; string? asm = null;
        if (b.Length >= 64 && b[0] == 'M' && b[1] == 'Z')
        {
            try
            {
                using var ms = new MemoryStream(b, false); using var pe = new PEReader(ms); var h = pe.PEHeaders; var opt = h.PEHeader;
                if (opt != null)
                {
                    isPe = true; var bits = opt.Magic == PEMagic.PE32Plus ? 64 : 32; var machine = h.CoffHeader.Machine.ToString();
                    var dll = (h.CoffHeader.Characteristics & Characteristics.Dll) != 0; var isNet = pe.HasMetadata;
                    type = $"{bits}-bit Windows {(dll ? "DLL" : "program")} (PE, {machine}{(isNet ? ", .NET" : ", native")})";
                    long stamp = unchecked((uint)h.CoffHeader.TimeDateStamp);
                    var built = stamp is > 0 and <= 253402300799 ? DateTimeOffset.FromUnixTimeSeconds(stamp).UtcDateTime.ToString("yyyy-MM-dd HH:mm 'UTC'") : "not set";
                    lines[lines.FindIndex(x => x.StartsWith("Type: "))] = $"Type: {type}";
                    lines.Add($"COFF: machine {machine}, {(dll ? "DLL" : "program")}, built {built}, characteristics {h.CoffHeader.Characteristics}");
                    lines.Add($"PE: subsystem {opt.Subsystem}, entry point 0x{opt.AddressOfEntryPoint:X}, image base 0x{opt.ImageBase:X}, linker {opt.MajorLinkerVersion}.{opt.MinorLinkerVersion}, DLL flags {opt.DllCharacteristics}");

                    // Sections: size, entropy and rights. Executable and writable at once is unusual and worth showing.
                    lines.Add("Sections:"); var names = new List<string>(); string? rwx = null;
                    foreach (var s in h.SectionHeaders)
                    {
                        sections++; names.Add(s.Name);
                        var e = Entropy(b, s.PointerToRawData, s.SizeOfRawData); var flags = SecFlags(s.SectionCharacteristics);
                        if ((s.SectionCharacteristics & (SectionCharacteristics.MemExecute | SectionCharacteristics.MemWrite)) == (SectionCharacteristics.MemExecute | SectionCharacteristics.MemWrite)) rwx = s.Name;
                        lines.Add($"  {s.Name}  virtual 0x{s.VirtualAddress:X} ({s.VirtualSize:N0} bytes)  raw {s.SizeOfRawData:N0} bytes  entropy {e:0.00}  {flags}");
                    }
                    facts.Add(("Sections", sections > 0 ? $"{sections}: {string.Join(" ", names)}" : "none"));
                    if (rwx != null) notes.Add($"Section {rwx} is both executable and writable. Packed or self-modifying code often has this.");

                    // Imports and exports, read from the data directories.
                    (dlls, var fns) = Imports(b, h, opt); dllCount = dlls.Count; fnCount = fns.Count;
                    var exps = Exports(b, h, opt); exCount = exps.Count;
                    if (dllCount > 0) { lines.Add($"Imports ({dllCount} DLLs, {fnCount} functions):"); foreach (var g in fns.GroupBy(x => x.Split('!', 2)[0])) lines.Add($"  {g.Key}: {string.Join(", ", g.Select(x => x.Split('!', 2)[1]).Take(40))}{(g.Count() > 40 ? ", …" : "")}"); }
                    if (fnCount == 0) lines.Add("Imports: none listed.");
                    if (exCount > 0) lines.Add($"Exports ({exCount}): {string.Join(", ", exps)}");

                    // Managed code: assembly, types and how many methods each type has.
                    if (isNet)
                    {
                        try
                        {
                            var md = pe.GetMetadataReader(); var a = md.GetAssemblyDefinition(); asm = $"{md.GetString(a.Name)} {a.Version}";
                            var types = new List<string>();
                            foreach (var th in md.TypeDefinitions)
                            {
                                var td = md.GetTypeDefinition(th); var tn = md.GetString(td.Name); if (tn == "<Module>") continue;
                                var ns = md.GetString(td.Namespace); var mc = td.GetMethods().Count; typeCount++; methodCount += mc;
                                if (types.Count < 80) types.Add($"{(ns.Length > 0 ? ns + "." : "")}{tn}{(mc > 0 ? $" ({mc})" : "")}");
                            }
                            lines.Add($".NET assembly: {asm}, {typeCount} types, {methodCount} methods");
                            if (types.Count > 0) lines.Add("Types: " + string.Join(", ", types));
                        }
                        catch (Exception e) when (e is BadImageFormatException or InvalidOperationException or ArgumentException) { lines.Add(".NET metadata: could not be read."); }
                    }
                }
            }
            catch (Exception e) when (e is BadImageFormatException or InvalidOperationException or ArgumentException) { lines.Add($"PE headers: could not be read ({e.Message})."); }
        }

        // Readable text, the first thing a reverse engineer greps for.
        var ascii = Strings(b, false); var wide = Strings(b, true);
        if (ascii.Count > 0) { lines.Add($"Text strings (ASCII, {ascii.Count} kept): " + string.Join(" | ", ascii)); }
        if (wide.Count > 0) { lines.Add($"Text strings (UTF-16, {wide.Count} kept): " + string.Join(" | ", wide)); }
        if (ascii.Count == 0 && wide.Count == 0) lines.Add("Text strings: none found.");

        facts.Insert(0, ("Type", type)); facts.Add(("Size", $"{f.Length:N0} bytes")); facts.Add(("SHA-256", sha));
        if (isPe)
        {
            facts.Add(("Imports", dllCount > 0 ? $"{dllCount} DLLs, {fnCount} functions: {string.Join(", ", dlls.Take(12))}" : "none"));
            if (exCount > 0) facts.Add(("Exports", exCount.ToString()));
            facts.Add((".NET", asm != null ? $"{asm} — {typeCount} types, {methodCount} methods" : "no (native code)"));
        }
        facts.Add(("Text", $"{ascii.Count} ASCII, {wide.Count} UTF-16 strings"));

        if (isPe)
        {
            notes.Insert(0, $"{type}. {sections} sections" + (dllCount > 0 ? $", imports {dllCount} DLLs ({string.Join(", ", dlls.Take(4))}{(dllCount > 4 ? ", …" : "")})" : ", no imports") + ".");
            if (asm != null) notes.Insert(0, $".NET assembly {asm}: {typeCount} types, {methodCount} methods.");
        }
        else notes.Add($"{type}, {f.Length:N0} bytes.");

        var summary = isPe
            ? $"{f.Name} is a {type}. It has {sections} sections and imports {dllCount} {(dllCount == 1 ? "DLL" : "DLLs")}{(asm != null ? $". It is a .NET assembly with {typeCount} types" : "")}."
            : $"{f.Name} is a {type}, {f.Length:N0} bytes. I read it without running it.";
        return new(f.Name, summary, string.Join("\n", lines), [.. facts], [.. notes]);
    }

    static string Magic(byte[] b)
    {
        static bool At(byte[] x, int at, string s) { if (x.Length < at + s.Length) return false; for (int i = 0; i < s.Length; i++) if (x[at + i] != (byte)s[i]) return false; return true; }
        if (At(b, 0, "MZ")) return "Windows program (PE)";
        if (At(b, 0, "\x7FELF")) return "Linux or Android program (ELF)";
        if (b.Length >= 4 && b[0] == 'P' && b[1] == 'K' && b[2] is 3 or 5 or 7) return "ZIP archive (also Office, JAR or APK)";
        if (At(b, 0, "%PDF-")) return "PDF document";
        if (At(b, 0, "\x89PNG")) return "PNG image";
        if (At(b, 0, "\xFF\xD8\xFF")) return "JPEG image";
        if (At(b, 0, "GIF8")) return "GIF image";
        if (At(b, 0, "7z\xBC\xAF\x27\x1C")) return "7-Zip archive";
        if (At(b, 0, "Rar!")) return "RAR archive";
        if (At(b, 0, "SQLite format 3")) return "SQLite database";
        if (At(b, 0, "OggS")) return "Ogg media";
        if (At(b, 0, "RIFF") && At(b, 8, "WAVE")) return "WAV audio";
        if (At(b, 0, "RIFF") && At(b, 8, "AVI ")) return "AVI video";
        if (At(b, 0, "fLaC")) return "FLAC audio";
        if (b.Length >= 12 && At(b, 4, "ftyp")) return "MP4 or MOV video";
        // Mostly printable text with no zero bytes: a script, source, config or document.
        var n = Math.Min(b.Length, 4096); if (n == 0) return "empty file"; int ok = 0;
        for (int i = 0; i < n; i++) if (b[i] is 9 or 10 or 13 or (>= 32 and < 127)) ok++;
        if (ok >= n * .95 && Array.IndexOf(b, (byte)0, 0, n) < 0) return "text file (source, script, config or notes)";
        return "binary data";
    }

    static string SecFlags(SectionCharacteristics s)
    {
        var l = new List<string>();
        if ((s & SectionCharacteristics.ContainsCode) != 0) l.Add("code");
        if ((s & SectionCharacteristics.MemExecute) != 0) l.Add("execute");
        if ((s & SectionCharacteristics.MemRead) != 0) l.Add("read");
        if ((s & SectionCharacteristics.MemWrite) != 0) l.Add("write");
        return string.Join("|", l);
    }

    static double Entropy(byte[] b, int start, int len)
    {
        if (len <= 0 || start < 0 || start >= b.Length) return 0;
        len = Math.Min(len, Math.Min(b.Length - start, 8 * 1024 * 1024)); var cnt = new long[256];
        for (int i = 0; i < len; i++) cnt[b[start + i]]++;
        double e = 0; foreach (var n in cnt) if (n > 0) { var p = (double)n / len; e -= p * Math.Log2(p); }
        return Math.Round(e, 2);
    }

    static bool In(byte[] b, int o, int n) => o >= 0 && o + n <= b.Length && n >= 0;
    static uint U32(byte[] b, int o) => In(b, o, 4) ? BitConverter.ToUInt32(b, o) : 0;
    static ulong U64(byte[] b, int o) => In(b, o, 8) ? BitConverter.ToUInt64(b, o) : 0;

    static int Offset(PEHeaders h, int rva)
    {
        if (rva <= 0) return -1;
        foreach (var s in h.SectionHeaders)
        {
            long end = (long)s.VirtualAddress + Math.Max(s.VirtualSize, s.SizeOfRawData);
            if (rva >= s.VirtualAddress && rva < end) { long off = s.PointerToRawData + (long)(rva - s.VirtualAddress); return off >= s.PointerToRawData && off < (long)s.PointerToRawData + s.SizeOfRawData ? (int)off : -1; }
        }
        return h.PEHeader != null && rva < h.PEHeader.SizeOfHeaders ? rva : -1;
    }

    static string Str(byte[] b, int off)
    {
        if (off < 0 || off >= b.Length) return ""; int e = off; while (e < b.Length && b[e] != 0 && e - off < 200) e++;
        var s = Encoding.ASCII.GetString(b, off, e - off); var sb = new StringBuilder(s.Length);
        foreach (var ch in s) if (ch is >= ' ' and < (char)127) sb.Append(ch); return sb.ToString();
    }

    static (List<string> Dlls, List<string> Functions) Imports(byte[] b, PEHeaders h, PEHeader opt)
    {
        var dlls = new List<string>(); var fns = new List<string>();
        var dir = opt.ImportTableDirectory; if (dir.RelativeVirtualAddress == 0) return (dlls, fns);
        int at = Offset(h, dir.RelativeVirtualAddress); if (at < 0) return (dlls, fns);
        var pe64 = opt.Magic == PEMagic.PE32Plus; var step = pe64 ? 8 : 4;
        for (int i = 0; i < 512; i++)
        {
            int d = at + i * 20; if (!In(b, d, 20)) break;
            uint oft = U32(b, d), name = U32(b, d + 12), ft = U32(b, d + 16); if (oft == 0 && name == 0 && ft == 0) break;
            var dll = Str(b, Offset(h, (int)name)); if (dll.Length > 0) dlls.Add(dll);
            int t = Offset(h, (int)(oft != 0 ? oft : ft)); if (t < 0) continue;
            for (int j = 0; j < 600; j++)
            {
                ulong v = pe64 ? U64(b, t + j * step) : U32(b, t + j * step); if (v == 0) break;
                var ord = pe64 ? (v & 0x8000000000000000UL) != 0 : (v & 0x80000000UL) != 0;
                var fn = ord ? $"#{v & 0xFFFF}" : Str(b, Offset(h, (int)(v & 0x7FFFFFFF) + 2));
                if (fn.Length > 0 && fns.Count < 300) fns.Add($"{dll}!{fn}");
            }
        }
        return (dlls, fns);
    }

    static List<string> Exports(byte[] b, PEHeaders h, PEHeader opt)
    {
        var list = new List<string>();
        var dir = opt.ExportTableDirectory; if (dir.RelativeVirtualAddress == 0) return list;
        int eo = Offset(h, dir.RelativeVirtualAddress); if (!In(b, eo, 40)) return list;
        var count = U32(b, eo + 24); var names = Offset(h, (int)U32(b, eo + 32));
        for (int i = 0; i < Math.Min(count, 200) && In(b, names + i * 4, 4); i++)
        {
            var n = Str(b, Offset(h, (int)U32(b, names + i * 4))); if (n.Length > 0 && list.Count < 200) list.Add(n);
        }
        return list;
    }

    /// <summary>Printable ASCII or UTF-16 text runs, longest first, without duplicates. Bounded so a huge file stays quick.</summary>
    static List<string> Strings(byte[] b, bool wide)
    {
        var seen = new HashSet<string>(StringComparer.Ordinal); var list = new List<string>(); var limit = Math.Min(b.Length, TextLimit); int max = wide ? 50 : 80;
        for (int i = 0; i < limit && list.Count < max * 3;)
        {
            int start = i, len = 0;
            if (wide)
            {
                while (i + 1 < limit && b[i] is >= 32 and < 127 && b[i + 1] == 0) { i += 2; len++; }
                if (len < 5) { i = start + 2; continue; }
            }
            else
            {
                while (i < limit && b[i] is >= 32 and < 127) { i++; len++; }
                if (len < 6) { i = Math.Max(i, start + 1); continue; }
            }
            var s = (wide ? Encoding.Unicode.GetString(b, start, len * 2) : Encoding.ASCII.GetString(b, start, len)).Trim();
            if (s.Length > 5 && s.Length <= 160 && s.Any(char.IsLetter) && seen.Add(s)) list.Add(s.Length > 100 ? s[..100] + "…" : s);
            if (len == 0) i++;
        }
        return [.. list.Take(max)];
    }
}
