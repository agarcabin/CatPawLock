# CatPawLock · 防猫踩键盘 v1.1.0

猫咪踩到几个相邻的键，或一直压住一个键时，CatPawLock 会锁住键盘。适用于 Windows 10/11 桌面，使用 .NET Framework 4.8。

[下载 Windows 单文件 EXE](https://github.com/agarcabin/CatPawLock/releases/download/v1.1.0/CatPawLock.exe) · [版本说明与 SHA-256](https://github.com/agarcabin/CatPawLock/releases/tag/v1.1.0)

## 怎么用

1. 双击 CatPawLock.exe。首页可选择轻柔、标准或灵敏，单键持续按住的触发时间依次为 **6 秒、4 秒、2 秒**。标准是默认档。玩游戏前可点「临时暂停」。
2. 离开座位时点「立即锁住键盘」。默认输入 **cat** 或按 **Ctrl + Alt + U** 即可解锁。右上角「设置」可以调整口令、快捷键、鼠标和触控板。紧急时按 **Ctrl + Alt + Del** 进入 Windows 安全界面。
3. 首页列出最近五次锁定或解锁。开启拍照后，锁定记录旁的「查看小猫」可查看当次照片。旧记录、拍照失败或清空后可能没有对应照片。
4. 最小化或关闭主窗口会收起到通知区域。右键猫爪图标可打开主界面或退出；图标也可能在任务栏的隐藏图标菜单里。

![首页示例](docs/screenshots/main-window.png)

## 隐私

拍照默认关闭。开启后，每次锁定会尝试拍一张照片。照片与活动记录只保存在当前 Windows 账户的本机目录；活动记录不保存输入内容。解锁口令作为本地设置保存，请勿使用账户密码。设置里可以看照片，清空前会要求确认。

## 文件校验与源码

此版本未签名，Windows 可能显示「未知发布者」。可用 `Get-FileHash .\CatPawLock.exe -Algorithm SHA256` 与版本页面公布的值核对。哈希用于核对文件，不能验证发布者身份。

在装有 .NET Framework 4.8 的 64 位 Windows 上，从源码目录运行 `.\build.ps1 -Test` 即可编译并执行测试，输出为 `dist\CatPawLock.exe`。加上 `-ScreenshotDemo` 可用示例数据生成界面截图。

本版本采用 [MIT 许可证](LICENSE)。
