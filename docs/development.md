# 开发、测试与发布

## 目录

| 文件 | 用途 |
| --- | --- |
| `src/Program.cs` | 程序入口、单实例唤回和诊断参数 |
| `src/Widget.cs` | 主窗口、菜单、设置持久化、行情刷新与分时图 |
| `src/Actions.cs` | 搜索、自选维护和个股详情 |
| `src/Market.cs` | 市场代码识别、行情接口、搜索和分时数据解析 |
| `src/Display.cs` | 透明度、鼠标穿透、热键和托盘交互 |
| `src/Cats.cs`、`src/Reactions.cs`、`src/Skins.cs` | 角色、台词、动画和主题 |
| `src/Diagnostics.cs` | 联网与显示自检 |
| `assets/cats/` | 三张基本形象和三张表情图集，编译时嵌入 EXE |
| `tests/Smoke.cs` | 离线检查与模拟行情预览，不编入发布程序 |

## 本地构建

在项目根目录执行。只编译时省略开关。

```powershell
.\build.ps1
.\build.ps1 -Test -Package
```

脚本优先使用系统目录中的 Framework64 编译器，必要时回退到 Framework。编译器路径为 `Microsoft.NET\Framework64\v4.0.30319\csc.exe` 或对应的 32 位路径。构建目标为 AnyCPU，推荐 .NET Framework 4.8。

离线检查不访问行情服务。它会验证代码解析、价格格式、60 句看盘台词、27 句互动台词、21 个角色姿态、自选增删排序、配置回读，并在 `artifacts/smoke/` 生成模拟行情截图。更新 README 时，只选取这个目录中的五张预览图。联网测试生成的截图包含实际行情，不用于项目展示。

## 手动集成检查

这些检查使用单独的测试配置，输出日志和截图。请在已登录的 Windows 桌面中执行。显示检查会短暂显示测试窗口，测试鼠标命中状态并尝试注册快捷键。

```powershell
.\build.ps1
New-Item -ItemType Directory -Force -Path artifacts\integration | Out-Null
Copy-Item -LiteralPath dist\StockWatch.exe -Destination artifacts\integration
foreach ($flag in '--check', '--check-display') {
    $process = Start-Process -FilePath .\artifacts\integration\StockWatch.exe -ArgumentList $flag -PassThru -Wait
    if ($process.ExitCode -ne 0) { throw "Failed $flag" }
}
Get-Content -Encoding UTF8 artifacts\integration\check.log, artifacts\integration\display-check.log
```

- `--check` 访问腾讯和新浪，检查行情、分时、名称与拼音搜索、自选变更、设置和猫咪交互。第三方接口中断、返回数据变化或网络限制都可能影响结果。
- `--check-display` 检查透明度、穿透前后的鼠标命中、配置持久化和快捷键注册状态。若热键被占用，可在托盘菜单切换穿透。

## 发布

GitHub Actions 在 Windows 上执行离线检查并上传构建产物，不会自动创建 Release。手动发布前请确认两个集成检查通过，并复核 ZIP 的内容。

- `dist/StockWatch-Windows.zip` 只含 `StockWatch.exe` 和 `使用说明.txt`。
- `dist/StockWatch-Windows.zip.sha256` 用于比对文件完整性。可用 `Get-FileHash .\dist\StockWatch-Windows.zip -Algorithm SHA256` 查看本地摘要。
- 将上述两个文件作为同一次 Release 的附件。不要上传自选配置、日志、含真实行情的自检截图或本机工作目录。
