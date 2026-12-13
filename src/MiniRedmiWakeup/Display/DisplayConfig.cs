using System.ComponentModel;
using System.Runtime.InteropServices;

namespace MiniRedmiWakeup.Display;

internal interface IDisplayConfig
{
  DisplayPath[] Query(bool all = false);
  int ValidateExtend();
  int ApplyExtend();
}

internal sealed unsafe class DisplayConfig : IDisplayConfig
{
  private const uint QdcAllPaths = 1, QdcOnlyActivePaths = 2;
  private const uint SdcTopologyExtend = 4, SdcValidate = 0x40, SdcApply = 0x80;
  private const int InsufficientBuffer = 122;

  public int ValidateExtend() => SetDisplayConfig(0, 0, 0, 0, SdcTopologyExtend | SdcValidate);
  public int ApplyExtend() => SetDisplayConfig(0, 0, 0, 0, SdcTopologyExtend | SdcApply);

  public DisplayPath[] Query(bool all = false)
  {
    var flags = all ? QdcAllPaths : QdcOnlyActivePaths;
    for (var attempt = 0; ; attempt++)
    {
      Check(GetDisplayConfigBufferSizes(flags, out var count, out var modeCount),
        nameof(GetDisplayConfigBufferSizes));
      var paths = new PathInfo[count];
      var modes = new ModeInfo[modeCount];
      var result = QueryDisplayConfig(flags, ref count, paths, ref modeCount, modes, 0);
      if (result == InsufficientBuffer && attempt < 2) continue;
      Check(result, nameof(QueryDisplayConfig));

      var names = new Dictionary<Endpoint, string>();
      var output = new List<DisplayPath>();
      foreach (ref readonly var path in paths.AsSpan(0, (int)count))
      {
        var active = (path.Flags & 1) != 0;
        if (!active && path.Available == 0) continue;
        if (!names.TryGetValue(path.Target, out var model))
          names[path.Target] = model = GetModel(path.Target);

        Point? position = null;
        string? signal = null;
        if (active && path.SourceMode < modeCount && modes[path.SourceMode].Type == 1)
          position = modes[path.SourceMode].Position;
        if (active && path.TargetMode < modeCount && modes[path.TargetMode].Type == 2)
        {
          ref readonly var mode = ref modes[path.TargetMode];
          var hz = mode.VSyncDen == 0 ? "?" : $"{(double)mode.VSyncNum / mode.VSyncDen:0.###}";
          signal = $"{mode.Width}×{mode.Height} {hz} Hz";
        }
        output.Add(new(path.Source, path.Target, model, path.Output, active,
          path.Available != 0, position, signal));
      }
      return output.ToArray();
    }
  }

  private static string GetModel(Endpoint target)
  {
    TargetName name = new() { Type = 2, Size = (uint)sizeof(TargetName), Target = target };
    Check(DisplayConfigGetDeviceInfo(&name), nameof(DisplayConfigGetDeviceInfo));
    return ParseModel(new string(name.DevicePath, 0, 128).TrimEnd('\0'));
  }

  internal static string ParseModel(string devicePath)
  {
    var parts = devicePath.Split('#');
    return parts.Length >= 3 && parts[0].Equals(@"\\?\DISPLAY", StringComparison.OrdinalIgnoreCase)
      ? parts[1].ToUpperInvariant() : "?";
  }

  private static void Check(int result, string api)
  {
    if (result != 0)
      throw new Win32Exception(result, $"{api} ({result}) {new Win32Exception(result).Message}");
  }

  // Non-virtual-mode QueryDisplayConfig uses one 32-bit mode index per endpoint.
  [StructLayout(LayoutKind.Sequential)]
  private struct PathInfo
  {
    public Endpoint Source;
    public uint SourceMode, SourceStatus;
    public Endpoint Target;
    public uint TargetMode;
    public Connector Output;
    public uint Rotation;
    public uint Scaling, RefreshNum, RefreshDen, ScanLine, Available, TargetStatus, Flags;
  }

  // DISPLAYCONFIG_MODE_INFO contains a union starting after the 16-byte header.
  [StructLayout(LayoutKind.Explicit, Size = 64)]
  private struct ModeInfo
  {
    [FieldOffset(0)] public uint Type;
    [FieldOffset(28)] public Point Position; // sourceMode.position
    [FieldOffset(32)] public uint VSyncNum; // targetMode.targetVideoSignalInfo
    [FieldOffset(36)] public uint VSyncDen;
    [FieldOffset(40)] public uint Width;
    [FieldOffset(44)] public uint Height;
  }

  [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
  private struct TargetName
  {
    public uint Type, Size;
    public Endpoint Target;
    public uint Flags;
    public Connector Output;
    public ushort Manufacturer, Product;
    public uint ConnectorInstance;
    public fixed char FriendlyName[64];
    public fixed char DevicePath[128];
  }

  [DllImport("user32.dll")]
  private static extern int GetDisplayConfigBufferSizes(uint flags, out uint paths, out uint modes);

  [DllImport("user32.dll")]
  private static extern int QueryDisplayConfig(uint flags, ref uint count, [Out] PathInfo[] paths,
    ref uint modeCount, [Out] ModeInfo[] modes, nint topology);

  [DllImport("user32.dll")]
  private static extern int DisplayConfigGetDeviceInfo(TargetName* name);

  [DllImport("user32.dll")]
  private static extern int SetDisplayConfig(uint count, nint paths, uint modeCount, nint modes, uint flags);
}
