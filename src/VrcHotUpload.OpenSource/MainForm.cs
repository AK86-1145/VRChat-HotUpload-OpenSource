using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace VrcHotUpload.OpenSource;

internal sealed class CacheEntry
{
    public string DataPath { get; init; } = "";
    public string RootName { get; init; } = "";
    public string LeafName { get; init; } = "";
    public long Size { get; init; }
    public DateTime LastWrite { get; init; }
    public string UnityVersion { get; init; } = "?";
    public string State { get; init; } = "?";
    public bool IsUnityFs { get; init; }
    public string Source => $"{RootName}\\{LeafName}";
}

internal sealed class MainForm : Form
{
    private const string TitleText = "VRChat 热上传工具 · GitHub 开源版 — 作者：哈基米涵涵涵涵";
    private const string AuthorText = "作者：哈基米涵涵涵涵";
    private readonly TextBox _cacheBox = new() { Dock = DockStyle.Fill };
    private readonly TextBox _outputBox = new() { Dock = DockStyle.Fill };
    private readonly TextBox _filterBox = new() { Width = 240, PlaceholderText = "筛选名称 / 缓存键" };
    private readonly ListView _list = new();
    private readonly Label _status = new() { Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleLeft };
    private readonly TextBox _log = new() { Multiline = true, ReadOnly = true, ScrollBars = ScrollBars.Vertical, Dock = DockStyle.Fill };
    private readonly List<CacheEntry> _entries = new();
    private readonly Button _scanBtn = new() { Text = "扫描缓存", AutoSize = true };
    private readonly Button _exportBtn = new() { Text = "打开当前选中文件夹", AutoSize = true };
    private readonly Button _exportAllBtn = new() { Text = "复制 __data 为 123.vrca 到上级", AutoSize = true };
    private readonly Button _openOutBtn = new() { Text = "打开输出目录", AutoSize = true };
    private readonly Button _arBtn = new() { Text = "用 AssetRipper 解包选中", AutoSize = true };
    private readonly Button _arFolderBtn = new() { Text = "AssetRipper 目录...", AutoSize = true };
    private readonly Button _deleteSelBtn = new() { Text = "一键删除选中缓存", AutoSize = true, ForeColor = Color.Firebrick };
    private readonly Button _deleteAllBtn = new() { Text = "一键清空全部缓存", AutoSize = true, ForeColor = Color.Firebrick };
    private string _assetRipperDir = "";
    private static readonly HttpClient Http = new() { Timeout = TimeSpan.FromMinutes(5) };
    private const int ArPort = 8123;
    private int _sortColumn = -1;
    private bool _sortAsc = false;

    public MainForm()
    {
        Text = TitleText;
        Width = 1280;
        Height = 800;
        StartPosition = FormStartPosition.CenterScreen;
        Font = new Font("Microsoft YaHei UI", 9.5f);
        AllowDrop = true;

        string cache = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),
            "AppData", "LocalLow", "VRChat", "VRChat", "Cache-WindowsPlayer");
        _cacheBox.Text = cache;
        _outputBox.Text = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), "VRChatRipped");
        _assetRipperDir = FindAssetRipper();

        var top = new TableLayoutPanel { Dock = DockStyle.Top, Height = 96, ColumnCount = 4, Padding = new Padding(8) };
        top.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 80));
        top.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        top.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 90));
        top.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 90));
        top.RowCount = 2;
        top.RowStyles.Add(new RowStyle(SizeType.Absolute, 36));
        top.RowStyles.Add(new RowStyle(SizeType.Absolute, 36));
        top.Controls.Add(new Label { Text = "缓存目录", TextAlign = ContentAlignment.MiddleLeft, Dock = DockStyle.Fill }, 0, 0);
        top.Controls.Add(_cacheBox, 1, 0);
        var cacheBrowse = new Button { Text = "浏览...", Dock = DockStyle.Fill };
        cacheBrowse.Click += (_, _) => BrowseFolder(_cacheBox);
        top.Controls.Add(cacheBrowse, 2, 0);
        var scanBtnHost = _scanBtn;
        scanBtnHost.Dock = DockStyle.Fill;
        scanBtnHost.Click += async (_, _) => await ScanAsync();
        top.Controls.Add(scanBtnHost, 3, 0);
        top.Controls.Add(new Label { Text = "输出目录", TextAlign = ContentAlignment.MiddleLeft, Dock = DockStyle.Fill }, 0, 1);
        top.Controls.Add(_outputBox, 1, 1);
        var outBrowse = new Button { Text = "浏览...", Dock = DockStyle.Fill };
        outBrowse.Click += (_, _) => BrowseFolder(_outputBox);
        top.Controls.Add(outBrowse, 2, 1);
        var openOut = _openOutBtn;
        openOut.Dock = DockStyle.Fill;
        openOut.Click += (_, _) => OpenFolder(_outputBox.Text);
        top.Controls.Add(openOut, 3, 1);

        var listPanel = new Panel { Dock = DockStyle.Fill, Padding = new Padding(8, 0, 8, 0) };
        var filterBar = new FlowLayoutPanel { Dock = DockStyle.Top, Height = 36, AutoSize = false };
        filterBar.Controls.Add(new Label { Text = "筛选：", AutoSize = true, Padding = new Padding(0, 7, 0, 0) });
        filterBar.Controls.Add(_filterBox);
        _filterBox.TextChanged += (_, _) => ApplyFilter();
        var folderBtn = _arFolderBtn;
        folderBtn.Click += (_, _) => BrowseAssetRipper();
        filterBar.Controls.Add(folderBtn);
        var arBtn = _arBtn;
        arBtn.Click += async (_, _) => await ExtractWithAssetRipperAsync();
        filterBar.Controls.Add(arBtn);
        filterBar.Controls.Add(new Label { Text = "  " + AuthorText + " · 开源离线版（无联网后端）", AutoSize = true, Padding = new Padding(8, 8, 0, 0), ForeColor = Color.DimGray });
        listPanel.Controls.Add(filterBar);

        _list.Dock = DockStyle.Fill;
        _list.View = View.Details;
        _list.FullRowSelect = true;
        _list.CheckBoxes = true;
        _list.HideSelection = false;
        _list.GridLines = true;
        _list.Columns.Add("状态", 90);
        _list.Columns.Add("缓存名称", 180);
        _list.Columns.Add("缓存键", 240);
        _list.Columns.Add("大小 MB", 90, HorizontalAlignment.Right);
        _list.Columns.Add("Unity 版本", 170);
        _list.Columns.Add("修改时间", 150);
        _list.Columns.Add("类型", 80);
        _list.Columns.Add("路径", 500);
        _list.DoubleClick += (_, _) => { if (SelectedEntries().Count == 1) ExportEntries(SelectedEntries(), true); };
        _list.ColumnClick += List_ColumnClick;
        _list.ItemChecked += (_, e) =>
        {
            if (e.Item.Tag is CacheEntry ce) e.Item.SubItems[0].Text = e.Item.Checked ? "已选" : (ce.IsUnityFs ? "可导出" : "不支持");
        };
        listPanel.Controls.Add(_list);
        _list.BringToFront();
        filterBar.BringToFront();

        var bottom = new FlowLayoutPanel { Dock = DockStyle.Bottom, Height = 44, Padding = new Padding(8, 6, 8, 0) };
        _exportBtn.Click += (_, _) => OpenSelectedCacheFolder();
        _exportAllBtn.Click += (_, _) => CopySelectedDataToParentVrca();
        _deleteSelBtn.Click += (_, _) => DeleteEntries(SelectedEntries(), false);
        _deleteAllBtn.Click += (_, _) => DeleteEntries(_entries, true);
        bottom.Controls.Add(_exportBtn);
        bottom.Controls.Add(_exportAllBtn);
        bottom.Controls.Add(_deleteSelBtn);
        bottom.Controls.Add(_deleteAllBtn);
        bottom.Controls.Add(new Label { Text = "（GitHub 开源版仅含本地缓存扫描 / VRCA 导出 / AssetRipper 解包，不含热上传联网后端）", AutoSize = true, Padding = new Padding(6, 8, 0, 0), ForeColor = Color.DimGray });

        var split = new SplitContainer { Dock = DockStyle.Fill, Orientation = Orientation.Horizontal, SplitterDistance = 520 };
        split.Panel1.Controls.Add(listPanel);
        split.Panel2.Padding = new Padding(8);
        split.Panel2.Controls.Add(new GroupBox { Text = "日志", Dock = DockStyle.Fill, Controls = { _log } });
        split.Panel2.Controls.Clear();
        var logGroup = new GroupBox { Text = "日志", Dock = DockStyle.Fill, Padding = new Padding(6) };
        logGroup.Controls.Add(_log);
        split.Panel2.Controls.Add(logGroup);

        var statusBar = new Panel { Dock = DockStyle.Bottom, Height = 26, BackColor = SystemColors.ControlLight };
        statusBar.Controls.Add(_status);
        _status.Text = "就绪。点击“扫描缓存”。";

        Controls.Add(split);
        Controls.Add(top);
        Controls.Add(bottom);
        Controls.Add(statusBar);

        Load += async (_, _) =>
        {
            Log("VRChat 热上传工具 GitHub 开源版 · " + AuthorText);
            Log("开源版说明：仅提供本地缓存扫描 / VRCA 导出 / AssetRipper 解包；不含联网后端、注入、EOS 替换或远程启动功能。");
            Log($"缓存目录: {_cacheBox.Text}");
            Log($"输出目录: {_outputBox.Text}");
            Log($"AssetRipper 目录: {(_assetRipperDir.Length > 0 ? _assetRipperDir : "未找到（可点“AssetRipper 目录...”选择）")}");
            Log("检测到当前 VRChat 缓存 __data 为 UnityFS 时，应用内直接导出 .vrca，无需另行解密。");
            if (Directory.Exists(_cacheBox.Text)) await ScanAsync();
        };
    }
    private void BrowseFolder(TextBox target)
    {
        using var dlg = new FolderBrowserDialog { SelectedPath = target.Text, ShowNewFolderButton = true };
        if (dlg.ShowDialog(this) == DialogResult.OK) target.Text = dlg.SelectedPath;
    }

    private void BrowseAssetRipper()
    {
        using var dlg = new FolderBrowserDialog { SelectedPath = Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), ShowNewFolderButton = false };
        if (dlg.ShowDialog(this) == DialogResult.OK)
        {
            _assetRipperDir = dlg.SelectedPath;
            Log($"AssetRipper 目录设为: {_assetRipperDir}");
        }
    }

    private string FindAssetRipper()
    {
        var candidates = new List<string>
        {
            Path.Combine(AppContext.BaseDirectory, "tools", "AssetRipper"),
            Path.Combine(AppContext.BaseDirectory, "AssetRipper"),
        };
        foreach (var dir in candidates)
        {
            if (!Directory.Exists(dir)) continue;
            if (Directory.GetFiles(dir, "AssetRipper*.exe", SearchOption.AllDirectories).Length > 0) return dir;
        }
        return "";
    }

    private void Log(string message)
    {
        if (InvokeRequired) { BeginInvoke(new Action(() => Log(message))); return; }
        _log.AppendText($"[{DateTime.Now:HH:mm:ss}] {message}\r\n");
    }
    private async Task ScanAsync()
    {
        string root = _cacheBox.Text.Trim();
        if (!Directory.Exists(root)) { MessageBox.Show(this, "缓存目录不存在: " + root, Text, MessageBoxButtons.OK, MessageBoxIcon.Warning); return; }
        _scanBtn.Enabled = false;
        _list.Items.Clear();
        _entries.Clear();
        _status.Text = "正在扫描缓存...";
        Log("开始扫描: " + root);
        var sw = Stopwatch.StartNew();
        try
        {
            var found = await Task.Run(() => ScanCache(root, p => Log(p)));
            _entries.AddRange(found.OrderByDescending(e => e.LastWrite));
            foreach (var e in _entries) AddListItem(e);
            sw.Stop();
            int ok = _entries.Count(e => e.IsUnityFs);
            _status.Text = $"扫描完成：{_entries.Count} 个缓存条目，其中 {ok} 个 UnityFS 可直接导出为 .vrca，用时 {sw.Elapsed.TotalSeconds:F1}s";
            Log(_status.Text);
            if (_entries.Count == 0) Log("未找到 __data 文件。");
        }
        catch (Exception ex)
        {
            Log("扫描失败: " + ex.Message);
            MessageBox.Show(this, ex.Message, Text, MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
        finally
        {
            _scanBtn.Enabled = true;
        }
    }

    private static List<CacheEntry> ScanCache(string root, Action<string> progress)
    {
        var result = new List<CacheEntry>();
        var files = Directory.EnumerateFiles(root, "__data", SearchOption.AllDirectories).ToList();
        progress($"发现 {files.Count} 个 __data 文件，开始解析...");
        int i = 0;
        foreach (var file in files)
        {
            i++;
            try
            {
                var fi = new FileInfo(file);
                byte[] head = new byte[128];
                int n;
                using (var fs = new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.ReadWrite, 4096, FileOptions.SequentialScan))
                    n = fs.Read(head, 0, head.Length);
                bool unity = n >= 8 && Encoding.ASCII.GetString(head, 0, 7) == "UnityFS";
                string ver = "?";
                if (unity)
                {
                    // Header: "UnityFS\0" [4 bytes format] "5.x.x\0" "6000.x.x...\0"
                    var ascii = new Regex("[ -~]{3,}").Matches(Encoding.ASCII.GetString(head, 0, n)).Select(m => m.Value).ToList();
                    ver = ascii.FirstOrDefault(s => Regex.IsMatch(s, @"^(6000|20\d\d|202\d|5\.\d+)\.")) ?? "UnityFS";
                }
                string leaf = fi.Directory?.Name ?? "?";
                string rootName = fi.Directory?.Parent?.Name ?? "?";
                string kind = "Bundle";
                if (leaf.Length >= 16)
                {
                    // VRChat cache key naming varies by version; keep generic bundle label.
                    kind = unity ? "VRCA/Bundle" : "未知";
                }
                result.Add(new CacheEntry
                {
                    DataPath = file, RootName = rootName, LeafName = leaf, Size = fi.Length,
                    LastWrite = fi.LastWriteTime, UnityVersion = ver, State = unity ? "可导出" : "非 UnityFS",
                    IsUnityFs = unity
                });
            }
            catch (Exception ex) { progress($"跳过 {file}: {ex.Message}"); }
        }
        return result;
    }

    private void AddListItem(CacheEntry e)
    {
        var item = new ListViewItem(new[]
        {
            e.IsUnityFs ? "可导出" : "不支持",
            e.RootName,
            e.LeafName,
            (e.Size / 1048576.0).ToString("F2"),
            e.UnityVersion,
            e.LastWrite.ToString("yyyy-MM-dd HH:mm:ss"),
            e.IsUnityFs ? "VRCA/Bundle" : "未知",
            e.DataPath
        })
        { Tag = e, Checked = false };
        _list.Items.Add(item);
    }

    private void ApplyFilter()
    {
        string q = _filterBox.Text.Trim();
        _list.BeginUpdate();
        foreach (ListViewItem item in _list.Items)
        {
            if (item.Tag is not CacheEntry e) continue;
            item.BackColor = (q.Length == 0 || e.Source.Contains(q, StringComparison.OrdinalIgnoreCase) || e.UnityVersion.Contains(q, StringComparison.OrdinalIgnoreCase))
                ? SystemColors.Window : Color.Gainsboro;
        }
        _list.EndUpdate();
    }

    private List<CacheEntry> SelectedEntries()
    {
        return _list.Items.Cast<ListViewItem>()
            .Where(i => i.Checked || i.Selected)
            .Select(i => i.Tag as CacheEntry).Where(x => x != null).Cast<CacheEntry>().Distinct().ToList();
    }

    private void OpenSelectedCacheFolder()
    {
        var selected = SelectedEntries();
        if (selected.Count == 0) { MessageBox.Show(this, "请先在列表里选中一个缓存条目。", Text, MessageBoxButtons.OK, MessageBoxIcon.Information); return; }
        string? dir = Path.GetDirectoryName(selected[0].DataPath);
        if (dir == null || !Directory.Exists(dir)) { MessageBox.Show(this, "缓存文件夹不存在。", Text, MessageBoxButtons.OK, MessageBoxIcon.Warning); return; }
        Log("打开缓存文件夹: " + dir);
        OpenFolder(dir);
    }

    private void CopySelectedDataToParentVrca()
    {
        var selected = SelectedEntries();
        if (selected.Count == 0) { MessageBox.Show(this, "请先选中一个缓存条目。", Text, MessageBoxButtons.OK, MessageBoxIcon.Information); return; }
        try
        {
            var e = selected[0];
            string? leafDir = Path.GetDirectoryName(e.DataPath);
            string? parentDir = leafDir == null ? null : Path.GetDirectoryName(leafDir);
            if (leafDir == null || parentDir == null) { MessageBox.Show(this, "无法确定缓存上级目录。", Text, MessageBoxButtons.OK, MessageBoxIcon.Warning); return; }
            string dst = Path.Combine(parentDir, "123.vrca");
            if (File.Exists(dst))
            {
                var dr = MessageBox.Show(this, $"上级目录已存在 123.vrca：\r\n{dst}\r\n是否覆盖？", Text, MessageBoxButtons.YesNo, MessageBoxIcon.Question);
                if (dr != DialogResult.Yes) return;
            }
            File.Copy(e.DataPath, dst, true);
            Log($"已复制 __data 为 VRCA: {dst}  ({e.Size / 1048576.0:F2} MB)");
            OpenFolder(parentDir);
        }
        catch (Exception ex)
        {
            Log("复制 __data 为 123.vrca 失败: " + ex.Message);
            MessageBox.Show(this, ex.Message, Text, MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }

    private void List_ColumnClick(object? sender, ColumnClickEventArgs e)
    {
        if (_sortColumn == e.Column) _sortAsc = !_sortAsc;
        else
        {
            _sortColumn = e.Column;
            // 默认：大小、时间按从大到小/新到旧；名称按 A→Z
            _sortAsc = !(e.Column == 3 || e.Column == 5);
        }
        SortItems();
    }

    private void SortItems()
    {
        if (_sortColumn < 0) return;
        var items = _list.Items.Cast<ListViewItem>().ToList();
        int col = _sortColumn;
        if (col == 3)
        {
            items = (_sortAsc ? items.OrderBy(i => (i.Tag as CacheEntry)?.Size ?? 0)
                              : items.OrderByDescending(i => (i.Tag as CacheEntry)?.Size ?? 0)).ToList();
        }
        else if (col == 5)
        {
            items = (_sortAsc ? items.OrderBy(i => (i.Tag as CacheEntry)?.LastWrite ?? DateTime.MinValue)
                              : items.OrderByDescending(i => (i.Tag as CacheEntry)?.LastWrite ?? DateTime.MinValue)).ToList();
        }
        else
        {
            items = (_sortAsc ? items.OrderBy(i => i.SubItems[Math.Min(col, i.SubItems.Count - 1)].Text, StringComparer.CurrentCultureIgnoreCase)
                              : items.OrderByDescending(i => i.SubItems[Math.Min(col, i.SubItems.Count - 1)].Text, StringComparer.CurrentCultureIgnoreCase)).ToList();
        }
        _list.BeginUpdate();
        _list.Items.Clear();
        _list.Items.AddRange(items.ToArray());
        _list.EndUpdate();
        _status.Text = $"已按“{_list.Columns[col].Text}”排序：{(_sortAsc ? "升序" : "降序")}";
    }

    private void DeleteEntries(List<CacheEntry> entries, bool all)
    {
        if (entries.Count == 0) { MessageBox.Show(this, "没有可删除的缓存条目。", Text, MessageBoxButtons.OK, MessageBoxIcon.Information); return; }
        long total = entries.Sum(e => e.Size);
        string desc = all ? $"全部 {entries.Count} 个缓存条目" : $"选中的 {entries.Count} 个缓存条目";
        var dr = MessageBox.Show(this,
            $"确定要永久删除{desc}吗？\r\n\r\n预计释放空间：{total / 1048576.0:F2} MB\r\n\r\n删除后会直接从 Cache-WindowsPlayer 移除对应缓存目录，无法恢复。\r\n建议先关闭 VRChat，避免文件被占用。",
            Text, MessageBoxButtons.YesNo, MessageBoxIcon.Warning, MessageBoxDefaultButton.Button2);
        if (dr != DialogResult.Yes) return;
        int ok = 0, fail = 0;
        foreach (var e in entries.ToList())
        {
            try
            {
                string? leafDir = Path.GetDirectoryName(e.DataPath);
                if (leafDir != null && Directory.Exists(leafDir))
                {
                    Directory.Delete(leafDir, true);
                    ok++;
                    Log($"已删除缓存目录: {leafDir} ({e.Size / 1048576.0:F2} MB)");
                    string? rootDir = Path.GetDirectoryName(leafDir);
                    if (rootDir != null && Directory.Exists(rootDir) && !Directory.EnumerateFileSystemEntries(rootDir).Any())
                        Directory.Delete(rootDir, false);
                }
                _entries.Remove(e);
                foreach (ListViewItem it in _list.Items.Cast<ListViewItem>().Where(x => ReferenceEquals(x.Tag, e)).ToList()) _list.Items.Remove(it);
            }
            catch (Exception ex) { fail++; Log($"删除失败 {e.DataPath}: {ex.Message}"); }
        }
        _status.Text = $"删除完成：成功 {ok}，失败 {fail}";
        Log(_status.Text + $"（释放约 {total / 1048576.0:F2} MB）");
    }

    private async void ExportEntries(List<CacheEntry> entries, bool openAfter)
    {
        if (entries.Count == 0) { MessageBox.Show(this, "请先勾选或选中缓存条目。", Text, MessageBoxButtons.OK, MessageBoxIcon.Information); return; }
        string outDir = _outputBox.Text.Trim();
        try { Directory.CreateDirectory(outDir); } catch (Exception ex) { MessageBox.Show(this, ex.Message, Text); return; }
        _status.Text = "正在导出 .vrca...";
        int ok = 0, fail = 0;
        await Task.Run(() =>
        {
            foreach (var e in entries)
            {
                try
                {
                    if (!e.IsUnityFs)
                    {
                        Log($"跳过 {e.Source}: 不是 UnityFS（可能已加密或非资源包）");
                        fail++;
                        continue;
                    }
                    string name = SafeName($"cache_{e.RootName}_{e.LeafName}.vrca");
                    string dst = Path.Combine(outDir, name);
                    int idx = 2;
                    while (File.Exists(dst) && new FileInfo(dst).Length != e.Size)
                        dst = Path.Combine(outDir, Path.GetFileNameWithoutExtension(name) + $"_{idx++}.vrca");
                    if (!File.Exists(dst)) File.Copy(e.DataPath, dst, false);
                    Log($"导出成功: {dst}  ({e.Size / 1048576.0:F2} MB, Unity {e.UnityVersion})");
                    ok++;
                }
                catch (Exception ex) { Log($"导出失败 {e.Source}: {ex.Message}"); fail++; }
            }
        });
        _status.Text = $"导出完成：成功 {ok}，失败 {fail}";
        Log(_status.Text);
        if (openAfter && ok > 0) OpenFolder(outDir);
    }

    private async Task<bool> EnsureAssetRipperHeadlessAsync(string arDir, string exe)
    {
        try
        {
            var resp = await Http.GetAsync($"http://localhost:{ArPort}/");
            if (resp.IsSuccessStatusCode) { Log($"复用已在运行的 AssetRipper 无头服务: localhost:{ArPort}"); return true; }
        }
        catch { }
        var psi = new ProcessStartInfo(exe) { UseShellExecute = false, CreateNoWindow = true, WorkingDirectory = arDir };
        psi.ArgumentList.Add("--headless"); psi.ArgumentList.Add("--port"); psi.ArgumentList.Add(ArPort.ToString()); psi.ArgumentList.Add("--log");
        try { Process.Start(psi); } catch (Exception ex) { Log("启动 AssetRipper 失败: " + ex.Message); return false; }
        for (int i = 0; i < 30; i++)
        {
            await Task.Delay(500);
            try { var resp = await Http.GetAsync($"http://localhost:{ArPort}/"); if (resp.IsSuccessStatusCode) { Log($"AssetRipper 无头服务已启动: localhost:{ArPort}"); return true; } } catch { }
        }
        Log("AssetRipper 无头服务未在 15 秒内就绪");
        return false;
    }

    private static async Task<bool> PostFormAsync(string url, Dictionary<string, string> form)
    {
        using var content = new FormUrlEncodedContent(form);
        using var resp = await Http.PostAsync(url, content);
        return resp.IsSuccessStatusCode;
    }

    private async Task ExtractWithAssetRipperAsync()
    {
        var selected = SelectedEntries();
        if (selected.Count == 0) { MessageBox.Show(this, "请先勾选要解包的缓存条目。", Text, MessageBoxButtons.OK, MessageBoxIcon.Information); return; }
        string arDir = _assetRipperDir;
        if (arDir.Length == 0 || !Directory.Exists(arDir)) { arDir = FindAssetRipper(); _assetRipperDir = arDir; }
        if (arDir.Length == 0)
        {
            MessageBox.Show(this, "未找到 AssetRipper 目录。\r\n请先下载 AssetRipper 2.0.0 Windows x64 并解压，然后点击“AssetRipper 目录...”指向解压目录（含 AssetRipper*.exe）。", Text, MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }
        string? exe = Directory.GetFiles(arDir, "AssetRipper*.exe", SearchOption.AllDirectories).FirstOrDefault();
        if (exe == null) { MessageBox.Show(this, "目录里没找到 AssetRipper*.exe", Text); return; }
        Log($"AssetRipper 可执行文件: {exe}");
        if (!await EnsureAssetRipperHeadlessAsync(arDir, exe)) return;

        string outRoot = Path.Combine(_outputBox.Text.Trim(), "AssetRipperExport");
        Directory.CreateDirectory(outRoot);
        string baseUrl = $"http://localhost:{ArPort}";
        foreach (var e in selected.Where(x => x.IsUnityFs))
        {
            string vrca = Path.Combine(_outputBox.Text.Trim(), SafeName($"cache_{e.RootName}_{e.LeafName}.vrca"));
            string outDir = Path.Combine(outRoot, SafeName($"{e.RootName}_{e.LeafName}"));
            try
            {
                if (!File.Exists(vrca)) File.Copy(e.DataPath, vrca, false);
                await PostFormAsync(baseUrl + "/Reset", new Dictionary<string, string>());
                Log($"AssetRipper LoadFile: {vrca}");
                bool loaded = await PostFormAsync(baseUrl + "/LoadFile", new Dictionary<string, string> { ["path"] = vrca });
                Log($"AssetRipper LoadFile 响应: {(loaded ? "OK" : "FAIL")}");
                Directory.CreateDirectory(outDir);
                bool exported = await PostFormAsync(baseUrl + "/Export/UnityProject", new Dictionary<string, string> { ["path"] = outDir });
                Log($"AssetRipper 导出请求: {(exported ? "已提交" : "失败")} -> {outDir}");
                // 等待导出目录出现 Unity 工程内容（ExportedProject 或 Assets）
                for (int i = 0; i < 180; i++)
                {
                    await Task.Delay(1000);
                    if (Directory.Exists(Path.Combine(outDir, "ExportedProject")) && Directory.EnumerateFileSystemEntries(Path.Combine(outDir, "ExportedProject")).Any()) break;
                    if (i % 10 == 9) Log($"等待 AssetRipper 导出... {i + 1}s");
                }
                if (Directory.Exists(Path.Combine(outDir, "ExportedProject"))) Log($"导出完成: {outDir}");
                else Log($"导出目录未生成或没有有效资源: {outDir}（该缓存可能仍为加密/不受支持格式）");
            }
            catch (Exception ex) { Log("AssetRipper 调用失败: " + ex.Message); }
        }
        _status.Text = "AssetRipper 解包流程结束";
        OpenFolder(outRoot);
    }

    private static string SafeName(string s) => string.Concat(s.Select(c => Path.GetInvalidFileNameChars().Contains(c) ? '_' : c));
    private void OpenFolder(string path)
    {
        try { Directory.CreateDirectory(path); Process.Start(new ProcessStartInfo("explorer.exe", $"\"{path}\"") { UseShellExecute = true }); }
        catch (Exception ex) { Log("打开目录失败: " + ex.Message); }
    }
}
