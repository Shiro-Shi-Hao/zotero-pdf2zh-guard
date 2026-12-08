using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Net.Sockets;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Windows.Forms;

namespace ZoteroPdf2zhGuard
{
    internal static class Program
    {
        private const string MutexName = "Global\\ZoteroPdf2zhGuard_SingleInstance_v2";

        [STAThread]
        private static void Main()
        {
            bool createdNew;
            using (var mutex = new Mutex(true, MutexName, out createdNew))
            {
                if (!createdNew)
                {
                    return;
                }

                Application.EnableVisualStyles();
                Application.SetCompatibleTextRenderingDefault(false);
                Application.Run(new GuardApplicationContext());
            }
        }
    }

    internal sealed class GuardConfig
    {
        public string ServerDir { get; set; }
        public string EnvTool { get; set; }
        public string CondaRoot { get; set; }
        public string CondaEnv { get; set; }
        public string PythonExe { get; set; }
        public string ServerArgs { get; set; }
        public string Host { get; set; }
        public int Port { get; set; }
        public string ZoteroExe { get; set; }
        public string ZoteroProcessName { get; set; }
        public int PollIntervalMs { get; set; }
        public int ExitGraceSeconds { get; set; }
        public int MaxRestartAttempts { get; set; }

        public GuardConfig()
        {
            ServerDir = string.Empty;
            EnvTool = "conda";
            CondaRoot = string.Empty;
            CondaEnv = "zotero-pdf2zh-server";
            PythonExe = string.Empty;
            ServerArgs = "--env_tool=conda --check_update=false";
            Host = "127.0.0.1";
            Port = 8890;
            ZoteroExe = string.Empty;
            ZoteroProcessName = "zotero";
            PollIntervalMs = 2000;
            ExitGraceSeconds = 3;
            MaxRestartAttempts = 3;
        }

        public static GuardConfig Load(string configPath, string baseDir)
        {
            var cfg = new GuardConfig();
            if (File.Exists(configPath))
            {
                var map = ParseIni(configPath);
                cfg.ServerDir = ExpandPath(Get(map, "server_dir", cfg.ServerDir), baseDir);
                cfg.EnvTool = Get(map, "env_tool", cfg.EnvTool).Trim().ToLowerInvariant();
                cfg.CondaRoot = ExpandPath(Get(map, "conda_root", cfg.CondaRoot), baseDir);
                cfg.CondaEnv = Get(map, "conda_env", cfg.CondaEnv).Trim();
                cfg.PythonExe = ExpandPath(Get(map, "python_exe", cfg.PythonExe), baseDir);
                cfg.ServerArgs = Get(map, "server_args", cfg.ServerArgs).Trim();
                cfg.Host = Get(map, "host", cfg.Host).Trim();
                cfg.Port = ParseInt(Get(map, "port", cfg.Port.ToString()), 8890, 1, 65535);
                cfg.ZoteroExe = ExpandPath(Get(map, "zotero_exe", cfg.ZoteroExe), baseDir);
                cfg.ZoteroProcessName = Get(map, "zotero_process_name", cfg.ZoteroProcessName).Trim();
                cfg.PollIntervalMs = ParseInt(Get(map, "poll_interval_ms", cfg.PollIntervalMs.ToString()), 2000, 500, 30000);
                cfg.ExitGraceSeconds = ParseInt(Get(map, "exit_grace_seconds", cfg.ExitGraceSeconds.ToString()), 3, 0, 60);
                cfg.MaxRestartAttempts = ParseInt(Get(map, "max_restart_attempts", cfg.MaxRestartAttempts.ToString()), 3, 0, 20);
            }

            // 自动探测未填写的常见路径
            if (string.IsNullOrWhiteSpace(cfg.ServerDir))
            {
                string siblingServer = Path.GetFullPath(Path.Combine(baseDir, @"..\server"));
                if (File.Exists(Path.Combine(siblingServer, "server.py")))
                {
                    cfg.ServerDir = siblingServer;
                }
            }

            if (string.IsNullOrWhiteSpace(cfg.ZoteroExe))
            {
                string[] zoteroCandidates =
                {
                    @"C:\Program Files\Zotero\zotero.exe",
                    @"C:\Program Files (x86)\Zotero\zotero.exe",
                    Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), @"Programs\Zotero\zotero.exe")
                };
                foreach (var candidate in zoteroCandidates)
                {
                    if (File.Exists(candidate))
                    {
                        cfg.ZoteroExe = candidate;
                        break;
                    }
                }
            }

            if (string.IsNullOrWhiteSpace(cfg.CondaRoot) && cfg.EnvTool == "conda")
            {
                string userProfile = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
                string[] condaCandidates =
                {
                    Path.Combine(userProfile, "anaconda3"),
                    Path.Combine(userProfile, "miniconda3"),
                    Path.Combine(userProfile, "miniforge3"),
                    @"C:\ProgramData\anaconda3",
                    @"C:\ProgramData\miniconda3"
                };
                foreach (var candidate in condaCandidates)
                {
                    if (File.Exists(Path.Combine(candidate, @"condabin\conda.bat")))
                    {
                        cfg.CondaRoot = candidate;
                        break;
                    }
                }
            }

            return cfg;
        }

        public string ResolveCondaEnvPath()
        {
            if (string.IsNullOrWhiteSpace(CondaRoot) || string.IsNullOrWhiteSpace(CondaEnv))
            {
                return string.Empty;
            }
            if (string.Equals(CondaEnv, "base", StringComparison.OrdinalIgnoreCase))
            {
                return CondaRoot;
            }
            if (Path.IsPathRooted(CondaEnv) && Directory.Exists(CondaEnv))
            {
                return CondaEnv;
            }
            return Path.Combine(CondaRoot, "envs", CondaEnv);
        }

        public string ResolvePythonExe()
        {
            if (!string.IsNullOrWhiteSpace(PythonExe))
            {
                return PythonExe;
            }

            if (EnvTool == "conda")
            {
                string envPath = ResolveCondaEnvPath();
                if (!string.IsNullOrWhiteSpace(envPath))
                {
                    return Path.Combine(envPath, "python.exe");
                }
            }

            if (!string.IsNullOrWhiteSpace(ServerDir))
            {
                string venvPython = Path.Combine(ServerDir, @".venv\Scripts\python.exe");
                if (File.Exists(venvPython))
                {
                    return venvPython;
                }
            }

            return "python.exe";
        }

        private static Dictionary<string, string> ParseIni(string path)
        {
            var result = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            foreach (string rawLine in File.ReadAllLines(path, Encoding.UTF8))
            {
                string line = rawLine.Trim();
                if (string.IsNullOrEmpty(line) || line.StartsWith("#") || line.StartsWith(";") || line.StartsWith("["))
                {
                    continue;
                }

                int idx = line.IndexOf('=');
                if (idx <= 0) continue;

                string key = line.Substring(0, idx).Trim();
                string value = line.Substring(idx + 1).Trim();
                if (value.Length >= 2 &&
                    ((value.StartsWith("\"") && value.EndsWith("\"")) ||
                     (value.StartsWith("'") && value.EndsWith("'"))))
                {
                    value = value.Substring(1, value.Length - 2);
                }

                result[key] = value;
            }
            return result;
        }

        private static string Get(Dictionary<string, string> map, string key, string defaultValue)
        {
            string val;
            return map.TryGetValue(key, out val) ? val : defaultValue;
        }

        private static string ExpandPath(string raw, string baseDir)
        {
            if (string.IsNullOrWhiteSpace(raw)) return string.Empty;
            string expanded = Environment.ExpandEnvironmentVariables(raw.Trim());
            if (!Path.IsPathRooted(expanded) && (expanded.StartsWith(".") || expanded.Contains("\\") || expanded.Contains("/")))
            {
                return Path.GetFullPath(Path.Combine(baseDir, expanded));
            }
            return expanded;
        }

        private static int ParseInt(string raw, int fallback, int min, int max)
        {
            int parsed;
            if (!int.TryParse(raw, out parsed)) return fallback;
            if (parsed < min) return min;
            if (parsed > max) return max;
            return parsed;
        }
    }

    internal sealed class GuardApplicationContext : ApplicationContext
    {
        private readonly string _launcherDir;
        private readonly string _configPath;
        private readonly string _exampleConfigPath;
        private readonly string _logFilePath;
        private readonly string _prevLogFilePath;

        private GuardConfig _config;
        private readonly NotifyIcon _trayIcon;
        private readonly ToolStripMenuItem _statusItem;
        private readonly ToolStripMenuItem _openWebItem;
        private readonly System.Windows.Forms.Timer _pollTimer;

        private Process _serverProcess;
        private StreamWriter _logWriter;
        private readonly object _syncLock = new object();

        private bool _attachedExternalServer;
        private DateTime? _zoteroExitedAt;
        private int _consecutiveCrashCount;
        private DateTime _nextRestartAllowedAt = DateTime.MinValue;
        private bool _isReady;
        private bool _isShuttingDown;

        [DllImport("kernel32.dll")]
        private static extern bool SetProcessWorkingSetSize(IntPtr proc, IntPtr min, IntPtr max);

        public GuardApplicationContext()
        {
            _launcherDir = AppDomain.CurrentDomain.BaseDirectory;
            _configPath = Path.Combine(_launcherDir, "config.ini");
            _exampleConfigPath = Path.Combine(_launcherDir, "config.example.ini");
            _logFilePath = Path.Combine(_launcherDir, "server.log");
            _prevLogFilePath = Path.Combine(_launcherDir, "server.prev.log");

            EnsureConfigExists();
            _config = GuardConfig.Load(_configPath, _launcherDir);

            _statusItem = new ToolStripMenuItem("状态：等待 Zotero 启动") { Enabled = false };
            _openWebItem = new ToolStripMenuItem(FormatWebMenuLabel(), null, (s, e) => OpenWebUi());

            var menu = new ContextMenuStrip();
            menu.Items.Add(_statusItem);
            menu.Items.Add(new ToolStripSeparator());
            menu.Items.Add(_openWebItem);
            menu.Items.Add("查看运行日志 (server.log)", null, (s, e) => OpenFileWithNotepad(_logFilePath, "暂无日志记录。\r\n"));
            menu.Items.Add("编辑配置文件 (config.ini)", null, (s, e) => OpenFileWithNotepad(_configPath, string.Empty));
            menu.Items.Add("重载配置并重启服务", null, (s, e) => ReloadAndRestartServer());
            menu.Items.Add("手动检查更新（打开终端）", null, (s, e) => OpenUpdateTerminal());
            menu.Items.Add(new ToolStripSeparator());
            menu.Items.Add("退出联动守护", null, (s, e) => ExitApplication());

            _trayIcon = new NotifyIcon
            {
                Icon = LoadTrayIcon(),
                Text = "Zotero PDF2zh：待机中",
                ContextMenuStrip = menu,
                Visible = false // Zotero 未运行时默认隐藏图标
            };
            _trayIcon.DoubleClick += (s, e) => OpenWebUi();

            _pollTimer = new System.Windows.Forms.Timer { Interval = _config.PollIntervalMs };
            _pollTimer.Tick += OnPollTick;
            _pollTimer.Start();

            OnPollTick(this, EventArgs.Empty);
        }

        private void EnsureConfigExists()
        {
            if (File.Exists(_configPath)) return;

            try
            {
                if (File.Exists(_exampleConfigPath))
                {
                    File.Copy(_exampleConfigPath, _configPath, false);
                }
            }
            catch
            {
                // 忽略复制异常，使用内存默认值继续运行
            }
        }

        private string FormatWebMenuLabel()
        {
            return string.Format("打开翻译进度页 ({0}:{1})", _config.Host, _config.Port);
        }

        private Icon LoadTrayIcon()
        {
            try
            {
                if (!string.IsNullOrWhiteSpace(_config.ZoteroExe) && File.Exists(_config.ZoteroExe))
                {
                    Icon extracted = Icon.ExtractAssociatedIcon(_config.ZoteroExe);
                    if (extracted != null) return extracted;
                }
            }
            catch
            {
                // 回退到默认系统图标
            }
            return SystemIcons.Application;
        }

        private void OnPollTick(object sender, EventArgs e)
        {
            if (_isShuttingDown) return;

            bool zoteroRunning = IsZoteroRunning();

            if (zoteroRunning)
            {
                _zoteroExitedAt = null;
                EnsureServerRunning();
            }
            else
            {
                _consecutiveCrashCount = 0;

                if (HasActiveManagedServer() || _attachedExternalServer || _trayIcon.Visible)
                {
                    if (_config.ExitGraceSeconds > 0)
                    {
                        if (_zoteroExitedAt == null)
                        {
                            _zoteroExitedAt = DateTime.UtcNow;
                            return;
                        }
                        if ((DateTime.UtcNow - _zoteroExitedAt.Value).TotalSeconds < _config.ExitGraceSeconds)
                        {
                            return;
                        }
                    }

                    StopManagedServer("检测到 Zotero 已关闭，自动停止翻译服务。");
                    _attachedExternalServer = false;
                    _isReady = false;
                    _zoteroExitedAt = null;

                    UpdateUiState(false, "待机中（等待 Zotero）");
                    TrimMemory();
                }
            }
        }

        private bool IsZoteroRunning()
        {
            Process[] procs = null;
            try
            {
                procs = Process.GetProcessesByName(_config.ZoteroProcessName);
                return procs.Length > 0;
            }
            catch
            {
                return false;
            }
            finally
            {
                if (procs != null)
                {
                    foreach (var p in procs)
                    {
                        try { p.Dispose(); } catch { }
                    }
                }
            }
        }

        private bool HasActiveManagedServer()
        {
            lock (_syncLock)
            {
                try
                {
                    return _serverProcess != null && !_serverProcess.HasExited;
                }
                catch
                {
                    return false;
                }
            }
        }

        private void EnsureServerRunning()
        {
            if (HasActiveManagedServer())
            {
                if (!_isReady && IsPortOpen(_config.Host, _config.Port))
                {
                    _isReady = true;
                    _consecutiveCrashCount = 0;
                    UpdateUiState(true, string.Format("运行中 ({0}:{1})", _config.Host, _config.Port));
                }
                return;
            }

            bool wasManagedExited = false;
            lock (_syncLock)
            {
                if (_serverProcess != null)
                {
                    wasManagedExited = true;
                    CleanupProcessHandlesLocked();
                }
            }

            if (wasManagedExited)
            {
                _isReady = false;
                _consecutiveCrashCount++;
                if (_consecutiveCrashCount > _config.MaxRestartAttempts)
                {
                    UpdateUiState(true, "服务异常退出（请右键查看日志或检查 config.ini）");
                    _trayIcon.ShowBalloonTip(
                        5000,
                        "Zotero PDF2zh 启动异常",
                        "翻译服务多次意外退出，请右键图标查看 server.log 或检查 config.ini。",
                        ToolTipIcon.Warning
                    );
                    _nextRestartAllowedAt = DateTime.MaxValue;
                    return;
                }
                _nextRestartAllowedAt = DateTime.UtcNow.AddSeconds(4);
                UpdateUiState(true, "服务异常退出，正在准备重试...");
                return;
            }

            // 端口已被外部手动启动的服务占用时，不重复启动也不干预外部进程
            if (IsPortOpen(_config.Host, _config.Port))
            {
                if (!_attachedExternalServer)
                {
                    _attachedExternalServer = true;
                    _isReady = true;
                    UpdateUiState(true, string.Format("运行中（外部已启动 :{0}）", _config.Port));
                }
                return;
            }

            _attachedExternalServer = false;
            if (DateTime.UtcNow < _nextRestartAllowedAt)
            {
                return;
            }

            StartManagedServer();
        }

        private void StartManagedServer()
        {
            string serverScript = string.IsNullOrWhiteSpace(_config.ServerDir)
                ? string.Empty
                : Path.Combine(_config.ServerDir, "server.py");
            string pythonExe = _config.ResolvePythonExe();

            if (string.IsNullOrWhiteSpace(_config.ServerDir) || !File.Exists(serverScript))
            {
                UpdateUiState(true, "未找到 server.py（请编辑 config.ini）");
                _trayIcon.ShowBalloonTip(
                    5000,
                    "请先配置 server_dir",
                    "未找到 server.py，请右键托盘图标打开 config.ini 填写路径后重载。",
                    ToolTipIcon.Info
                );
                _nextRestartAllowedAt = DateTime.MaxValue;
                return;
            }

            if (Path.IsPathRooted(pythonExe) && !File.Exists(pythonExe))
            {
                UpdateUiState(true, "未找到 python.exe（请编辑 config.ini）");
                _trayIcon.ShowBalloonTip(
                    5000,
                    "未找到 Python 环境",
                    "无法定位 " + pythonExe + "，请右键打开 config.ini 检查配置。",
                    ToolTipIcon.Warning
                );
                _nextRestartAllowedAt = DateTime.MaxValue;
                return;
            }

            try
            {
                lock (_syncLock)
                {
                    RotateLogLocked();

                    string args = "-u server.py";
                    if (!string.IsNullOrWhiteSpace(_config.ServerArgs))
                    {
                        args += " " + _config.ServerArgs;
                    }

                    var psi = new ProcessStartInfo
                    {
                        FileName = pythonExe,
                        Arguments = args,
                        WorkingDirectory = _config.ServerDir,
                        UseShellExecute = false,
                        CreateNoWindow = true,
                        RedirectStandardOutput = true,
                        RedirectStandardError = true,
                        RedirectStandardInput = true,
                        StandardOutputEncoding = Encoding.UTF8,
                        StandardErrorEncoding = Encoding.UTF8
                    };

                    InjectEnvironmentVariables(psi);

                    var proc = new Process { StartInfo = psi, EnableRaisingEvents = false };
                    proc.OutputDataReceived += (s, ev) => AppendLog(ev.Data);
                    proc.ErrorDataReceived += (s, ev) => AppendLog(ev.Data);

                    WriteGuardLog(string.Format("检测到 Zotero 运行，正在后台静默启动: \"{0}\" {1}", pythonExe, args));
                    proc.Start();

                    // 关闭 stdin 防止非交互模式下阻塞在 input()
                    try { proc.StandardInput.Close(); } catch { }

                    proc.BeginOutputReadLine();
                    proc.BeginErrorReadLine();

                    _serverProcess = proc;
                    _isReady = false;
                }

                UpdateUiState(true, string.Format("启动中 ({0}:{1})...", _config.Host, _config.Port));
            }
            catch (Exception ex)
            {
                WriteGuardLog("启动翻译服务失败: " + ex);
                _nextRestartAllowedAt = DateTime.UtcNow.AddSeconds(10);
                UpdateUiState(true, "启动失败（请查看 server.log）");
            }
        }

        private void InjectEnvironmentVariables(ProcessStartInfo psi)
        {
            psi.EnvironmentVariables["PYTHONUTF8"] = "1";
            psi.EnvironmentVariables["PYTHONIOENCODING"] = "utf-8";
            psi.EnvironmentVariables["PYTHONUNBUFFERED"] = "1";

            if (_config.EnvTool != "conda")
            {
                return;
            }

            string condaEnvPath = _config.ResolveCondaEnvPath();
            if (string.IsNullOrWhiteSpace(condaEnvPath))
            {
                return;
            }

            string existingPath = Environment.GetEnvironmentVariable("PATH") ?? string.Empty;
            var pathEntries = new List<string>
            {
                condaEnvPath,
                Path.Combine(condaEnvPath, @"Library\mingw-w64\bin"),
                Path.Combine(condaEnvPath, @"Library\usr\bin"),
                Path.Combine(condaEnvPath, @"Library\bin"),
                Path.Combine(condaEnvPath, "Scripts"),
                Path.Combine(condaEnvPath, "bin")
            };

            if (!string.IsNullOrWhiteSpace(_config.CondaRoot))
            {
                pathEntries.Add(Path.Combine(_config.CondaRoot, "condabin"));
                psi.EnvironmentVariables["CONDA_EXE"] = Path.Combine(_config.CondaRoot, @"Scripts\conda.exe");
                psi.EnvironmentVariables["CONDA_PYTHON_EXE"] = Path.Combine(_config.CondaRoot, "python.exe");
            }

            psi.EnvironmentVariables["PATH"] = string.Join(";", pathEntries) + ";" + existingPath;
            psi.EnvironmentVariables["CONDA_DEFAULT_ENV"] = _config.CondaEnv;
            psi.EnvironmentVariables["CONDA_PREFIX"] = condaEnvPath;
            psi.EnvironmentVariables["CONDA_SHLVL"] = "1";
        }

        private void StopManagedServer(string reason)
        {
            int pidToKill = -1;
            lock (_syncLock)
            {
                if (_serverProcess != null)
                {
                    try
                    {
                        if (!_serverProcess.HasExited)
                        {
                            pidToKill = _serverProcess.Id;
                        }
                    }
                    catch { }
                }
            }

            if (pidToKill > 0)
            {
                WriteGuardLog(reason + " (PID=" + pidToKill + ")");
                KillProcessTree(pidToKill);
            }

            lock (_syncLock)
            {
                CleanupProcessHandlesLocked();
            }
        }

        private void KillProcessTree(int pid)
        {
            try
            {
                var psi = new ProcessStartInfo
                {
                    FileName = "taskkill.exe",
                    Arguments = string.Format("/PID {0} /T /F", pid),
                    UseShellExecute = false,
                    CreateNoWindow = true
                };
                using (var killer = Process.Start(psi))
                {
                    if (killer != null)
                    {
                        killer.WaitForExit(5000);
                    }
                }
            }
            catch
            {
                try
                {
                    using (var p = Process.GetProcessById(pid))
                    {
                        p.Kill();
                    }
                }
                catch { }
            }
        }

        private void CleanupProcessHandlesLocked()
        {
            if (_serverProcess != null)
            {
                try { _serverProcess.Dispose(); } catch { }
                _serverProcess = null;
            }
            if (_logWriter != null)
            {
                try { _logWriter.Flush(); _logWriter.Dispose(); } catch { }
                _logWriter = null;
            }
        }

        private void RotateLogLocked()
        {
            if (_logWriter != null)
            {
                try { _logWriter.Dispose(); } catch { }
                _logWriter = null;
            }

            try
            {
                if (File.Exists(_logFilePath))
                {
                    if (File.Exists(_prevLogFilePath)) File.Delete(_prevLogFilePath);
                    File.Move(_logFilePath, _prevLogFilePath);
                }
            }
            catch { }

            _logWriter = new StreamWriter(
                new FileStream(_logFilePath, FileMode.Create, FileAccess.Write, FileShare.ReadWrite),
                new UTF8Encoding(false)
            )
            {
                AutoFlush = true
            };
        }

        private void AppendLog(string line)
        {
            if (line == null) return;
            lock (_syncLock)
            {
                try
                {
                    if (_logWriter != null)
                    {
                        _logWriter.WriteLine(line);
                    }
                }
                catch { }
            }
        }

        private void WriteGuardLog(string message)
        {
            AppendLog(string.Format("[Guard {0:yyyy-MM-dd HH:mm:ss}] {1}", DateTime.Now, message));
        }

        private bool IsPortOpen(string host, int port)
        {
            try
            {
                using (var client = new TcpClient())
                {
                    var result = client.BeginConnect(host, port, null, null);
                    bool success = result.AsyncWaitHandle.WaitOne(TimeSpan.FromMilliseconds(250));
                    if (!success) return false;
                    client.EndConnect(result);
                    return true;
                }
            }
            catch
            {
                return false;
            }
        }

        private void UpdateUiState(bool visible, string statusText)
        {
            _trayIcon.Visible = visible;
            _statusItem.Text = "状态：" + statusText;
            string tip = "Zotero PDF2zh：" + statusText;
            _trayIcon.Text = tip.Length > 63 ? tip.Substring(0, 63) : tip;
        }

        private void OpenWebUi()
        {
            try
            {
                Process.Start(new ProcessStartInfo
                {
                    FileName = string.Format("http://{0}:{1}/", _config.Host, _config.Port),
                    UseShellExecute = true
                });
            }
            catch { }
        }

        private void OpenFileWithNotepad(string filePath, string fallbackContent)
        {
            try
            {
                if (!File.Exists(filePath) && fallbackContent != null)
                {
                    File.WriteAllText(filePath, fallbackContent, new UTF8Encoding(false));
                }
                Process.Start(new ProcessStartInfo
                {
                    FileName = "notepad.exe",
                    Arguments = "\"" + filePath + "\"",
                    UseShellExecute = true
                });
            }
            catch { }
        }

        private void ReloadAndRestartServer()
        {
            _config = GuardConfig.Load(_configPath, _launcherDir);
            _pollTimer.Interval = _config.PollIntervalMs;
            _openWebItem.Text = FormatWebMenuLabel();
            _trayIcon.Icon = LoadTrayIcon();

            _consecutiveCrashCount = 0;
            _nextRestartAllowedAt = DateTime.MinValue;
            _attachedExternalServer = false;
            StopManagedServer("用户重载配置并重启翻译服务。");

            if (IsZoteroRunning())
            {
                StartManagedServer();
            }
        }

        private void OpenUpdateTerminal()
        {
            try
            {
                StopManagedServer("用户打开交互终端检查更新，先释放端口。");
                string cmd;
                if (_config.EnvTool == "conda" && !string.IsNullOrWhiteSpace(_config.CondaRoot))
                {
                    cmd = string.Format(
                        "/k call \"{0}\\condabin\\conda.bat\" activate {1} && cd /d \"{2}\" && python server.py --env_tool=conda",
                        _config.CondaRoot,
                        _config.CondaEnv,
                        _config.ServerDir
                    );
                }
                else
                {
                    cmd = string.Format(
                        "/k cd /d \"{0}\" && \"{1}\" server.py --env_tool={2}",
                        _config.ServerDir,
                        _config.ResolvePythonExe(),
                        _config.EnvTool
                    );
                }

                Process.Start(new ProcessStartInfo
                {
                    FileName = "cmd.exe",
                    Arguments = cmd,
                    UseShellExecute = true
                });
            }
            catch { }
        }

        private void TrimMemory()
        {
            try
            {
                GC.Collect();
                GC.WaitForPendingFinalizers();
                SetProcessWorkingSetSize(Process.GetCurrentProcess().Handle, (IntPtr)(-1), (IntPtr)(-1));
            }
            catch { }
        }

        private void ExitApplication()
        {
            _isShuttingDown = true;
            _pollTimer.Stop();
            _pollTimer.Dispose();
            StopManagedServer("用户退出联动守护程序。");
            _trayIcon.Visible = false;
            _trayIcon.Dispose();
            ExitThread();
        }
    }
}
