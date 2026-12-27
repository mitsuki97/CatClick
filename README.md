# CatClick

CatClick 是一个 Windows 模拟按键工具，可发送 A 或交替发送 A、D。

## 使用

将启动脚本、界面和按键程序放在同一目录，双击 `Start-CatClick.cmd`。设置每秒按键频率和单轮次数，点「开始」。3 秒后开始发送，达到次数后自动停止。运行中可点「结束」或按 F1。

「运行时屏蔽实体输入」默认关闭。启用后，自动按键时会暂时屏蔽鼠标和键盘的实体输入，最多 2 分钟。按 F1 可结束本轮并恢复输入。

## 构建

在项目目录用 PowerShell 运行以下命令。构建需要 Windows 上的 .NET Framework C# 编译器。

```powershell
& "$env:WINDIR\Microsoft.NET\Framework\v4.0.30319\csc.exe" /nologo /target:winexe /out:ClickWorker.exe ClickWorker.cs
```

许可证为 MIT。
