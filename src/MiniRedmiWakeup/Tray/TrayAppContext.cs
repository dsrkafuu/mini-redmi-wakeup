using System.Diagnostics;
using MiniRedmiWakeup.Diagnostics;
using MiniRedmiWakeup.Display;

namespace MiniRedmiWakeup.Tray;

internal sealed class TrayAppContext : ApplicationContext
{
  private const string Title = "Mini Redmi Wakeup";
  private const int MaxTooltipLength = 127;
  private readonly DisplayConfig _display = new();
  private readonly WakeRecovery _recovery;
  private readonly NativeTrayHost _host;
  private readonly System.Windows.Forms.Timer _timer = new();
  private LayoutForm? _layout;
  private bool _menuOpen;
  private bool _disposed;

  public TrayAppContext()
  {
    NativeTrayMenu.EnableDarkMode();
    _recovery = new WakeRecovery(_display, WakeLog.Write);
    _host = new NativeTrayHost(FormatTooltip(_recovery.Status), power =>
    {
      _recovery.PowerChanged(power, Environment.TickCount64);
      UpdateStatus();
    });
    _host.MenuRequested += ShowMenu;
    _timer.Tick += (_, _) =>
    {
      _timer.Stop();
      _recovery.Tick(Environment.TickCount64);
      UpdateStatus();
    };
  }

  internal static string FormatTooltip(string status)
  {
    var text = string.IsNullOrWhiteSpace(status) ? Title : $"{Title}\n{status}";
    return text.Length <= MaxTooltipLength ? text : text[..(MaxTooltipLength - 1)] + "…";
  }

  private void UpdateStatus()
  {
    // Power notifications can arrive while the shell is registering the icon.
    _host?.UpdateTooltip(FormatTooltip(_recovery.Status));
    if (_recovery.NextDelayMs == 0) _timer.Stop();
    else if (!_timer.Enabled)
    {
      _timer.Interval = _recovery.NextDelayMs;
      _timer.Start();
    }
  }

  private void ShowMenu(Point position)
  {
    if (_disposed || _menuOpen) return;
    _menuOpen = true;
    try
    {
      bool? startup = null;
      try { startup = StartupManager.IsEnabled(); }
      catch (Exception ex) { WakeLog.Write($"开机启动状态读取失败 | {ex.Message}"); }

      var items = BuildMenu(_recovery, startup, UpdateStatus, ShowLayout, OpenLogs, ExitThread);
      NativeTrayMenu.Show(_host.Handle, position, items);
    }
    catch (Exception ex)
    {
      WakeLog.Write(ex.Message);
      MessageBox.Show(ex.Message, Title, MessageBoxButtons.OK, MessageBoxIcon.Warning);
    }
    finally { _menuOpen = false; }
  }

  internal static IReadOnlyList<TrayMenuItem> BuildMenu(WakeRecovery recovery, bool? startup,
    Action updateStatus, Action showLayout, Action openLogs, Action exit) =>
  [
    new(recovery.Status, Enabled: false),
    TrayMenuItem.Separator,
    new("自动恢复", () =>
    {
      recovery.SetEnabled(!recovery.Enabled);
      updateStatus();
    }, recovery.Enabled),
    new("开机启动", () => StartupManager.SetEnabled(startup == false), startup == true, Enabled: startup.HasValue),
    TrayMenuItem.Separator,
    new("查看显示布局…", showLayout),
    new("打开日志文件夹", openLogs),
    TrayMenuItem.Separator,
    new("退出", exit)
  ];

  private void ShowLayout()
  {
    if (_layout is null || _layout.IsDisposed)
      _layout = new LayoutForm(_display, () => _recovery.Status);
    _layout.ShowDetails();
  }

  private static void OpenLogs()
  {
    Directory.CreateDirectory(WakeLog.Folder);
    Process.Start(new ProcessStartInfo(WakeLog.Folder) { UseShellExecute = true });
  }

  protected override void Dispose(bool disposing)
  {
    if (disposing && !_disposed)
    {
      _disposed = true;
      _host.MenuRequested -= ShowMenu;
      _timer.Dispose();
      _layout?.Dispose();
      _host.Dispose();
    }
    base.Dispose(disposing);
  }
}
