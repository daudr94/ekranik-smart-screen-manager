# 自定义屏幕固件

[English](README.md) · [Polski](README.pl.md)

**此操作并非必需。** Auxel 完全支持原厂固件。本固件可接收压缩图像，切换主题只需零点几秒，而不是约两秒。

## 风险由您自行承担

- **原厂固件将永久消失。** 事先无法从芯片中备份，我们也没有可用于恢复的文件。
- 芯片不符、电路板不同或导线接错都可能损坏屏幕或 USB 接口。
- 您可能失去保修，厂商软件也可能无法再使用该屏幕。
- Auxel 作者对任何损坏概不负责。代码按 GPL-3.0 提供，不附带任何担保。

## 您的屏幕是否适用

我们只测试过**一块**电路板：Turing Smart Screen 3.5"，序列号 `USB35INCHIPSV2`，芯片 **CH552T**，显示控制器 **ILI9488**。

同一产品可能使用不同的电路板，Windows 中显示的名称无法区分。请打开外壳，与下方照片对比：

- 最大的芯片 U1 上印有 `CH552T`；
- 电路板上印有“Turing Smart Screen”，并有两个 USB-C 接口；
- 元件布局相同，R4 位于 U1 左侧。

**只要有任何不同，请勿刷写。** 这也包括 CH552G、CH551、CH554、其他品牌、XuanFang、UsbPCMonitor、Kipye 以及其他尺寸的屏幕。在不同的电路板上，下图标出的接触点可能是错误的。

Auxel 也能识别 ST7796 控制器，但仅在模拟器中测试过。

## 首次刷写

需要 [WCHISPStudio](https://www.wch.cn/downloads/WCHISPTool_Setup_exe.html)（Auxel 只使用随其安装的驱动）、两根 USB-C 数据线（其中一根带 USB-A 插头）和一小段细导线。

1. 安装 WCHISPStudio，并保持关闭。
2. 拔下屏幕，打开外壳，并**断开显示屏排线**。
3. 在 Auxel 中打开 **设置 → 屏幕固件 → 自定义屏幕固件…**（先在左下角打开**高级**），勾选确认项，然后点击 **刷写到屏幕**。Auxel 最多等待 5 分钟。
4. 按图连接。将导线按在 R4 右端和悬空插头**中间**两个触点之一上，然后把普通数据线插入电脑。约一秒后移开导线。

![接触位置](boot-zh.jpg)

5. Auxel 会检查芯片、刷写固件并显示结果。如果仍在等待，请拔下数据线，再试另一个中间触点。切勿接触外侧触点。
6. 拔下**两根**数据线，插回排线，再连接屏幕。Auxel 会识别显示屏，最多需要两分钟。如果屏幕仍为黑色，请在 **设置 → 屏幕** 中点击 **识别显示屏**。
7. 如果颜色不正确，请在 **设置 → 屏幕固件** 中尝试其他颜色方案。一切正常后再装回外壳。

### 如果 Auxel 无法完成

从同一窗口保存固件文件（即 [auxel-ekran.hex](auxel-ekran.hex)），关闭 Auxel 并使用 WCHISPStudio：选择 **E8051 USB MCUs**，按下表设置选项，勾选 **Automatic Download When Device Connect**，然后重复第 4 步。等待出现 **Succeed!**，再取消勾选自动下载。

| 选项 | 值 |
|---|---|
| Chip Serie / Chip Model | CH55x / CH552 |
| Dnld Port | USB |
| Object File1 | 保存的文件，勾选 |
| DataFlash File 及其他文件 | 不勾选 |
| **Download Cfg Pin** | **P3.6，请勿更改，否则可能无法再用此方法进入刷写模式** |
| Run The Target Program After Download、Clear DataFlash | 勾选 |
| 其他选项 | 保持不变 |

## 后续更新

**请勿卸载 WCHISPStudio。** Auxel 更新固件时需要使用其驱动。

1. 关闭 WCHISPStudio。
2. 在 Auxel 中打开 **设置 → 屏幕固件 → 自定义屏幕固件…**（先在左下角打开**高级**），点击 **刷写固件，版本 …**。无需打开外壳。
3. 在 Auxel 显示结果之前，请勿拔下屏幕。

Auxel 在擦除之前会检查芯片，写入后与文件比较，并将报告保存在 `%AppData%\Auxel`（`wgrywanie-….txt`）。

**如果新版本失败，Auxel 会自动恢复**到版本 2（[auxel-ekran-awaryjny.hex](auxel-ekran-awaryjny.hex)），该版本已在真实屏幕上验证。从版本 4 起，固件本身也会提供帮助：如果连续四次死机或无法通过 USB 连接，它会自动进入刷写模式。您也可以随时点击 **恢复到经过验证的版本**。原厂固件无法恢复。

如果失败，请保存固件文件，在 WCHISPStudio 中启用自动下载，然后在 Auxel 中点击 **进入刷写模式**。此时出现红色提示“configuration bits cannot be modified”属于正常情况。如果固件完全无法启动，仍可使用导线方法。

## 开发者说明

`fw.c` 是固件，`gen.py` 生成其中的高速循环，`build-firmware.sh` 使用 SDCC 编译。`emu.c` 和 `test.c` 模拟芯片、USB 和显示屏：`./emu fw.ihx 1 125` 会随机选择一种电路板布局，无误时输出 `BLEDOW: 0`。

显示屏信号线上拉至 3.3 V，而芯片使用 5 V 供电。固件只能将这些线拉低或释放，绝不能主动输出高电平。
