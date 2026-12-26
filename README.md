# SEGAio

Tools for SEGA-related I/O, based on Dniel97-segatools.

Windows 桌面工具（Flutter + Fluent UI），为 segatools 的 18 个游戏种类（chusan / mai2 / mu3 / chuni / idac / idz / ekt / sekito / diva / apm3 / carol / cm / cxb / fgo / kemono / mercury / swdc / tokyo）提供：

- **Config**：按 `lib/config/registry.dart` 中各种类定义的 section 列表，逐项编辑游戏目录下的 `segatools.ini`；保存为无损合并（`lib/shared/ini_writer.dart`），保留模板注释、注释默认值（`;key=value`）与未知 section/键。支持测试配置（导出到 `data/test/<VARIETY>_TEST.ini`）、绝对/相对路径切换、重置为模板默认值。Topbar「加载 segatools」可独立解压安装（setup 全量覆盖 / 增量只补缺失文件，可选顺带添加为项目），已建项目可「重跑 Setup（覆盖）」；`[chuniio]` section 可从 gitea 下载最新 chuniio-rs 并按设备填充 dll 路径。新建配置走单步向导（选目录自动检测种类 → 方式 → 命名）；编辑有未保存脏点指示与离开确认（Ctrl+S 保存），宽窗口下有左侧 section 锚点导航。
- **Launcher**：隐藏窗口运行 `launch.bat`（缺失时由 `lib/shared/launch_scripts.dart` 按 registry 的 `launchCmds` 生成，不覆盖已有 bat），支持主屏 + 卫星屏双实例并行，日志面板、游戏进程存活检测、退出自动清理 daemon。启动前确认 dialog（全局默认 + 项目级覆写，留空继承全局）：静默启动勾选后不再弹窗；伴随启动 Revealer 时，启动后 30 秒开始轮询共享内存并自动切换到 Revealer 页，游戏退出后自动停止读取（页面不切回）；Revealer 类型按 io dll 文件名自动匹配，失败弹窗提示且本次不启动。
- **Revealer**：Major = 种类（chusan/chuni/mu3/mai2），Minor = 具体 dll 类型（Rustnithm / LaveritaV2·V3 / TasollerV1·V2·Plus / Yubideck / Yuangeki / Ontroller / ADX·NDX·Maitroller），不允许自定义共享内存名。通过 Rust 后台线程轮询共享内存，实时显示 Chusan 家族的输入状态（原子层统一为 34 字节协议：`[test/service 标志, air 位图, slider×32]`）、Mu3（4 字节原样透传）、Mai2（5 字节原样透传），可切换到 ttyd 调试行。
- **Settings**：主题/语言/窗口材质、启动行为全局开关（静默启动 / 伴随启动 Revealer）；segatools.zip 在线/本地更新与版本管理（Settings 页），模板 INI 从 zip 中按种类提取。默认打开 Settings 页。底部状态栏常显 segatools / chuniio-rs 版本（含新版提示）、项目数与 Revealer 读取状态。跨页项目数据由 `ProjectStore` 单例统一，设置与 INI 读取带进程内缓存。

运行数据为便携式，保存在 exe 同级 `data/` 目录（`projects.json`、`settings.json`、`segatools.zip`、测试配置）。

## 架构

```
lib/
  main.dart               应用入口、主题/语言/材质、导航（Launcher / Config / Revealer / Settings）
  pages/                  launcher.dart / config.dart / settings.dart / dialogs.dart / import_dialog.dart
  config/
    registry.dart         18 个 GameType 定义：section 列表、launchCmds、serverProcessNames、gameProcess
    modify_page.dart      按 GameType 动态渲染各 section，triggerSaveAll() 收集并保存
    sections/             约 30 个 section widget（各自实现 ConfigSection：读 INI / getConfigData()）
    section_widget.dart   ConfigSection 接口 + VkKeyRow
    setting_field.dart    带 tooltip 与搜索高亮的字段行
  revealer/               RevealerPage + option/inject（协议解析）+ chusan/mu3/mai2 可视化
  services/
    app_settings.dart     settings.json 统一读写（主题/语言/材质/segatoolsVersion）
    segatools_updater.dart zip 下载/校验/模板提取
    chuniio_rs_updater.dart 经 Gitea API 查最新 release 并下载 chuniio-rs
  shared/
    ini_reader.dart       INI 解析（含 ;key=value 注释默认值）
    ini_writer.dart       无损 INI 合并写入
    bridge/               rust_io_ffi.dart（Revealer 回调）、launcher_ffi.dart（隐藏窗口执行）
native/                   Rust cdylib：lib.rs（共享内存轮询）+ launcher.rs（cmd 隐藏窗口多实例）+ chu/（Chusan 解析器）
installer/setup.iss       Inno Setup 安装脚本
tool/build_release.ps1    一键 Release 构建（Rust → Flutter → 可选安装包）
```

## 构建

前置：Flutter SDK（Dart ^3.10）、Rust（rustup，MSVC 工具链）。

```powershell
# 1) 构建 Rust DLL 并部署到项目根目录 rust_io.dll
./native/build_rust_io.ps1

# 2) 开发运行（rust_io.dll 须在项目根目录，工作目录为仓库根时可直接加载）
flutter run

# 3) Release（CMake POST_BUILD 会把根目录的 rust_io.dll 拷贝到 Release 输出）
./tool/build_release.ps1            # 或手动 flutter build windows --release
./tool/build_release.ps1 -Installer # 额外生成 Inno 安装包（需 ISCC.exe）
```

仅改 Dart 侧时根目录的 `rust_io.dll` 可直接复用；改 `native/` 后必须重跑第 1 步，否则 FFI 行为与 Dart 侧协议不一致。

## 测试

```powershell
flutter test     # INI 读写、Revealer 协议、Launcher bat 生成、模板覆盖（可选）
cargo test --manifest-path native/Cargo.toml
```

真实模板覆盖测试通过环境变量 `SEGAIO_TEMPLATES_DIR` 指定 segatools 模板目录，未设置时依次查找 `build/windows/x64/runner/Debug/data/segatools` 与仓库根 `data/segatools`，找不到则跳过（打印原因）。
