# 奶蛙鼠标指针

为 Windows 10 及以上系统准备的 17 种奶蛙指针。快速甩动可让鼠标指针临时放大，方便定位鼠标指针在屏幕上的位置。

**图片来源于小红书博主 @豆冻球，本项目开源已获原作者授权。**

[下载 Windows 一键安装包](https://github.com/richardyuan-0403/milkfrog-cursor/releases/latest/download/MilkFrogCursor-Setup.exe) · [版本与校验值](https://github.com/richardyuan-0403/milkfrog-cursor/releases)

![奶蛙的 17 种 Windows 指针样式](docs/cursors.png)

## 安装与使用

1. 双击 `MilkFrogCursor-Setup.exe`。保留「安装时使用奶蛙外观」的勾选，点击「一键安装奶蛙指针」。如果想保留现有主题，取消该勾选再安装即可。
2. 按需开启「甩动放大」。单独快速来回甩动鼠标，指针会短暂放大到 3 倍，停下后平滑缩回。点击、拖拽、滚动或按键时会暂停识别。
3. 安装后从开始菜单打开「奶蛙鼠标指针」。甩动开关立即生效并记住选择，开启后随 Windows 登录启动。点击「恢复 Windows 默认指针」可单独切换回系统默认外观。

程序按当前 Windows 用户安装。要卸载，可在 Windows 设置的「应用」中找到「奶蛙鼠标指针」。

![安装界面及独立的甩动放大开关](docs/manager.png)

## 从源码构建

在 Windows 上准备 .NET Framework 4.x 自带的 C# 编译器和 NSIS 3 Unicode。仓库已包含构建需要的指针文件与图标。在项目根目录的 PowerShell 中运行以下命令。

```powershell
powershell.exe -NoProfile -ExecutionPolicy RemoteSigned -File .\build.ps1
```

如使用便携版 NSIS，可显式传入编译器位置。

```powershell
powershell.exe -NoProfile -ExecutionPolicy RemoteSigned -File .\build.ps1 -MakeNsis 'D:\Tools\NSIS\Bin\makensis.exe'
```

安装包生成在 `dist/MilkFrogCursor-Setup.exe`，脚本同时输出其 SHA-256 校验值。

| 路径 | 内容 |
| --- | --- |
| `src/` | C# 管理界面、系统指针设置、甩动检测和缩放动画 |
| `installer/` | NSIS 安装与卸载脚本 |
| `assets/` | 两张透明图集、17 个多尺寸指针、程序图标和界面预览素材 |
| `tools/` | 根据图集生成指针、点击热点、图标和预览图的工具 |

要修改图稿，可编辑 `assets/atlases/` 下的两张 PNG。使用 Node.js 20.9 或更高版本，在项目根目录运行以下命令，再执行构建脚本。

```powershell
npm ci --prefix tools
npm --prefix tools run cursors
```

## 许可与署名

程序源码和构建脚本采用 MIT 许可证。奶蛙图片及其指针、图标、预览图按原作者对本项目的授权使用。[代码许可证](LICENSE) · [图片来源与授权说明](NOTICE.txt)
