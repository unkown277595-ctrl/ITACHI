using System.Runtime.InteropServices;

namespace Itachi.Service;

/// <summary>
/// Space on the drives and safe cleanup of junk. Only temporary folders and the Recycle Bin are ever touched.
/// Files newer than the age limit are kept so that working apps do not lose data.
/// </summary>
public static class Clean
{
    [StructLayout(LayoutKind.Sequential)] struct RbInfo { public uint Size; public long Bytes; public long Items; }
    [DllImport("shell32.dll", CharSet = CharSet.Unicode)] static extern int SHQueryRecycleBin(string? root, ref RbInfo info);
    [DllImport("shell32.dll", CharSet = CharSet.Unicode)] static extern uint SHEmptyRecycleBin(nint hwnd, string? root, uint flags);
    const uint NoConfirm = 1, NoProgress = 2, NoSound = 4;

    public sealed record Drive(string Name, string Format, long Total, long Free);
    public sealed record Plan(string What, string[] Folders, List<string> Files, long Bytes, int OlderThanHours);

    public static List<Drive> Drives() => [.. DriveInfo.GetDrives().Where(d => d.IsReady && d.DriveType == DriveType.Fixed).Select(d => new Drive(d.Name, d.DriveFormat, d.TotalSize, d.AvailableFreeSpace))];

    /// <summary>Temporary folders that are safe to empty.</summary>
    public static string[] TempDirs()
    {
        var list = new List<string> { Path.GetTempPath() };
        var local = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        if (local.Length > 0) list.Add(Path.Combine(local, "Temp"));
        list.Add(Path.Combine(Environment.GetEnvironmentVariable("SystemRoot") ?? @"C:\Windows", "Temp"));
        return [.. list.Select(Path.GetFullPath).Distinct(StringComparer.OrdinalIgnoreCase)];
    }

    /// <summary>Lists what can be removed. Only old files in temporary folders, plus the Recycle Bin when asked.</summary>
    public static Plan Scan(string what = "temp", int minHours = 24, IEnumerable<string>? tempDirs = null)
    {
        what = what.ToLowerInvariant() is "recycle" ? "recycle" : what.ToLowerInvariant() is "all" or "both" ? "all" : "temp";
        var folders = (tempDirs ?? TempDirs()).Select(Path.GetFullPath).Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
        var files = new List<string>(); long bytes = 0; const int Cap = 50000;
        if (what is "temp" or "all")
            foreach (var f in folders.Where(Directory.Exists))
            {
                try
                {
                    foreach (var x in new DirectoryInfo(f).EnumerateFiles("*", new EnumerationOptions { RecurseSubdirectories = true, IgnoreInaccessible = true, AttributesToSkip = FileAttributes.ReparsePoint | FileAttributes.System }))
                    {
                        if (files.Count >= Cap) break;
                        if (x.LastWriteTimeUtc >= DateTime.UtcNow.AddHours(-minHours)) continue;
                        files.Add(x.FullName); bytes += x.Length;
                    }
                }
                catch (Exception e) when (e is IOException or UnauthorizedAccessException or System.Security.SecurityException) { }
            }
        if (what is "recycle" or "all") bytes += RecycleBytes();
        return new(what, folders, files, bytes, minHours);
    }

    /// <summary>Deletes the planned files and, when planned, empties the Recycle Bin. Locked or missing files are skipped.</summary>
    public static (int Files, long Bytes) Remove(Plan plan, CancellationToken c = default)
    {
        var n = 0; long bytes = 0;
        foreach (var f in plan.Files)
        {
            c.ThrowIfCancellationRequested();
            try
            {
                var info = new FileInfo(f); if (!info.Exists) continue; var size = info.Length;
                info.Attributes = FileAttributes.Normal; info.Delete(); n++; bytes += size;
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException or System.Security.SecurityException) { }
        }
        if (plan.What is "recycle" or "all") EmptyRecycleBin();
        return (n, bytes);
    }

    public static void EmptyRecycleBin()
    {
        try { SHEmptyRecycleBin(nint.Zero, null, NoConfirm | NoProgress | NoSound); }
        catch (Exception e) when (e is DllNotFoundException or EntryPointNotFoundException) { }
    }

    static long RecycleBytes()
    {
        try { var i = new RbInfo { Size = (uint)Marshal.SizeOf<RbInfo>() }; return SHQueryRecycleBin(null, ref i) == 0 ? i.Bytes : 0; }
        catch (Exception e) when (e is DllNotFoundException or EntryPointNotFoundException) { return 0; }
    }

    public static string Text(long bytes) => bytes >= 1_073_741_824 ? $"{bytes / 1_073_741_824.0:0.0} GB" : bytes >= 1_048_576 ? $"{bytes / 1_048_576.0:0.0} MB" : bytes >= 1024 ? $"{bytes / 1024.0:0} KB" : $"{bytes} bytes";
}
