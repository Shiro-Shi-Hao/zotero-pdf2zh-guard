# Zotero PDF2zh Guard

> 第三方开源插件 [guaguastandup/zotero-pdf2zh](https://github.com/guaguastandup/zotero-pdf2zh) 的 Windows 无感联动启动器。

告别每次翻译论文都要手动点 `.bat` 批处理、满屏留着黑色命令行窗口的麻烦。**Zotero PDF2zh Guard** 是一个极轻量的原生 Windows 后台守护程序（编译后仅 ~18 KB，零额外运行时依赖）：

- **随 Zotero 自动启停**：打开 Zotero 时自动后台静默启动 `server.py`（无黑框）；关闭 Zotero 约 3 秒后自动终止服务及其子进程树，平时不占内存。
- **动态系统托盘图标**：Zotero 未运行时完全隐身不打扰；Zotero 运行期间在右下角显示托盘图标，双击打开翻译进度页（`http://127.0.0.1:8890/`），右键可查看实时日志、编辑配置、热重载重启或打开终端检查更新。
- **开箱兼容 Conda / uv / venv**：通过简洁的 `config.ini` 配置即可适配任意本地目录与环境工具，自动设置 UTF-8 输出避免中文/Emoji 日志崩溃，并屏蔽非交互模式下的 `input()` 卡死。
- **冲突保护与异常自恢复**：若端口已被手动启动的服务占用，不会重复拉起也不会误杀；服务意外崩溃时自动有限重试并在多次失败后弹出托盘提醒。
- **零侵入设计**：完全独立于原插件与服务端代码，无需修改 `zotero-pdf2zh` 任何源文件。

---

## 前置要求

- Windows 10 / 11（自带 .NET Framework 4.x，无需安装 Visual Studio 或额外运行库）
- 已按官方说明配置好 [zotero-pdf2zh](https://github.com/guaguastandup/zotero-pdf2zh) 插件及本地 `server.py` 环境

---

## 快速上手

### 1. 获取并编译程序

克隆或下载本仓库后，双击运行 [`scripts/build.bat`](scripts/build.bat)：

```bat
scripts\build.bat
```

脚本会直接调用 Windows 内置的 `.NET Framework 4.x` 编译器 (`csc.exe`)，在仓库根目录生成 `ZoteroPdf2zhGuard.exe`。

### 2. 配置 `config.ini`

复制仓库根目录的 [`config.example.ini`](config.example.ini) 并重命名为 `config.ini`，按本机实际路径修改：

```ini
[Guard]
# zotero-pdf2zh 的 server.py 所在目录
server_dir = C:\zotero-pdf2zh\server

# 环境管理模式：conda / uv / auto
env_tool = conda

# Conda 安装根目录与环境名（仅 conda 模式需要）
conda_root = %USERPROFILE%\anaconda3
conda_env = zotero-pdf2zh-server

# 如使用 uv / venv / 自定义 Python，可直接填写 python_exe（优先生效）
python_exe =

# 传给 server.py 的启动参数
server_args = --env_tool=conda --check_update=false

host = 127.0.0.1
port = 8890
```

> 提示：若使用 `uv` 或普通 `venv`，只需将 `env_tool = uv`（或 `auto`）、填好 `python_exe`（或留空以自动探测 `server_dir\.venv\Scripts\python.exe`），并把 `server_args` 改为 `--env_tool=uv --check_update=false` 即可。

### 3. 启用开机自启

双击运行 [`scripts/install-autostart.bat`](scripts/install-autostart.bat)，脚本会：
1. 将 `ZoteroPdf2zhGuard.exe` 写入当前用户开机自启（`HKCU\Software\Microsoft\Windows\CurrentVersion\Run`）；
2. 立即在后台启动守护程序。

以后只需像平时一样直接打开 Zotero 即可翻译论文，再也不用手动点批处理文件。

### 4. 卸载 / 停用

双击运行 [`scripts/uninstall-autostart.bat`](scripts/uninstall-autostart.bat)，即可一键停止守护进程并移除开机自启项。

---

## 托盘菜单说明（仅在 Zotero 运行时显示）

| 操作 | 说明 |
| --- | --- |
| **双击图标** | 在浏览器打开 `http://127.0.0.1:8890/` 翻译进度监控页 |
| **查看运行日志 (server.log)** | 使用记事本打开完整 UTF-8 启动与翻译日志 |
| **编辑配置文件 (config.ini)** | 快速打开并修改本地配置 |
| **重载配置并重启服务** | 重新读取 `config.ini` 并重启后台 `server.py` |
| **手动检查更新（打开终端）** | 临时释放端口并打开可见终端运行原版 `server.py`，方便手动交互更新 |
| **退出联动守护** | 停止后台翻译服务并退出守护程序 |

---

## 常见问题

**Q：如何确认翻译服务已经随 Zotero 正常启动？**  
打开 Zotero 后等待数秒，鼠标悬停在右下角托盘图标上，状态会从 `启动中` 变为 `运行中 (127.0.0.1:8890)`；也可以右键查看 `server.log`。

**Q：我想更新 `zotero-pdf2zh` 服务端版本怎么办？**  
右键托盘图标选择「手动检查更新（打开终端）」，程序会自动释放 8890 端口并拉起原版交互式命令行窗口完成更新。

**Q：如何排查翻译失败原因？**  
所有终端标准输出与错误输出都按 UTF-8 保存在程序同目录的 `server.log`（上一次运行的日志自动轮转为 `server.prev.log`），右键托盘图标即可直接查看。

---

## 致谢与声明

- 本项目为 [guaguastandup/zotero-pdf2zh](https://github.com/guaguastandup/zotero-pdf2zh) 的第三方配套工具，与原项目无隶属关系，仓库内不包含原项目任何代码。
- 本项目采用 [MIT License](LICENSE) 开源。
