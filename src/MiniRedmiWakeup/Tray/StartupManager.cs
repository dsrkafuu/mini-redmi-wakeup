using Microsoft.Win32;

namespace MiniRedmiWakeup.Tray;

internal static class StartupManager
{
  private const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
  private const string ApprovedKey = @"Software\Microsoft\Windows\CurrentVersion\Explorer\StartupApproved\Run";
  private const string Name = "MiniRedmiWakeup";
  private static string Executable => Environment.ProcessPath
    ?? throw new InvalidOperationException("无法确定程序路径");

  private static string? ReadPath(RegistryKey? key)
  {
    if (key?.GetValue(Name, null, RegistryValueOptions.DoNotExpandEnvironmentNames) is not string command
      || key.GetValueKind(Name) != RegistryValueKind.String) return null;
    return ParsePath(command);
  }

  // The app writes one quoted executable. Never migrate an argument list or a launcher.
  internal static string? ParsePath(string command)
  {
    var path = command.Trim();
    if (path.Length >= 2 && path[0] == '"' && path[^1] == '"')
      path = path[1..^1];
    else if (path.Any(char.IsWhiteSpace)) return null;

    if (!Path.IsPathFullyQualified(path) || path.Contains('"')) return null;
    var file = Path.GetFileName(path);
    return file.Equals(Name + ".exe", StringComparison.OrdinalIgnoreCase)
      || (file.StartsWith(Name + "-", StringComparison.OrdinalIgnoreCase)
        && file.EndsWith(".exe", StringComparison.OrdinalIgnoreCase)) ? path : null;
  }

  internal static bool IsApproved(RegistryKey? approvedKey) =>
    approvedKey?.GetValue(Name) is not byte[] data || data.Length == 0 || (data[0] & 1) == 0;

  internal static bool IsEnabled(RegistryKey? runKey, RegistryKey? approvedKey, string executable) =>
    string.Equals(ReadPath(runKey), executable, StringComparison.OrdinalIgnoreCase) && IsApproved(approvedKey);

  public static bool IsEnabled()
  {
    using var runKey = Registry.CurrentUser.OpenSubKey(RunKey);
    using var approvedKey = Registry.CurrentUser.OpenSubKey(ApprovedKey);
    return IsEnabled(runKey, approvedKey, Executable);
  }

  public static void RefreshPath()
  {
    using var key = Registry.CurrentUser.OpenSubKey(RunKey, writable: true);
    if (key is not null) RefreshPath(key, Executable);
  }

  internal static void RefreshPath(RegistryKey key, string executable)
  {
    if (ReadPath(key) is { } previous && !previous.Equals(executable, StringComparison.OrdinalIgnoreCase)
      && ParsePath($"\"{executable}\"") is not null)
      key.SetValue(Name, $"\"{executable}\"", RegistryValueKind.String);
  }

  public static void SetEnabled(bool enabled)
  {
    using var runKey = Registry.CurrentUser.CreateSubKey(RunKey);
    using var approvedKey = Registry.CurrentUser.OpenSubKey(ApprovedKey, writable: true);
    SetEnabled(runKey, approvedKey, enabled, enabled ? Executable : string.Empty);
  }

  internal static void SetEnabled(RegistryKey runKey, RegistryKey? approvedKey, bool enabled, string executable)
  {
    if (runKey.GetValue(Name) is not null && ReadPath(runKey) is null)
      throw new InvalidOperationException("已存在自定义启动命令，请先在 Windows 中检查该启动项。");
    if (enabled)
    {
      var command = $"\"{executable}\"";
      if (ParsePath(command) is null) throw new InvalidOperationException("请使用 MiniRedmiWakeup.exe 启动程序。");
      runKey.SetValue(Name, command, RegistryValueKind.String);
      if (!IsApproved(approvedKey))
        approvedKey!.DeleteValue(Name, throwOnMissingValue: false);
    }
    else
    {
      runKey.DeleteValue(Name, throwOnMissingValue: false);
      approvedKey?.DeleteValue(Name, throwOnMissingValue: false);
    }
  }
}
