using MiniRedmiWakeup.Tray;

namespace MiniRedmiWakeup;

internal static class Program
{
  [STAThread]
  private static void Main()
  {
    using var instance = new Mutex(false, @"Local\MiniRedmiWakeup_SingleInstance", out var first);
    if (!first) return;

    ApplicationConfiguration.Initialize();
    try
    {
      using var context = new TrayAppContext();
      try { StartupManager.RefreshPath(); }
      catch (Exception ex) { WakeLog.Write($"开机启动路径更新失败 | {ex.Message}"); }
      Application.Run(context);
    }
    catch (Exception ex)
    {
      WakeLog.Write(ex.ToString());
      MessageBox.Show(ex.Message, "Mini Redmi Wakeup", MessageBoxButtons.OK, MessageBoxIcon.Error);
    }
  }
}
