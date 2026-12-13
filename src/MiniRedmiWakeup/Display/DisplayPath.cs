using System.Runtime.InteropServices;

namespace MiniRedmiWakeup.Display;

internal enum Connector : uint { HDMI = 5, DisplayPort = 10 }

// LUID is two DWORDs with 4-byte alignment, including inside DISPLAYCONFIG_PATH_INFO.
[StructLayout(LayoutKind.Sequential)]
internal readonly record struct Endpoint(uint AdapterLow, int AdapterHigh, uint Id);

internal sealed record DisplayPath(Endpoint Source, Endpoint Target, string Model,
  Connector Output, bool Active, bool Available, Point? Position, string? Signal)
{
  public bool Redmi => Model == "XMI3009" && Output == Connector.DisplayPort;
  public bool Sculptor => Model == "YCT18C0" && Output == Connector.HDMI;
  public bool Primary => Position == Point.Empty;

  public override string ToString() =>
    $"{Model} {Output} #{Target.Id} {(Active ? Primary ? "主屏" : "副屏" : "未激活")} {Signal}".TrimEnd();
}

internal static class Layout
{
  public static bool IsExtended(DisplayPath[] active) =>
    active.Length == 2 && active[0].Source != active[1].Source &&
    active.All(p => p.Active && p.Available && p.Position.HasValue) &&
    active.Any(p => p.Redmi && p.Primary) && active.Any(p => p.Sculptor && !p.Primary);

  public static bool IsSculptorOnly(DisplayPath[] active) =>
    active is [{ Sculptor: true, Active: true, Available: true, Primary: true }];

  public static Endpoint? MissingRedmi(DisplayPath[] all, Endpoint sculptor)
  {
    // All possible source/target pairings may repeat the same physical monitor.
    // Reject a changed layout between queries or any additional available target.
    var active = all.Where(p => p.Active).ToArray();
    if (!IsSculptorOnly(active) || active[0].Target != sculptor) return null;
    var others = all.Where(p => p.Available && p.Target != sculptor).ToArray();
    if (!others.All(p => p.Redmi && !p.Active)) return null;
    var targets = others.Select(p => p.Target).Distinct().ToArray();
    return targets.Length == 1 ? targets[0] : null;
  }

  public static string Describe(DisplayPath[] paths) =>
    paths.Length == 0 ? "无活动路径" : string.Join(" / ", paths.Select(p => p.ToString()));
}
