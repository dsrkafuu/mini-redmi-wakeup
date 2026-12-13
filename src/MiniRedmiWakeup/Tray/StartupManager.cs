using Microsoft.Win32;

namespace MiniRedmiWakeup.Tray;

internal static class StartupManager
{
  private const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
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

  public static bool IsEnabled()
  {
    using var key = Registry.CurrentUser.OpenSubKey(RunKey);
    return string.Equals(ReadPath(key), Executable, StringComparison.OrdinalIgnoreCase);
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
    using var key = Registry.CurrentUser.CreateSubKey(RunKey);
    if (key.GetValue(Name) is not null && ReadPath(key) is null)
      throw new InvalidOperationException("已存在自定义启动命令，请先在 Windows 中检查该启动项。");
    if (enabled)
    {
      var command = $"\"{Executable}\"";
      if (ParsePath(command) is null) throw new InvalidOperationException("请使用 MiniRedmiWakeup.exe 启动程序。");
      key.SetValue(Name, command, RegistryValueKind.String);
    }
    else key.DeleteValue(Name, throwOnMissingValue: false);
  }
}
