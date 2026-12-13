# 红米主屏唤醒恢复

2026-12-03 记录的故障中，两块屏仍连接，Windows 却只把 Sculptor 纳入活动桌面。红米在 144 Hz 和 60 Hz 下都出现过这个现象。手动重新应用已保存的扩展布局曾让红米恢复出画并重新成为主屏。掉屏原因仍待定位。

## 触发过程

1. 隐藏的 WinForms 窗口注册 [GUID_SESSION_DISPLAY_STATUS](https://learn.microsoft.com/windows/win32/power/power-setting-guids)，校验电源消息的 GUID、长度和状态值。首次通知只建立初始状态，日常待机时没有轮询。
2. 亮屏或变暗转为熄屏时，通过 [QueryDisplayConfig](https://learn.microsoft.com/windows/win32/api/winuser/nf-winuser-querydisplayconfig) 查询活动路径。仅当有两个独立显示源，且红米 XMI3009 走 DP、坐标为 (0, 0)，Sculptor YCT18C0 走 HDMI、坐标非原点时，记录本轮可恢复。设备型号来自目标设备路径。
3. 下次点亮后等待 2 秒，每秒检查一次，观察窗口为 20 秒。连续 4 次双屏正常、出现其他活动布局、再次息屏或查询出错时结束本轮。
4. 仅剩 Sculptor 为主屏时查询全部路径。按适配器 LUID 和目标 ID 去重，核对活动路径仍为同一副屏，且唯一额外可用的目标为未激活的红米。两次连续采样必须匹配同一对目标，短暂恢复或目标不可用会清零计数。
5. 调用 [SetDisplayConfig](https://learn.microsoft.com/windows/win32/api/winuser/nf-winuser-setdisplayconfig)，路径与模式数组均为空。先用 `SDC_TOPOLOGY_EXTEND | SDC_VALIDATE` 验证，成功后执行一次 `SDC_TOPOLOGY_EXTEND | SDC_APPLY`。布局、刷新率及颜色配置由 Windows 决定。应用成功后等 2.5 秒，读回主副屏、信号分辨率和刷新率。任何失败均结束本轮。

在观察窗口内主动切到仅副屏，可能与故障呈现相同的路径状态。需要在唤醒时切换布局，可先暂停自动恢复。

## 托盘与诊断

单个隐藏窗口同时接收电源和任务栏消息。托盘使用 `Shell_NotifyIconW`，根据任务栏 DPI 从内嵌 ICO 选取图像，收到 `TaskbarCreated` 后重新注册。仅在注册失败时每 3 秒重试，成功后停止。右键菜单按需创建，优先锚定到托盘图标的位置。

「查看显示布局」按需在后台读取全部路径。同一目标有多条路径时优先展示活动路径。诊断窗口只读，刷新不会触发或重置唤醒检测。

程序以当前用户权限运行。启动时只更新已有的、指向本程序的普通 Run 字符串。读取启动项失败时，其余托盘功能仍可使用。

## 实机验收

- 先用「查看显示布局」确认识别结果。在方便时让两块屏正常息屏约 45–60 秒，再唤醒。检查托盘状态和日志。
- 若复现仅副屏亮起，确认日志中的 VALIDATE、APPLY 返回码均为 0，红米重新出画并恢复主屏角色。检查 Windows 高级显示设置中的 4K 144 Hz、色深和 HDR 状态。日志能确认活动路径，实际出画仍要目视确认。
- 若双屏正常唤醒，日志应为「双屏正常」，本轮无布局应用记录。息屏前手动改为仅副屏时，应保持单屏。
- 自动测试使用模拟的显示路径与返回码，测试过程中不会切换桌面布局。
