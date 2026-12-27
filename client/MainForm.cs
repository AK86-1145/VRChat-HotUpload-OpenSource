using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Net.Sockets;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace VrcModelRipper;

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
    public string DisplayName { get; init; } = "";
    public string CacheKind { get; init; } = "未知";
    public string ExportExtension { get; init; } = "";
    public string TxtPath { get; init; } = "";
    public string TxtName { get; init; } = "";
    public string CacheRootDir { get; init; } = "";
    public bool HasTxt => CacheKind == "Avatar" || CacheKind == "World";
    public string Source => $"{RootName}\\{LeafName}";
}

internal sealed class MainForm : Form
{
    private const string TitleText = "【整合&制作】VRChat 热上传整合工具 V1.4.1 — NEVERLOAD CLIENT";
    private readonly Button _themeBtn = new() { Text = "🌙 深色模式", AutoSize = true, Anchor = AnchorStyles.Top | AnchorStyles.Right, Tag = "themeButton", FlatStyle = FlatStyle.Flat };
    private readonly TextBox _cacheBox = new() { Dock = DockStyle.Fill };
    private readonly TextBox _outputBox = new() { Dock = DockStyle.Fill };
    private readonly TextBox _filterBox = new() { Width = 240, PlaceholderText = "筛选名称 / 缓存键" };
    private readonly ListView _list = new();
    private readonly Label _status = new() { Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleLeft };
    private readonly TextBox _log = new() { Multiline = true, ReadOnly = true, ScrollBars = ScrollBars.Vertical, Dock = DockStyle.Fill };
    private readonly List<CacheEntry> _entries = new();
    private readonly Button _scanBtn = new() { Text = "扫描缓存", AutoSize = true };
    private readonly Button _exportBtn = new() { Text = "打开当前选中文件夹", AutoSize = true };
    private readonly Button _exportAllBtn = new() { Text = "按 TXT 自动导出 .vrca / .vrcw", AutoSize = true };
    private readonly Button _openOutBtn = new() { Text = "打开输出目录", AutoSize = true };
    private readonly Button _arBtn = new() { Text = "用 AssetRipper 解包选中", AutoSize = true };
    private readonly Button _arFolderBtn = new() { Text = "AssetRipper 目录...", AutoSize = true };
    private readonly Button _deleteSelBtn = new() { Text = "一键删除选中缓存", AutoSize = true, ForeColor = Color.Firebrick };
    private readonly Button _deleteAllBtn = new() { Text = "一键清空全部缓存", AutoSize = true, ForeColor = Color.Firebrick };
    private readonly Button _enableBackendBtn = new() { Text = "云端后端已移除", Enabled = false, AutoSize = true, BackColor = Color.FromArgb(198, 239, 206), Font = new Font("Microsoft YaHei UI", 9.5f, FontStyle.Bold), Tag = "primary" };
    private readonly Button _releaseBackendBtn = new() { Text = "释放后端", AutoSize = true, Enabled = false };
    private readonly Button _dllPickBtn = new() { Text = "选择 DLL 目录...", AutoSize = true };
    private readonly Label _dllLabel = new() { Text = "注入 DLL: 未选择", AutoSize = true, Padding = new Padding(6, 8, 0, 0), ForeColor = Color.DimGray };
    private readonly Label _queueLabel = new() { Text = "当前排队：--", AutoSize = true, Padding = new Padding(12, 8, 0, 0), ForeColor = Color.DarkBlue, Font = new Font("Microsoft YaHei UI", 9F, FontStyle.Bold), Tag = "dynamic" };
    private readonly Label _backendLabel = new() { Text = "后端：未启用 | 剩余：--:-- | 端口：--", AutoSize = true, Padding = new Padding(12, 8, 0, 0), ForeColor = Color.DimGray, Font = new Font("Microsoft YaHei UI", 9F, FontStyle.Bold), Tag = "dynamic" };
    private readonly Label _gameDirLabel = new() { AutoSize = false, Height = 24, Location = new Point(24, 156), ForeColor = UiTheme.Text, Font = new Font("Microsoft YaHei UI", 9.3F), AutoEllipsis = true };
    private string _assetRipperDir = "";
    private string _injectDllPath = "";
    private string _vrchatDir = LoadOrFindVrchatDir();
    private static readonly HttpClient Http = new() { Timeout = TimeSpan.FromMinutes(5) };
    private const int ArPort = 8123;
    private const string BackendIp = "";
    private const string MaskedBackend = "公网后端(IP已隐藏)";
    private const string QueueBaseUrl = "";
    private readonly QueueBackendClient _queue = new(QueueBaseUrl);
    private CancellationTokenSource? _leaseKeeperCts;
    private string _leaseToken = "";
    private string _leaseSummary = "";
    private LocalRelay? _relay;
    private bool _enablingBackend;
    private int _sortColumn = -1;
    private bool _sortAsc = false;
    [DllImport("user32.dll", CharSet = CharSet.Auto)]
    private static extern IntPtr SendMessage(IntPtr hWnd, int msg, IntPtr wParam, IntPtr lParam);

    public MainForm()
    {
        Text = TitleText;
        Width = 1420;
        Height = 880;
        MinimumSize = new Size(1120, 720);
        StartPosition = FormStartPosition.CenterScreen;
        Font = new Font("Microsoft YaHei UI", 9.5f);
        AllowDrop = true;
        DoubleBuffered = true;
        BackColor = UiTheme.WindowBg;
        ForeColor = UiTheme.Text;

        string cache = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),
            "AppData", "LocalLow", "VRChat", "VRChat", "Cache-WindowsPlayer");
        _cacheBox.Text = cache;
        _outputBox.Text = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), "VRChatRipped");
        _assetRipperDir = FindAssetRipper();
        UiTheme.Load();

        // ================= NEVERLOAD 风格外壳 =================
        var sidebar = new Panel { Dock = DockStyle.Left, Width = 216, BackColor = Color.FromArgb(8, 12, 19) };
        sidebar.Paint += (_, e) =>
        {
            using var pen = new Pen(Color.FromArgb(22, 38, 56), 1);
            e.Graphics.DrawLine(pen, sidebar.Width - 1, 0, sidebar.Width - 1, sidebar.Height);
        };
        var sideGlow = new Panel { Dock = DockStyle.Top, Height = 3, BackColor = UiTheme.Accent };
        sidebar.Controls.Add(sideGlow);
        var brandTop = new Label { Text = "// VRC TOOLKIT SUITE", ForeColor = UiTheme.Accent, Font = new Font("Consolas", 9F, FontStyle.Bold), AutoSize = true, Location = new Point(20, 24) };
        var brandBig = new Label { Text = "VRC热上传(免费）", ForeColor = Color.White, Font = new Font("Microsoft YaHei UI", 14.5F, FontStyle.Bold), AutoSize = true, Location = new Point(18, 48) };
        var brandSub = new Label { Text = "V1.4.1  //  CLIENT EDITION", ForeColor = UiTheme.Muted, Font = new Font("Consolas", 8.5F), AutoSize = true, Location = new Point(21, 88) };
        var brandBar = new Panel { Location = new Point(21, 112), Size = new Size(48, 3), BackColor = UiTheme.Accent };
        sidebar.Controls.Add(brandTop); sidebar.Controls.Add(brandBig); sidebar.Controls.Add(brandSub); sidebar.Controls.Add(brandBar);
        var sideFooter = new Label { Dock = DockStyle.Bottom, Height = 86, Text = "POWERED BY HANHAN\n整合 / 热上传 / 回环中继\n制作：", ForeColor = Color.FromArgb(99, 116, 138), Font = new Font("Consolas", 8F), TextAlign = ContentAlignment.MiddleLeft, Padding = new Padding(20, 0, 0, 12) };
        sidebar.Controls.Add(sideFooter);

        Control pagesHost = null!;
        Panel cachePage = null!, backendPage = null!, infoPage = null!;
        var navButtons = new List<(Button Btn, Panel Page)>();
        void SelectPage(Panel page, Button active)
        {
            cachePage.Visible = page == cachePage;
            backendPage.Visible = page == backendPage;
            infoPage.Visible = page == infoPage;
            foreach (var (b, _) in navButtons)
            {
                b.BackColor = b == active ? Color.FromArgb(16, 35, 52) : Color.FromArgb(11, 17, 26);
                b.ForeColor = b == active ? UiTheme.Accent : Color.FromArgb(170, 190, 210);
            }
            pagesHost.Invalidate(true);
        }
        Button MakeNav(string text, int y, Panel page, bool defaultActive = false)
        {
            var b = new Button
            {
                Text = text, Location = new Point(10, y), Size = new Size(196, 42),
                FlatStyle = FlatStyle.Flat, TextAlign = ContentAlignment.MiddleLeft, Padding = new Padding(12, 0, 0, 0),
                Font = new Font("Microsoft YaHei UI", 10F, FontStyle.Bold), BackColor = Color.FromArgb(11, 17, 26),
                ForeColor = Color.FromArgb(170, 190, 210), Cursor = Cursors.Hand,
            };
            b.FlatAppearance.BorderSize = 0;
            b.FlatAppearance.MouseOverBackColor = Color.FromArgb(17, 30, 46);
            b.Click += (_, _) => SelectPage(page, b);
            navButtons.Add((b, page));
            sidebar.Controls.Add(b);
            b.BringToFront();
            return b;
        }

        var main = new Panel { Dock = DockStyle.Fill, Padding = new Padding(16, 12, 16, 10), BackColor = UiTheme.WindowBg };
        var header = new Panel { Dock = DockStyle.Top, Height = 70, BackColor = Color.FromArgb(9, 14, 22) };
        header.Paint += (_, e) =>
        {
            using var brush = new System.Drawing.Drawing2D.LinearGradientBrush(header.ClientRectangle, Color.FromArgb(9, 14, 22), Color.FromArgb(13, 24, 38), 0f);
            e.Graphics.FillRectangle(brush, header.ClientRectangle);
            using var pen = new Pen(UiTheme.Accent, 2);
            e.Graphics.DrawLine(pen, 0, header.Height - 2, 160, header.Height - 2);
        };
        var titleLabel = new Label { Text = "VRChat 热上传整合工具", Font = new Font("Microsoft YaHei UI", 18F, FontStyle.Bold), AutoSize = true, Location = new Point(18, 10), BackColor = Color.Transparent, ForeColor = Color.White };
        var subLabel = new Label { Text = "V1.4.1  ·  CACHE WORKBENCH  /  ASSETRIPPER  /  HOT UPLOAD BACKEND  ·  NEVERLOSE INSPIRED UI", Font = new Font("Consolas", 8.5F), AutoSize = true, Location = new Point(20, 46), BackColor = Color.Transparent, ForeColor = UiTheme.Accent };
        var badge = new Label { Text = "V1.4.1.1", ForeColor = Color.FromArgb(4, 16, 24), BackColor = UiTheme.Accent, Font = new Font("Consolas", 9F, FontStyle.Bold), TextAlign = ContentAlignment.MiddleCenter, Size = new Size(82, 26), Location = new Point(header.Width - 104, 20), Anchor = AnchorStyles.Top | AnchorStyles.Right };
        header.Controls.Add(titleLabel); header.Controls.Add(subLabel); header.Controls.Add(badge);
        header.Resize += (_, _) => badge.Location = new Point(Math.Max(360, header.ClientSize.Width - badge.Width - 20), 20);

        // ---------- PAGE 1 : 缓存工作台 ----------
        cachePage = new Panel { Dock = DockStyle.Fill, BackColor = UiTheme.WindowBg };
        var pathCard = new Panel { Dock = DockStyle.Top, Height = 104, BackColor = UiTheme.Surface, Padding = new Padding(14, 10, 14, 8) };
        pathCard.Paint += CardBorder;
        var pathGrid = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 4, RowCount = 2, BackColor = UiTheme.Surface, Padding = new Padding(0) };
        pathGrid.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 120));
        pathGrid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        pathGrid.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 92));
        pathGrid.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 98));
        pathGrid.RowStyles.Add(new RowStyle(SizeType.Absolute, 37));
        pathGrid.RowStyles.Add(new RowStyle(SizeType.Absolute, 37));
        pathGrid.Controls.Add(new Label { Text = "缓存目录 // CACHE", TextAlign = ContentAlignment.MiddleLeft, Dock = DockStyle.Fill, ForeColor = UiTheme.Accent, Font = new Font("Consolas", 8.5F, FontStyle.Bold), BackColor = UiTheme.Surface }, 0, 0);
        _cacheBox.Dock = DockStyle.Fill; _cacheBox.Margin = new Padding(0, 4, 8, 4);
        pathGrid.Controls.Add(_cacheBox, 1, 0);
        var cacheBrowse = new Button { Text = "浏览...", Dock = DockStyle.Fill, Margin = new Padding(0, 3, 6, 3) };
        StyleBtn(cacheBrowse);
        cacheBrowse.Click += (_, _) => BrowseFolder(_cacheBox);
        pathGrid.Controls.Add(cacheBrowse, 2, 0);
        _scanBtn.Text = "扫描缓存"; _scanBtn.Dock = DockStyle.Fill; _scanBtn.Margin = new Padding(0, 3, 0, 3); StyleBtn(_scanBtn, UiTheme.Accent, Color.FromArgb(4, 16, 24), true);
        _scanBtn.Click += async (_, _) => await ScanAsync();
        pathGrid.Controls.Add(_scanBtn, 3, 0);
        pathGrid.Controls.Add(new Label { Text = "输出目录 // OUTPUT", TextAlign = ContentAlignment.MiddleLeft, Dock = DockStyle.Fill, ForeColor = UiTheme.Accent, Font = new Font("Consolas", 8.5F, FontStyle.Bold), BackColor = UiTheme.Surface }, 0, 1);
        _outputBox.Dock = DockStyle.Fill; _outputBox.Margin = new Padding(0, 4, 8, 4);
        pathGrid.Controls.Add(_outputBox, 1, 1);
        var outBrowse = new Button { Text = "浏览...", Dock = DockStyle.Fill, Margin = new Padding(0, 3, 6, 3) };
        StyleBtn(outBrowse);
        outBrowse.Click += (_, _) => BrowseFolder(_outputBox);
        pathGrid.Controls.Add(outBrowse, 2, 1);
        _openOutBtn.Text = "打开输出"; _openOutBtn.Dock = DockStyle.Fill; _openOutBtn.Margin = new Padding(0, 3, 0, 3); StyleBtn(_openOutBtn);
        _openOutBtn.Click += (_, _) => OpenFolder(_outputBox.Text);
        pathGrid.Controls.Add(_openOutBtn, 3, 1);
        pathCard.Controls.Add(pathGrid);

        var filterBar = new FlowLayoutPanel { Dock = DockStyle.Top, Height = 48, BackColor = UiTheme.WindowBg, Padding = new Padding(2, 6, 0, 4), WrapContents = false };
        filterBar.Controls.Add(new Label { Text = "FILTER //", AutoSize = true, Padding = new Padding(0, 8, 2, 0), ForeColor = UiTheme.Accent, Font = new Font("Consolas", 8.5F, FontStyle.Bold) });
        _filterBox.Width = 250; _filterBox.Margin = new Padding(0, 4, 8, 0);
        filterBar.Controls.Add(_filterBox);
        _arFolderBtn.Text = "AssetRipper 目录..."; StyleBtn(_arFolderBtn); _arFolderBtn.Size = new Size(154, 32);
        _arFolderBtn.Click += (_, _) => BrowseAssetRipper();
        filterBar.Controls.Add(_arFolderBtn);
        _arBtn.Text = "用 AssetRipper 解包选中"; StyleBtn(_arBtn); _arBtn.Size = new Size(196, 32);
        _arBtn.Click += async (_, _) => await ExtractWithAssetRipperAsync();
        filterBar.Controls.Add(_arBtn);
        filterBar.Controls.Add(new Label { Text = "AUTO: Avatar TXT → .vrca   World TXT → .vrcw", AutoSize = true, Padding = new Padding(10, 9, 0, 0), ForeColor = UiTheme.Muted, Font = new Font("Consolas", 8F) });

        _list.Dock = DockStyle.Fill;
        _list.View = View.Details;
        _list.FullRowSelect = true;
        _list.CheckBoxes = true;
        _list.HideSelection = false;
        _list.GridLines = false;
        _list.BorderStyle = BorderStyle.None;
        _list.BackColor = UiTheme.Surface;
        _list.ForeColor = UiTheme.Text;
        _list.Font = new Font("Microsoft YaHei UI", 9.2F);
        _list.Columns.Add("状态", 82);
        _list.Columns.Add("缓存名称 (TXT/目录)", 220);
        _list.Columns.Add("缓存键", 210);
        _list.Columns.Add("大小 MB", 86, HorizontalAlignment.Right);
        _list.Columns.Add("Unity 版本", 160);
        _list.Columns.Add("修改时间", 150);
        _list.Columns.Add("类型 / TXT 识别", 160);
        _list.Columns.Add("路径", 420);
        _list.DoubleClick += (_, _) => { if (SelectedEntries().Count == 1) ExportEntries(SelectedEntries(), true); };
        _list.ColumnClick += List_ColumnClick;
        _list.ItemChecked += (_, e) =>
        {
            if (e.Item.Tag is CacheEntry ce) e.Item.SubItems[0].Text = e.Item.Checked ? "已选" : (ce.IsUnityFs ? "可导出" : "不支持");
        };
        var listCard = new Panel { Dock = DockStyle.Fill, BackColor = UiTheme.Surface, Padding = new Padding(12, 8, 12, 8) };
        listCard.Paint += CardBorder;
        listCard.Controls.Add(_list);
        listCard.Controls.Add(filterBar);
        filterBar.BringToFront();
        _list.BringToFront();

        var bottom = new FlowLayoutPanel { Dock = DockStyle.Bottom, Height = 48, BackColor = UiTheme.WindowBg, Padding = new Padding(0, 7, 0, 3), WrapContents = false };
        _exportBtn.Text = "打开选中缓存文件夹"; _exportBtn.AutoSize = false; _exportBtn.Size = new Size(170, 32); StyleBtn(_exportBtn);
        _exportBtn.Click += (_, _) => OpenSelectedCacheFolder();
        _exportAllBtn.Text = "按 TXT 自动导出 .vrca / .vrcw"; _exportAllBtn.AutoSize = false; _exportAllBtn.Size = new Size(230, 32); StyleBtn(_exportAllBtn, Color.FromArgb(14, 40, 56), UiTheme.Accent, true);
        _exportAllBtn.Click += (_, _) => CopySelectedDataToParentVrca();
        _deleteSelBtn.Text = "删除选中缓存"; _deleteSelBtn.AutoSize = false; _deleteSelBtn.Size = new Size(132, 32); StyleBtn(_deleteSelBtn, Color.FromArgb(45, 18, 26), UiTheme.Danger);
        _deleteSelBtn.Click += (_, _) => DeleteEntries(SelectedEntries(), false);
        _deleteAllBtn.Text = "清空全部缓存"; _deleteAllBtn.AutoSize = false; _deleteAllBtn.Size = new Size(132, 32); StyleBtn(_deleteAllBtn, Color.FromArgb(45, 18, 26), UiTheme.Danger);
        _deleteAllBtn.Click += (_, _) => DeleteEntries(_entries, true);
        bottom.Controls.Add(_exportBtn); bottom.Controls.Add(_exportAllBtn); bottom.Controls.Add(_deleteSelBtn); bottom.Controls.Add(_deleteAllBtn);
        cachePage.Controls.Add(listCard);
        cachePage.Controls.Add(bottom);
        cachePage.Controls.Add(pathCard);

        // ---------- PAGE 2 : 热上传后端 ----------
        backendPage = new Panel { Dock = DockStyle.Fill, BackColor = UiTheme.WindowBg, Visible = false };
        var backendCard = new Panel { Dock = DockStyle.Top, Height = 310, BackColor = UiTheme.Surface, Padding = new Padding(22, 16, 22, 12) };
        backendCard.Paint += CardBorder;
        var bkTitle = new Label { Text = "HOT UPLOAD // 后端调度", AutoSize = true, Location = new Point(24, 18), ForeColor = UiTheme.Accent, Font = new Font("Consolas", 11F, FontStyle.Bold) };
        _backendLabel.Location = new Point(24, 54); _backendLabel.Padding = new Padding(0); _backendLabel.Font = new Font("Microsoft YaHei UI", 12F, FontStyle.Bold); _backendLabel.ForeColor = UiTheme.Text;
        _queueLabel.Location = new Point(24, 94); _queueLabel.Padding = new Padding(0); _queueLabel.Font = new Font("Microsoft YaHei UI", 10F, FontStyle.Bold); _queueLabel.ForeColor = UiTheme.Accent;
        _dllLabel.Location = new Point(24, 128); _dllLabel.Padding = new Padding(0); _dllLabel.ForeColor = UiTheme.Muted;
        _gameDirLabel.Location = new Point(24, 162); _gameDirLabel.Width = 920; _gameDirLabel.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right; _gameDirLabel.BackColor = UiTheme.Surface;
        var backendButtons = new FlowLayoutPanel { Location = new Point(20, 206), Size = new Size(1080, 48), BackColor = UiTheme.Surface, WrapContents = false, Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right };
        _enableBackendBtn.Text = "云端后端已移除（本地版）"; _enableBackendBtn.AutoSize = false; _enableBackendBtn.Size = new Size(170, 36); StyleBtn(_enableBackendBtn, UiTheme.Accent, Color.FromArgb(4, 16, 24), true);
        _enableBackendBtn.Click += async (_, _) => await EnableBackendAndLaunchAsync();
        _releaseBackendBtn.Text = "■ 释放后端（已移除）"; _releaseBackendBtn.AutoSize = false; _releaseBackendBtn.Size = new Size(130, 36); StyleBtn(_releaseBackendBtn, Color.FromArgb(45, 18, 26), UiTheme.Danger);
        _releaseBackendBtn.Click += async (_, _) => await ReleaseBackendAsync("windows-release-button");
        _dllPickBtn.Text = "选择 DLL 目录..."; _dllPickBtn.AutoSize = false; _dllPickBtn.Size = new Size(150, 36); StyleBtn(_dllPickBtn);
        _dllPickBtn.Click += (_, _) => PickInjectDll();
        var gameDirPickBtn = new Button { Text = "选择游戏目录...", AutoSize = false, Size = new Size(150, 36) };
        StyleBtn(gameDirPickBtn);
        gameDirPickBtn.Click += (_, _) => PickGameDir();
        backendButtons.Controls.Add(_enableBackendBtn); backendButtons.Controls.Add(_releaseBackendBtn); backendButtons.Controls.Add(gameDirPickBtn); backendButtons.Controls.Add(_dllPickBtn);
        backendCard.Controls.Add(bkTitle); backendCard.Controls.Add(_backendLabel); backendCard.Controls.Add(_queueLabel); backendCard.Controls.Add(_dllLabel); backendCard.Controls.Add(_gameDirLabel); backendCard.Controls.Add(backendButtons);
        var backendInfo = new Panel { Dock = DockStyle.Fill, BackColor = UiTheme.Surface, Padding = new Padding(24, 20, 24, 20), Margin = new Padding(0, 10, 0, 0) };
        backendInfo.Paint += CardBorder;
        var infoText = new Label
        {
            Dock = DockStyle.Fill, BackColor = UiTheme.Surface, ForeColor = Color.FromArgb(190, 208, 226), Font = new Font("Microsoft YaHei UI", 10F),
            Text = "NEVERLOAD // HOT UPLOAD\r\n\r\n" +
                   "• 选择游戏目录：指定 VRChat.exe 所在目录（也可选其上级 Steam 目录），自动识别并记住；预检、EOS 运行库和启动 VRChat 都使用该目录。\r\n" +
                   "• 启用后端：先向 Linux 队列申请隔离 worker，就绪后通过本机回环中继启动 VRChat。\r\n" +
                   "• 客户端 V1.4.1 会向队列上报系统版本；管理端端口监控可查看连接客户端 IP 与系统版本。\r\n" +
                   "• 释放后端：结束当前租约并回收 Linux 端进程树。\r\n" +
                   "• 注入 DLL / Injector / EOS 运行库预检全部在启用前完成；缺失时会给出明确清单。\r\n\r\n" +
                   "CACHE WORKBENCH  →  HOT UPLOAD  →  GAME\r\nV1.4.1 CLIENT EDITION // 制作：",
        };
        backendInfo.Controls.Add(infoText);
        backendPage.Controls.Add(backendInfo); backendPage.Controls.Add(backendCard);

        // ---------- PAGE 3 : 使用说明 ----------
        infoPage = new Panel { Dock = DockStyle.Fill, BackColor = UiTheme.WindowBg, Visible = false };
        var infoCard = new Panel { Dock = DockStyle.Fill, BackColor = UiTheme.Surface, Padding = new Padding(26, 22, 26, 22) };
        infoCard.Paint += CardBorder;
        var infoLabel = new Label
        {
            Dock = DockStyle.Fill, BackColor = UiTheme.Surface, ForeColor = Color.FromArgb(190, 208, 226), Font = new Font("Microsoft YaHei UI", 10.5F),
            Text = "NEVERLOAD // V1.4.1 使用说明\r\n\r\n" +
                   "01  缓存工作台\r\n" +
                   "    · 自动扫描 Cache-WindowsPlayer 下的 __data。\r\n" +
                   "    · 根目录存在 Avatar 命名的 TXT → 自动复制 __data 为「TXT名.vrca」到缓存根目录。\r\n" +
                   "    · 根目录存在 World 命名的 TXT → 自动复制 __data 为「TXT名.vrcw」到缓存根目录。\r\n" +
                   "    · 缺 TXT 时列表显示原目录名，并提示检查缓存目录是否为默认路径或检查 DLL 注入情况。\r\n\r\n" +
                   "02  热上传后端\r\n" +
                   "    · 启用后端后自动完成 Linux 队列申请、worker 启动、本机回环中继和 VRChat 启动。\r\n" +
                   "    · 客户端上报系统版本；服务端记录真实连接 IP，供管理端端口监控查看。\r\n\r\n" +
                   "03  列表滚动修正\r\n" +
                   "    · 扫描、筛选、排序后自动把列表横向/纵向滚动条复位到开头，避免开头列被遮挡。\r\n\r\n" +
                   "制作：  //  V1.4.1.1  //  NEVERLOAD UI",
        };
        infoCard.Controls.Add(infoLabel);
        infoPage.Controls.Add(infoCard);

        pagesHost = new Panel { Dock = DockStyle.Fill, BackColor = UiTheme.WindowBg };
        pagesHost.Controls.Add(cachePage); pagesHost.Controls.Add(backendPage); pagesHost.Controls.Add(infoPage);
        cachePage.BringToFront();

        // ---------- 底部日志控制台 + 状态栏 ----------
        var logCard = new Panel { Dock = DockStyle.Bottom, Height = 198, BackColor = UiTheme.Surface, Padding = new Padding(14, 6, 14, 10) };
        logCard.Paint += CardBorder;
        var logTitle = new Label { Text = "// CONSOLE  —  运行日志", Dock = DockStyle.Top, Height = 22, ForeColor = UiTheme.Accent, Font = new Font("Consolas", 8.5F, FontStyle.Bold), BackColor = UiTheme.Surface };
        _log.Dock = DockStyle.Fill;
        _log.BackColor = Color.FromArgb(4, 8, 13);
        _log.ForeColor = Color.FromArgb(167, 211, 226);
        _log.BorderStyle = BorderStyle.None;
        _log.Font = new Font("Consolas", 9.5F);
        logCard.Controls.Add(_log); logCard.Controls.Add(logTitle); logTitle.BringToFront();

        var statusBar = new Panel { Dock = DockStyle.Bottom, Height = 30, BackColor = Color.FromArgb(8, 13, 20), Padding = new Padding(14, 0, 0, 0) };
        _status.Dock = DockStyle.Fill; _status.ForeColor = Color.FromArgb(125, 158, 184); _status.BackColor = Color.FromArgb(8, 13, 20); _status.Font = new Font("Consolas", 9F); _status.TextAlign = ContentAlignment.MiddleLeft;
        _status.Text = "READY // 点击「扫描缓存」开始";
        statusBar.Controls.Add(_status);

        main.Controls.Add(pagesHost);
        main.Controls.Add(logCard);
        main.Controls.Add(statusBar);
        main.Controls.Add(header);
        header.BringToFront(); statusBar.BringToFront(); logCard.BringToFront(); pagesHost.BringToFront();

        Controls.Add(main);
        Controls.Add(sidebar);
        sidebar.BringToFront();
        main.BringToFront();

        var navCache = MakeNav("01   缓存工作台", 142, cachePage, true);
        var navBackend = MakeNav("02   热上传后端", 194, backendPage);
        var navInfo = MakeNav("03   使用说明", 246, infoPage);
        SelectPage(cachePage, navCache);

        Load += async (_, _) =>
        {
            _injectDllPath = FindInjectDll();
            UpdateDllLabel();
            var queueTimer = new System.Windows.Forms.Timer { Interval = 3000 };
            queueTimer.Tick += async (_, _) => await RefreshQueueAsync();
            queueTimer.Start();
            FormClosing += (_, _) =>
            {
                queueTimer.Stop();
                _leaseKeeperCts?.Cancel();
            };
            FormClosed += (_, _) =>
            {
                _relay?.Dispose();
                _relay = null;
                if (_leaseToken.Length > 0 && !Process.GetProcessesByName("VRChat").Any())
                {
                    try { _queue.ReleaseAsync(_leaseToken, "launcher-closed", CancellationToken.None).GetAwaiter().GetResult(); }
                    catch { }
                }
            };
            await RefreshQueueAsync();
            ApplyCurrentTheme();
            Log($"缓存目录: {_cacheBox.Text}");
            Log($"输出目录: {_outputBox.Text}");
            UpdateGameDirLabel();
            Log($"VRChat 游戏目录: {_vrchatDir}");
            Log($"AssetRipper 目录: {(_assetRipperDir.Length > 0 ? _assetRipperDir : "未找到（可点“AssetRipper 目录...”选择）")}");
            Log("V1.4.1 NEVERLOAD UI · 自动识别 Avatar/World TXT 并导出 .vrca / .vrcw");
            if (Directory.Exists(_cacheBox.Text)) await ScanAsync();
        };
    }

    private void CardBorder(object? sender, PaintEventArgs e)
    {
        if (sender is not Control c) return;
        using var pen = new Pen(Color.FromArgb(24, 42, 62), 1);
        e.Graphics.DrawRectangle(pen, 0, 0, c.Width - 1, c.Height - 1);
        using var glow = new SolidBrush(Color.FromArgb(0, 217, 255));
        e.Graphics.FillRectangle(glow, 0, 0, 3, Math.Min(c.Height, 26));
    }

    private static void StyleBtn(Button b, Color? back = null, Color? fore = null, bool accent = false)
    {
        b.FlatStyle = FlatStyle.Flat;
        b.FlatAppearance.BorderSize = 1;
        b.FlatAppearance.BorderColor = accent ? (fore ?? UiTheme.OnAccent) : Color.FromArgb(31, 52, 74);
        b.FlatAppearance.MouseOverBackColor = accent ? UiTheme.AccentHover : Color.FromArgb(20, 33, 50);
        b.BackColor = back ?? Color.FromArgb(14, 22, 34);
        b.ForeColor = fore ?? Color.FromArgb(205, 224, 240);
        b.Font = new Font("Microsoft YaHei UI", 9.3F, accent ? FontStyle.Bold : FontStyle.Regular);
        b.UseVisualStyleBackColor = false;
        b.Cursor = Cursors.Hand;
        b.AutoSize = false;
        if (b.Height < 28) b.Height = 32;
        b.Padding = new Padding(6, 0, 6, 0);
    }
    private void BrowseFolder(TextBox target)
    {
        using var dlg = new FolderBrowserDialog { SelectedPath = target.Text, ShowNewFolderButton = true };
        if (dlg.ShowDialog(this) == DialogResult.OK) target.Text = dlg.SelectedPath;
    }

    private void BrowseAssetRipper()
    {
        using var dlg = new FolderBrowserDialog { SelectedPath = "tools\\VRCWork", ShowNewFolderButton = false };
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
            @"tools\AssetRipper-2.0.0",
            @"tools\AssetRipper",
        };
        foreach (var dir in candidates)
        {
            if (!Directory.Exists(dir)) continue;
            if (Directory.GetFiles(dir, "AssetRipper*.exe", SearchOption.AllDirectories).Length > 0) return dir;
        }
        return "";
    }

    private static string FindVrchatDir()
    {
        var candidates = new List<string>();
        foreach (var d in DriveInfo.GetDrives())
        {
            try
            {
                if (!d.IsReady) continue;
                string r = d.RootDirectory.FullName;
                candidates.Add(Path.Combine(r, "SteamLibrary", "steamapps", "common", "VRChat"));
                candidates.Add(Path.Combine(r, "Program Files (x86)", "Steam", "steamapps", "common", "VRChat"));
                candidates.Add(Path.Combine(r, "Program Files", "Steam", "steamapps", "common", "VRChat"));
                candidates.Add(Path.Combine(r, "Steam", "steamapps", "common", "VRChat"));
                candidates.Add(Path.Combine(r, "Games", "Steam", "steamapps", "common", "VRChat"));
            }
            catch { }
        }
        return candidates.FirstOrDefault(Directory.Exists) ?? @"E:\SteamLibrary\steamapps\common\VRChat";
    }

    private static string GameDirSettingsFile => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "VrcModelRipper", "game_dir.txt");

    private static bool IsValidVrchatDir(string dir)
    {
        try { return !string.IsNullOrWhiteSpace(dir) && File.Exists(Path.Combine(dir, "VRChat.exe")); }
        catch { return false; }
    }

    private static string ResolveVrchatDir(string raw)
    {
        try
        {
            string dir = (raw ?? "").Trim().Trim('"').TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
            if (dir.Length == 0 || !Directory.Exists(dir)) return "";
            if (IsValidVrchatDir(dir)) return Path.GetFullPath(dir);
            string sub = Path.Combine(dir, "VRChat");
            if (IsValidVrchatDir(sub)) return Path.GetFullPath(sub);
            foreach (string child in Directory.EnumerateDirectories(dir))
            {
                if (IsValidVrchatDir(child)) return Path.GetFullPath(child);
            }
        }
        catch { }
        return "";
    }

    private static string LoadOrFindVrchatDir()
    {
        try
        {
            if (File.Exists(GameDirSettingsFile))
            {
                string saved = File.ReadAllText(GameDirSettingsFile).Trim();
                string resolved = ResolveVrchatDir(saved);
                if (resolved.Length > 0) return resolved;
            }
        }
        catch { }
        return FindVrchatDir();
    }

    private void SaveVrchatDir()
    {
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(GameDirSettingsFile)!);
            File.WriteAllText(GameDirSettingsFile, _vrchatDir, new UTF8Encoding(false));
        }
        catch (Exception ex) { Log("保存游戏目录设置失败: " + ex.Message); }
    }

    private void UpdateGameDirLabel()
    {
        bool ok = IsValidVrchatDir(_vrchatDir);
        _gameDirLabel.Text = $"游戏目录 // GAME: {_vrchatDir}" + (ok ? "" : "    [未找到 VRChat.exe，请点击“选择游戏目录...”]");
        _gameDirLabel.ForeColor = ok ? UiTheme.Text : UiTheme.Warning;
    }

    private void PickGameDir()
    {
        using var dlg = new FolderBrowserDialog
        {
            Description = "选择 VRChat 游戏目录（目录内必须包含 VRChat.exe，也可以选择它的上级 Steam 目录）",
            UseDescriptionForTitle = true,
            ShowNewFolderButton = false,
            SelectedPath = Directory.Exists(_vrchatDir) ? _vrchatDir : AppContext.BaseDirectory,
        };
        if (dlg.ShowDialog(this) != DialogResult.OK) return;
        string resolved = ResolveVrchatDir(dlg.SelectedPath);
        if (resolved.Length == 0)
        {
            MessageBox.Show(this, "所选目录内没有找到 VRChat.exe。\r\n请选择 VRChat 的安装目录（例如 ...\\steamapps\\common\\VRChat）。", Text, MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }
        _vrchatDir = resolved;
        SaveVrchatDir();
        UpdateGameDirLabel();
        Log("已选择 VRChat 游戏目录: " + _vrchatDir);
        _status.Text = "游戏目录已设置: " + _vrchatDir;
    }

    private void ApplyCurrentTheme()
    {
        _themeBtn.Visible = false;
        BackColor = UiTheme.WindowBg;
        ForeColor = UiTheme.Text;
        Invalidate(true);
    }

    private void Log(string message)
    {
        if (InvokeRequired) { BeginInvoke(new Action(() => Log(message))); return; }
        if (!string.IsNullOrEmpty(message)) message = message.Replace(BackendIp, MaskedBackend);
        _log.AppendText($"[{DateTime.Now:HH:mm:ss}] {message}\r\n");
    }

    private static bool IsOwnerHost()
    {
        return string.Equals(Environment.MachineName, "DESKTOP-EES5VFH", StringComparison.OrdinalIgnoreCase)
            && string.Equals(Environment.UserName, "<USER>", StringComparison.OrdinalIgnoreCase)
            && File.Exists(@"tools\id_ed25519");
    }

    private static readonly HttpClient QueueHttp = new() { Timeout = TimeSpan.FromSeconds(2) };
    private async Task RefreshQueueAsync()
    {
        try
        {
            string text = ""; await Task.CompletedTask;
            var m = System.Text.RegularExpressions.Regex.Match(text, "\"(?:current_queue|waiting|queue_length|count)\"\\s*:\\s*(\\d+)");
            if (m.Success)
            {
                int n = int.Parse(m.Groups[1].Value);
                _queueLabel.Text = n > 0 ? $"当前排队：{n} 人" : "当前排队：0 人（可直接使用）";
                _queueLabel.ForeColor = n > 0 ? UiTheme.Warning : UiTheme.Success;
            }
            else _queueLabel.Text = "当前排队：未知";
        }
        catch
        {
            _queueLabel.Text = "当前排队：--（队列服务未连接）";
            _queueLabel.ForeColor = UiTheme.Muted;
        }
    }

    private string FindInjectDll()
    {
        string[] candidates =
        {
            Path.Combine(AppContext.BaseDirectory, "dll", "nativebridge.dll"),
            "",
            "",
            Path.Combine(_vrchatDir, "nativebridge.dll")
        };
        return candidates.FirstOrDefault(File.Exists) ?? "";
    }

    private static string FindInjectorExe()
    {
        string[] candidates =
        {
            Path.Combine(AppContext.BaseDirectory, "Injector.exe"),
            Path.Combine(AppContext.BaseDirectory, "tools", "Injector.exe"),
            ""
        };
        return candidates.FirstOrDefault(File.Exists) ?? "";
    }

    private static bool IsPe64(string path)
    {
        try
        {
            using var fs = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
            using var br = new BinaryReader(fs);
            if (fs.Length < 0x40 || br.ReadUInt16() != 0x5A4D) return false;
            fs.Position = 0x3C;
            int pe = br.ReadInt32();
            if (pe <= 0 || pe + 6 > fs.Length) return false;
            fs.Position = pe;
            if (br.ReadUInt32() != 0x00004550) return false;
            return br.ReadUInt16() == 0x8664;
        }
        catch { return false; }
    }

    /// <summary>
    /// 点击“启用后端”前在本机做的静态预检；只读文件和探测队列，不申请 worker、不启动 VRChat。
    /// </summary>
    private async Task<List<string>> RunPreflightAsync()
    {
        var problems = new List<string>();
        string exe = Path.Combine(_vrchatDir, "VRChat.exe");
        if (!File.Exists(exe))
            problems.Add("VRChat 主程序: 缺少 " + exe);
        else
            Log("预检通过 [主程序]: " + exe);

        string eosDir = Path.Combine(_vrchatDir, "VRChat_Data", "Plugins", "x86_64");
        if (!Directory.Exists(eosDir))
            problems.Add("VRChat 安装不完整: 缺少目录 " + eosDir);

        string dll = File.Exists(_injectDllPath) ? _injectDllPath : FindInjectDll();
        if (dll.Length == 0 || !File.Exists(dll))
        {
            problems.Add("注入 DLL: 缺少 nativebridge.dll（应位于 " + Path.Combine(AppContext.BaseDirectory, "dll") + "，或点“选择 DLL 目录...”）");
        }
        else
        {
            try
            {
                long len = new FileInfo(dll).Length;
                if (len < 4096) problems.Add("注入 DLL 文件过小或损坏: " + dll);
                else if (!IsPe64(dll)) problems.Add("注入 DLL 不是有效的 64 位 PE 文件: " + dll);
                else Log($"预检通过 [注入 DLL]: {dll} ({len} 字节)");
            }
            catch (Exception ex) { problems.Add("注入 DLL 无法读取: " + dll + " — " + ex.Message); }
        }

        string injector = FindInjectorExe();
        if (injector.Length == 0)
            problems.Add("Injector.exe: 缺少自动注入器（应位于 " + Path.Combine(AppContext.BaseDirectory, "Injector.exe") + "）");
        else
        {
            try
            {
                long len = new FileInfo(injector).Length;
                if (len < 1024) problems.Add("Injector.exe 文件过小或损坏: " + injector);
                else Log($"预检通过 [Injector]: {injector} ({len} 字节)");
            }
            catch (Exception ex) { problems.Add("Injector.exe 无法读取: " + ex.Message); }
        }

        string bundled = Path.Combine(AppContext.BaseDirectory, "eos");
        foreach (string name in new[] { "EOSSDK-Win64-Shipping.dll", "libwinpthread-1.dll" })
        {
            string path = Path.Combine(bundled, name);
            try
            {
                if (!File.Exists(path) || new FileInfo(path).Length < 1024)
                    problems.Add("EOS 运行库: 缺少或损坏 " + path);
                else
                    Log($"预检通过 [EOS 运行库]: {path} ({new FileInfo(path).Length} 字节)");
            }
            catch (Exception ex) { problems.Add("EOS 运行库无法读取: " + path + " — " + ex.Message); }
        }

        try
        {
            using var resp = await QueueHttp.GetAsync(QueueBaseUrl + "/health");
            string body = await resp.Content.ReadAsStringAsync();
            if (!resp.IsSuccessStatusCode || !body.Contains("\"status\":\"ok\"", StringComparison.OrdinalIgnoreCase))
                problems.Add("队列服务异常: " + QueueBaseUrl + " 返回 HTTP " + (int)resp.StatusCode);
            else
                Log("预检通过 [队列服务]: " + QueueBaseUrl);
        }
        catch (Exception ex) { problems.Add("队列服务不可达: " + QueueBaseUrl + " — " + ex.Message); }
        return problems;
    }

    private void UpdateDllLabel()
    {
        _dllLabel.Text = _injectDllPath.Length > 0
            ? $"注入目录: {Path.GetDirectoryName(_injectDllPath)}  |  注入文件: {Path.GetFileName(_injectDllPath)}"
            : "注入 DLL 目录: 未选择";
    }

    private void PickInjectDll()
    {
        using var dlg = new FolderBrowserDialog
        {
            Description = "选择存放 nativebridge.dll 的目录（程序会自动选择目录内的 nativebridge.dll）",
            UseDescriptionForTitle = true,
            SelectedPath = _injectDllPath.Length > 0 && Directory.Exists(Path.GetDirectoryName(_injectDllPath))
                ? Path.GetDirectoryName(_injectDllPath)
                : (Directory.Exists(Path.Combine(AppContext.BaseDirectory, "dll")) ? Path.Combine(AppContext.BaseDirectory, "dll") : AppContext.BaseDirectory)
        };
        if (dlg.ShowDialog(this) == DialogResult.OK)
        {
            string dir = dlg.SelectedPath;
            string dll = Path.Combine(dir, "nativebridge.dll");
            if (!File.Exists(dll))
            {
                var found = Directory.GetFiles(dir, "*.dll").OrderBy(x => x).ToArray();
                if (found.Length == 0)
                {
                    MessageBox.Show(this, "该目录内没有 DLL 文件。", Text, MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    return;
                }
                dll = found[0];
            }
            _injectDllPath = dll;
            UpdateDllLabel();
            Log("已选择 DLL 目录: " + dir + "，自动注入文件: " + dll);
        }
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
            ResetListScroll();
            sw.Stop();
            int ok = _entries.Count(e => e.IsUnityFs);
            int copied = 0, missingTxt = 0;
            foreach (var e in _entries)
            {
                if (!e.IsUnityFs) continue;
                if (e.HasTxt)
                {
                    if (TryCopyCacheData(e, false, true)) copied++;
                }
                else missingTxt++;
            }
            _status.Text = $"扫描完成：{_entries.Count} 个缓存条目，{ok} 个 UnityFS，自动导出 {copied} 个；缺 TXT {missingTxt} 个，用时 {sw.Elapsed.TotalSeconds:F1}s";
            Log(_status.Text);
            if (_entries.Count == 0) Log("未找到 __data 文件。");
            if (missingTxt > 0)
            {
                string warn = $"有 {missingTxt} 个缓存目录缺少文件名包含 Avatar 或 World 的 TXT 文件，无法判断应导出为 .vrca 还是 .vrcw。\r\n\r\n请检查游戏缓存目录是否为默认路径，或检查 DLL 注入情况。";
                Log("[!] " + warn.Replace("\r\n\r\n", " "));
                _status.Text = $"扫描完成，但有 {missingTxt} 个缓存缺 TXT：请检查缓存目录是否为默认或检查 DLL 注入情况";
                MessageBox.Show(this, warn, Text, MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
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
                string leafDir = fi.Directory?.FullName ?? "";
                string cacheRoot = fi.Directory?.Parent?.FullName ?? "";
                string displayName = rootName;
                string cacheKind = "未知";
                string ext = "";
                string txtPath = "";
                string txtName = "";
                try
                {
                    var txts = string.IsNullOrEmpty(cacheRoot) ? new string[0] : Directory.EnumerateFiles(cacheRoot, "*.txt", SearchOption.TopDirectoryOnly).ToArray();
                    string chosen = txts.FirstOrDefault(t =>
                        Path.GetFileName(t).IndexOf("Avatar", StringComparison.OrdinalIgnoreCase) >= 0) ??
                        txts.FirstOrDefault(t =>
                        Path.GetFileName(t).IndexOf("World", StringComparison.OrdinalIgnoreCase) >= 0);
                    if (chosen != null)
                    {
                        txtPath = chosen;
                        txtName = Path.GetFileName(chosen);
                        string baseName = Path.GetFileNameWithoutExtension(chosen);
                        if (baseName.Trim().Length > 0) displayName = baseName.Trim();
                        if (txtName.IndexOf("Avatar", StringComparison.OrdinalIgnoreCase) >= 0)
                        {
                            cacheKind = "Avatar";
                            ext = ".vrca";
                        }
                        else
                        {
                            cacheKind = "World";
                            ext = ".vrcw";
                        }
                    }
                }
                catch { }
                result.Add(new CacheEntry
                {
                    DataPath = file, RootName = rootName, LeafName = leaf, Size = fi.Length,
                    LastWrite = fi.LastWriteTime, UnityVersion = ver, State = unity ? "可导出" : "非 UnityFS",
                    IsUnityFs = unity, DisplayName = displayName, CacheKind = cacheKind, ExportExtension = ext,
                    TxtPath = txtPath, TxtName = txtName, CacheRootDir = cacheRoot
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
            string.IsNullOrEmpty(e.DisplayName) ? e.RootName : e.DisplayName,
            e.LeafName,
            (e.Size / 1048576.0).ToString("F2"),
            e.UnityVersion,
            e.LastWrite.ToString("yyyy-MM-dd HH:mm:ss"),
            e.IsUnityFs ? (e.CacheKind == "Avatar" ? "Avatar → .vrca" : e.CacheKind == "World" ? "World → .vrcw" : "缺 TXT / 未知") : "未知",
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
            item.BackColor = (q.Length == 0 || e.Source.Contains(q, StringComparison.OrdinalIgnoreCase) || (e.DisplayName ?? "").Contains(q, StringComparison.OrdinalIgnoreCase) || e.CacheKind.Contains(q, StringComparison.OrdinalIgnoreCase) || e.UnityVersion.Contains(q, StringComparison.OrdinalIgnoreCase))
                ? UiTheme.Surface : UiTheme.SurfaceAlt;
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
        int ok = 0, missing = 0;
        foreach (var e in selected)
        {
            if (!e.HasTxt)
            {
                missing++;
                continue;
            }
            if (TryCopyCacheData(e, true, true)) ok++;
        }
        if (missing > 0)
        {
            string warn = $"有 {missing} 个选中的缓存缺少文件名包含 Avatar 或 World 的 TXT 文件，无法判断导出类型。\r\n\r\n请检查游戏缓存目录是否为默认路径，或检查 DLL 注入情况。";
            Log("[!] " + warn.Replace("\r\n\r\n", " "));
            MessageBox.Show(this, warn, Text, MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }
        if (ok > 0) Log($"已按 TXT 类型导出 {ok} 个缓存到上级目录");
    }

    private bool TryCopyCacheData(CacheEntry e, bool openFolder, bool quietIfSame)
    {
        try
        {
            if (!e.HasTxt || string.IsNullOrEmpty(e.ExportExtension))
            {
                Log($"缺少 Avatar/World TXT，无法导出: {e.DataPath}");
                return false;
            }
            if (string.IsNullOrEmpty(e.CacheRootDir) || !Directory.Exists(e.CacheRootDir)) return false;
            string dst = Path.Combine(e.CacheRootDir, SafeName(e.DisplayName) + e.ExportExtension);
            if (string.Equals(Path.GetFullPath(dst), Path.GetFullPath(e.DataPath), StringComparison.OrdinalIgnoreCase)) return false;
            if (File.Exists(dst))
            {
                var old = new FileInfo(dst);
                if (old.Length == e.Size && quietIfSame)
                {
                    Log($"已存在同大小 {e.ExportExtension}: {dst}");
                    return false;
                }
            }
            File.Copy(e.DataPath, dst, true);
            Log($"自动导出 [{e.CacheKind} / {e.TxtName}] -> {dst} ({e.Size / 1048576.0:F2} MB)");
            if (openFolder) OpenFolder(e.CacheRootDir);
            return true;
        }
        catch (Exception ex)
        {
            Log($"按 TXT 导出失败 {e.DataPath}: {ex.Message}");
            return false;
        }
    }

    private void ResetListScroll()
    {
        try
        {
            if (!_list.IsHandleCreated) return;
            // WM_HSCROLL / WM_VSCROLL with SB_TOP / SB_LEFT=6 -> 回到最左/最上，避免开头列被遮住。
            SendMessage(_list.Handle, 0x0114, (IntPtr)6, IntPtr.Zero);
            SendMessage(_list.Handle, 0x0115, (IntPtr)6, IntPtr.Zero);
            _list.Invalidate();
        }
        catch { }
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
        ResetListScroll();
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

    private void WriteBackendConfig(bool logResult, string host, int tcp, int http)
    {
        try
        {
            string configPath = Path.Combine(_vrchatDir, "config.json");
            var cfg = new Dictionary<string, object>
            {
                ["ip"] = host,
                ["ports"] = new Dictionary<string, int> { ["tcp"] = tcp, ["http"] = http },
                ["logger"] = true,
            };
            string json = JsonSerializer.Serialize(cfg, new JsonSerializerOptions { WriteIndented = true }) + "\n";
            File.WriteAllText(configPath, json, new UTF8Encoding(false));
            if (logResult) Log($"已写入后端配置: {configPath} -> {host}:{tcp}/{http}");
        }
        catch (Exception ex) { Log("写入后端配置失败: " + ex.Message); }
    }

    private static bool TcpReachable(string host, int port, int timeoutMs)
    {
        try
        {
            using var client = new TcpClient();
            var ar = client.BeginConnect(host, port, null, null);
            if (!ar.AsyncWaitHandle.WaitOne(timeoutMs)) return false;
            client.EndConnect(ar);
            return true;
        }
        catch { return false; }
    }

    private Process? LaunchVrchatBypassEac(string host, int tcp, int http)
    {
        try
        {
            string exe = Path.Combine(_vrchatDir, "VRChat.exe");
            if (!File.Exists(exe)) { Log("找不到 VRChat.exe: " + exe); return null; }
            var existing = Process.GetProcessesByName("VRChat").FirstOrDefault();
            if (existing != null)
            {
                Log($"VRChat 已在运行: PID {existing.Id}，不重复启动。");
                _status.Text = $"VRChat 已在运行 PID {existing.Id}";
                return null;
            }
            DeployBundledRuntime();
            string eos = Path.Combine(_vrchatDir, "VRChat_Data", "Plugins", "x86_64", "EOSSDK-Win64-Shipping.dll");
            long eosSize = File.Exists(eos) ? new FileInfo(eos).Length : 0;
            Log($"EOSSDK 文件: {eos}  大小={eosSize}");
            if (!File.Exists(Path.Combine(_vrchatDir, "libwinpthread-1.dll")))
                Log("警告: VRChat 根目录仍缺少 libwinpthread-1.dll，请检查整合包 eos 目录是否完整。");
            WriteBackendConfig(false, host, tcp, http);
            bool backendOk = TcpReachable(host, tcp, 1500);
            Log($"Linux EAC 后端 {host}:{tcp} 可达: {backendOk}");
            if (!backendOk)
            {
                Log("后端 TCP 端口不可达，取消启动 VRChat.exe");
                return null;
            }
            Log("绕过 EAC 启动方式：直接启动 VRChat.exe，不使用 launch.exe / start_protected_game.exe");
            var psi = new ProcessStartInfo(exe) { WorkingDirectory = _vrchatDir, UseShellExecute = true };
            var p = Process.Start(psi);
            if (p == null) { Log("Process.Start 返回空，VRChat 未启动"); return null; }
            Thread.Sleep(800);
            Log($"已启动 VRChat.exe，PID={p.Id}，EOS 后端={host}:{tcp}");
            _status.Text = $"已绕过 EAC 启动 VRChat.exe PID={p.Id}（Linux 后端 {host}:{tcp}）";
            _ = AutoInjectAfterLaunchAsync(p);
            return p;
        }
        catch (Exception ex)
        {
            Log("绕过 EAC 启动失败: " + ex.Message);
            return null;
        }
    }

    private void DeployBundledRuntime()
    {
        try
        {
            string bundled = Path.Combine(AppContext.BaseDirectory, "eos");
            string srcEos = Path.Combine(bundled, "EOSSDK-Win64-Shipping.dll");
            string srcPth = Path.Combine(bundled, "libwinpthread-1.dll");
            string dstEos = Path.Combine(_vrchatDir, "VRChat_Data", "Plugins", "x86_64", "EOSSDK-Win64-Shipping.dll");
            string dstPth = Path.Combine(_vrchatDir, "libwinpthread-1.dll");

            if (File.Exists(srcEos))
            {
                Directory.CreateDirectory(Path.GetDirectoryName(dstEos)!);
                if (!SameFileContent(srcEos, dstEos))
                {
                    if (File.Exists(dstEos) && !File.Exists(dstEos + ".orig-backup")) File.Copy(dstEos, dstEos + ".orig-backup", true);
                    File.Copy(srcEos, dstEos, true);
                    Log("已自动部署替换版 EOSSDK 到 VRChat 插件目录");
                }
                else Log("替换版 EOSSDK 已存在");
            }
            else Log("警告: 整合包缺少 eos\\EOSSDK-Win64-Shipping.dll");

            if (File.Exists(srcPth))
            {
                if (!SameFileContent(srcPth, dstPth))
                {
                    if (File.Exists(dstPth) && !File.Exists(dstPth + ".orig-backup")) File.Copy(dstPth, dstPth + ".orig-backup", true);
                    File.Copy(srcPth, dstPth, true);
                    Log("已自动部署 libwinpthread-1.dll 到 VRChat 根目录");
                }
                else Log("libwinpthread-1.dll 已存在");
            }
            else Log("警告: 整合包缺少 eos\\libwinpthread-1.dll");
        }
        catch (Exception ex) { Log("自动部署运行库失败: " + ex.Message); }
    }

    private static bool SameFileContent(string a, string b)
    {
        if (!File.Exists(a) || !File.Exists(b)) return false;
        var fa = new FileInfo(a); var fb = new FileInfo(b);
        if (fa.Length != fb.Length) return false;
        return File.ReadAllBytes(a).SequenceEqual(File.ReadAllBytes(b));
    }

    private async Task AutoInjectAfterLaunchAsync(Process game)
    {
        try
        {
            string injector = FindInjectorExe();
            string dll = File.Exists(_injectDllPath) ? _injectDllPath : FindInjectDll();
            if (injector.Length == 0 || !File.Exists(injector)) { Log("自动注入失败: 找不到 Injector.exe"); return; }
            if (dll.Length == 0) { Log("自动注入失败: 找不到 nativebridge.dll"); return; }
            Log($"自动注入等待游戏初始化: PID {game.Id}");
            // 等 VRChat 主窗口出现，再给渲染/资源加载留出一点启动时间
            for (int i = 0; i < 60; i++)
            {
                await Task.Delay(1000);
                try
                {
                    game.Refresh();
                    if (game.HasExited) { Log("自动注入取消: VRChat 已退出"); return; }
                    if (game.MainWindowHandle != IntPtr.Zero && !string.IsNullOrWhiteSpace(game.MainWindowTitle)) break;
                }
                catch { }
            }
            await Task.Delay(8000);
            if (game.HasExited) { Log("自动注入取消: VRChat 已退出"); return; }
            string logPath = Path.Combine(Path.GetTempPath(), "auto-inject.log");
            try { if (File.Exists(logPath)) File.Delete(logPath); } catch { }
            string args = $"/c \"\"{injector}\" {game.Id} \"{dll}\" > \"{logPath}\" 2>&1\"";
            Log($"自动注入: \"{injector}\" {game.Id} \"{dll}\"");
            var psi = new ProcessStartInfo("cmd.exe", args) { UseShellExecute = true, Verb = "runas", WindowStyle = ProcessWindowStyle.Hidden };
            using var proc = Process.Start(psi);
            if (proc != null) await proc.WaitForExitAsync();
            await Task.Delay(500);
            string result = File.Exists(logPath) ? File.ReadAllText(logPath).Trim() : "(无注入日志)";
            Log("自动注入结果: " + result.Replace("\r", " ").Replace("\n", " "));
            _status.Text = result.Contains("returned=", StringComparison.OrdinalIgnoreCase)
                ? $"自动注入完成 PID {game.Id}: {dll}"
                : $"自动注入可能失败，请查看日志 PID {game.Id}";
        }
        catch (System.ComponentModel.Win32Exception ex) when (ex.NativeErrorCode == 1223)
        {
            Log("自动注入取消: 用户拒绝了管理员权限");
        }
        catch (Exception ex) { Log("自动注入异常: " + ex.Message); }
    }

    /// <summary>
    /// One click on Windows: ask the Linux queue to load a backend worker, wait
    /// for the lease to be granted and its public TCP entry to answer, write the
    /// granted endpoint into VRChat config.json, and only then start VRChat.exe.
    /// </summary>
    private async Task EnableBackendAndLaunchAsync()
    {
        if (_enablingBackend) return;
        _enablingBackend = true;
        _enableBackendBtn.Enabled = false;
        _releaseBackendBtn.Enabled = false;
        string token = "";
        bool success = false;
        using var cancel = new CancellationTokenSource();
        CancellationToken ct = cancel.Token;
        try
        {
            if (Process.GetProcessesByName("VRChat").Length > 0)
            {
                Log("本机 VRChat 已在运行，未申请新的 Linux 后端。");
                MessageBox.Show(this, "检测到本机 VRChat 已在运行。\r\n请先关闭当前 VRChat，再点击“启用后端”。", Text, MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }
            _status.Text = "正在执行启用前预检...";
            var problems = await RunPreflightAsync();
            if (problems.Count > 0)
            {
                string report = "启用后端前预检未通过，未向 Linux 申请 worker：\r\n\r\n• " + string.Join("\r\n• ", problems);
                Log("预检未通过，共 " + problems.Count + " 项：");
                foreach (string item in problems) Log("  [缺失] " + item);
                _status.Text = "预检未通过：" + problems.Count + " 项缺失，未申请后端";
                MessageBox.Show(this, report, Text + " - 预检未通过", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }
            Log("启用前预检全部通过（主程序 / 注入 DLL / Injector / EOS 运行库 / 队列服务）");

            Log("启用后端：先向 Linux 队列申请 worker（此时本机 VRChat 尚未启动）...");
            _status.Text = "正在向 Linux 端申请后端...";
            UpdateBackendLabel("申请中...");
            var lease = await _queue.AcquireAsync(ct);
            token = lease.Token;
            _leaseToken = token;
            var sw = Stopwatch.StartNew();
            int lastPos = int.MinValue, lastTotal = -1;
            string lastStatus = "";
            while (lease.Status != "granted")
            {
                ct.ThrowIfCancellationRequested();
                if (lease.Status == "failed")
                    throw new BackendApiException($"Linux 端 worker {lease.WorkerName} 启动失败：{lease.Message}\r\n该 worker 已被临时隔离，重新点击“启用后端”会自动换下一个空闲 worker。");
                if (lease.HttpStatus == 404 || lease.Status == "expired")
                    throw new BackendApiException("后端租约已过期或被服务端清理，请重新点击“启用后端”");
                if (lease.HttpStatus != 200)
                    throw new BackendApiException($"查询后端状态失败（HTTP {lease.HttpStatus}）{lease.Message}");
                if (lease.Status == "queued")
                {
                    if (lease.Position != lastPos || lease.Total != lastTotal)
                    {
                        lastPos = lease.Position; lastTotal = lease.Total;
                        Log($"正在排队：第 {lease.Position} 位 / 共 {lease.Total} 人（当前空闲 worker {lease.FreeWorkers}/{lease.Capacity}）");
                    }
                    _status.Text = $"正在排队：第 {lease.Position} 位 / 共 {lease.Total} 人";
                }
                else if (lease.Status == "starting")
                {
                    if (lastStatus != "starting")
                        Log($"Linux 端正在加载后端进程：worker {lease.WorkerName}（guard + Proton + VRChat，首次约 30-60 秒）...");
                    _status.Text = $"等待 Linux 端启动后端进程 {lease.WorkerName} ... 已等待 {sw.Elapsed.TotalSeconds:F0}s";
                }
                else
                {
                    throw new BackendApiException($"后端返回未知状态: {lease.Status} {lease.Message}");
                }
                lastStatus = lease.Status;
                await Task.Delay(1000, ct);
                lease = await _queue.StatusAsync(token, ct);
            }
            string host = lease.Host;
            int tcp = lease.Tcp;
            int http = lease.Http;
            if (host.Length == 0 || tcp <= 0)
                throw new BackendApiException("后端已授权，但响应中缺少 host/tcp");
            _leaseSummary = $"worker {lease.WorkerName} @ {host}:{tcp} (http {http})";
            int limitSeconds = lease.SessionLimitSeconds > 0 ? lease.SessionLimitSeconds : 360;
            int initialRemain = lease.RemainingSeconds > 0 ? lease.RemainingSeconds : limitSeconds;
            DateTime localDeadline = DateTime.UtcNow.AddSeconds(initialRemain);
            Log($"Linux 后端已就绪：{_leaseSummary}，本次使用限时 {limitSeconds} 秒（{limitSeconds / 60} 分钟），倒计时从 granted 开始");
            _status.Text = $"Linux 后端 {lease.WorkerName} 已启动，正在确认公网入口 {host}:{tcp} ...";
            UpdateBackendLabel($"{lease.WorkerName} 启动中", initialRemain, tcp, http);

            bool reachable = false;
            for (int i = 0; i < 20; i++)
            {
                ct.ThrowIfCancellationRequested();
                if (TcpReachable(host, tcp, 1500)) { reachable = true; break; }
                await Task.Delay(1000, ct);
            }
            if (!reachable)
                throw new BackendApiException($"Linux 后端已启动（{lease.WorkerName}），但公网入口 {host}:{tcp} 20 秒内不可达；未启动游戏");

            Log($"公网入口验证通过：{host}:{tcp} 可连接，现在才启动本机 VRChat");
            _status.Text = $"后端 {lease.WorkerName} 已就绪，正在启动本机 VRChat...";
            _relay?.Dispose();
            _relay = new LocalRelay(host, tcp, http);
            _relay.Start();
            int localTcp = _relay.LocalTcp;
            int localHttp = _relay.LocalHttp;
            Log($"V1.3 本机回环中继已启动：localhost:{localTcp} → {host}:{tcp}（EOS websocket），localhost:{localHttp} → {host}:{http}（HTTP）");
            Process? game = LaunchVrchatBypassEac("localhost", localTcp, localHttp);
            if (game == null) throw new BackendApiException("启动本机 VRChat 失败，将释放 Linux 后端");
            StartLeaseKeeper(token, game, lease.WorkerName, host, tcp, http, localDeadline, limitSeconds);
            success = true;
            _releaseBackendBtn.Enabled = true;
            int shownRemain = Math.Max(0, (int)(localDeadline - DateTime.UtcNow).TotalSeconds);
            _status.Text = $"后端 {lease.WorkerName} 在线 @ {host}:{tcp} | 剩余 {shownRemain / 60:D2}:{shownRemain % 60:D2} | VRChat PID {game.Id}";
            UpdateBackendLabel($"{lease.WorkerName} 在线", shownRemain, tcp, http);
            Log($"顺序完成：Linux 后端 {lease.WorkerName} 已启动 → config.json 指向本机中继 localhost:{localTcp}/{localHttp} → 本机 VRChat PID {game.Id} 已启动（后端公网 {host}:{tcp}）");
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            Log("已取消启用后端");
            _status.Text = "已取消启用后端";
        }
        catch (Exception ex)
        {
            Log("启用后端失败: " + ex.Message);
            _status.Text = "启用后端失败: " + ex.Message;
            MessageBox.Show(this, ex.Message, Text, MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }
        finally
        {
            if (!success && token.Length > 0)
            {
                if (_leaseToken == token) _leaseToken = "";
                try
                {
                    await _queue.ReleaseAsync(token, "windows-enable-failed", CancellationToken.None);
                    Log("已回滚：释放未投入使用的 Linux 后端 " + token.Substring(0, Math.Min(10, token.Length)));
                }
                catch (Exception rex) { Log("回滚释放后端失败: " + rex.Message); }
            }
            _enablingBackend = false;
            _enableBackendBtn.Enabled = true;
            _releaseBackendBtn.Enabled = _leaseKeeperCts != null && _leaseToken.Length > 0;
            if (!success && _leaseKeeperCts == null) UpdateBackendLabel("未启用");
            if (!success) { _relay?.Dispose(); _relay = null; }
        }
    }

    private void StartLeaseKeeper(string token, Process game, string workerName, string host, int tcp, int http, DateTime localDeadline, int limitSeconds)
    {
        _leaseKeeperCts?.Cancel();
        _leaseToken = token;
        _leaseSummary = $"worker {workerName} @ {host}:{tcp}";
        var cts = new CancellationTokenSource();
        _leaseKeeperCts = cts;
        _ = Task.Run(() => LeaseKeeperLoopAsync(token, game, workerName, host, tcp, http, localDeadline, limitSeconds, cts.Token));
    }

    private async Task LeaseKeeperLoopAsync(string token, Process game, string workerName, string host, int tcp, int http, DateTime localDeadline, int limitSeconds, CancellationToken ct)
    {
        try
        {
            int exitTicks = 0;
            bool closingSoon = false;
            while (!ct.IsCancellationRequested)
            {
                await Task.Delay(5000, ct).ConfigureAwait(false);
                double localRemaining = (localDeadline - DateTime.UtcNow).TotalSeconds;
                if (localRemaining <= 0)
                {
                    // Windows 端本地硬截止：不依赖心跳/网络，到点直接强杀本机 VRChat。
                    try
                    {
                        if (!game.HasExited)
                        {
                            game.Kill(true);
                            Log($"已到使用上限，Windows 端强制终止 VRChat.exe PID {game.Id}（整棵进程树）");
                        }
                    }
                    catch (Exception killEx) { Log("强制终止 VRChat 失败: " + killEx.Message); }
                    await ReleaseTokenAsync(token, "windows-session-limit").ConfigureAwait(false);
                    _relay?.Dispose(); _relay = null;
                    PostUi(() =>
                    {
                        if (_leaseToken == token)
                        {
                            _leaseToken = "";
                            _leaseSummary = "";
                            _releaseBackendBtn.Enabled = false;
                            _status.Text = $"使用时长已到（{limitSeconds / 60} 分钟），已强制终止本机 VRChat";
                            UpdateBackendLabel("已到期", 0, tcp, http);
                        }
                    });
                    return;
                }
                bool exited = false;
                try { game.Refresh(); exited = game.HasExited; }
                catch { exited = true; }
                if (exited)
                {
                    exitTicks++;
                    if (exitTicks >= 2)
                    {
                        _relay?.Dispose(); _relay = null;
                        if (!closingSoon)
                        {
                            Log($"检测到本机 VRChat 已退出，自动释放 Linux 后端 {workerName}");
                            await ReleaseTokenAsync(token, "game-exited").ConfigureAwait(false);
                        }
                        PostUi(() =>
                        {
                            if (_leaseToken == token)
                            {
                                _leaseToken = "";
                                _leaseSummary = "";
                                _releaseBackendBtn.Enabled = false;
                                _status.Text = closingSoon
                                    ? "使用时长已到（6 分钟），Linux 后端已回收"
                                    : "VRChat 已退出，Linux 后端已释放";
                                if (closingSoon) UpdateBackendLabel("已到期", 0, tcp, http);
                                else UpdateBackendLabel("未启用");
                            }
                        });
                        return;
                    }
                }
                else exitTicks = 0;

                try
                {
                    var lease = await _queue.HeartbeatAsync(token, ct).ConfigureAwait(false);
                    if (lease.HttpStatus == 404 || lease.Status == "expired")
                    {
                        string endMessage = string.IsNullOrWhiteSpace(lease.Message)
                            ? "使用时长已到（6 分钟），Linux 后端已回收"
                            : lease.Message;
                        Log(endMessage + $"（{workerName}）");
                        try
                        {
                            if (!game.HasExited)
                            {
                                game.Kill(true);
                                Log($"服务端已到使用上限，Windows 端强制终止 VRChat.exe PID {game.Id}");
                            }
                        }
                        catch (Exception killEx) { Log("强制终止 VRChat 失败: " + killEx.Message); }
                        _relay?.Dispose(); _relay = null;
                        PostUi(() =>
                        {
                            if (_leaseToken == token)
                            {
                                _leaseToken = "";
                                _leaseSummary = "";
                                _releaseBackendBtn.Enabled = false;
                                _status.Text = endMessage;
                                UpdateBackendLabel("已到期", 0, tcp, http);
                            }
                        });
                        return;
                    }
                    if (lease.Status == "granted")
                    {
                        int remain = lease.RemainingSeconds;
                        if ((remain <= 10 || localRemaining <= 10) && !closingSoon)
                        {
                            closingSoon = true;
                            Log("使用时间剩余不足 10 秒，正在关闭本机 VRChat；到点未退出将强制终止");
                            try { if (!game.HasExited) game.CloseMainWindow(); }
                            catch { }
                        }
                        PostUi(() =>
                        {
                            if (_leaseToken != token) return;
                            _status.Text = closingSoon
                                ? $"使用时间即将结束 | 正在关闭 VRChat | 剩余 {Math.Max(0, Math.Min(remain, localRemaining)):F0} 秒"
                                : $"后端 {workerName} 在线 @ {host}:{tcp} | 剩余 {remain / 60:D2}:{remain % 60:D2} | VRChat PID {game.Id}";
                            int shownLeft = Math.Max(0, (int)Math.Min(remain, localRemaining));
                            UpdateBackendLabel(closingSoon ? $"{workerName} 即将到期" : $"{workerName} 在线", shownLeft, tcp, http);
                        });
                    }
                }
                catch (OperationCanceledException) { throw; }
                catch (Exception ex) { Log("后端心跳失败（下次重试）: " + ex.Message); }
            }
        }
        catch (OperationCanceledException) { }
        catch (Exception ex) { Log("后端租约守护异常: " + ex.Message); }
    }

    private async Task ReleaseTokenAsync(string token, string reason)
    {
        try
        {
            await _queue.ReleaseAsync(token, reason, CancellationToken.None).ConfigureAwait(false);
            Log("Linux 后端已释放: " + _leaseSummary + " (" + reason + ")");
        }
        catch (Exception ex) { Log("释放后端失败: " + ex.Message); }
    }

    private async Task ReleaseBackendAsync(string reason)
    {
        var keeper = _leaseKeeperCts;
        _leaseKeeperCts = null;
        try { keeper?.Cancel(); } catch { }
        _relay?.Dispose();
        _relay = null;
        string token = _leaseToken;
        string summary = _leaseSummary;
        _leaseToken = "";
        _leaseSummary = "";
        _releaseBackendBtn.Enabled = false;
        UpdateBackendLabel("未启用");
        if (token.Length == 0)
        {
            Log("当前没有由本工具持有的后端租约");
            _status.Text = "当前没有可释放的后端";
            return;
        }
        _status.Text = "正在释放 Linux 后端...";
        Log($"正在释放 Linux 后端：{summary} ({reason})");
        try
        {
            await _queue.ReleaseAsync(token, reason, CancellationToken.None);
            Log("Linux 后端已释放: " + summary);
            _status.Text = "Linux 后端已释放";
        }
        catch (Exception ex)
        {
            Log("释放后端失败: " + ex.Message);
            _status.Text = "释放后端失败: " + ex.Message;
        }
    }

    private void UpdateBackendLabel(string state, int? remainingSeconds = null, int? tcpPort = null, int? httpPort = null)
    {
        if (InvokeRequired) { PostUi(() => UpdateBackendLabel(state, remainingSeconds, tcpPort, httpPort)); return; }
        string remaining = remainingSeconds.HasValue
            ? $"{Math.Max(0, remainingSeconds.Value) / 60:D2}:{Math.Max(0, remainingSeconds.Value) % 60:D2}"
            : "--:--";
        string ports = tcpPort.HasValue ? (httpPort.HasValue ? $"{tcpPort.Value}/{httpPort.Value}" : tcpPort.Value.ToString()) : "--";
        _backendLabel.Text = $"后端：{state} | 剩余：{remaining} | 端口：{ports}";
        if (!remainingSeconds.HasValue) _backendLabel.ForeColor = UiTheme.Muted;
        else if (remainingSeconds.Value <= 60) _backendLabel.ForeColor = UiTheme.Danger;
        else if (remainingSeconds.Value <= 300) _backendLabel.ForeColor = UiTheme.Warning;
        else _backendLabel.ForeColor = UiTheme.Success;
    }

    private void PostUi(Action action)
    {
        if (IsDisposed || !IsHandleCreated) return;
        try { BeginInvoke(action); }
        catch (InvalidOperationException) { }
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
