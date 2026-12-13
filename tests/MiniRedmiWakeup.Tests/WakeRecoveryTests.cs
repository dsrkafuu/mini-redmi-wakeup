using System.ComponentModel;
using System.Drawing;
using MiniRedmiWakeup.Display;
using Xunit;

namespace MiniRedmiWakeup.Tests;

public sealed class WakeRecoveryTests
{
  private static readonly DisplayPath Redmi = new(new(1, 0, 0), new(1, 0, 4355), "XMI3009",
    Connector.DisplayPort, true, true, Point.Empty, "3840×2160 143.988 Hz");
  private static readonly DisplayPath Sculptor = new(new(1, 0, 1), new(1, 0, 4352), "YCT18C0",
    Connector.HDMI, true, true, new Point(-3840, 0), "3840×2160 60 Hz");
  private static readonly DisplayPath Only = Sculptor with { Position = Point.Empty };
  private static readonly DisplayPath Missing = Redmi with { Active = false, Position = null, Signal = null };

  private readonly FakeDisplay _display = new();
  private readonly List<string> _log = [];
  private readonly WakeRecovery _wake;

  public WakeRecoveryTests() => _wake = new(_display, _log.Add);

  private void Wake()
  {
    _wake.PowerChanged(DisplayPower.On, 0);
    _wake.PowerChanged(DisplayPower.Off, 10);
    _wake.PowerChanged(DisplayPower.On, 100);
    _display.Active = [Only];
  }

  [Fact]
  public void RecoversOnceAfterTwoSamplesThenVerifies()
  {
    Wake();
    Assert.Equal(2000, _wake.NextDelayMs);
    _wake.Tick(2100);
    Assert.Empty(_display.Calls);
    Assert.Equal(1000, _wake.NextDelayMs);
    _wake.Tick(3100);
    Assert.Equal(["validate", "apply"], _display.Calls);
    Assert.Equal(2500, _wake.NextDelayMs);
    _display.Active = [Sculptor, Redmi];
    _wake.Tick(5600);
    Assert.Equal(0, _wake.NextDelayMs);
    Assert.Equal("已恢复双屏扩展", _wake.Status);
    Assert.Contains("143.988 Hz", _log.Last());
    Assert.Contains("60 Hz", _log.Last());
  }

  [Fact]
  public void NormalWakeStopsAfterFourSamplesWithoutQueryingAllPaths()
  {
    Wake();
    _display.Active = [Redmi, Sculptor];
    foreach (var now in new[] { 2100, 3100, 4100 }) _wake.Tick(now);
    Assert.Equal(1000, _wake.NextDelayMs);
    _wake.Tick(5100);
    Assert.Equal(0, _wake.NextDelayMs);
    Assert.Equal(0, _display.AllQueries);
    Assert.Empty(_display.Calls);
  }

  [Fact]
  public void InitialOffAndRepeatedOnDoNotArm()
  {
    _wake.PowerChanged(DisplayPower.Off, 0);
    _wake.PowerChanged(DisplayPower.On, 10);
    _wake.PowerChanged(DisplayPower.On, 100);
    Assert.Equal(0, _wake.NextDelayMs);
    Assert.Equal(0, _display.ActiveQueries);
  }

  [Fact]
  public void DimAndDuplicateNotificationsPreserveOneSnapshot()
  {
    _wake.PowerChanged(DisplayPower.Dim, 0);
    _wake.PowerChanged(DisplayPower.Off, 1);
    _display.Active = [Only];
    _wake.PowerChanged(DisplayPower.Off, 2);
    _wake.PowerChanged(DisplayPower.Dim, 3);
    Assert.Equal(0, _wake.NextDelayMs);
    _wake.PowerChanged(DisplayPower.On, 100);
    _wake.Tick(2100);
    _wake.PowerChanged(DisplayPower.On, 2500);
    _wake.Tick(3100);
    Assert.Equal(["validate", "apply"], _display.Calls);
  }

  [Fact]
  public void SkipsIntentionalSingleScreenCloneWrongRoleAndDifferentMonitors()
  {
    DisplayPath[][] layouts = [
      [Only], [Redmi], [], [Redmi, Sculptor with { Source = Redmi.Source }],
      [Redmi with { Position = new Point(3840, 0) }, Only],
      [Redmi with { Output = Connector.HDMI }, Sculptor],
      [Redmi with { Model = "XMI30090" }, Sculptor],
      [Redmi, Sculptor with { Position = null }],
      [Redmi, Sculptor, Only]
    ];
    foreach (var layout in layouts)
    {
      _display.Active = layout;
      Wake();
      Assert.Equal(0, _wake.NextDelayMs);
    }
    Assert.Empty(_display.Calls);
  }

  [Fact]
  public void RejectsUnpluggedAmbiguousOrChangedTargets()
  {
    DisplayPath[][] layouts = [
      [Only], [Only, Missing with { Available = false }],
      [Only, Missing, Missing with { Target = new(2, 0, 4355) }],
      [Only, Missing, Missing with { Model = "OTHER", Target = new(1, 0, 3) }],
      [Only, Missing with { Output = Connector.HDMI }],
      [Only, Missing, Redmi], [Redmi, Sculptor],
      [Only with { Target = new(1, 0, 8) }, Missing]
    ];
    foreach (var layout in layouts)
      Assert.Null(Layout.MissingRedmi(layout, Only.Target));
  }

  [Fact]
  public void IntermittentFaultRequiresConsecutiveSamplesOfSameTarget()
  {
    Wake();
    _wake.Tick(2100);
    _display.Active = [Redmi, Sculptor];
    _wake.Tick(3100);
    _display.Active = [Only];
    _wake.Tick(4100);
    _display.All = [Only];
    _wake.Tick(5100);
    _display.All = [Only, Missing];
    _wake.Tick(6100);
    _display.All = [Only, Missing with { Target = new(1, 0, 9) }];
    _wake.Tick(7100);
    Assert.Empty(_display.Calls);
    _wake.Tick(8100);
    Assert.Equal(["validate", "apply"], _display.Calls);
  }

  [Fact]
  public void ChangedHdmiTargetRequiresAnotherSample()
  {
    Wake();
    _wake.Tick(2100);
    var moved = Only with { Target = new(1, 0, 100) };
    _display.Active = [moved];
    _display.All = [moved, Missing];
    _wake.Tick(3100);
    Assert.Empty(_display.Calls);
    _wake.Tick(4100);
    Assert.Equal(["validate", "apply"], _display.Calls);
  }

  [Fact]
  public void StopsOnTimeoutEvenWhenTimerIsDelayed()
  {
    Wake();
    _wake.Tick(2100);
    _wake.Tick(20100);
    Assert.Empty(_display.Calls);
    Assert.Equal(0, _wake.NextDelayMs);
  }

  [Fact]
  public void StopsOnOtherActiveLayout()
  {
    Wake();
    _wake.Tick(2100);
    _display.Active = [Redmi];
    _wake.Tick(3100);
    Assert.Empty(_display.Calls);
    Assert.Equal(0, _wake.NextDelayMs);
  }

  [Fact]
  public void NewOffCancelsPreviousObservation()
  {
    Wake();
    _wake.Tick(2100);
    _wake.PowerChanged(DisplayPower.Off, 2200);
    _wake.Tick(3100);
    _wake.PowerChanged(DisplayPower.On, 3200);
    Assert.Empty(_display.Calls);
    Assert.Equal(0, _wake.NextDelayMs);
  }

  [Fact]
  public void PausingDiscardsArmedSnapshotAndPendingSamples()
  {
    Wake();
    _wake.Tick(2100);
    _wake.SetEnabled(false);
    _wake.Tick(3100);
    _wake.PowerChanged(DisplayPower.Off, 3200);
    _wake.SetEnabled(true);
    _wake.PowerChanged(DisplayPower.On, 3300);
    Assert.Empty(_display.Calls);
    Assert.Equal(0, _wake.NextDelayMs);
  }

  [Theory]
  [InlineData(5, 0, 1)]
  [InlineData(0, 87, 2)]
  [InlineData(0, 0, 2)]
  public void FailedValidationApplyOrReadbackNeverRetries(int validation, int apply, int calls)
  {
    Wake();
    _display.Validation = validation;
    _display.Apply = apply;
    _wake.Tick(2100);
    _wake.Tick(3100);
    _wake.Tick(5600);
    _wake.Tick(6600);
    Assert.Equal(calls, _display.Calls.Count);
    Assert.Equal(0, _wake.NextDelayMs);
    Assert.NotEqual("已恢复双屏扩展", _wake.Status);
  }

  [Fact]
  public void AccessDeniedEndsObservation()
  {
    Wake();
    _wake.Tick(2100);
    _display.Denied = true;
    _wake.Tick(3100);
    Assert.Equal(0, _wake.NextDelayMs);
    Assert.Contains("(5)", _log.Last());
    Assert.Empty(_display.Calls);
  }

  [Theory]
  [InlineData(@"\\?\DISPLAY#xmi3009#5&123#{guid}", "XMI3009")]
  [InlineData(@"\\?\DISPLAY#YCT18C0#5&123#{guid}", "YCT18C0")]
  [InlineData(@"\\?\USB#XMI3009#5&123", "?")]
  [InlineData("", "?")]
  public void ExtractsPnpModel(string path, string expected) =>
    Assert.Equal(expected, DisplayConfig.ParseModel(path));

  private sealed class FakeDisplay : IDisplayConfig
  {
    public DisplayPath[] Active = [Redmi, Sculptor];
    public DisplayPath[] All = [Only, Missing, Missing with { Source = Only.Source },
      Only with { Source = Redmi.Source, Active = false }];
    public int ActiveQueries, AllQueries, Validation, Apply;
    public bool Denied;
    public List<string> Calls = [];

    public DisplayPath[] Query(bool all = false)
    {
      if (Denied) throw new Win32Exception(5);
      if (all) AllQueries++;
      else ActiveQueries++;
      return all ? All : Active;
    }

    public int ValidateExtend() { Calls.Add("validate"); return Validation; }
    public int ApplyExtend() { Calls.Add("apply"); return Apply; }
  }
}
