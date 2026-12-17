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

  [Fact]
  public void DetectsAndClearsDisabledStartupApprovedEntries()
  {
    var id = Guid.NewGuid().ToString("N");
    var runSubkey = $@"Software\MiniRedmiWakeup.Tests.Run-{id}";
    var approvedSubkey = $@"Software\MiniRedmiWakeup.Tests.Approved-{id}";
    using var runKey = Registry.CurrentUser.CreateSubKey(runSubkey, true, RegistryOptions.Volatile);
    using var approvedKey = Registry.CurrentUser.CreateSubKey(approvedSubkey, true, RegistryOptions.Volatile);
    try
    {
      runKey.SetValue(Name, $"\"{Current}\"", RegistryValueKind.String);
      Assert.True(StartupManager.IsEnabled(runKey, null, Current));
      Assert.True(StartupManager.IsEnabled(runKey, approvedKey, Current));

      approvedKey.SetValue(Name, new byte[] { 0x02, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0 }, RegistryValueKind.Binary);
      Assert.True(StartupManager.IsEnabled(runKey, approvedKey, Current));

      approvedKey.SetValue(Name, new byte[] { 0x01, 0, 0, 0, 0x37, 0x23, 0x9C, 0x51, 0xD4, 0x8A, 0xDD, 0x01 }, RegistryValueKind.Binary);
      Assert.False(StartupManager.IsEnabled(runKey, approvedKey, Current));

      approvedKey.SetValue(Name, new byte[] { 0x03, 0, 0, 0, 0x74, 0x6E, 0x89, 0xBC, 0xEB, 0x59, 0xDD, 0x01 }, RegistryValueKind.Binary);
      Assert.False(StartupManager.IsEnabled(runKey, approvedKey, Current));

      StartupManager.SetEnabled(runKey, approvedKey, true, Current);
      Assert.True(StartupManager.IsEnabled(runKey, approvedKey, Current));
      Assert.Null(approvedKey.GetValue(Name));

      approvedKey.SetValue(Name, new byte[] { 0x02, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0 }, RegistryValueKind.Binary);
      StartupManager.SetEnabled(runKey, approvedKey, false, Current);
      Assert.Null(runKey.GetValue(Name));
      Assert.Null(approvedKey.GetValue(Name));
    }
    finally
    {
      Registry.CurrentUser.DeleteSubKey(runSubkey, throwOnMissingSubKey: false);
      Registry.CurrentUser.DeleteSubKey(approvedSubkey, throwOnMissingSubKey: false);
    }
  }
}
