using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows.Forms;
using Microsoft.Win32;

[assembly: System.Reflection.AssemblyTitle("Free Up RAM Space")]
[assembly: System.Reflection.AssemblyProduct("Free Up RAM Space")]
[assembly: System.Reflection.AssemblyVersion("1.0.0.0")]

namespace FreeUpRamSpace
{
    internal static class Program
    {
        [STAThread]
        private static void Main()
        {
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            Application.Run(new MainForm());
        }
    }

    public class MainForm : Form
    {
        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Auto)]
        private class MEMORYSTATUSEX
        {
            public uint dwLength;
            public uint dwMemoryLoad;
            public ulong ullTotalPhys;
            public ulong ullAvailPhys;
            public ulong ullTotalPageFile;
            public ulong ullAvailPageFile;
            public ulong ullTotalVirtual;
            public ulong ullAvailVirtual;
            public ulong ullAvailExtendedVirtual;
            public MEMORYSTATUSEX() { dwLength = (uint)Marshal.SizeOf(typeof(MEMORYSTATUSEX)); }
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct PERFORMANCE_INFORMATION
        {
            public int cb;
            public IntPtr CommitTotal;
            public IntPtr CommitLimit;
            public IntPtr CommitPeak;
            public IntPtr PhysicalTotal;
            public IntPtr PhysicalAvailable;
            public IntPtr SystemCache;
            public IntPtr KernelTotal;
            public IntPtr KernelPaged;
            public IntPtr KernelNonpaged;
            public IntPtr PageSize;
            public int HandleCount;
            public int ProcessCount;
            public int ThreadCount;
        }

        [DllImport("kernel32.dll", CharSet = CharSet.Auto, SetLastError = true)]
        private static extern bool GlobalMemoryStatusEx([In, Out] MEMORYSTATUSEX lpBuffer);

        [DllImport("psapi.dll", SetLastError = true)]
        private static extern bool GetPerformanceInfo([Out] out PERFORMANCE_INFORMATION pPerformanceInformation, [In] int cb);

        [DllImport("psapi.dll", SetLastError = true)]
        private static extern bool EmptyWorkingSet(IntPtr hProcess);

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern bool SetProcessWorkingSetSize(IntPtr proc, IntPtr min, IntPtr max);

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern IntPtr OpenProcess(uint dwDesiredAccess, bool bInheritHandle, int dwProcessId);

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern bool CloseHandle(IntPtr hObject);

        [DllImport("ntdll.dll")]
        private static extern int NtSetSystemInformation(int SystemInformationClass, IntPtr SystemInformation, int SystemInformationLength);

        [DllImport("advapi32.dll", SetLastError = true)]
        private static extern bool OpenProcessToken(IntPtr ProcessHandle, uint DesiredAccess, out IntPtr TokenHandle);

        [DllImport("advapi32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
        private static extern bool LookupPrivilegeValue(string lpSystemName, string lpName, out LUID lpLuid);

        [DllImport("advapi32.dll", SetLastError = true)]
        private static extern bool AdjustTokenPrivileges(IntPtr TokenHandle, bool DisableAllPrivileges, ref TOKEN_PRIVILEGES NewState, int BufferLength, IntPtr PreviousState, IntPtr ReturnLength);

        [DllImport("kernel32.dll")]
        private static extern IntPtr GetCurrentProcess();

        [StructLayout(LayoutKind.Sequential)]
        private struct LUID
        {
            public uint LowPart;
            public int HighPart;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct LUID_AND_ATTRIBUTES
        {
            public LUID Luid;
            public uint Attributes;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct TOKEN_PRIVILEGES
        {
            public uint PrivilegeCount;
            public LUID_AND_ATTRIBUTES Privilege;
        }

        private Label lblSummary;
        private Label lblDetails;
        private ProgressBar barMemory;
        private ListView lvProcesses;
        private Label lblStatus;
        private Button btnRefresh;
        private Button btnTrimSelected;
        private Button btnTrimAll;
        private Button btnExtreme;
        private Button btnEndTask;
        private Button btnClearClipboard;
        private CheckBox chkOnlyLarge;
        private Timer refreshTimer;
        private ToolTip toolTips;
        private readonly Color accent = Color.FromArgb(0, 120, 215);

        public MainForm()
        {
            Text = "Free Up RAM Space";
            Width = 980;
            Height = 700;
            MinimumSize = new Size(980, 560);
            StartPosition = FormStartPosition.CenterScreen;
            Icon = LoadAppIcon();
            Font = new Font("Segoe UI", 9F, FontStyle.Regular, GraphicsUnit.Point);

            BuildUi();
            RefreshAll();
        }

        private static Icon LoadAppIcon()
        {
            try
            {
                using (Stream stream = typeof(MainForm).Assembly.GetManifestResourceStream("FreeUpRamSpace.bern.ico"))
                {
                    if (stream != null) return new Icon(stream);
                }
            }
            catch
            {
            }

            try
            {
                Icon associated = Icon.ExtractAssociatedIcon(Application.ExecutablePath);
                if (associated != null) return associated;
            }
            catch
            {
            }

            return SystemIcons.Application;
        }

        private void BuildUi()
        {
            var root = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 1,
                RowCount = 4,
                Padding = new Padding(12),
                BackColor = Color.White
            };
            root.RowStyles.Add(new RowStyle(SizeType.Absolute, 130));
            root.RowStyles.Add(new RowStyle(SizeType.Absolute, 52));
            root.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            root.RowStyles.Add(new RowStyle(SizeType.Absolute, 44));

            var header = new Panel { Dock = DockStyle.Fill, Padding = new Padding(0) };
            var title = new Label
            {
                Text = "Free Up RAM Space",
                Font = new Font("Segoe UI", 20F, FontStyle.Bold),
                AutoSize = true,
                Location = new Point(0, 0),
                ForeColor = Color.FromArgb(32, 32, 32)
            };
            var subtitle = new Label
            {
                Text = "Review memory usage and reclaim RAM by trimming working sets or closing memory-heavy apps. Actions are safe and reversible, but closing apps may lose unsaved work.",
                Font = new Font("Segoe UI", 9F),
                AutoSize = false,
                Location = new Point(2, 42),
                Size = new Size(920, 20),
                ForeColor = Color.FromArgb(80, 80, 80),
                Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right
            };
            barMemory = new ProgressBar
            {
                Location = new Point(2, 72),
                Size = new Size(920, 22),
                Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right,
                Style = ProgressBarStyle.Continuous
            };
            lblSummary = new Label
            {
                Location = new Point(2, 98),
                Size = new Size(920, 24),
                Font = new Font("Segoe UI", 10F, FontStyle.Bold),
                ForeColor = Color.FromArgb(40, 40, 40),
                Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right
            };
            header.Controls.Add(title);
            header.Controls.Add(subtitle);
            header.Controls.Add(barMemory);
            header.Controls.Add(lblSummary);
            root.Controls.Add(header, 0, 0);

            var actions = new FlowLayoutPanel
            {
                Dock = DockStyle.Fill,
                FlowDirection = FlowDirection.LeftToRight,
                WrapContents = false,
                Margin = new Padding(0)
            };
            btnRefresh = MakeButton("Refresh", false);
            btnRefresh.Click += delegate { RefreshAll(); };
            btnTrimSelected = MakeButton("Trim Selected", false);
            btnTrimSelected.Click += delegate { TrimSelected(); };
            btnTrimAll = MakeButton("Quick Clean (Trim All)", true);
            btnTrimAll.Click += delegate { TrimAll(); };
            btnExtreme = MakeButton("Extreme Free RAM", true);
            btnExtreme.BackColor = Color.FromArgb(196, 43, 28);
            btnExtreme.FlatAppearance.BorderColor = Color.FromArgb(196, 43, 28);
            btnExtreme.Click += delegate { ExtremeFreeRam(); };
            btnEndTask = MakeButton("End Selected Task", false);
            btnEndTask.Click += delegate { EndSelected(); };
            btnClearClipboard = MakeButton("Clear Clipboard", false);
            btnClearClipboard.Click += delegate { ClearClipboardMemory(); };
            chkOnlyLarge = new CheckBox
            {
                Text = "Show > 100 MB only",
                AutoSize = true,
                Padding = new Padding(8, 8, 0, 0),
                Checked = false
            };
            chkOnlyLarge.CheckedChanged += delegate { RefreshProcessList(); };
            actions.Controls.Add(btnRefresh);
            actions.Controls.Add(btnTrimSelected);
            actions.Controls.Add(btnTrimAll);
            actions.Controls.Add(btnExtreme);
            actions.Controls.Add(btnEndTask);
            actions.Controls.Add(btnClearClipboard);
            actions.Controls.Add(chkOnlyLarge);
            root.Controls.Add(actions, 0, 1);

            toolTips = new ToolTip();
            toolTips.SetToolTip(btnTrimAll, "Quick cleanup: one trim pass over accessible processes.");
            toolTips.SetToolTip(btnExtreme, "Deeper safe cleanup: two trim passes plus standby/cached memory release. Never closes apps or deletes data.");

            var body = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 2,
                RowCount = 1,
                Margin = new Padding(0)
            };
            body.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            body.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 280));

            lvProcesses = new ListView
            {
                Dock = DockStyle.Fill,
                View = View.Details,
                FullRowSelect = true,
                MultiSelect = true,
                HideSelection = false,
                GridLines = true,
                BorderStyle = BorderStyle.FixedSingle
            };
            lvProcesses.Columns.Add("Process", 240);
            lvProcesses.Columns.Add("PID", 70);
            lvProcesses.Columns.Add("Working Set", 110);
            lvProcesses.Columns.Add("Private", 110);
            lvProcesses.Columns.Add("Session", 70);
            lvProcesses.Columns.Add("Can Trim", 80);
            lvProcesses.Columns.Add("Path", 420);
            lvProcesses.ColumnClick += LvProcesses_ColumnClick;
            body.Controls.Add(lvProcesses, 0, 0);

            var detailsPanel = new Panel { Dock = DockStyle.Fill, Padding = new Padding(10, 0, 0, 0) };
            var detailsTitle = new Label
            {
                Text = "Memory Details",
                Font = new Font("Segoe UI", 11F, FontStyle.Bold),
                Dock = DockStyle.Top,
                Height = 28
            };
            lblDetails = new Label
            {
                Dock = DockStyle.Fill,
                Font = new Font("Consolas", 9F),
                ForeColor = Color.FromArgb(50, 50, 50),
                AutoSize = false
            };
            var tip = new Label
            {
                Dock = DockStyle.Bottom,
                Height = 120,
                Font = new Font("Segoe UI", 8.5F),
                ForeColor = Color.FromArgb(90, 90, 90),
                Text = "Tips:\r\n• 'Trim' asks Windows to reduce a process working set. RAM may return when the app needs it.\r\n• Run as Administrator to trim more system processes.\r\n• 'End Task' closes the app; save work first.\r\n• This tool does not install drivers or modify system files."
            };
            detailsPanel.Controls.Add(lblDetails);
            detailsPanel.Controls.Add(tip);
            detailsPanel.Controls.Add(detailsTitle);
            body.Controls.Add(detailsPanel, 1, 0);
            root.Controls.Add(body, 0, 2);

            var statusPanel = new Panel { Dock = DockStyle.Fill };
            lblStatus = new Label
            {
                Dock = DockStyle.Fill,
                TextAlign = ContentAlignment.MiddleLeft,
                ForeColor = Color.FromArgb(60, 60, 60),
                Text = "Ready."
            };
            statusPanel.Controls.Add(lblStatus);
            root.Controls.Add(statusPanel, 0, 3);

            Controls.Add(root);

            refreshTimer = new Timer { Interval = 15000 };
            refreshTimer.Tick += delegate { RefreshMemoryOnly(); };
            refreshTimer.Start();
        }

        private Button MakeButton(string text, bool primary)
        {
            var b = new Button
            {
                Text = text,
                AutoSize = true,
                Height = 34,
                Padding = new Padding(10, 2, 10, 2),
                Margin = new Padding(0, 0, 8, 0),
                FlatStyle = FlatStyle.Flat,
                Cursor = Cursors.Hand
            };
            b.FlatAppearance.BorderSize = 1;
            if (primary)
            {
                b.BackColor = accent;
                b.ForeColor = Color.White;
                b.FlatAppearance.BorderColor = accent;
            }
            else
            {
                b.BackColor = Color.White;
                b.ForeColor = Color.FromArgb(40, 40, 40);
                b.FlatAppearance.BorderColor = Color.FromArgb(180, 180, 180);
            }
            return b;
        }

        private void RefreshAll()
        {
            RefreshMemoryOnly();
            RefreshProcessList();
            lblStatus.Text = "Refreshed at " + DateTime.Now.ToString("HH:mm:ss") + ".";
        }

        private void RefreshMemoryOnly()
        {
            var mem = GetMemoryStatus();
            if (mem == null)
            {
                lblSummary.Text = "Unable to read memory status.";
                return;
            }

            ulong used = mem.ullTotalPhys - mem.ullAvailPhys;
            int load = (int)mem.dwMemoryLoad;
            barMemory.Value = Math.Max(0, Math.Min(100, load));
            lblSummary.Text = string.Format("RAM Used: {0} / {1} ({2}%)  |  Available: {3}",
                FormatBytes(used), FormatBytes(mem.ullTotalPhys), load, FormatBytes(mem.ullAvailPhys));

            var pi = GetPerfInfo();
            var sb = new StringBuilder();
            sb.AppendLine("Physical total:  " + FormatBytes(mem.ullTotalPhys));
            sb.AppendLine("Physical avail:  " + FormatBytes(mem.ullAvailPhys));
            sb.AppendLine("Physical used:   " + FormatBytes(used));
            sb.AppendLine("Memory load:     " + load + "%");
            sb.AppendLine("Page file total: " + FormatBytes(mem.ullTotalPageFile));
            sb.AppendLine("Page file free:  " + FormatBytes(mem.ullAvailPageFile));
            if (pi.HasValue)
            {
                var p = pi.Value;
                ulong pageSize = (ulong)p.PageSize.ToInt64();
                sb.AppendLine();
                sb.AppendLine("System cache:    " + FormatBytes((ulong)p.SystemCache.ToInt64() * pageSize));
                sb.AppendLine("Kernel total:    " + FormatBytes((ulong)p.KernelTotal.ToInt64() * pageSize));
                sb.AppendLine("Kernel paged:    " + FormatBytes((ulong)p.KernelPaged.ToInt64() * pageSize));
                sb.AppendLine("Kernel nonpaged: " + FormatBytes((ulong)p.KernelNonpaged.ToInt64() * pageSize));
                sb.AppendLine("Processes:       " + p.ProcessCount);
                sb.AppendLine("Threads:         " + p.ThreadCount);
                sb.AppendLine("Handles:         " + p.HandleCount);
            }
            sb.AppendLine();
            sb.AppendLine("Admin:           " + (IsAdmin() ? "Yes" : "No (limited trim)"));
            lblDetails.Text = sb.ToString();
        }

        private MEMORYSTATUSEX GetMemoryStatus()
        {
            var m = new MEMORYSTATUSEX();
            if (!GlobalMemoryStatusEx(m)) return null;
            return m;
        }

        private PERFORMANCE_INFORMATION? GetPerfInfo()
        {
            PERFORMANCE_INFORMATION pi = new PERFORMANCE_INFORMATION();
            pi.cb = Marshal.SizeOf(typeof(PERFORMANCE_INFORMATION));
            if (GetPerformanceInfo(out pi, pi.cb)) return pi;
            return null;
        }

        private class ProcRow
        {
            public string Name;
            public int Pid;
            public long WorkingSet;
            public long PrivateBytes;
            public int SessionId;
            public bool CanTrim;
            public string Path;
            public Process Process;
        }

        private List<ProcRow> currentRows = new List<ProcRow>();
        private int sortColumn = 2;
        private bool sortAsc = false;

        private void RefreshProcessList()
        {
            var rows = new List<ProcRow>();
            var self = Process.GetCurrentProcess().Id;
            foreach (var p in Process.GetProcesses())
            {
                try
                {
                    if (p.Id == 0) { p.Dispose(); continue; }
                    long ws = 0;
                    long priv = 0;
                    try { ws = p.WorkingSet64; } catch { }
                    try { priv = p.PrivateMemorySize64; } catch { }
                    string path = "";
                    try { path = p.MainModule.FileName; } catch { path = ""; }
                    bool canTrim = p.Id != self;
                    rows.Add(new ProcRow
                    {
                        Name = p.ProcessName,
                        Pid = p.Id,
                        WorkingSet = ws,
                        PrivateBytes = priv,
                        SessionId = SafeSessionId(p),
                        CanTrim = canTrim,
                        Path = path,
                        Process = p
                    });
                }
                catch
                {
                    try { p.Dispose(); } catch { }
                }
            }

            foreach (var old in currentRows)
            {
                if (old.Process != null)
                {
                    try { old.Process.Dispose(); } catch { }
                }
            }
            currentRows = rows;
            ApplyProcessFilterAndSort();
        }

        private int SafeSessionId(Process p)
        {
            try { return p.SessionId; } catch { return -1; }
        }

        private void ApplyProcessFilterAndSort()
        {
            IEnumerable<ProcRow> q = currentRows;
            if (chkOnlyLarge.Checked)
                q = q.Where(r => r.WorkingSet >= 100L * 1024 * 1024);

            q = SortRows(q, sortColumn, sortAsc);
            var list = q.ToList();

            lvProcesses.BeginUpdate();
            lvProcesses.Items.Clear();
            foreach (var r in list)
            {
                var item = new ListViewItem(r.Name);
                item.SubItems.Add(r.Pid.ToString());
                item.SubItems.Add(FormatBytes((ulong)Math.Max(0, r.WorkingSet)));
                item.SubItems.Add(FormatBytes((ulong)Math.Max(0, r.PrivateBytes)));
                item.SubItems.Add(r.SessionId >= 0 ? r.SessionId.ToString() : "-");
                item.SubItems.Add(r.CanTrim ? "Yes" : "No");
                item.SubItems.Add(string.IsNullOrEmpty(r.Path) ? "(access denied)" : r.Path);
                item.Tag = r;
                if (r.WorkingSet >= 500L * 1024 * 1024)
                    item.BackColor = Color.FromArgb(255, 245, 245);
                else if (r.WorkingSet >= 200L * 1024 * 1024)
                    item.BackColor = Color.FromArgb(255, 252, 240);
                lvProcesses.Items.Add(item);
            }
            lvProcesses.EndUpdate();
        }

        private IEnumerable<ProcRow> SortRows(IEnumerable<ProcRow> q, int col, bool asc)
        {
            Func<ProcRow, object> key;
            switch (col)
            {
                case 0: key = r => r.Name.ToLowerInvariant(); break;
                case 1: key = r => r.Pid; break;
                case 2: key = r => r.WorkingSet; break;
                case 3: key = r => r.PrivateBytes; break;
                case 4: key = r => r.SessionId; break;
                case 5: key = r => r.CanTrim ? 1 : 0; break;
                case 6: key = r => r.Path ?? ""; break;
                default: key = r => r.WorkingSet; break;
            }
            var ordered = asc ? q.OrderBy(key) : q.OrderByDescending(key);
            if (col != 2) ordered = asc ? ((IOrderedEnumerable<ProcRow>)ordered).ThenByDescending(r => r.WorkingSet) : ((IOrderedEnumerable<ProcRow>)ordered).ThenByDescending(r => r.WorkingSet);
            return ordered;
        }

        private void LvProcesses_ColumnClick(object sender, ColumnClickEventArgs e)
        {
            if (sortColumn == e.Column) sortAsc = !sortAsc;
            else { sortColumn = e.Column; sortAsc = e.Column == 0 || e.Column == 6; }
            ApplyProcessFilterAndSort();
        }

        private List<ProcRow> SelectedRows()
        {
            var list = new List<ProcRow>();
            foreach (ListViewItem item in lvProcesses.SelectedItems)
            {
                var r = item.Tag as ProcRow;
                if (r != null) list.Add(r);
            }
            return list;
        }

        private void TrimSelected()
        {
            var rows = SelectedRows();
            if (rows.Count == 0)
            {
                MessageBox.Show(this, "Select one or more processes to trim.", "Nothing selected", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }
            RunTrim(rows, "selected processes");
        }

        private void TrimAll()
        {
            var confirm = MessageBox.Show(this,
                "Quick Clean will ask Windows to trim working sets for accessible processes.\n\n" +
                "This can free RAM temporarily. Apps may become briefly slower as they reload data.\n\nContinue?",
                "Quick Clean", MessageBoxButtons.YesNo, MessageBoxIcon.Question);
            if (confirm != DialogResult.Yes) return;

            var rows = currentRows.Where(r => r.CanTrim && r.WorkingSet > 0).ToList();
            RunTrim(rows, "all accessible processes");
        }

        private void RunTrim(List<ProcRow> rows, string scope)
        {
            SetBusy(true);
            lblStatus.Text = "Trimming " + scope + "...";
            Application.DoEvents();

            ulong before = 0;
            var memBefore = GetMemoryStatus();
            if (memBefore != null) before = memBefore.ullAvailPhys;

            int ok = 0, fail = 0, denied = 0;
            var self = Process.GetCurrentProcess().Id;
            foreach (var r in rows)
            {
                if (r.Pid == self) continue;
                try
                {
                    var p = r.Process;
                    bool alive = false;
                    try { alive = !p.HasExited; } catch { alive = false; }
                    if (!alive) { fail++; continue; }

                    bool trimmed = false;
                    try { trimmed = EmptyWorkingSet(p.Handle); } catch { trimmed = false; }
                    if (!trimmed)
                    {
                        try { trimmed = SetProcessWorkingSetSize(p.Handle, (IntPtr)(-1), (IntPtr)(-1)); } catch { trimmed = false; }
                    }

                    if (trimmed) ok++;
                    else
                    {
                        int err = Marshal.GetLastWin32Error();
                        if (err == 5) denied++; else fail++;
                    }
                }
                catch
                {
                    fail++;
                }
            }

            System.Threading.Thread.Sleep(500);
            RefreshAll();

            ulong after = 0;
            var memAfter = GetMemoryStatus();
            if (memAfter != null) after = memAfter.ullAvailPhys;
            long delta = (long)after - (long)before;
            string deltaText = delta >= 0 ? "+" + FormatBytes((ulong)delta) : "-" + FormatBytes((ulong)(-delta));

            lblStatus.Text = string.Format("Trim complete: {0} trimmed, {1} access denied, {2} failed. Available RAM change: {3}.",
                ok, denied, fail, deltaText);
            SetBusy(false);
        }

        private void ExtremeFreeRam()
        {
            var confirm = MessageBox.Show(this,
                "Extreme Free RAM performs a deeper, still-safe cleanup:\n\n" +
                "  - Enables extra privileges (run as Administrator for the strongest result)\n" +
                "  - Trims working sets of all accessible processes in two passes\n" +
                "  - Asks Windows to release standby/cached memory\n\n" +
                "It never closes apps or deletes data. Apps and Windows may be briefly slower while they reload cached data.\n\nContinue?",
                "Extreme Free RAM", MessageBoxButtons.YesNo, MessageBoxIcon.Warning);
            if (confirm != DialogResult.Yes) return;

            RunExtremeClean();
        }

        private void RunExtremeClean()
        {
            SetBusy(true);
            string finalStatus;
            try
            {
                lblStatus.Text = "Extreme clean: preparing...";
                Application.DoEvents();

                var memBefore = GetMemoryStatus();
                ulong before = memBefore != null ? memBefore.ullAvailPhys : 0;

                EnablePrivilege("SeDebugPrivilege");
                EnablePrivilege("SeProfileSingleProcessPrivilege");
                EnablePrivilege("SeIncreaseQuotaPrivilege");

                var pids = new List<int>();
                int self = Process.GetCurrentProcess().Id;
                foreach (var p in Process.GetProcesses())
                {
                    try
                    {
                        if (p.Id != 0 && p.Id != self) pids.Add(p.Id);
                    }
                    catch
                    {
                    }
                    finally
                    {
                        p.Dispose();
                    }
                }

                var trimmed = new HashSet<int>();
                const int passes = 2;
                for (int pass = 1; pass <= passes; pass++)
                {
                    lblStatus.Text = string.Format("Extreme clean: pass {0} of {1} over {2} processes...", pass, passes, pids.Count);
                    Application.DoEvents();

                    foreach (int pid in pids)
                    {
                        // PROCESS_QUERY_LIMITED_INFORMATION | PROCESS_SET_QUOTA
                        IntPtr handle = OpenProcess(0x1000 | 0x0100, false, pid);
                        if (handle == IntPtr.Zero) continue;
                        try
                        {
                            if (TryTrimHandle(handle)) trimmed.Add(pid);
                        }
                        finally
                        {
                            CloseHandle(handle);
                        }
                    }

                    if (pass < passes)
                    {
                        System.Threading.Thread.Sleep(350);
                        Application.DoEvents();
                    }
                }

                string purgeText;
                if (!IsAdmin())
                {
                    purgeText = "skipped (run as Administrator)";
                }
                else
                {
                    lblStatus.Text = "Extreme clean: releasing standby/cached memory...";
                    Application.DoEvents();
                    int purgeStatus = PurgeStandbyList();
                    purgeText = purgeStatus == 0 ? "done" : "not available (0x" + purgeStatus.ToString("X8") + ")";
                }

                System.Threading.Thread.Sleep(400);
                RefreshAll();

                var memAfter = GetMemoryStatus();
                ulong after = memAfter != null ? memAfter.ullAvailPhys : 0;
                long delta = (long)after - (long)before;
                string deltaText = delta >= 0 ? "+" + FormatBytes((ulong)delta) : "-" + FormatBytes((ulong)(-delta));

                finalStatus = string.Format(
                    "Extreme clean complete: {0} processes trimmed ({1} passes), standby/cache release {2}. Available RAM change: {3}.",
                    trimmed.Count, passes, purgeText, deltaText);
            }
            catch (Exception ex)
            {
                finalStatus = "Extreme clean failed: " + ex.Message;
            }
            finally
            {
                SetBusy(false);
            }
            lblStatus.Text = finalStatus;
        }

        private void SetBusy(bool busy)
        {
            btnRefresh.Enabled = !busy;
            btnTrimSelected.Enabled = !busy;
            btnTrimAll.Enabled = !busy;
            btnExtreme.Enabled = !busy;
            btnEndTask.Enabled = !busy;
            btnClearClipboard.Enabled = !busy;
            chkOnlyLarge.Enabled = !busy;
        }

        private static bool TryTrimHandle(IntPtr handle)
        {
            try
            {
                if (EmptyWorkingSet(handle)) return true;
            }
            catch
            {
            }
            try
            {
                return SetProcessWorkingSetSize(handle, (IntPtr)(-1), (IntPtr)(-1));
            }
            catch
            {
                return false;
            }
        }

        private static int PurgeStandbyList()
        {
            const int SystemMemoryListInformation = 80;
            const int MemoryPurgeStandbyList = 4;
            IntPtr buffer = Marshal.AllocHGlobal(sizeof(int));
            try
            {
                Marshal.WriteInt32(buffer, MemoryPurgeStandbyList);
                return NtSetSystemInformation(SystemMemoryListInformation, buffer, sizeof(int));
            }
            catch
            {
                return -1;
            }
            finally
            {
                Marshal.FreeHGlobal(buffer);
            }
        }

        private static bool EnablePrivilege(string name)
        {
            const uint TokenAdjustPrivileges = 0x0020;
            const uint TokenQuery = 0x0008;
            const uint SePrivilegeEnabled = 0x0002;

            IntPtr token = IntPtr.Zero;
            try
            {
                if (!OpenProcessToken(GetCurrentProcess(), TokenAdjustPrivileges | TokenQuery, out token)) return false;
                LUID luid;
                if (!LookupPrivilegeValue(null, name, out luid)) return false;

                var tp = new TOKEN_PRIVILEGES();
                tp.PrivilegeCount = 1;
                tp.Privilege.Luid = luid;
                tp.Privilege.Attributes = SePrivilegeEnabled;
                if (!AdjustTokenPrivileges(token, false, ref tp, 0, IntPtr.Zero, IntPtr.Zero)) return false;
                return Marshal.GetLastWin32Error() == 0; // 1300 (ERROR_NOT_ALL_ASSIGNED) means not held
            }
            catch
            {
                return false;
            }
            finally
            {
                if (token != IntPtr.Zero) CloseHandle(token);
            }
        }

        private void EndSelected()
        {
            var rows = SelectedRows();
            if (rows.Count == 0)
            {
                MessageBox.Show(this, "Select a process to end.", "Nothing selected", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }
            if (rows.Count > 1)
            {
                MessageBox.Show(this, "Please select only one process to end at a time for safety.", "Select one", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }
            var r = rows[0];
            if (r.Pid == Process.GetCurrentProcess().Id)
            {
                MessageBox.Show(this, "Cannot end the RAM cleaner itself.", "Not allowed", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            var confirm = MessageBox.Show(this,
                "End task '" + r.Name + "' (PID " + r.Pid + ")?\n\nUnsaved work in that app may be lost.",
                "Confirm End Task", MessageBoxButtons.YesNo, MessageBoxIcon.Warning, MessageBoxDefaultButton.Button2);
            if (confirm != DialogResult.Yes) return;

            try
            {
                var p = Process.GetProcessById(r.Pid);
                p.Kill();
                p.WaitForExit(3000);
                lblStatus.Text = "Ended " + r.Name + " (PID " + r.Pid + ").";
                RefreshAll();
            }
            catch (Exception ex)
            {
                MessageBox.Show(this, "Could not end process: " + ex.Message, "Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
                lblStatus.Text = "Failed to end " + r.Name + ": " + ex.Message;
            }
        }

        private void ClearClipboardMemory()
        {
            try
            {
                Clipboard.Clear();
                lblStatus.Text = "Clipboard cleared. Large copied images/data, if any, can now be released.";
            }
            catch (Exception ex)
            {
                lblStatus.Text = "Clipboard clear failed: " + ex.Message;
            }
        }

        private static bool IsAdmin()
        {
            try
            {
                var identity = System.Security.Principal.WindowsIdentity.GetCurrent();
                var principal = new System.Security.Principal.WindowsPrincipal(identity);
                return principal.IsInRole(System.Security.Principal.WindowsBuiltInRole.Administrator);
            }
            catch { return false; }
        }

        private static string FormatBytes(ulong bytes)
        {
            string[] units = { "B", "KB", "MB", "GB", "TB" };
            double v = bytes;
            int i = 0;
            while (v >= 1024 && i < units.Length - 1) { v /= 1024; i++; }
            if (i == 0) return bytes + " B";
            return v.ToString(v >= 100 ? "0" : v >= 10 ? "0.0" : "0.00") + " " + units[i];
        }

        protected override void OnFormClosed(FormClosedEventArgs e)
        {
            try { if (refreshTimer != null) refreshTimer.Stop(); } catch { }
            foreach (var r in currentRows)
            {
                try { if (r.Process != null) r.Process.Dispose(); } catch { }
            }
            base.OnFormClosed(e);
        }
    }
}
