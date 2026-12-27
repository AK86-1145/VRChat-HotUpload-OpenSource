using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Windows.Forms;

namespace VrcAutoLoader;

internal sealed class MainForm : Form
{
    private const string LoaderTitle = "VRC热上传更新器 V1.4.1 — 适配 V1.4.1 热上传客户端";
    private readonly TextBox _targetBox = new() { Dock = DockStyle.Fill };
    private readonly Button _browseBtn = new() { Text = "浏览...", AutoSize = true };
    private readonly Button _loadBtn = new() { Text = "一键加载热上传 V1.4.1 并启动", AutoSize = true, BackColor = Color.FromArgb(190, 235, 200), Font = new Font("Microsoft YaHei UI", 10F, FontStyle.Bold) };
    private readonly TextBox _log = new() { Multiline = true, ReadOnly = true, ScrollBars = ScrollBars.Vertical, Dock = DockStyle.Fill, BackColor = Color.FromArgb(25, 28, 34), ForeColor = Color.FromArgb(210, 230, 210), Font = new Font("Consolas", 10F) };
    private readonly Label _status = new() { Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleLeft };

    public MainForm()
    {
        Text = LoaderTitle;
        Width = 900;
        Height = 580;
        MinimumSize = new Size(760, 480);
        StartPosition = FormStartPosition.CenterScreen;
        Font = new Font("Microsoft YaHei UI", 9.5F);

        var header = new Panel { Dock = DockStyle.Top, Height = 70, Padding = new Padding(14, 10, 14, 4), BackColor = Color.FromArgb(35, 60, 90) };
        var title = new Label { Text = "VRC热上传更新器 V1.4.1 · 自动加载器（已适配 V1.4.1）", ForeColor = Color.White, Font = new Font("Microsoft YaHei UI", 14F, FontStyle.Bold), AutoSize = true, Location = new Point(14, 9) };
        var sub = new Label { Text = "更新器已适配 V1.4.1 · 内置原始 V1.4.1 热上传负载（10 个，含 EOSSDK / 注入 DLL / Injector）· 自动覆盖 · SHA-256 校验 · 启动主程序", ForeColor = Color.FromArgb(205, 225, 245), AutoSize = true, Location = new Point(17, 42) };
        header.Controls.Add(title);
        header.Controls.Add(sub);

        var targetPanel = new TableLayoutPanel { Dock = DockStyle.Top, Height = 46, ColumnCount = 3, Padding = new Padding(14, 8, 14, 4) };
        targetPanel.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 150));
        targetPanel.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        targetPanel.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 90));
        targetPanel.Controls.Add(new Label { Text = "便携包目录：", Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleLeft }, 0, 0);
        targetPanel.Controls.Add(_targetBox, 1, 0);
        _browseBtn.Dock = DockStyle.Fill;
        targetPanel.Controls.Add(_browseBtn, 2, 0);

        var actionPanel = new FlowLayoutPanel { Dock = DockStyle.Top, Height = 50, Padding = new Padding(14, 6, 14, 4), AutoScroll = true };
        actionPanel.Controls.Add(_loadBtn);
        actionPanel.Controls.Add(new Label { Text = "加载前会自动关闭旧版 VrcModelRipper；请先退出正在运行的 VRChat。", AutoSize = true, Padding = new Padding(12, 9, 0, 0), ForeColor = Color.DimGray });

        var statusPanel = new Panel { Dock = DockStyle.Bottom, Height = 30, BackColor = SystemColors.ControlLight };
        statusPanel.Controls.Add(_status);
        _status.Text = "就绪";

        var logPanel = new Panel { Dock = DockStyle.Fill, Padding = new Padding(14, 4, 14, 6) };
        logPanel.Controls.Add(_log);

        Controls.Add(logPanel);
        Controls.Add(statusPanel);
        Controls.Add(actionPanel);
        Controls.Add(targetPanel);
        Controls.Add(header);

        _browseBtn.Click += (_, _) => BrowseTarget();
        _loadBtn.Click += (_, _) => LoadAndRun();

        Load += (_, _) =>
        {
            string found = FindExistingInstall();
            _targetBox.Text = found;
            AppendLog("VRC热上传更新器 V1.4.1 自动加载器已启动（已适配 V1.4.1 热上传客户端）");
            AppendLog("内置文件：VrcModelRipper.exe / .dll / .pdb / deps.json / runtimeconfig.json / Injector.exe");
            AppendLog("          dll\\nativebridge.dll / dll\\nativebridge-v2.dll / eos\\EOSSDK-Win64-Shipping.dll / eos\\libwinpthread-1.dll");
            if (found.Length > 0) AppendLog("已自动定位便携包目录：" + found);
            else
            {
                AppendLog("未自动找到已有便携包，请点“浏览...”选择包含 VrcModelRipper.exe 和 .NET 运行库的目录。");
                _status.Text = "请选择便携包目录";
            }
        };
    }

    private void AppendLog(string line)
    {
        if (InvokeRequired) { BeginInvoke(new Action(() => AppendLog(line))); return; }
        _log.AppendText($"[{DateTime.Now:HH:mm:ss}] {line}\r\n");
        _log.SelectionStart = _log.TextLength;
        _log.ScrollToCaret();
    }

    private static string SettingsFile => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "VrcAutoLoader", "target.txt");

    private static bool LooksLikePackage(string dir)
    {
        try
        {
            return File.Exists(Path.Combine(dir, "VrcModelRipper.exe"))
                && File.Exists(Path.Combine(dir, "coreclr.dll"))
                && File.Exists(Path.Combine(dir, "hostfxr.dll"))
                && File.Exists(Path.Combine(dir, "VrcModelRipper.runtimeconfig.json"));
        }
        catch { return false; }
    }

    private static string FindExistingInstall()
    {
        try
        {
            if (File.Exists(SettingsFile))
            {
                string saved = File.ReadAllText(SettingsFile).Trim();
                if (saved.Length > 0 && LooksLikePackage(saved)) return saved;
            }
        }
        catch { }

        string ownDir = AppContext.BaseDirectory.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
        if (LooksLikePackage(ownDir)) return ownDir;

        string localApp = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "VrcModelRipper", "app");
        if (LooksLikePackage(localApp)) return localApp;

        try
        {
            string desktop = Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory);
            foreach (string dir in Directory.EnumerateDirectories(desktop)
                         .Where(d => LooksLikePackage(d))
                         .OrderByDescending(d => { try { return File.GetLastWriteTimeUtc(Path.Combine(d, "VrcModelRipper.exe")); } catch { return DateTime.MinValue; } }))
            {
                return dir;
            }
            if (LooksLikePackage(desktop)) return desktop;
        }
        catch { }
        return "";
    }

    private void BrowseTarget()
    {
        using var dlg = new FolderBrowserDialog
        {
            Description = "选择包含 VrcModelRipper.exe 和 .NET 运行库的便携包目录",
            UseDescriptionForTitle = true,
            ShowNewFolderButton = false,
            SelectedPath = Directory.Exists(_targetBox.Text) ? _targetBox.Text : Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory),
        };
        if (dlg.ShowDialog(this) == DialogResult.OK)
        {
            _targetBox.Text = dlg.SelectedPath;
            AppendLog("已选择便携包目录：" + dlg.SelectedPath);
            _status.Text = LooksLikePackage(dlg.SelectedPath) ? "目标目录有效，可点击一键加载" : "警告：该目录缺少 VrcModelRipper.exe 或 .NET 运行库";
        }
    }

    private void LoadAndRun()
    {
        string target = _targetBox.Text.Trim().TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
        if (target.Length == 0 || !Directory.Exists(target))
        {
            MessageBox.Show(this, "请先选择正确的便携包目录。", Text, MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }
        if (!LooksLikePackage(target))
        {
            string msg = "目标目录不像完整的 V1.4.1 热上传便携包：\r\n" + target + "\r\n\r\n必须包含 VrcModelRipper.exe、coreclr.dll、hostfxr.dll、VrcModelRipper.runtimeconfig.json。\r\n请先解压一次完整便携包，再用本加载器自动更新文件。";
            AppendLog("错误：" + msg.Replace("\r\n", " "));
            MessageBox.Show(this, msg, Text, MessageBoxButtons.OK, MessageBoxIcon.Error);
            return;
        }
        if (Process.GetProcessesByName("VRChat").Length > 0)
        {
            string msg = "检测到 VRChat.exe 正在运行。请先退出 VRChat（以及客户端的旧启动器），再点一键加载。";
            AppendLog("中止：" + msg);
            MessageBox.Show(this, msg, Text, MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }

        _loadBtn.Enabled = false;
        _browseBtn.Enabled = false;
        try
        {
            AppendLog("========== 开始自动加载热上传 V1.4.1 负载 ==========");
            _status.Text = "正在关闭旧启动器...";
            foreach (var p in Process.GetProcessesByName("VrcModelRipper"))
            {
                try
                {
                    if (p.HasExited) continue;
                    AppendLog($"关闭旧 VrcModelRipper.exe PID {p.Id}");
                    p.CloseMainWindow();
                    if (!p.WaitForExit(3500)) { p.Kill(true); p.WaitForExit(2500); }
                }
                catch (Exception ex) { AppendLog("关闭旧进程提示：" + ex.Message); }
            }

            var asm = Assembly.GetExecutingAssembly();
            using var resource = asm.GetManifestResourceStream("payload.zip") ?? throw new InvalidOperationException("程序内缺少 payload.zip 资源");
            using var zip = new ZipArchive(resource, ZipArchiveMode.Read);
            var entries = zip.Entries.ToDictionary(e => e.FullName.Replace('\\', '/'), e => e, StringComparer.OrdinalIgnoreCase);
            var manifestEntry = entries["manifest.json"];
            string manifestJson;
            using (var mr = new StreamReader(manifestEntry.Open(), Encoding.UTF8)) manifestJson = mr.ReadToEnd();
            var manifest = JsonSerializer.Deserialize<Dictionary<string, string>>(manifestJson) ?? throw new InvalidOperationException("manifest.json 无法解析");

            string targetFull = Path.GetFullPath(target);
            string prefix = targetFull.EndsWith(Path.DirectorySeparatorChar.ToString()) ? targetFull : targetFull + Path.DirectorySeparatorChar;
            int index = 0;
            foreach (var kv in manifest.OrderBy(k => k.Key, StringComparer.OrdinalIgnoreCase))
            {
                index++;
                string rel = kv.Key.Replace('\\', '/');
                if (!entries.TryGetValue(rel, out var entry)) throw new InvalidOperationException("内置包缺少文件：" + rel);
                string dest = Path.GetFullPath(Path.Combine(targetFull, rel.Replace('/', Path.DirectorySeparatorChar)));
                if (!dest.StartsWith(prefix, StringComparison.OrdinalIgnoreCase)) throw new InvalidOperationException("非法路径：" + rel);
                Directory.CreateDirectory(Path.GetDirectoryName(dest)!);
                if (File.Exists(dest))
                {
                    var attr = File.GetAttributes(dest);
                    if ((attr & FileAttributes.ReadOnly) != 0) File.SetAttributes(dest, attr & ~FileAttributes.ReadOnly);
                }
                _status.Text = $"正在写入 [{index}/{manifest.Count}] {rel} ...";
                entry.ExtractToFile(dest, true);
                string actual = Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(dest))).ToLowerInvariant();
                if (!string.Equals(actual, kv.Value, StringComparison.OrdinalIgnoreCase))
                    throw new InvalidOperationException($"SHA-256 校验失败：{rel}\r\n期望 {kv.Value}\r\n实际 {actual}");
                AppendLog($"[{index}/{manifest.Count}] {rel}  {actual.Substring(0, 16)}…  校验通过");
            }

            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(SettingsFile)!);
                File.WriteAllText(SettingsFile, targetFull, new UTF8Encoding(false));
            }
            catch { }

            AppendLog($"全部 {manifest.Count} 个文件写入并 SHA-256 校验通过。");
            string mainExe = Path.Combine(targetFull, "VrcModelRipper.exe");
            AppendLog("正在启动：" + mainExe);
            Process.Start(new ProcessStartInfo { FileName = mainExe, WorkingDirectory = targetFull, UseShellExecute = true });
            AppendLog("已启动 V1.4.1 热上传客户端。窗口标题应为 ... VRChat 热上传整合工具 V1.4.1 ...");
            _status.Text = $"加载完成：{manifest.Count} 个文件校验通过，热上传 V1.4.1 已启动";
            _status.ForeColor = Color.DarkGreen;
        }
        catch (Exception ex)
        {
            AppendLog("加载失败：" + ex.Message);
            _status.Text = "加载失败：" + ex.Message;
            _status.ForeColor = Color.Firebrick;
            MessageBox.Show(this, "自动加载失败：\r\n" + ex.Message + "\r\n\r\n如果提示文件被占用，请关闭旧 VrcModelRipper、旧 VRChat 和杀毒软件占用后重试。", Text, MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
        finally
        {
            _loadBtn.Enabled = true;
            _browseBtn.Enabled = true;
        }
    }
}
