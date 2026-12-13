using MiniRedmiWakeup.Display;
using MiniRedmiWakeup.Tray;

namespace MiniRedmiWakeup.Diagnostics;

internal sealed class LayoutForm : Form
{
  private readonly RichTextBox _details = new()
  {
    Dock = DockStyle.Fill, ReadOnly = true, DetectUrls = false,
    BackColor = SystemColors.Control, BorderStyle = BorderStyle.None,
    ScrollBars = RichTextBoxScrollBars.Both, WordWrap = false
  };
  private readonly Button _refresh = CreateButton("刷新");
  private readonly Icon _image = NativeTrayHost.LoadIcon(SystemInformation.IconSize.Width);
  private readonly IDisplayConfig _display;
  private readonly Func<string> _status;

  public LayoutForm(IDisplayConfig display, Func<string> status)
  {
    _display = display;
    _status = status;
    Text = "显示布局 - Mini Redmi Wakeup";
    Icon = _image;
    StartPosition = FormStartPosition.CenterScreen;
    SuspendLayout();
    AutoScaleDimensions = new SizeF(96, 96);
    AutoScaleMode = AutoScaleMode.Dpi;
    ClientSize = new Size(440, 172);
    MinimumSize = new Size(340, 160);
    Padding = new Padding(10, 8, 10, 0);

    var close = CreateButton("关闭");
    var copy = CreateButton("复制");
    var buttons = new FlowLayoutPanel
    {
      Dock = DockStyle.Bottom, FlowDirection = FlowDirection.RightToLeft,
      AutoSize = true, Padding = new Padding(0, 6, 0, 6)
    };
    buttons.Controls.AddRange([close, copy, _refresh]);
    Controls.AddRange([_details, buttons]);
    CancelButton = close;
    ResumeLayout(performLayout: true);
    close.Click += (_, _) => Close();
    copy.Click += (_, _) =>
    {
      try { Clipboard.SetText(_details.Text); }
      catch (Exception ex) { MessageBox.Show(this, ex.Message, "复制失败", MessageBoxButtons.OK, MessageBoxIcon.Warning); }
    };
    _refresh.Click += (_, _) => RefreshDetails();
  }

  private static Button CreateButton(string text) => new()
  {
    Text = text, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, Padding = new Padding(10, 1, 10, 1)
  };

  public void ShowDetails()
  {
    if (WindowState == FormWindowState.Minimized) WindowState = FormWindowState.Normal;
    if (!Visible) Show();
    Activate();
    if (_refresh.Enabled) RefreshDetails();
  }

  private async void RefreshDetails()
  {
    _refresh.Enabled = false;
    _details.Text = "正在读取显示布局…";
    try
    {
      var paths = await Task.Run(() => _display.Query(all: true));
      if (!IsDisposed) _details.Text = Describe(paths, _status());
    }
    catch (Exception ex)
    {
      if (!IsDisposed) _details.Text = $"读取显示布局失败：{ex.Message}";
    }
    finally
    {
      if (!IsDisposed) _refresh.Enabled = true;
    }
  }

  protected override void Dispose(bool disposing)
  {
    base.Dispose(disposing);
    if (disposing) _image.Dispose();
  }

  internal static string Describe(DisplayPath[] paths, string status)
  {
    var active = paths.Where(p => p.Active).ToArray();
    var summary = Display.Layout.IsExtended(active) ? "当前布局符合息屏前的恢复条件" : "当前布局不符合息屏前的恢复条件";
    // Prefer the active source over alternative mappings of the same target.
    var targets = paths.Where(p => p.Active || p.Available)
      .OrderByDescending(p => p.Active).DistinctBy(p => p.Target);
    var lines = targets.Select(p => p.Position is { } pos
      ? $"{p}  ({pos.X}, {pos.Y})" : p.ToString());
    return $"{summary}\r\n\r\n{string.Join("\r\n", lines)}\r\n\r\n{status}";
  }
}
