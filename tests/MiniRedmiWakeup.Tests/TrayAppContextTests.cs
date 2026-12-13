using System.Drawing;
using MiniRedmiWakeup.Diagnostics;
using MiniRedmiWakeup.Display;
using MiniRedmiWakeup.Tray;
using Xunit;

namespace MiniRedmiWakeup.Tests;

public sealed class TrayAppContextTests
{
  [Fact]
  public void TooltipFitsShellLimit()
  {
    Assert.Equal("Mini Redmi Wakeup", TrayAppContext.FormatTooltip(""));
    Assert.Equal("Mini Redmi Wakeup\n等待息屏", TrayAppContext.FormatTooltip("等待息屏"));
    var longText = TrayAppContext.FormatTooltip(new string('A', 200));
    Assert.Equal(127, longText.Length);
    Assert.EndsWith("…", longText);
  }

  [Theory]
  [InlineData(16)]
  [InlineData(20)]
  [InlineData(24)]
  [InlineData(28)]
  [InlineData(32)]
  [InlineData(44)]
  [InlineData(64)]
  public void TrayIconLoadsAtRequestedSize(int pixels)
  {
    using var icon = NativeTrayHost.LoadIcon(pixels);
    Assert.Equal(new Size(pixels, pixels), icon.Size);
  }

  [Fact]
  public void UnreadableStartupDoesNotBlockRecoveryOrExit()
  {
    var recovery = new WakeRecovery(new DisplayConfig(), _ => { });
    var updated = false;
    var exited = false;
    var menu = TrayAppContext.BuildMenu(recovery, null, () => updated = true,
      () => { }, () => { }, () => exited = true);
    Assert.False(menu.Single(item => item.Text == "开机启动").Enabled);
    var toggle = menu.Single(item => item.Text == "自动恢复");
    Assert.True(toggle.Checked);
    toggle.Click!();
    Assert.True(updated);
    Assert.False(recovery.Enabled);
    Assert.False(exited);
    menu.Single(item => item.Text == "退出").Click!();
    Assert.True(exited);
  }

  [Fact]
  public void DiagnosticsPreferActivePathsAndShowEachAvailableTargetOnce()
  {
    var redmi = new DisplayPath(new(1, 0, 0), new(1, 0, 101), "XMI3009",
      Connector.DisplayPort, true, true, Point.Empty, "3840×2160 143.988 Hz");
    var hdmi = new DisplayPath(new(1, 0, 1), new(1, 0, 102), "YCT18C0",
      Connector.HDMI, true, true, new(-3840, 0), "3840×2160 60 Hz");
    var inactive = redmi with { Active = false, Position = null, Signal = null };
    var normal = LayoutForm.Describe([inactive, hdmi, redmi], "等待息屏");
    Assert.Contains("当前布局符合", normal);
    Assert.Contains("143.988 Hz", normal);
    Assert.Contains("(-3840, 0)", normal);
    Assert.DoesNotContain("未激活", normal);

    var missing = LayoutForm.Describe([inactive, inactive, hdmi with { Position = Point.Empty }], "复查");
    Assert.Contains("当前布局不符合", missing);
    Assert.Single(missing.Split("\r\n"), s => s.Contains("未激活"));
    Assert.EndsWith("复查", missing);
  }
}
