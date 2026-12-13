using Microsoft.Win32;
using MiniRedmiWakeup.Tray;
using Xunit;

namespace MiniRedmiWakeup.Tests;

public sealed class StartupManagerTests
{
  private const string Current = @"D:\软件 目录\MiniRedmiWakeup.exe";
  private const string Name = "MiniRedmiWakeup";

  [Theory]
  [InlineData("", null)]
  [InlineData("MiniRedmiWakeup.exe", null)]
  [InlineData(@"C:\App\MiniRedmiWakeup.exe", @"C:\App\MiniRedmiWakeup.exe")]
  [InlineData("\"D:\\软件 目录\\MiniRedmiWakeup.exe\"", Current)]
  [InlineData("\"C:\\Old\\MiniRedmiWakeup.exe\" --custom", null)]
  [InlineData("\"C:\\Old\\MiniRedmiWakeup.exe", null)]
  [InlineData(@"C:\launcher.exe D:\MiniRedmiWakeup.exe", null)]
  [InlineData(@"C:\Other.exe", null)]
  public void ParsesOnlyStandaloneApplicationPaths(string command, string? expected) =>
    Assert.Equal(expected, StartupManager.ParsePath(command));

  [Fact]
  public void RepairsOnlyAnExistingPlainAppEntry()
  {
    var subkey = $@"Software\MiniRedmiWakeup.Tests-{Guid.NewGuid():N}";
    using var key = Registry.CurrentUser.CreateSubKey(subkey, true, RegistryOptions.Volatile);
    try
    {
      StartupManager.RefreshPath(key, Current);
      Assert.Null(key.GetValue(Name));

      const string custom = "\"C:\\MiniRedmiWakeup.exe\" --custom";
      key.SetValue(Name, custom);
      StartupManager.RefreshPath(key, Current);
      Assert.Equal(custom, key.GetValue(Name));

      const string old = "\"C:\\Old App\\MiniRedmiWakeup-v0.1.0.exe\"";
      key.SetValue(Name, old, RegistryValueKind.ExpandString);
      StartupManager.RefreshPath(key, Current);
      Assert.Equal(old, key.GetValue(Name));

      key.SetValue(Name, old, RegistryValueKind.String);
      StartupManager.RefreshPath(key, @"C:\Program Files\dotnet\dotnet.exe");
      Assert.Equal(old, key.GetValue(Name));
      StartupManager.RefreshPath(key, Current);
      Assert.Equal($"\"{Current}\"", key.GetValue(Name));
      StartupManager.RefreshPath(key, Current.ToUpperInvariant());
      Assert.Equal($"\"{Current}\"", key.GetValue(Name));
    }
    finally { Registry.CurrentUser.DeleteSubKey(subkey); }
  }
}
