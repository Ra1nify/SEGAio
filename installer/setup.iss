; SEGAio — Inno Setup 安装脚本
; 使用前先执行 flutter build windows --release，然后运行本脚本

#define MyAppName "SEGAio"
#ifndef MyAppVersion
#define MyAppVersion "2.0.0"
#endif
#define MyAppPublisher "C-F0x"
#define MyAppURL "https://github.com/C-F0x/SEGAIO"
#define MyAppExeName "SEGAio.exe"

; 构建产物路径 — 根据实际 flutter build 输出调整
#define BuildDir "..\build\windows\x64\runner\Release"
#define ProjectRoot ".."

[Setup]
AppId={{B8F4A3D2-1E5C-4A7B-9D6F-8C3E2A1B5F7D}
AppName={#MyAppName}
AppVersion={#MyAppVersion}
AppPublisher={#MyAppPublisher}
AppPublisherURL={#MyAppURL}
DefaultDirName={autopf}\{#MyAppName}
DefaultGroupName={#MyAppName}
DisableProgramGroupPage=yes
; 便携模式 — 数据存储在安装目录下
PrivilegesRequired=lowest
OutputDir=.
OutputBaseFilename=SEGAio-Setup-{#MyAppVersion}
SetupIconFile={#ProjectRoot}\windows\runner\resources\app_icon.ico
Compression=lzma
SolidCompression=yes
WizardStyle=modern
; 安装后让用户能看到目录内的所有文件（不隐藏）
UninstallDisplayIcon={app}\{#MyAppExeName}

[Languages]
Name: "chinesesimplified"; MessagesFile: "compiler:Languages\ChineseSimplified.isl"
Name: "english"; MessagesFile: "compiler:Default.isl"

; WinUI3 unpackaged 发布输出（build.ps1 用 /DPublishDir 注入；源目录不入仓库）
#ifndef PublishDir
#define PublishDir "..\artifacts\win-x64"
#endif

[Files]
; dotnet publish 全部输出（exe + WinAppSDK 运行时 + rust_io.dll 等）
Source: "{#PublishDir}\*"; DestDir: "{app}"; Flags: ignoreversion recursesubdirs createallsubdirs

[Icons]
Name: "{group}\{#MyAppName}"; Filename: "{app}\{#MyAppExeName}"
Name: "{group}\{cm:UninstallProgram,{#MyAppName}}"; Filename: "{uninstallexe}"
Name: "{commondesktop}\{#MyAppName}"; Filename: "{app}\{#MyAppExeName}"; Tasks: desktopicon

[Tasks]
Name: "desktopicon"; Description: "{cm:CreateDesktopIcon}"; GroupDescription: "{cm:AdditionalIcons}"

[Run]
Filename: "{app}\{#MyAppExeName}"; Description: "{cm:LaunchProgram,{#MyAppName}}"; Flags: nowait postinstall skipifsilent

[UninstallRun]
; 卸载时询问是否删除便携数据
Filename: "{cmd}"; Parameters: "/C rmdir /S /Q ""{app}\data"""; Flags: runhidden; RunOnceId: "CleanData"
