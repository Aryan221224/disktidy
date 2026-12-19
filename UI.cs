using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.IO;
using System.Linq;
using System.Security.Principal;
using System.Text;
using System.Threading;
using System.Windows.Forms;

namespace DiskTidy
{
    static class Program
    {
        [STAThread]
        static void Main(string[] args)
        {
            Theme.Init();
            Classifier.LoadUserProtect(System.IO.Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "protect.txt"));
            if (args.Length >= 3 && args[0] == "--scan")
            {
                var sc = new Scanner(); var r = sc.Run(args[1]);
                var sb = new StringBuilder("TOTAL " + r.Size + " files " + r.Files + "\r\n");
                foreach (var k in r.Kids) sb.AppendLine(k.C + "|" + k.Label + "|" + k.Size + "|" + k.Path);
                File.WriteAllText(args[2], sb.ToString()); return;
            }
            if (args.Length >= 1 && args[0] == "--clean")
            {
                string drv = args.Length > 1 ? args[1] : "C:\\";
                var sc = new Scanner(); var r = sc.Run(drv); var all = new List<Node>(); Scanner.Flatten(r, all);
                var items = all.Where(n => n != r && n.C == Cls.Safe && n.Size >= 1048576L && (n.Parent == null || n.Parent.C != Cls.Safe)).OrderByDescending(n => n.Size).ToList();
                long before = new DriveInfo(drv.Substring(0, 1)).AvailableFreeSpace; var sb = new StringBuilder();
                var d = new Deleter { Log = s => sb.AppendLine(s) };
                foreach (var n in items) d.Delete(n);
                long freed = new DriveInfo(drv.Substring(0, 1)).AvailableFreeSpace - before;
                sb.AppendLine("FREED " + Fmt.Size(freed));
                File.WriteAllText(System.IO.Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "clean_log.txt"), sb.ToString()); return;
            }
            Application.EnableVisualStyles();
            Application.Run(new MainForm());
        }
    }

    class ListState { public string Title, Sub; public List<Node> Items; }

    class MainForm : Form
    {
        enum V { Over, Safe, Review, Data, Big, Apps, Browse }
        static readonly Dictionary<string, string> Why = new Dictionary<string, string> {
            {"Cache","Temporary files the app rebuilds by itself"},{"Logs","Old activity logs"},{"Recycle Bin","Files you already deleted"},
            {"Dev dependencies","Downloaded code libraries, reinstall any time"},{"Dev tool data","Settings and history of developer tools"},
            {"App data","Saved settings and sign-ins, deleting resets the app"},{"Large file","A big file, check it first"},{"Your files","Your own file, cannot be recovered"},
            {"Installed app","A program, remove it in Windows Settings"},{"Other","Not recognised, check before deleting"},{"Windows / system","Needed by Windows, locked"},
            {"System file","Needed by Windows, locked"},{"Container","Holds system folders, locked"},{"User profile","Your Windows account, locked"},
            {"Windows profile data","Windows account data, locked"},{"Keys and credentials","Sign-in keys, locked"},{"Protected","Protected by you, locked"},{"Your folder","Open it to pick files inside"} };

        Panel side = new Panel(), content = new Panel(), bar = new Panel(), pgOver = new Panel(), pgList = new Panel(), head = new Panel();
        Label lTitle = new Label(), lSub = new Label(), lProg = new Label(), lSel = new Label(), lAfter = new Label(), hTitle = new Label(), hSub = new Label();
        DiskBar disk = new DiskBar(); Stripe stripe = new Stripe();
        CatCard[] cards = new CatCard[4];
        RoundButton bScan = new RoundButton(), bQuick = new RoundButton(), bClean = new RoundButton(), bAll = new RoundButton(), bNone = new RoundButton(), bBack = new RoundButton(), bSettings = new RoundButton();
        CheckBox recycle = new CheckBox(), ask = new CheckBox(), sched = new CheckBox(); ComboBox drive = new ComboBox(); RoundButton bAdmin = new RoundButton(); bool isAdmin;
        SideItem[] nav = new SideItem[7];
        FastList list = new FastList();
        System.Windows.Forms.Timer tick = new System.Windows.Forms.Timer();

        Scanner scanner; Node root; List<Node> all = new List<Node>(); HashSet<Node> sel = new HashSet<Node>();
        List<Node> safeTop = new List<Node>(), reviewTop = new List<Node>(), dataTop = new List<Node>(), bigFiles = new List<Node>(), appsTop = new List<Node>();
        Stack<ListState> back = new Stack<ListState>(); ListState cur; V view = V.Over; bool busy; long maxSize = 1;

        public MainForm()
        {
            Text = "DiskTidy"; Width = 1100; Height = 740; MinimumSize = new Size(900, 600); StartPosition = FormStartPosition.CenterScreen;
            Font = Theme.F(9.5f, false); BackColor = Theme.Bg; DoubleBuffered = true;

            side.Dock = DockStyle.Left; side.Width = 230; side.BackColor = Theme.Side;
            var logo = new Label { Text = "DiskTidy", Font = Theme.F(15f, true), ForeColor = Theme.Text, Left = 20, Top = 20, AutoSize = true };
            side.Controls.Add(logo);
            string[] names = { "Overview", "Safe to clean", "Needs a look", "Your files", "Biggest files", "Installed apps", "Browse all" };
            Color[] cols = { Theme.Blue, Theme.Green, Theme.Orange, Theme.Red, Theme.Blue, Theme.Purple, Theme.Gray };
            for (int i = 0; i < 7; i++)
            {
                int k = i; nav[i] = new SideItem { Title = names[i], Dot = cols[i], Left = 0, Top = 70 + i * 38, Width = 230, Height = 36 };
                nav[i].Click += (s, e) => { if (root != null || k == 0) Nav((V)k); };
                side.Controls.Add(nav[i]);
            }
            drive.DropDownStyle = ComboBoxStyle.DropDownList; drive.FlatStyle = FlatStyle.Flat; drive.BackColor = Theme.Card; drive.ForeColor = Theme.Text; drive.Left = 20; drive.Width = 190; drive.Anchor = AnchorStyles.Left | AnchorStyles.Bottom; drive.Top = 640;
            foreach (var d in DriveInfo.GetDrives()) try { if (d.DriveType == DriveType.Fixed && d.IsReady) drive.Items.Add(d.Name); } catch { }
            drive.SelectedIndex = Math.Max(0, drive.Items.IndexOf("C:\\"));
            var dl = new Label { Text = "Drive", Left = 20, Top = 620, AutoSize = true, ForeColor = Theme.Sub, Anchor = AnchorStyles.Left | AnchorStyles.Bottom };
            side.Controls.Add(dl); side.Controls.Add(drive);
            ask.Text = "Ask before cleaning"; ask.Checked = true; ask.AutoSize = true; ask.Left = 20; ask.Top = 520; ask.Anchor = AnchorStyles.Left | AnchorStyles.Bottom; ask.ForeColor = Theme.Text;
            sched.Text = "Finish locked files at restart"; sched.AutoSize = true; sched.Left = 20; sched.Top = 548; sched.Anchor = AnchorStyles.Left | AnchorStyles.Bottom; sched.ForeColor = Theme.Text;
            bAdmin.Text = "Run as administrator"; bAdmin.Outline = true; bAdmin.Left = 20; bAdmin.Top = 576; bAdmin.Width = 190; bAdmin.Height = 30; bAdmin.Anchor = AnchorStyles.Left | AnchorStyles.Bottom;
            bAdmin.Click += (s, e) => { try { Process.Start(new ProcessStartInfo(Application.ExecutablePath) { Verb = "runas", UseShellExecute = true }); Close(); } catch { } };
            side.Controls.Add(ask); side.Controls.Add(sched); side.Controls.Add(bAdmin);

            content.Dock = DockStyle.Fill; content.BackColor = Theme.Bg;
            bar.Dock = DockStyle.Bottom; bar.Height = 72; bar.BackColor = Theme.Card; bar.Visible = false;
            lSel.Left = 28; lSel.Top = 12; lSel.AutoSize = true; lSel.Font = Theme.F(11f, true); lSel.ForeColor = Theme.Text;
            lAfter.Left = 28; lAfter.Top = 38; lAfter.AutoSize = true; lAfter.ForeColor = Theme.Sub;
            recycle.Text = "Move to Recycle Bin instead (can be undone)"; recycle.AutoSize = true; recycle.Top = 26; recycle.ForeColor = Theme.Sub; recycle.Anchor = AnchorStyles.Top | AnchorStyles.Right;
            bClean.Text = "Clean"; bClean.Width = 170; bClean.Height = 42; bClean.Top = 15; bClean.Anchor = AnchorStyles.Top | AnchorStyles.Right; bClean.Fill = Theme.Blue;
            bar.Controls.AddRange(new Control[] { lSel, lAfter, recycle, bClean });
            bar.Resize += (s, e) => { bClean.Left = bar.Width - 200; recycle.Left = bar.Width - 200 - recycle.Width - 24; };

            pgOver.Dock = DockStyle.Fill; pgOver.BackColor = Theme.Bg;
            lTitle.Font = Theme.F(24f, true); lTitle.ForeColor = Theme.Text; lTitle.AutoSize = true; lTitle.Left = 36; lTitle.Top = 28;
            lSub.Font = Theme.F(11f, false); lSub.ForeColor = Theme.Sub; lSub.AutoSize = false; lSub.Left = 38; lSub.Top = 78; lSub.Height = 44;
            disk.Left = 38; disk.Top = 140; disk.Visible = false;
            string[] ct = { "Safe to clean", "Needs a look", "Your files", "Installed apps" }; Color[] cc = { Theme.Green, Theme.Orange, Theme.Red, Theme.Purple };
            for (int i = 0; i < 4; i++) { int k = i + 1; cards[i] = new CatCard { Title = ct[i], Accent = cc[i], Visible = false }; cards[i].Click += (s, e) => Nav((V)k); pgOver.Controls.Add(cards[i]); }
            bScan.Text = "Scan drive"; bScan.Width = 150; bScan.Height = 44; bScan.Click += (s, e) => StartScan();
            bQuick.Text = "Review safe items"; bQuick.Width = 200; bQuick.Height = 44; bQuick.Fill = Theme.Green; bQuick.Visible = false;
            bQuick.Click += (s, e) => { sel.UnionWith(safeTop.Where(Classifier.Selectable)); Nav(V.Safe); };
            stripe.Left = 38; stripe.Visible = false; lProg.AutoSize = true; lProg.ForeColor = Theme.Sub; lProg.Left = 38; lProg.Visible = false;
            pgOver.Controls.AddRange(new Control[] { lTitle, lSub, disk, bScan, bQuick, stripe, lProg });
            pgOver.Resize += (s, e) => LayoutOver();

            pgList.Dock = DockStyle.Fill; pgList.BackColor = Theme.Bg; pgList.Visible = false;
            head.Dock = DockStyle.Top; head.Height = 110; head.BackColor = Theme.Bg;
            hTitle.Font = Theme.F(20f, true); hTitle.ForeColor = Theme.Text; hTitle.AutoSize = true; hTitle.Left = 28; hTitle.Top = 14;
            hSub.ForeColor = Theme.Sub; hSub.AutoSize = false; hSub.Left = 30; hSub.Top = 54; hSub.Height = 40; hSub.Font = Theme.F(9.5f, false);
            bBack.Text = "Back"; bBack.Outline = true; bBack.Width = 80; bBack.Height = 30; bBack.Top = 18; bBack.Visible = false;
            bAll.Text = "Select all"; bAll.Outline = true; bAll.Width = 100; bAll.Height = 30; bAll.Top = 18; bAll.Anchor = AnchorStyles.Top | AnchorStyles.Right;
            bNone.Text = "Select none"; bNone.Outline = true; bNone.Width = 110; bNone.Height = 30; bNone.Top = 18; bNone.Anchor = AnchorStyles.Top | AnchorStyles.Right;
            bSettings.Text = "Open Windows Settings"; bSettings.Width = 200; bSettings.Height = 30; bSettings.Top = 18; bSettings.Visible = false; bSettings.Anchor = AnchorStyles.Top | AnchorStyles.Right;
            head.Controls.AddRange(new Control[] { hTitle, hSub, bBack, bAll, bNone, bSettings });
            head.Resize += (s, e) => { bNone.Left = head.Width - 130; bAll.Left = bNone.Left - 108; bSettings.Left = head.Width - 224; hSub.Width = head.Width - 60; bBack.Left = head.Width - 130 - 108 - 90; };
            bAll.Click += (s, e) => { if (cur != null) { foreach (var n in cur.Items) if (Classifier.Selectable(n)) sel.Add(n); Refresh2(); } };
            bNone.Click += (s, e) => { if (cur != null) { foreach (var n in cur.Items) sel.Remove(n); Refresh2(); } };
            bBack.Click += (s, e) => { if (back.Count > 0) { cur = back.Pop(); Show(cur); } };
            bSettings.Click += (s, e) => { try { Process.Start("ms-settings:appsfeatures"); } catch { } };

            list.Dock = DockStyle.Fill; list.View = View.Details; list.HeaderStyle = ColumnHeaderStyle.None; list.OwnerDraw = true; list.FullRowSelect = true; list.MultiSelect = false;
            list.BorderStyle = BorderStyle.None; list.BackColor = Theme.Row; list.Columns.Add("", 800); list.SmallImageList = new ImageList { ImageSize = new Size(1, 58) };
            list.HandleCreated += (s, e) => Theme.DarkScroll(list.Handle); list.DrawItem += DrawRow; list.DrawSubItem += (s, e) => { }; list.DrawColumnHeader += (s, e) => { };
            list.Resize += (s, e) => { if (list.Columns.Count > 0) list.Columns[0].Width = Math.Max(300, list.ClientSize.Width); };
            list.MouseDown += (s, e) =>
            {
                var it = list.GetItemAt(e.X, e.Y); if (it == null) return; var n = it.Tag as Node; if (n == null) return;
                if (e.X < 56 && Classifier.Selectable(n)) { if (!sel.Remove(n)) sel.Add(n); Refresh2(); }
            };
            list.MouseDoubleClick += (s, e) => { var it = list.GetItemAt(e.X, e.Y); if (it != null && e.X >= 56) Drill(it.Tag as Node); };
            list.KeyDown += (s, e) =>
            {
                if (list.SelectedItems.Count == 0) return; var n = list.SelectedItems[0].Tag as Node;
                if (e.KeyCode == Keys.Space && Classifier.Selectable(n)) { if (!sel.Remove(n)) sel.Add(n); Refresh2(); e.Handled = true; }
                if (e.KeyCode == Keys.Enter) Drill(n);
            };
            pgList.Controls.Add(list); pgList.Controls.Add(head);

            content.Controls.Add(pgOver); content.Controls.Add(pgList); content.Controls.Add(bar);
            Controls.Add(content); Controls.Add(side);

            bClean.Click += (s, e) => DoClean();
            tick.Interval = 250; tick.Tick += (s, e) => { if (scanner != null && busy) lProg.Text = "Looking through your drive: " + scanner.FilesSeen.ToString("N0") + " files so far"; };

            bool admin = new WindowsPrincipal(WindowsIdentity.GetCurrent()).IsInRole(WindowsBuiltInRole.Administrator); isAdmin = admin; bAdmin.Visible = !admin; sched.Enabled = admin; if (!admin) sched.Text = "Finish locked files at restart (admin)";
            lTitle.Text = "Free up space on your drive";
            lSub.Text = "DiskTidy looks through your drive, sorts everything into plain groups, and lets you clean only what you choose. Nothing is deleted without your confirmation." + (admin ? "" : " (Running without administrator rights: some system items cannot be touched.)");
            Nav(V.Over); LayoutOver(); Totals();
        }

        protected override void OnHandleCreated(EventArgs e) { base.OnHandleCreated(e); Theme.TitleBar(Handle); }

        void LayoutOver()
        {
            int w = pgOver.ClientSize.Width - 76; if (w < 300) return;
            lSub.Width = w; disk.Width = w; stripe.Width = w;
            int cw = (w - 3 * 14) / 4;
            for (int i = 0; i < 4; i++) { cards[i].Left = 38 + i * (cw + 14); cards[i].Width = cw; cards[i].Top = 220; }
            bool done = root != null;
            bScan.Left = 38; bScan.Top = done ? 372 : 150; bScan.Text = done ? "Scan again" : "Scan drive"; bScan.Fill = done ? Theme.Gray : Theme.Blue;
            bQuick.Left = 200; bQuick.Top = 372;
            stripe.Top = 210; lProg.Top = 226;
        }

        void Nav(V v)
        {
            view = v; for (int i = 0; i < 7; i++) nav[i].Selected = (i == (int)v); foreach (var n in nav) n.Invalidate();
            pgOver.Visible = (v == V.Over); pgList.Visible = (v != V.Over); back.Clear(); bBack.Visible = false; bSettings.Visible = (v == V.Apps);
            if (v == V.Over) return;
            bAll.Visible = bNone.Visible = (v != V.Apps);
            switch (v)
            {
                case V.Safe: Show(new ListState { Title = "Safe to clean", Sub = "Temporary files that apps rebuild by themselves. Nothing here is personal. Tick what you want to remove.", Items = safeTop }); break;
                case V.Review: Show(new ListState { Title = "Needs a quick look", Sub = "App settings, developer files and big leftovers. Windows is not affected, but apps may sign you out or download things again. Double-click a folder to look inside.", Items = reviewTop }); break;
                case V.Data: Show(new ListState { Title = "Your files", Sub = "Your own documents, downloads and videos. Deleted files cannot be recovered, so tick only what you are sure about. Double-click a folder to look inside.", Items = dataTop }); break;
                case V.Big: Show(new ListState { Title = "Biggest files", Sub = "The largest single files you could remove. Check each one before ticking it.", Items = bigFiles }); break;
                case V.Apps: Show(new ListState { Title = "Installed apps", Sub = "Programs should be uninstalled from Windows Settings so they are removed properly. Click the button on the right.", Items = appsTop }); break;
                default: Show(new ListState { Title = "Browse everything", Sub = "Double-click a folder to look inside. Grey items belong to Windows and are locked.", Items = root == null ? new List<Node>() : root.Kids.Where(k => k.Size >= 1048576L).ToList() }); break;
            }
        }

        void Show(ListState st)
        {
            cur = st; hTitle.Text = st.Title; hSub.Text = st.Sub; bBack.Visible = back.Count > 0;
            maxSize = st.Items.Count > 0 ? Math.Max(1, st.Items.Max(n => n.Size)) : 1;
            list.BeginUpdate(); list.Items.Clear();
            foreach (var n in st.Items) { var it = new ListViewItem(n.Name); it.Tag = n; list.Items.Add(it); }
            list.EndUpdate(); list.Invalidate(); Totals();
        }

        void Drill(Node n)
        {
            if (n == null || n.IsFile || n.Kids.Count == 0) return;
            back.Push(cur);
            Show(new ListState { Title = n.Name, Sub = n.Path + "   Double-click a folder to look deeper.", Items = n.Kids.Where(k => k.Size >= 1048576L).ToList() });
        }

        void Refresh2() { list.Invalidate(); Totals(); }

        void DrawRow(object sender, DrawListViewItemEventArgs e)
        {
            var n = e.Item.Tag as Node; if (n == null) return;
            var g = e.Graphics; g.SmoothingMode = SmoothingMode.AntiAlias; g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;
            var r = e.Bounds; r.Width = list.ClientSize.Width; bool chk = sel.Contains(n), lk = !Classifier.Selectable(n);
            using (var b = new SolidBrush(chk ? Theme.RowChk : e.Item.Selected ? Theme.RowSel : Theme.Row)) g.FillRectangle(b, r);
            using (var p = new Pen(Theme.Hair)) g.DrawLine(p, r.X + 20, r.Bottom - 1, r.Right, r.Bottom - 1);
            int cy = r.Y + (r.Height - 22) / 2; var cb = new RectangleF(20, cy, 22, 22);
            if (lk)
            {
                using (var b = new SolidBrush(Color.FromArgb(174, 174, 178))) g.FillRectangle(b, 26, cy + 10, 11, 9);
                using (var p = new Pen(Color.FromArgb(174, 174, 178), 2f)) g.DrawArc(p, 27, cy + 3, 9, 11, 180, 180);
            }
            else
            {
                using (var p = Theme.RR(cb, 6))
                {
                    if (chk) { using (var b = new SolidBrush(Theme.Blue)) g.FillPath(b, p); }
                    else { using (var b = new SolidBrush(Theme.Row)) g.FillPath(b, p); using (var pen = new Pen(Color.FromArgb(150, 150, 158), 1.5f)) g.DrawPath(pen, p); }
                }
                if (chk) using (var pen = new Pen(Color.White, 2.2f)) { g.DrawLine(pen, 26, cy + 11, 30, cy + 15); g.DrawLine(pen, 30, cy + 15, 37, cy + 7); }
            }
            var tf = new StringFormat { Trimming = StringTrimming.EllipsisCharacter, FormatFlags = StringFormatFlags.NoWrap };
            int rw = 170, tx = 58; float tw = r.Width - tx - rw - 40;
            using (var b = new SolidBrush(lk ? Theme.Sub : Theme.Text)) g.DrawString(n.Name, Theme.F(10.5f, true), b, new RectangleF(tx, r.Y + 8, tw, 20), tf);
            string why; if (!Why.TryGetValue(n.Label, out why)) why = "";
            string dir = n.Parent != null ? n.Parent.Path : "";
            using (var b = new SolidBrush(Theme.Sub)) g.DrawString(why + (dir.Length > 0 ? "   " + dir : ""), Theme.F(8.5f, false), b, new RectangleF(tx, r.Y + 29, tw, 16), tf);
            float bw = (tw) * n.Size / maxSize; if (bw < 3) bw = 3;
            using (var b = new SolidBrush(Color.FromArgb(120, Theme.For(n.C)))) g.FillRectangle(b, tx, r.Bottom - 7, bw, 3);
            var rf = new StringFormat { Alignment = StringAlignment.Far };
            float rx = r.Width - rw - 30;
            using (var b = new SolidBrush(Theme.Text)) g.DrawString(Fmt.Size(n.Size), Theme.F(11f, true), b, new RectangleF(rx, r.Y + 8, rw, 20), rf);
            using (var b = new SolidBrush(Theme.For(n.C) == Theme.Gray ? Theme.Sub : Theme.For(n.C))) g.DrawString(n.Label + (n.IsFile ? "" : "  " + n.Files.ToString("N0") + " files"), Theme.F(8.5f, false), b, new RectangleF(rx - 30, r.Y + 30, rw + 30, 16), rf);
            if (!n.IsFile && n.Kids.Count > 0) using (var pen = new Pen(Color.FromArgb(190, 190, 196), 1.8f)) { g.DrawLine(pen, r.Width - 20, cy + 6, r.Width - 14, cy + 11); g.DrawLine(pen, r.Width - 14, cy + 11, r.Width - 20, cy + 16); }
        }

        void StartScan()
        {
            if (busy) return;
            string r = drive.Text; if (!Directory.Exists(r)) return;
            busy = true; sel.Clear(); root = null; cur = null; list.Items.Clear(); bar.Visible = false;
            lTitle.Text = "Scanning " + r; lSub.Text = "This usually takes a few seconds. Nothing is changed during a scan.";
            foreach (var c in cards) c.Visible = false; disk.Visible = false; bQuick.Visible = false; bScan.Visible = false;
            foreach (var n in nav) n.Badge = ""; stripe.Visible = true; stripe.Run(true); lProg.Visible = true; LayoutOver(); Nav(V.Over);
            scanner = new Scanner(); tick.Start(); var sw = Stopwatch.StartNew();
            new Thread(() =>
            {
                Node res = scanner.Run(r); var lst = new List<Node>(); Scanner.Flatten(res, lst);
                BeginInvoke((Action)(() => { root = res; all = lst; tick.Stop(); stripe.Run(false); stripe.Visible = false; lProg.Visible = false; busy = false; bScan.Visible = true; Compute(); Summary(sw.Elapsed.TotalSeconds); }));
            }) { IsBackground = true }.Start();
        }

        void Compute()
        {
            const long MB = 1048576L;
            safeTop = all.Where(n => n != root && n.C == Cls.Safe && n.Size >= MB && (n.Parent == null || n.Parent.C != Cls.Safe)).OrderByDescending(n => n.Size).ToList();
            reviewTop = all.Where(n => n != root && n.C == Cls.Review && n.Size >= 20 * MB && (n.Parent == null || n.Parent.C != Cls.Review)).OrderByDescending(n => n.Size).ToList();
            dataTop = all.Where(n => n.C == Cls.Data && n.Size >= 20 * MB && (n.Parent == null || n.Parent.C != Cls.Data)).OrderByDescending(n => n.Size).ToList();
            bigFiles = all.Where(n => n.IsFile && Classifier.Selectable(n) && n.Size >= 50 * MB).OrderByDescending(n => n.Size).Take(300).ToList();
            appsTop = all.Where(n => n.C == Cls.App && (n.Parent == null || n.Parent.C != Cls.App) && n.Size >= 20 * MB).OrderByDescending(n => n.Size).ToList();
        }

        void Summary(double secs)
        {
            long s = safeTop.Sum(n => n.Size), rv = reviewTop.Sum(n => n.Size), d = dataTop.Sum(n => n.Size), a = appsTop.Sum(n => n.Size);
            var di = new DriveInfo(drive.Text.Substring(0, 1));
            disk.Total = di.TotalSize; disk.Free = di.AvailableFreeSpace; disk.Clean = s; disk.Visible = true; disk.Invalidate();
            lTitle.Text = s > 0 ? "You can free up " + Fmt.Size(s) + " safely" : "Your drive looks tidy";
            lSub.Text = "Scanned " + root.Files.ToString("N0") + " files in " + secs.ToString("0.0") + " seconds. Green is safe to clean, orange needs a look, red is your own files.";
            cards[0].Value = Fmt.Size(s); cards[0].Caption = safeTop.Count + " items. Temporary files, caches and logs. Safe to remove.";
            cards[1].Value = Fmt.Size(rv); cards[1].Caption = reviewTop.Count + " items. App data and developer files. Take a quick look first.";
            cards[2].Value = Fmt.Size(d); cards[2].Caption = dataTop.Count + " items. Your documents, downloads and videos. Pick carefully.";
            cards[3].Value = Fmt.Size(a); cards[3].Caption = appsTop.Count + " programs. Uninstall them from Windows Settings.";
            foreach (var c in cards) { c.Visible = true; c.Invalidate(); }
            nav[1].Badge = Fmt.Size(s); nav[2].Badge = Fmt.Size(rv); nav[3].Badge = Fmt.Size(d); nav[4].Badge = bigFiles.Count > 0 ? Fmt.Size(bigFiles.Sum(n => n.Size)) : ""; nav[5].Badge = Fmt.Size(a); nav[6].Badge = Fmt.Size(root.Size);
            foreach (var n in nav) n.Invalidate();
            bQuick.Visible = s > 0; LayoutOver(); bar.Visible = true; Totals();
        }

        List<Node> TopSel()
        {
            var res = new List<Node>();
            foreach (var n in sel) { bool cover = false; for (var p = n.Parent; p != null; p = p.Parent) if (sel.Contains(p)) { cover = true; break; } if (!cover) res.Add(n); }
            return res.OrderByDescending(n => n.Size).ToList();
        }

        long Free() { try { return new DriveInfo(drive.Text.Substring(0, 1)).AvailableFreeSpace; } catch { return 0; } }

        void Totals()
        {
            var t = TopSel(); long sz = t.Sum(n => n.Size);
            lSel.Text = t.Count == 0 ? "Nothing selected" : t.Count + (t.Count == 1 ? " item" : " items") + " selected  -  " + Fmt.Size(sz);
            lAfter.Text = t.Count == 0 ? "Tick items in the lists to clean them." : "Free space after cleaning: " + Fmt.Size(Free() + sz);
            bClean.Text = t.Count == 0 ? "Clean" : "Clean " + Fmt.Size(sz); bClean.Enabled = t.Count > 0 && !busy;
        }

        void DoClean()
        {
            if (busy) return; var items = TopSel(); if (items.Count == 0) return;
            long total = items.Sum(n => n.Size); int risky = items.Count(n => n.C != Cls.Safe);
            string msg = "Remove " + items.Count + " items (" + Fmt.Size(total) + ")" + (recycle.Checked ? " to the Recycle Bin?" : " permanently? This cannot be undone.");
            if (risky > 0) msg += "\r\n\r\n" + risky + " of these are not plain caches. App data resets the app and can sign you out; your own files cannot be recovered.";
            msg += "\r\n\r\nWindows files, Forza, shader caches and anything in protect.txt are never touched.";
            if (ask.Checked && MessageBox.Show(this, msg, "Confirm cleaning", MessageBoxButtons.YesNo, MessageBoxIcon.Question, MessageBoxDefaultButton.Button2) != DialogResult.Yes) return;
            busy = true; bClean.Enabled = false; bScan.Enabled = false; long before = Free(); var sbLog = new StringBuilder(); int okc = 0, bad = 0;
            var d = new Deleter { Recycle = recycle.Checked, ScheduleLocked = sched.Checked && isAdmin, Log = s => { lock (sbLog) sbLog.AppendLine(s); } };
            new Thread(() =>
            {
                var done = new List<Node>(); int i = 0;
                foreach (var n in items) { i++; int k = i; BeginInvoke((Action)(() => lSel.Text = "Cleaning " + k + " of " + items.Count + "...")); if (d.Delete(n)) { done.Add(n); okc++; } else bad++; }
                BeginInvoke((Action)(() =>
                {
                    foreach (var n in done) Detach(n); sel.Clear(); busy = false; bScan.Enabled = true;
                    long freed = Free() - before; all = new List<Node>(); Scanner.Flatten(root, all); Compute(); Summary(0);
                    if (view != V.Over) Nav(view);
                    Result(freed, okc, bad, sbLog.ToString());
                }));
            }) { IsBackground = true }.Start();
        }

        void Detach(Node n) { if (n.Parent == null) return; n.Parent.Kids.Remove(n); for (var p = n.Parent; p != null; p = p.Parent) { p.Size -= n.Size; p.Files -= n.Files; } }

        void Result(long freed, int ok, int bad, string log)
        {
            var f = new Form { Text = "Done", Width = 560, Height = 440, StartPosition = FormStartPosition.CenterParent, BackColor = Theme.Bg, FormBorderStyle = FormBorderStyle.FixedDialog, MaximizeBox = false, MinimizeBox = false };
            var t = new Label { Text = freed > 0 ? "Freed " + Fmt.Size(freed) : "Cleaning finished", Font = Theme.F(22f, true), AutoSize = true, Left = 24, Top = 18, ForeColor = Theme.Text };
            var s = new Label { Text = ok + " items removed" + (bad > 0 ? ", " + bad + " could not be removed (in use by an app, or needs administrator rights)." : "."), Left = 26, Top = 66, Width = 500, Height = 40, ForeColor = Theme.Sub };
            var tb = new TextBox { Multiline = true, ReadOnly = true, ScrollBars = ScrollBars.Vertical, Left = 26, Top = 112, Width = 500, Height = 220, Text = log, Font = new Font("Consolas", 8.5f), BackColor = Theme.Row, ForeColor = Theme.Text, BorderStyle = BorderStyle.FixedSingle };
            var b = new RoundButton { Text = "Done", Left = 396, Top = 346, Width = 130, Height = 38 }; b.Click += (x, y) => f.Close();
            f.Controls.AddRange(new Control[] { t, s, tb, b }); f.HandleCreated += (x, y) => Theme.TitleBar(f.Handle); f.ShowDialog(this);
        }
    }
}
