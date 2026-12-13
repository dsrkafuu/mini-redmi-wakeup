using System.ComponentModel;
using System.Runtime.InteropServices;

namespace MiniRedmiWakeup.Tray;

internal class PowerWindow : NativeWindow, IDisposable
{
  private const int WmPowerBroadcast = 0x218, PbtPowerSettingChange = 0x8013;
  private static readonly Guid SessionDisplayStatus = new("2B84C20E-AD23-4DDF-93DB-05FFBD7EFCA5");
  private readonly Action<DisplayPower> _changed;
  private readonly nint _registration;

  public PowerWindow(Action<DisplayPower> changed)
  {
    _changed = changed;
    CreateHandle(new CreateParams { Caption = "Mini Redmi Wakeup" });
    _registration = RegisterPowerSettingNotification(Handle, in SessionDisplayStatus, 0);
    if (_registration == 0)
    {
      var error = new Win32Exception();
      DestroyHandle();
      throw error;
    }
  }

  protected override void WndProc(ref Message m)
  {
    if (m.Msg == WmPowerBroadcast && m.WParam == PbtPowerSettingChange && m.LParam != 0
      && Marshal.PtrToStructure<Guid>(m.LParam) == SessionDisplayStatus
      && Marshal.ReadInt32(m.LParam, 16) == sizeof(int))
    {
      var value = Marshal.ReadInt32(m.LParam, 20);
      if (value is >= 0 and <= 2) _changed((DisplayPower)value);
      m.Result = 1;
      return;
    }
    base.WndProc(ref m);
  }

  public virtual void Dispose()
  {
    if (Handle == 0) return;
    UnregisterPowerSettingNotification(_registration);
    DestroyHandle();
  }

  [DllImport("user32.dll", SetLastError = true)]
  private static extern nint RegisterPowerSettingNotification(nint recipient, in Guid setting, uint flags);

  [DllImport("user32.dll")]
  private static extern bool UnregisterPowerSettingNotification(nint registration);
}
