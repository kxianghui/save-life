# Save Life

[English](README.en.md)

一个轻量的 Windows 托盘常驻提醒工具：在中国法定工作日的工作时段内，按每条提醒各自的节奏弹出提醒卡片，或用默认浏览器打开指定网页/本地页面。

程序没有主窗口，常驻系统托盘，单实例运行；发布产物为**免安装的单个 exe**，双击即用。

## 功能

- **工作日感知**：按中国法定节假日与调休判定工作日——节假日不打扰，调休上班日照常提醒。节假日数据自动联网获取（[holiday-cn](https://github.com/NateScarlet/holiday-cn) 公开数据）并缓存；离线或获取失败时使用上次缓存，无缓存则退化为周一至周五。可在基础设置的「节假日判断」开关中关闭，关闭后每天在时段内都提醒。
- **每条提醒独立节奏**：每条提醒有自己的间隔（默认 30 分钟），各自独立计时，可同时到点；保存时校验间隔必须大于 0 且小于工作时段长度。
- **两种动作**：
  - **弹窗**：屏幕右下角置顶卡片，不抢占焦点，多条同时触发时自动堆叠；可选提示音和自动关闭秒数（0 = 手动关闭）。每条提醒可在编辑弹框中单独设置「弹框自动关闭」覆盖基础设置（`-1` = 沿用基础设置，`0` = 不自动关闭）。
  - **打开网页**：用默认浏览器打开 URL 或本地文件/页面路径；可设置「打开前需点击确认」（弹框显示按钮）或「到点自动打开」。
- **错过即丢弃**：睡眠、关机、暂停、工作时段外或非工作日期间错过的触发点不补发，恢复后重新计时，不会出现补弹风暴。
- **全局设置**：工作时段（默认 08:30–17:30）、弹框自动关闭（默认 0 秒，即手动关闭）、节假日判断（默认开启）、弹窗提示音（默认关闭）、开机自启；基础设置中的折叠区默认展开，可点击右上角按钮收起；设置窗口固定高度，提醒卡片随条目数收缩，最多显示 4 行提醒（超过出现滚动条），收起基础设置后最多显示 5 行。
- **托盘控制**：右键托盘图标可暂停/继续、打开设置、退出；双击打开设置。

## 运行环境

- Windows 10 1809+ / Windows 11（x64）
- 发布版为自包含单文件，**无需安装 .NET 运行时**
- 需要联网获取节假日数据（获取失败自动降级，不影响提醒）

## 下载与使用

1. 从 Releases 下载 `SaveLife.exe`，双击运行（未签名的 exe 首次运行可能被 SmartScreen 拦截，选择「更多信息 → 仍要运行」即可）。
2. 程序启动后常驻托盘，不显示主窗口；右键或双击托盘图标打开设置。
3. 在设置里维护工作时段和提醒列表，保存后即时生效。
4. 退出请使用托盘菜单里的「退出」。

### 配置与数据

全部数据保存在 `%APPDATA%\SaveLife\`：

| 文件 | 说明 |
|---|---|
| `config.json` | 提醒配置（工作时段、提醒列表、弹窗设置等） |
| `state.json` | 运行状态（暂停状态等） |
| `holidays\<年份>.json` | 节假日数据缓存 |

开机自启写入 `HKCU\Software\Microsoft\Windows\CurrentVersion\Run\SaveLife`，指向当前 exe 路径。如果移动了 exe 位置，在设置里重新开关一次「开机自启」即可。

## 构建

需要 [.NET 10 SDK](https://dotnet.microsoft.com/download)。

```bash
# 构建
dotnet build SaveLife.slnx

# 运行单元测试
dotnet test SaveLife.slnx

# 发布自包含单 exe（输出到 dist\SaveLife.exe，约 75 MB）
dotnet publish src/SaveLife/SaveLife.csproj -c Release -p:PublishProfile=win-x64-single-file
```

发布配置位于 `src/SaveLife/Properties/PublishProfiles/win-x64-single-file.pubxml`：自包含、单文件、内嵌压缩、不生成 pdb。

## 项目结构

```
src/SaveLife/
  App.xaml(.cs)          应用入口与单实例守护
  Themes/                设计令牌、控件样式、图标资源
  Tray/                  托盘控制器、开机自启注册
  UI/                    设置窗口、提醒弹窗、托盘菜单及自定义控件
  Services/              调度器、配置存储、节假日服务、动作分发
  Models/                配置与状态模型
tests/SaveLife.Tests/    单元测试（xUnit）
```

## 第三方数据

工作日判定依赖 [NateScarlet/holiday-cn](https://github.com/NateScarlet/holiday-cn) 提供的中国节假日公开数据，通过 jsDelivr CDN 获取，失败时回退到 raw.githubusercontent。

## License

[MIT](LICENSE)
