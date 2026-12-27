# SEGAio 迁移到原生 WinUI 3（C#）实施清单

> 冻结版本：`deprecated-flutter` 分支 @ `13e83e2`（Flutter + fluent_ui 最终版）。
> 迁移目标：原生 WinUI 3 (Windows App SDK) + C#，经 winapp CLI 0.9.0 / winui-* skills 0.10.0 构建。
> 原则：Rust 后端与数据格式不变，UI 层与业务逻辑重写；Flutter 版保留为回滚点。

## 0. 不动的部分（契约）

- [ ] `native/` Rust crate 原样保留：`rust_io.dll` C ABI（`rust_io_register_callback/start/stop/free_string`、`launcher_*`）经 P/Invoke 调用；如需补导出/头文件只做加法。
- [ ] 数据格式兼容：`data/projects.json`、`data/settings.json` 字段与语义不变（新版能直接读旧版数据）；游戏目录 `segatools.ini` 无损读写语义不变（保留注释/`;key=` 默认值/未知段）。
- [ ] 分发形态不变：便携数据目录（exe 同级 `data/`）、Inno Setup 安装包 + 便携 zip（Gravityless 同款 unpackaged 模式）、Authenticode 签名（`tool/sign.ps1` 与两个 Secret 名不变）。

## 1. Spike（半天–1天，go/no-go 决策点）

用 `winapp new` 建 WinUI3 空壳，先验证三件事，任一不成立就停下来重新评估：

- [ ] 壳：`MainWindow` 设默认尺寸约 1180×760（物理像素 × DPI），`NavigationView` 左侧四项（启动器/配置管理/Revealer/设置，默认选中设置）+ 底部状态栏；mica 背景（`DesktopAcrylicBackdrop`/`MicaBackdrop` 系统材质）。
- [ ] 渲染：Settings 页用 Toolkit `SettingsCard` 形态复刻一页，确认 ClearType/mica 质感达到预期（截图对比当前 Flutter 版）。
- [ ] 表单：`registry` 数据结构在 C# 里建成字段描述符模型，先只做 vfs + aime 两个 section 的动态渲染（TextBox/路径行/ToggleSwitch），确认"描述符驱动生成控件"路线成立。
- [ ] Revealer：Chusan 页用 Canvas 画一版（AIR×6 + slider 32 格），P/Invoke 调 `rust_io_start/stop` + 回调（线程回调经 `DispatcherQueue` 回主线程），无共享内存时显示等待态。
- [ ] 决策点：渲染质感 ✓ / FFI 回调顺畅 ✓ / 表单生成可行 ✓ → 进入全量；任一否 → 回滚到 Flutter 版继续维护。

工具：`winapp find-ui` 查样例（SettingsCard、NavigationView、AutoSuggestBox）、`winui-dev-workflow` 的 build/run 循环、`winui-design` 的尺寸与主题规则。

## 2. 核心层移植（无 UI，可独立测试）

- [ ] 工程结构：`src/SEGAio.App/`（WinUI3 应用）、`src/SEGAio.Core/`（逻辑类库）或单工程 `src/SEGAio/`；MVVM 用 CommunityToolkit.Mvvm（`winapp new` 模板默认）。
- [ ] 模型：`Project`（含 silent/auto 覆写）、`AppSettings`（含 segatoolsTag、双开关）、`GameType`/section/field 描述符全量移植自 `lib/config/registry.dart`（含 hodzero）。
- [ ] `IniReader`/`IniWriter`：无损解析与合并写入（含注释默认值、缓存+mtime 失效），xUnit 测试对应现有 Dart 测试（ini_reader/ini_writer/ini_cache 用例平移）。
- [ ] `ProjectStore`/`AppSettings`：内存缓存 + JSON 持久化（文件格式与 Flutter 版逐字段对齐，加往返测试）。
- [ ] `MinorMatcher`：dll 文件名 token → (variety, family, minor) 移植 + 测试平移。

## 3. 服务层移植

- [ ] `SegatoolsUpdater`：HttpClient 下载（进度）、zip 校验（registry 驱动的种类齐全 + README + 内层模板 + sha256 digest）、版本解析与 tag 记录、模板提取、本地 zip 更新。
- [ ] `ChuniioRsUpdater`：Gitea API 资产挑选（排除 linux 包）、下载解压、`version.txt` 记录、dll 聚类（双文件配对/单文件）。
- [ ] Launcher 引擎：`launcher_*` P/Invoke 多实例回调、行日志、退出事件；进程检测改用 `Process.GetProcessesByName`（不再 shell 调 tasklist/taskkill），daemon 清理同理。
- [ ] Revealer 桥：`GoRevealerBridge` 等价物——`rust_io_*` P/Invoke、JSON patch 解析（base64）、轮询配置（majorType 家族分发不变）。

## 4. 页面层（XAML）

按当前 Flutter 版的功能面逐页复刻，控件映射以 `winui-design` 的 reach-for-this 表为准：

- [ ] **Shell**：NavigationView（默认设置页）、受控展开/收起（`IsPaneOpen` + 自定义切换，规避 fluent_ui 那个坑的原生对应问题不存在）、底部状态栏（双版本+新版提示、项目数、Revealer 状态、点击跳转）。
- [ ] **Launcher**：项目卡列表、MAIN/SAT 实例行、状态徽标、日志面板（可展开、限高）、启动确认 ContentDialog（伴随/静默双开关 + 生效值显示）、伴随 Revealer=立即起 bridge + 首数据到达软跳转（5 秒 InfoBar 可取消，与现行语义一致）、游戏退出停 bridge、空状态 + CTA。
- [ ] **Config**：列表页（加载 segatools / 添加配置 / Test 三入口、行菜单含重跑 Setup 与覆写开关）、详情页（AutoSuggestBox 搜索、左侧 section 锚点导航 ≥900px、section 卡片可折叠+\[gun\] 等全部 section）、脏检测与离开守卫、Ctrl+S 保存、限宽 960；section 渲染器覆盖全部字段类型：文本/路径选择/开关/下拉/VK 扫描行/滑块行/IR 映射行/dinput 滑杆行等（以 Flutter 版 `lib/config/sections/` 为功能清单逐类对齐，不做子集）。
- [ ] **建配置向导**：单步 ContentDialog（路径自动检测种类、Setup 全量/增量勾选、未装 segatools 时内嵌下载）。
- [ ] **Revealer**：OptionBar（种类下拉 + dll 类型下拉 + 采样频率 + 调试等级，无自定义输入）、Chusan/Mu3/Mai2 三个 Canvas 页、ttyd 调试页。
- [ ] **Settings**：关于（SettingsCard 形态）、外观（主题/语言/材质）、启动行为（全局双开关）、数据管理、segatools 版本行（SettingsExpander 展开在线/本地更新与重置）。

## 5. 构建、打包与 CI

- [ ] 根目录 `build.ps1`（对标 Gravityless）：`dotnet publish` unpackaged win-x64（框架依赖或自包含在 spike 后定）→ 签名（复用 `tool/sign.ps1`，环境变量不变）→ Inno 编译（`setup.iss` 改为引用 publish 输出目录，版本号经 `/D` 注入）→ 便携 zip。
- [ ] `.github/workflows/ci.yml` build job 换工具链：setup-dotnet + Inno Setup 7（步骤不变）；构建命令换 `build.ps1`；测试门禁换 `dotnet test`；发布 job（publish.yml）结构与签名门禁不变，仅产物文件名对齐。
- [ ] `installer/setup.iss`：Source 指向 publish 输出；`MyAppVersion` 已可由 `/D` 覆盖，保持。
- [ ] README 与本清单状态同步更新。

## 6. Cutover 与清理

- [ ] 数据兼容验收：用现存 `projects.json`/`settings.json` 启动新版，列表与开关状态正确；对同一游戏目录做一次"Flutter 改 → 新版读 → 新版改回"，ini 无损往返无差异。
- [ ] 功能验收清单逐项过：启动弹窗三路径（静默/伴随匹配失败/成功跳转）、Revealer 手动开关、假共享内存数据到达跳转、配置全 section 保存往返、路径相对/绝对切换、测试配置导出、segatools 在线更新（新校验）、chuniio-rs 下载到回填。
- [ ] 删除 Flutter 遗留：`lib/`、`windows/`（Flutter runner）、`pubspec.*`、`tool/build_release.ps1`（被根 `build.ps1` 取代）、`rust_io.h` 若与新工程重复则保留 native 侧一份。
- [ ] `deprecated-flutter` 分支保持只读冻结；main 切到 WinUI3 后首个正式发布走 Publish 签名发版。

## 风险与对策

| 风险 | 对策 |
|---|---|
| Rust 回调在非 UI 线程，封送错误易崩 | Spike 阶段就验证 `DispatcherQueue.TryEnqueue` 全路径；字符串释放约定与 Dart 版一致（回调内即时转码） |
| WinApp SDK 运行时依赖影响分发 | unpackaged + 框架依赖时在安装包里带 .NET/WinApp SDK 引导，或自包含发布（体积换省心，spike 后定） |
| section 字段类型覆盖不全导致渲染器漏字段 | 以 Flutter 版 30 个 section 文件为验收清单逐类做，往返测试用真实模板（313 section）全量跑 |
| 渲染质感仍不及预期 | Spike 决策点拦截；不过再回滚，Flutter 版不受影响 |

## 工作量估计

Spike 半天–1 天；核心+服务移植 2–4 天；页面层 5–10 天；打包/CI/验收 1–2 天。合计约 2–3 周兼职节奏，或 1 周全职冲刺。

## 实施状态（2026-12-27）

- [x] Phase 1 Spike：通过（渲染质感 / P/Invoke 数据链 / 描述符表单三项均成立；假 Rustnithm 共享内存端到端点亮 AIR1）。
- [x] Phase 2 核心层：完成。`SEGAio.Core`（INI 无损读写含缓存、19 种类注册表全量平移、Project/AppSettings/ProjectStore 与 Flutter 版 JSON 格式双向兼容），xUnit 测试全量通过。
- [x] Phase 3 服务层：完成。SegatoolsUpdater（新校验链）、ChuniioRsUpdater、MinorMatcher 平移，测试通过。
- [x] Phase 4 页面层：完成。Launcher（确认弹窗/轮询/日志/伴随逻辑）、Config（列表+详情+测试页，62 section/415 字段描述符，脏守卫、锚点导航）、Revealer 三家族 Canvas 页 + 设置页（主题/材质真切换）。简化项见各页实现内注释（slider/touch 点击网格简化为 VK 行、aime 建卡未移植、Mai2 挖空近似、字段 tooltip/类别搜索建议未移植、VK 扫描为窗口一次性捕获）。
- [x] Phase 5 打包与 CI：根目录 `build.ps1`（复用 sign.ps1/Inno 发现逻辑）、`setup.iss` 改指 publish 输出、CI 换 .NET 工具链并保留双 workflow 骨架；本地 publish + zip + 直跑存活已验证。未推送，CI 远端验证待推送后进行。
- 后续调整（2026-12-27）：dev 阶段本地构建测试，日常推送不自动跑 CI；`ci.yml` 已去掉 push 触发，仅保留手动触发与 Publish 复用调用。安装器桌面快捷方式改指当前用户桌面（`{userdesktop}`，修复公共桌面写权限导致的 `IPersistFile::Save 0x80070005`，MyAppVersion 注入不变）。
- [x] Phase 6 Cutover（2026-12-28）：所有者验收后删除 Flutter 树（lib/windows/test/assets/pubspec 等），README 重写为 WinUI 版；Flutter 最终版保留在 `deprecated-flutter` 分支不再维护。首个签名正式版 `26.12.00` 已于 2026-12-27 发布。
- 生产化重构（2026-12-27）：DI 组合根（Microsoft.Extensions.DependencyInjection，App 静态 Services）、Revealer/Launcher 的 Shared 单例消除改为构造注入、Config/Settings 逻辑抽入 ViewModel（页面只留视图接线）、壳子改手动实例化页面并缓存、崩溃日志落数据目录 `logs/`、Core 文件日志（AppLog）。V1.0 发布（26.12.00）后追加图标替换（IO.svg 母图生成全套资产）。
