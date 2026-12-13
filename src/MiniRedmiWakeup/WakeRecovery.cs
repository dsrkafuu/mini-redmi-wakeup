using System.ComponentModel;
using MiniRedmiWakeup.Display;

namespace MiniRedmiWakeup;

internal enum DisplayPower { Off, On, Dim }

internal sealed class WakeRecovery(IDisplayConfig display, Action<string> log)
{
  private DisplayPower? _power;
  private bool _armed;
  private bool _verify;
  private long _wakeTime;
  private int _normalCount;
  private (Endpoint Redmi, Endpoint Sculptor)? _candidate;

  public string Status { get; private set; } = "等待息屏";
  public int NextDelayMs { get; private set; }
  public bool Enabled { get; private set; } = true;

  public void SetEnabled(bool enabled)
  {
    Enabled = enabled;
    _armed = false;
    Finish(enabled ? "等待息屏" : "已暂停");
  }

  public void PowerChanged(DisplayPower power, long now)
  {
    var previous = _power;
    _power = power;
    if (!Enabled || previous is null || previous == power) return;

    if (power == DisplayPower.Off)
    {
      _armed = false;
      NextDelayMs = 0;
      try
      {
        var active = display.Query();
        _armed = Layout.IsExtended(active);
        Status = _armed ? "等待唤醒" : "息屏时布局不匹配，已跳过";
        log($"{Status} | {Layout.Describe(active)}");
      }
      catch (Win32Exception ex) { Failed(ex); }
    }
    else if (power == DisplayPower.On && _armed)
    {
      _armed = false;
      _verify = false;
      _wakeTime = now;
      _normalCount = 0;
      _candidate = null;
      NextDelayMs = 2000;
      Status = "正在检查唤醒后的布局";
      log(Status);
    }
  }

  public void Tick(long now)
  {
    if (NextDelayMs == 0) return;
    NextDelayMs = 0;
    try
    {
      if (_verify)
      {
        var after = display.Query();
        var result = Layout.IsExtended(after) ? "已恢复双屏扩展" : "恢复后布局不匹配";
        Finish(result, Layout.Describe(after));
        return;
      }

      if (now - _wakeTime >= 20_000)
      {
        Finish("观察超时，未更改布局");
        return;
      }

      var active = display.Query();
      NextDelayMs = 1000;
      if (Layout.IsExtended(active))
      {
        _candidate = null;
        if (++_normalCount == 4) Finish("双屏正常", Layout.Describe(active));
        return;
      }
      _normalCount = 0;
      if (!Layout.IsSculptorOnly(active))
      {
        Finish("活动布局已变化，已跳过", Layout.Describe(active));
        return;
      }

      var sculptor = active[0].Target;
      var missing = Layout.MissingRedmi(display.Query(all: true), sculptor);
      if (missing is null)
      {
        _candidate = null;
        log("仅副屏活动，未找到唯一可恢复的红米目标");
        return;
      }
      if (_candidate != (missing.Value, sculptor))
      {
        _candidate = (missing.Value, sculptor);
        log($"红米 #{missing.Value.Id} 可用但未激活，等待复查");
        return;
      }

      NextDelayMs = 0;
      log($"恢复前 | {Layout.Describe(active)} / XMI3009 DisplayPort #{missing.Value.Id} 未激活");
      var validation = display.ValidateExtend();
      log($"SetDisplayConfig(EXTEND | VALIDATE) = {validation}");
      if (validation != 0)
      {
        Finish($"扩展布局验证失败 ({validation})");
        return;
      }

      var applied = display.ApplyExtend();
      log($"SetDisplayConfig(EXTEND | APPLY) = {applied}");
      if (applied != 0)
      {
        Finish($"扩展布局应用失败 ({applied})");
        return;
      }
      Status = "正在确认恢复结果";
      _verify = true;
      NextDelayMs = 2500;
    }
    catch (Win32Exception ex) { Failed(ex); }
  }

  private void Failed(Win32Exception ex) =>
    Finish($"查询失败 ({ex.NativeErrorCode})", ex.Message);

  private void Finish(string status, string? detail = null)
  {
    NextDelayMs = 0;
    Status = status;
    log(detail is null ? status : $"{status} | {detail}");
  }
}
