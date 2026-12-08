<div align="center">

# 安娜桌宠 · Ana Desktop Pet

一个常驻 Windows 桌面的 Q 版安娜。打字时，她会敲自己的键盘；按技能键时，她会在桌面上演出纳米激素、生物手雷和睡眠针。

[下载最新版](https://github.com/Yeeexiu/AnaDesktopPet/releases/latest) · [查看更新记录](https://github.com/Yeeexiu/AnaDesktopPet/releases)

![安娜桌宠的三段技能动画](docs/skills.gif)

</div>

## 下载与运行

1. 打开 [Releases](https://github.com/Yeeexiu/AnaDesktopPet/releases)，下载最新版本下的 `AnaDesktopPet-v*.exe`。
2. 双击运行，并确认 Windows 的管理员权限提示。程序支持 Windows 10/11 和 .NET Framework 4.8，素材已内嵌在单个 EXE 中。
3. 右键安娜或双击系统托盘图标，打开设置。升级前先从托盘退出正在运行的旧版。

在《守望先锋》中使用时，可选择无边框窗口，并在桌宠设置中启用置顶和全屏兼容。桌宠可拖到游戏所在的屏幕，点击穿透可把鼠标点击交给游戏。

## 操作

| 操作 | 效果 |
| --- | --- |
| 普通按键 | 在四个敲键姿势之间逐次切换，支持字母键提示 |
| **Q** | 从袖口给拔刀的源氏注入纳米激素 |
| **E** | 抛出生物手雷 |
| **Shift** | 发射睡眠针，让铁拳倒下 |
| 左键单击 / 拖动 | 显示一条可编辑的台词 / 移动桌宠 |
| **Ctrl + Alt + F10** | 显示或隐藏桌宠 |

设置包含独立的人物与六边形比例、透明度、台词、点击穿透、开机启动和检查更新。界面提供跟随系统、简体中文、繁體中文、English、日本語和 한국어。

## 从源码构建

在 64 位 Windows 上，在项目根目录运行：

```powershell
powershell.exe -NoProfile -STA -ExecutionPolicy Bypass -File .\Build.ps1 -Verify
powershell.exe -NoProfile -STA -ExecutionPolicy Bypass -File .\Build.ps1
```

第一条运行本地验证。第二条生成发行用的 `AnaDesktopPet.exe`。

## 发版

发布前检查 `UpdateRepository.txt`。更新按钮通过该文件中内置的仓库名查询 GitHub 的正式发布。小改动递增版本号最后一位，并在 GitHub Releases 建立同名标签，例如 `v1.0.19`。把构建的 EXE 重命名为 `AnaDesktopPet-v1.0.19.exe` 后上传为发布附件。

默认设置位于 `DefaultSettings.xml`。更换分享用默认配置时，可以在这里调整默认台词、比例和桌宠位置。本机设置保存在用户的应用数据目录。

## 关于

这是非官方同人项目。角色与技能设计来自暴雪娱乐的《守望先锋》。桌宠互动受到 [KuroCat](https://github.com/qianyiai/KuroCat) 启发。

