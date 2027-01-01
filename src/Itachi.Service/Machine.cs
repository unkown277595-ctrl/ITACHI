using System.Runtime.InteropServices;
using Itachi.Core;

namespace Itachi.Service;

/// <summary>Facts about this PC: processor, memory, graphics card, power, uptime and fixed drives. Read only.</summary>
public static class Machine
{
    [StructLayout(LayoutKind.Sequential)] struct Memory { public uint Length, Load; public ulong TotalPhys, AvailPhys, TotalPage, AvailPage, TotalVirtual, AvailVirtual, AvailExtended; }
    [DllImport("kernel32.dll", SetLastError = true)] static extern bool GlobalMemoryStatusEx(ref Memory m);
    [StructLayout(LayoutKind.Sequential)] struct Power { public byte AcLine, BatteryFlag, BatteryPercent, Saved; public uint BatteryLife, BatteryFull; }
    [DllImport("kernel32.dll")] static extern bool GetSystemPowerStatus(out Power s);
    static string Size(ulong b) => b >= 1UL << 30 ? $"{b / (double)(1UL << 30):0.0} GB" : $"{b / (double)(1UL << 20):0} MB";

    static string Cpu()
    {
        try { using var key = Microsoft.Win32.Registry.LocalMachine.OpenSubKey(@"HARDWARE\DESCRIPTION\System\CentralProcessor\0"); return key?.GetValue("ProcessorNameString") as string is { Length: > 0 } n ? n.Trim() : "unknown"; }
        catch (Exception e) when (e is System.Security.SecurityException or UnauthorizedAccessException or IOException) { return "unknown"; }
    }

    public static string Report()
    {
        var lines = new List<string> { $"Processor: {Cpu()}, {Environment.ProcessorCount} logical cores." };
        var m = new Memory { Length = (uint)Marshal.SizeOf<Memory>() };
        if (GlobalMemoryStatusEx(ref m)) lines.Add($"Memory: {Size(m.AvailPhys)} free of {Size(m.TotalPhys)} ({m.Load}% in use).");
        lines.Add($"Graphics card: {Parts.Gpu.Value?.ToString() ?? "no NVIDIA card found (the processor is used for AI)."}");
        lines.Add($"Uptime: {(int)TimeSpan.FromMilliseconds(Environment.TickCount64).TotalDays} days, {TimeSpan.FromMilliseconds(Environment.TickCount64).Hours} hours, {TimeSpan.FromMilliseconds(Environment.TickCount64).Minutes} minutes.");
        if (GetSystemPowerStatus(out var p) && (p.BatteryFlag & 128) == 0 && p.BatteryPercent <= 100) lines.Add($"Battery: {p.BatteryPercent}%{(p.AcLine == 1 ? ", plugged in" : ", on battery")}.");
        foreach (var d in Clean.Drives()) lines.Add($"Drive {d.Name}: {Clean.Text(d.Free)} free of {Clean.Text(d.Total)}.");
        return string.Join("\n", lines);
    }
}
