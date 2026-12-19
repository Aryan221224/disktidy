using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Runtime.InteropServices;

namespace DiskTidy
{
    public enum Cls { Safe, Review, Data, App, Locked }

    public class Node
    {
        public string Name, Path, Label;
        public long Size;
        public int Files;
        public bool IsFile, Inherit;
        public Cls C;
        public Node Parent;
        public List<Node> Kids = new List<Node>();
    }

    public static class Fmt
    {
        public static string Size(long b)
        {
            if (b >= 1073741824L) return (b / 1073741824.0).ToString("0.00") + " GB";
            if (b >= 1048576L) return (b / 1048576.0).ToString("0") + " MB";
            return (b / 1024.0).ToString("0") + " KB";
        }
    }

    public static class Classifier
    {
        static readonly string[] CacheSeg = { "cache", "code cache", "gpucache", "cachestorage", "crashdumps", "temp", "tmp", "npm-cache", "_cacache", "_npx", "inetcache", "grshadercache", "crx_cache", "component_crx_cache", "puppeteer-cache", "webcache", "htmlcache", "appcache", "cacheddata", "cache_data", "cefcache", "http2", "thumbnails", ".cache", "pip", "uv", "ms-playwright", "__pycache__", ".pytest_cache", ".mypy_cache", "service worker", "dawncache", "dawngraphitecache", "dawnwebgpucache", "shared dictionary" };
        static readonly string[] DevSeg = { "node_modules", ".venv", "venv", ".gradle", ".nuget", ".next", "target" };
        static readonly string[] LockedTok = { "\\microsoft\\credentials", "\\microsoft\\protect", "\\microsoft\\vault", "\\microsoft\\crypto", "\\microsoft\\systemcertificates", "usrclass.dat", "\\.ssh", "\\.gnupg" };
        static readonly string[] LockedPre = { "c:\\windows", "c:\\$sysreset", "c:\\recovery", "c:\\system volume information", "c:\\boot", "c:\\efi", "c:\\program files\\windowsapps", "c:\\program files\\common files", "c:\\program files (x86)\\common files", "c:\\programdata\\microsoft", "c:\\programdata\\nvidia", "c:\\programdata\\package cache", "c:\\config.msi" };
        static readonly string[] BigExt = { ".zip", ".7z", ".rar", ".iso", ".img", ".vhdx", ".vmdk", ".vdi", ".tar", ".gz", ".mp4", ".mkv", ".mov", ".avi", ".wav", ".flac", ".psd", ".blend", ".glb", ".fbx", ".joblib", ".pkl", ".pt", ".pth", ".onnx", ".h5", ".safetensors", ".gguf", ".ckpt", ".db", ".sqlite", ".parquet", ".csv", ".exe", ".msi", ".dmp", ".etl" };
        static readonly string[] UserDirs = { "\\documents", "\\downloads", "\\desktop", "\\pictures", "\\videos", "\\music" };
        public static List<string> Protect = new List<string> { "forza", "f80horizon", "shader", "dxcache", "glcache", "d3dscache" };

        public static void LoadUserProtect(string file)
        {
            try { foreach (var s in File.ReadAllLines(file)) { var t = s.Trim().ToLowerInvariant(); if (t.Length > 1 && !t.StartsWith("#")) Protect.Add(t); } } catch { }
        }

        static string Seg(string p) { int i = p.LastIndexOf('\\'); return i >= 0 ? p.Substring(i + 1) : p; }
        static bool Has(string[] a, string s) { foreach (var x in a) if (x == s) return true; return false; }
        static bool In(string l, string pre) { return l == pre || l.StartsWith(pre + "\\"); }

        public static void Classify(Node n)
        {
            string l = n.Path.ToLowerInvariant().TrimEnd('\\');
            string name = Seg(l);
            Node p = n.Parent;
            if (p != null && p.Inherit) { n.C = p.C; n.Label = p.Label; n.Inherit = true; return; }
            foreach (var t in Protect) if (l.Contains(t)) { Set(n, Cls.Locked, "Protected", true); return; }
            if (name == "pagefile.sys" || name == "hiberfil.sys" || name == "swapfile.sys" || name.StartsWith("ntuser")) { Set(n, Cls.Locked, "System file", false); return; }
            foreach (var t in LockedTok) if (l.Contains(t)) { Set(n, Cls.Locked, "Keys and credentials", true); return; }
            string[] cont = { "c:", "c:\\users", "c:\\program files", "c:\\program files (x86)", "c:\\programdata" };
            foreach (var c in cont) if (l == c) { Set(n, Cls.Locked, "Container", false); return; }
            if (l.StartsWith("c:\\users\\"))
            {
                string rest = l.Substring(9); int d = rest.Split('\\').Length;
                if (d == 1) { Set(n, Cls.Locked, "User profile", false); return; }
                string r2 = rest.Substring(rest.IndexOf('\\') + 1);
                if (r2 == "appdata" || r2 == "appdata\\local" || r2 == "appdata\\roaming" || r2 == "appdata\\locallow" || r2 == "appdata\\local\\microsoft" || r2 == "appdata\\roaming\\microsoft" || r2 == "appdata\\local\\packages") { Set(n, Cls.Locked, "Windows profile data", false); return; }
            }
            foreach (var pre in LockedPre) if (In(l, pre)) { Set(n, Cls.Locked, "Windows / system", true); return; }
            if (l.StartsWith("c:\\program files") || l.StartsWith("c:\\python") || l.Contains("\\appdata\\local\\programs\\")) { Set(n, Cls.App, "Installed app", true); return; }
            if (l.Contains("$recycle.bin")) { Set(n, Cls.Safe, "Recycle Bin", true); return; }
            if (p != null && p.C == Cls.Safe) { n.C = Cls.Safe; n.Label = p.Label; n.Inherit = true; return; }
            if (Has(CacheSeg, name)) { Set(n, Cls.Safe, "Cache", true); return; }
            if (name == "logs" || name == "log" || l.EndsWith(".log") || l.EndsWith(".dmp") || l.EndsWith(".etl") || l.EndsWith(".mdmp")) { Set(n, Cls.Safe, "Logs", true); return; }
            if (Has(DevSeg, name)) { Set(n, Cls.Review, "Dev dependencies", false); return; }
            if (l.StartsWith("c:\\users\\"))
            {
                string[] ud = { "documents", "downloads", "desktop", "pictures", "videos", "music" }; if (l.Substring(9).Split((char)92).Length == 2 && Has(ud, name)) { Set(n, Cls.Locked, "Your folder", false); return; } foreach (var u in UserDirs) if (l.Contains(u + "\\")) { Set(n, Cls.Data, "Your files", false); return; }
                if (l.Contains("\\documents\\") || l.Contains("\\downloads\\")) { Set(n, Cls.Data, "Your files", false); return; }
                string rest = l.Substring(9); int i = rest.IndexOf('\\');
                string after = i >= 0 ? rest.Substring(i + 1) : "";
                if (after.StartsWith(".")) { Set(n, Cls.Review, "Dev tool data", false); return; }
                if (after.StartsWith("appdata")) { Set(n, Cls.Review, "App data", false); return; }
            }
            if (n.IsFile) { string ext = System.IO.Path.GetExtension(l); if (Has(BigExt, ext)) { Set(n, Cls.Review, "Large file", false); return; } }
            Set(n, Cls.Review, "Other", false);
        }

        static void Set(Node n, Cls c, string label, bool inh) { n.C = c; n.Label = label; n.Inherit = inh; }

        public static bool Selectable(Node n) { return n.C == Cls.Safe || n.C == Cls.Review || n.C == Cls.Data; }
    }

    public class Scanner
    {
        public long FilesSeen, DirsSeen;
        public long BigFile = 20L * 1048576L;
        public volatile bool Cancel;

        public Node Run(string root)
        {
            var di = new DirectoryInfo(root);
            return Walk(di, null, 0);
        }

        Node Walk(DirectoryInfo di, Node parent, int depth)
        {
            var n = new Node { Name = parent == null ? di.FullName : di.Name, Path = di.FullName, Parent = parent };
            Classifier.Classify(n);
            Interlocked.Increment(ref DirsSeen);
            var subs = new List<DirectoryInfo>();
            long size = 0; int files = 0;
            try
            {
                foreach (var e in di.EnumerateFileSystemInfos())
                {
                    if (Cancel) break;
                    if ((e.Attributes & FileAttributes.ReparsePoint) != 0) continue;
                    var d = e as DirectoryInfo;
                    if (d != null) { subs.Add(d); continue; }
                    var f = e as FileInfo;
                    if (f == null) continue;
                    long len; try { len = f.Length; } catch { continue; }
                    size += len; files++;
                    if (len >= BigFile)
                    {
                        var fn = new Node { Name = f.Name, Path = f.FullName, Parent = n, IsFile = true, Size = len, Files = 1 };
                        Classifier.Classify(fn);
                        n.Kids.Add(fn);
                    }
                }
            }
            catch { }
            Interlocked.Add(ref FilesSeen, files);
            var res = new Node[subs.Count];
            if (depth < 2 && subs.Count > 1)
                Parallel.For(0, subs.Count, i => { res[i] = Walk(subs[i], n, depth + 1); });
            else
                for (int i = 0; i < subs.Count; i++) res[i] = Walk(subs[i], n, depth + 1);
            foreach (var r in res) { if (r == null) continue; n.Kids.Add(r); size += r.Size; files += r.Files; }
            n.Size = size; n.Files = files;
            n.Kids.Sort((a, b) => b.Size.CompareTo(a.Size));
            return n;
        }

        public static void Flatten(Node n, List<Node> all) { all.Add(n); foreach (var k in n.Kids) Flatten(k, all); }
    }

    public class Deleter
    {
        public bool Recycle, ScheduleLocked;
        public Action<string> Log;
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        static extern bool MoveFileEx(string from, string to, int flags);

        int Schedule(string p)
        {
            int cnt = 0;
            try
            {
                if (File.Exists(p)) { if (MoveFileEx(p, null, 4)) cnt++; return cnt; }
                var di = new DirectoryInfo(p);
                foreach (var e in di.EnumerateFileSystemInfos())
                {
                    if ((e.Attributes & FileAttributes.ReparsePoint) != 0) continue;
                    if (e is DirectoryInfo) cnt += Schedule(e.FullName);
                    else if (MoveFileEx(e.FullName, null, 4)) cnt++;
                }
                if (MoveFileEx(p, null, 4)) cnt++;
            }
            catch { }
            return cnt;
        }

        public bool Delete(Node n)
        {
            if (!Classifier.Selectable(n)) { Log("REFUSED (locked or app) " + n.Path); return false; }
            var chk = new Node { Path = n.Path, IsFile = n.IsFile };
            Classifier.Classify(chk);
            if (chk.C == Cls.Locked) { Log("REFUSED (protected) " + n.Path); return false; }
            if (n.Path.Length <= 3) { Log("REFUSED (root) " + n.Path); return false; }
            try
            {
                if (n.IsFile) DelFile(n.Path); else DelDir(n.Path, true);
                Log("DELETED " + n.Path);
                return true;
            }
            catch (Exception ex)
            {
                bool gone = !(File.Exists(n.Path) || Directory.Exists(n.Path));
                Log((gone ? "DELETED " : "FAILED(partial) ") + n.Path + " :: " + ex.Message.Split('\n')[0].Trim());
                if (!gone && ScheduleLocked) { int s = Schedule(n.Path); if (s > 0) Log("SCHEDULED " + s + " locked files to be removed at next restart: " + n.Path); }
                return gone;
            }
        }

        void DelFile(string p)
        {
            if (Recycle) { Microsoft.VisualBasic.FileIO.FileSystem.DeleteFile(p, Microsoft.VisualBasic.FileIO.UIOption.OnlyErrorDialogs, Microsoft.VisualBasic.FileIO.RecycleOption.SendToRecycleBin); return; }
            try { File.SetAttributes(p, FileAttributes.Normal); } catch { }
            File.Delete(p);
        }

        void DelDir(string p, bool top)
        {
            if (top && Recycle) { Microsoft.VisualBasic.FileIO.FileSystem.DeleteDirectory(p, Microsoft.VisualBasic.FileIO.UIOption.OnlyErrorDialogs, Microsoft.VisualBasic.FileIO.RecycleOption.SendToRecycleBin); return; }
            var di = new DirectoryInfo(p);
            Exception first = null;
            foreach (var e in di.EnumerateFileSystemInfos())
            {
                try
                {
                    bool link = (e.Attributes & FileAttributes.ReparsePoint) != 0;
                    if (e is DirectoryInfo)
                    {
                        if (link) { ((DirectoryInfo)e).Delete(false); }
                        else DelDir(e.FullName, false);
                    }
                    else { try { e.Attributes = FileAttributes.Normal; } catch { } e.Delete(); }
                }
                catch (Exception ex) { if (first == null) first = ex; }
            }
            try { di.Attributes = FileAttributes.Normal; di.Delete(false); }
            catch (Exception ex) { if (first == null) first = ex; }
            if (first != null && top) throw first;
            if (first != null) throw first;
        }
    }
}

