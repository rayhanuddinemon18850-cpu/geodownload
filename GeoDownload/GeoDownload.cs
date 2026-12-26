using System.IO.Compression;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Net;
using System.Security.Cryptography;
using System.Globalization;
using System.Text.RegularExpressions;
using System.Text;
using System.Threading;
using System.Windows.Forms;
using Microsoft.Win32;

// GeoDownload - original download manager (segmented, pause/resume, queue)
class Settings
{
    public string SaveFolder = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Downloads");
    public int SpeedLimitKB = 0;          // 0 = unlimited
    public int MaxConcurrent = 2;
    public bool UseCategories = true;
    public bool SchedulerEnabled = false;
    public string SchedulerTime = "02:00";
    public int Segments = 8;
    public string ProxyHost = "";
    public int ProxyPort = 8080;
    public string ProxyUser = "";
    public string ProxyPass = "";
    public bool DarkTheme = false;
    public bool AntivirusScan = false;
    public bool ClipboardMonitor = true;
    public string FinishAction = "None"; // None, Shutdown, Logoff, OpenFile
    public string FinishFile = "";
    public string AutoCatchExtensions = ".zip,.rar,.7z,.exe,.msi,.mp4,.mkv,.mp3,.pdf,.iso,.apk,.dmg";
    public string SiteExceptions = "";
    public bool ShowSiteGrabber = true;
    public bool ShowBatch = true;
    public bool ShowSettings = true;
    public string Language = "English"; // English thakbe
    public bool DownloadSubtitles = true;
    public bool FinishSound = true;
    public string UpdateUrl = "https://example.com/geodownload-version.txt";

    public string IniPath { get { return Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "GeoDownload.ini"); } }

    public void Load()
    {
        try
        {
            if (!File.Exists(IniPath)) return;
            foreach (string line in File.ReadAllLines(IniPath))
            {
                int i = line.IndexOf('=');
                if (i < 1) continue;
                string k = line.Substring(0, i).Trim();
                string v = line.Substring(i + 1).Trim();
                if (k == "SaveFolder") SaveFolder = v;
                else if (k == "SpeedLimitKB") int.TryParse(v, out SpeedLimitKB);
                else if (k == "MaxConcurrent") int.TryParse(v, out MaxConcurrent);
                else if (k == "UseCategories") UseCategories = v == "1";
                else if (k == "SchedulerEnabled") SchedulerEnabled = v == "1";
                else if (k == "SchedulerTime") SchedulerTime = v;
                else if (k == "Segments") int.TryParse(v, out Segments);
                else if (k == "ProxyHost") ProxyHost = v;
                else if (k == "ProxyPort") int.TryParse(v, out ProxyPort);
                else if (k == "ProxyUser") ProxyUser = v;
                else if (k == "ProxyPass") ProxyPass = v;
                else if (k == "DarkTheme") DarkTheme = v == "1";
                else if (k == "AntivirusScan") AntivirusScan = v == "1";
                else if (k == "ClipboardMonitor") ClipboardMonitor = v == "1";
                else if (k == "FinishAction") FinishAction = v;
                else if (k == "FinishFile") FinishFile = v;
                else if (k == "AutoCatchExtensions") AutoCatchExtensions = v;
                else if (k == "SiteExceptions") SiteExceptions = v;
                else if (k == "ShowSiteGrabber") ShowSiteGrabber = v == "1";
                else if (k == "ShowBatch") ShowBatch = v == "1";
                else if (k == "ShowSettings") ShowSettings = v == "1";
                else if (k == "Language") Language = "English";
                else if (k == "UpdateUrl") UpdateUrl = v;
                else if (k == "DownloadSubtitles") DownloadSubtitles = v == "1";
                else if (k == "FinishSound") FinishSound = v == "1";
            }
        }
        catch { }
        if (MaxConcurrent < 1) MaxConcurrent = 1;
        if (MaxConcurrent > 5) MaxConcurrent = 5;
        if (Segments < 1) Segments = 1;
        if (Segments > 16) Segments = 16;
    }

    public void Save()
    {
        try
        {
            File.WriteAllLines(IniPath, new string[] {
                "SaveFolder=" + SaveFolder,
                "SpeedLimitKB=" + SpeedLimitKB,
                "MaxConcurrent=" + MaxConcurrent,
                "UseCategories=" + (UseCategories ? "1" : "0"),
                "SchedulerEnabled=" + (SchedulerEnabled ? "1" : "0"),
                "SchedulerTime=" + SchedulerTime,
                "Segments=" + Segments,
                "ProxyHost=" + ProxyHost,
                "ProxyPort=" + ProxyPort,
                "ProxyUser=" + ProxyUser,
                "ProxyPass=" + ProxyPass,
                "DarkTheme=" + (DarkTheme ? "1" : "0"),
                "AntivirusScan=" + (AntivirusScan ? "1" : "0"),
                "ClipboardMonitor=" + (ClipboardMonitor ? "1" : "0"),
                "FinishAction=" + FinishAction,
                "FinishFile=" + FinishFile,
                "AutoCatchExtensions=" + AutoCatchExtensions,
                "SiteExceptions=" + SiteExceptions,
                "ShowSiteGrabber=" + (ShowSiteGrabber ? "1" : "0"),
                "ShowBatch=" + (ShowBatch ? "1" : "0"),
                "ShowSettings=" + (ShowSettings ? "1" : "0"),
                "Language=" + Language,
                "UpdateUrl=" + UpdateUrl,
                "DownloadSubtitles=" + (DownloadSubtitles ? "1" : "0"),
                "FinishSound=" + (FinishSound ? "1" : "0")
            });
        }
        catch { }
    }
}

class DownloadItem
{
    public string Url = "";
    public string FileName = "";
    public string SaveFolder = "";
    public long Total = -1;
    public long Downloaded = 0;
    public string Status = "Queued"; // Queued, Downloading, Paused, Completed, Error, Cancelled, Scheduled
    public DateTime Added = DateTime.Now;
    public DateTime LastTry = DateTime.MinValue; // last start/resume attempt (grid "Last Try Date")
    public volatile bool PauseRequested = false;
    public volatile bool CancelRequested = false;
    public int ActiveThreads = 0;
    public long LastBytes = 0;
    public DateTime LastTick = DateTime.Now;
    public double SpeedBps = 0;
    public bool AcceptRanges = false;
    public int SegmentCount = 8;
    public string Error = "";
    public bool IsYtDlp = false;
    public string YtFormat = "Best MP4";
    public double YtPercent = 0;
    public Process YtProcess = null;
    public string Queue = "Queue 1";
    public string Checksum = "";
    public string ChecksumResult = "";
    public List<Seg> Segs = new List<Seg>();
    public object SegLock = new object();

    public string FinalPath { get { return Path.Combine(SaveFolder, FileName); } }
    public string StatePath { get { return FinalPath + ".gstate"; } }
    public string PartPath(int i) { return FinalPath + ".part" + i; }

    public int Percent
    {
        get
        {
            if (IsYtDlp) return (int)Math.Max(0, Math.Min(100, YtPercent));
            if (Total <= 0) return 0;
            long p = Downloaded * 100 / Total;
            if (p > 100) p = 100;
            return (int)p;
        }
    }
}

class Seg
{
    public int Idx; public long Start; public long End;
    public long DownloadedBytes = 0;
    public volatile bool Active = false;
    public volatile bool Done = false;
    public Seg(int idx, long start, long end) { Idx = idx; Start = start; End = end; }
    public long Length { get { return End >= Start ? End - Start + 1 : 0; } }
    public long Remaining { get { long r = Length - DownloadedBytes; return r > 0 ? r : 0; } }
}

static class Util
{
    public const string Version = "3.5";

    public static string Human(long bytes)
    {
        if (bytes < 0) return "?";
        string[] u = new string[] { "B", "KB", "MB", "GB", "TB" };
        double v = bytes;
        int i = 0;
        while (v >= 1024 && i < u.Length - 1) { v /= 1024; i++; }
        return v.ToString(i == 0 ? "0" : "0.0") + " " + u[i];
    }

    public static string HumanSpeed(double bps)
    {
        if (bps <= 0) return "-";
        return Human((long)bps) + "/s";
    }

    public static string Eta(DownloadItem it)
    {
        if (it.Total <= 0 || it.SpeedBps <= 0) return "-";
        long left = it.Total - it.Downloaded;
        if (left <= 0) return "0s";
        long sec = (long)(left / it.SpeedBps);
        if (sec < 60) return sec + "s";
        if (sec < 3600) return (sec / 60) + "m " + (sec % 60) + "s";
        return (sec / 3600) + "h " + ((sec % 3600) / 60) + "m";
    }

    public static string FileNameFromUrl(string url)
    {
        try
        {
            Uri uri = new Uri(url);
            string name = Path.GetFileName(uri.LocalPath);
            name = Uri.UnescapeDataString(name);
            if (string.IsNullOrEmpty(name)) name = "download.bin";
            foreach (char c in Path.GetInvalidFileNameChars()) name = name.Replace(c, '_');
            return name;
        }
        catch { return "download.bin"; }
    }

    public static string CategoryFolder(string fileName)
    {
        string ext = Path.GetExtension(fileName).ToLowerInvariant();
        string[] video = new string[] { ".mp4", ".mkv", ".avi", ".mov", ".wmv", ".webm", ".flv" };
        string[] music = new string[] { ".mp3", ".wav", ".flac", ".aac", ".ogg", ".m4a" };
        string[] docs = new string[] { ".pdf", ".doc", ".docx", ".xls", ".xlsx", ".ppt", ".pptx", ".txt", ".epub" };
        string[] progs = new string[] { ".exe", ".msi", ".apk", ".dmg", ".iso" };
        string[] comp = new string[] { ".zip", ".rar", ".7z", ".tar", ".gz" };
        foreach (string e in video) if (ext == e) return "Video";
        foreach (string e in music) if (ext == e) return "Music";
        foreach (string e in docs) if (ext == e) return "Documents";
        foreach (string e in progs) if (ext == e) return "Programs";
        foreach (string e in comp) if (ext == e) return "Compressed";
        return "Other";
    }

    public static bool IsVideoSite(string url)
    {
        try
        {
            string host = new Uri(url.Trim()).Host.ToLowerInvariant();
            return host == "youtube.com" || host.EndsWith(".youtube.com")
                || host == "youtu.be" || host == "facebook.com"
                || host.EndsWith(".facebook.com") || host == "fb.watch"
                || host == "m.facebook.com" || host == "drive.google.com" || host == "docs.google.com" || host.EndsWith("instagram.com") || host.EndsWith("tiktok.com") || host == "x.com" || host.EndsWith("twitter.com") || host.EndsWith("twitch.tv");
        }
        catch { return false; }
    }

    public static string FindYtDlp()
    {
        string beside = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "yt-dlp.exe");
        if (File.Exists(beside)) return beside;
        string pathEnv = Environment.GetEnvironmentVariable("PATH") ?? "";
        foreach (string dir in pathEnv.Split(';'))
        {
            try
            {
                string cand = Path.Combine(dir.Trim(), "yt-dlp.exe");
                if (File.Exists(cand)) return cand;
            }
            catch { }
        }
        return null;
    }

    public static bool IsUrl(string text)
    {
        if (string.IsNullOrEmpty(text)) return false;
        text = text.Trim();
        return text.StartsWith("http://", StringComparison.OrdinalIgnoreCase)
            || text.StartsWith("https://", StringComparison.OrdinalIgnoreCase)
            || text.StartsWith("ftp://", StringComparison.OrdinalIgnoreCase);
    }
}

class DownloadEngine
{
    public Settings Cfg;
    public Action<DownloadItem> OnComplete;
    public Action<DownloadItem> OnError;

    public DownloadEngine(Settings cfg) { Cfg = cfg; }

    public HttpWebRequest CreateHttp(string url)
    {
        HttpWebRequest req = (HttpWebRequest)WebRequest.Create(url);
        req.UserAgent = "GeoDownload/" + Util.Version;
        req.Timeout = 30000;
        req.ReadWriteTimeout = 30000;
        ApplyProxy(req);
        try
        {
            Uri uri = new Uri(url);
            if (!string.IsNullOrEmpty(uri.UserInfo))
            {
                string ui = Uri.UnescapeDataString(uri.UserInfo);
                int c = ui.IndexOf(':');
                if (c >= 0) req.Credentials = new NetworkCredential(ui.Substring(0, c), ui.Substring(c + 1));
                else req.Credentials = new NetworkCredential(ui, "");
            }
        }
        catch { }
        return req;
    }

    void ApplyProxy(WebRequest req)
    {
        if (string.IsNullOrEmpty(Cfg.ProxyHost)) return;
        try
        {
            WebProxy proxy = new WebProxy(Cfg.ProxyHost, Cfg.ProxyPort);
            if (!string.IsNullOrEmpty(Cfg.ProxyUser))
                proxy.Credentials = new NetworkCredential(Cfg.ProxyUser, Cfg.ProxyPass);
            req.Proxy = proxy;
        }
        catch { }
    }

    void SaveState(DownloadItem it)
    {
        try
        {
            Directory.CreateDirectory(it.SaveFolder);
            List<string> lines = new List<string>();
            lines.Add("Url=" + it.Url);
            lines.Add("Total=" + it.Total);
            lines.Add("Segments=" + it.SegmentCount);
            lines.Add("AcceptRanges=" + (it.AcceptRanges ? "1" : "0"));
            lock (it.SegLock)
                foreach (Seg sg in it.Segs)
                    lines.Add("Seg=" + sg.Idx + "," + sg.Start + "," + sg.End);
            File.WriteAllLines(it.StatePath, lines.ToArray());
        }
        catch { }
    }

    bool LoadState(DownloadItem it)
    {
        try
        {
            if (!File.Exists(it.StatePath)) return false;
            foreach (string line in File.ReadAllLines(it.StatePath))
            {
                int i = line.IndexOf('=');
                if (i < 1) continue;
                string k = line.Substring(0, i), v = line.Substring(i + 1);
                if (k == "Total") long.TryParse(v, out it.Total);
                else if (k == "Segments") int.TryParse(v, out it.SegmentCount);
                else if (k == "AcceptRanges") it.AcceptRanges = v == "1";
                else if (k == "Seg")
                {
                    string[] pp = v.Split(',');
                    int idx; long st, en;
                    if (pp.Length == 3 && int.TryParse(pp[0], out idx)
                        && long.TryParse(pp[1], out st) && long.TryParse(pp[2], out en))
                        it.Segs.Add(new Seg(idx, st, en));
                }
            }
            return it.Total > 0;
        }
        catch { return false; }
    }

    void Probe(DownloadItem it)
    {
        // Range probe: GET bytes=0-0
        HttpWebRequest req = CreateHttp(it.Url);
        req.Method = "GET";
        req.AddRange(0, 0);
        using (HttpWebResponse resp = (HttpWebResponse)req.GetResponse())
        {
            string cr = resp.Headers["Content-Range"];
            if (resp.StatusCode == HttpStatusCode.PartialContent && cr != null && cr.Contains("/"))
            {
                it.AcceptRanges = true;
                long total;
                if (long.TryParse(cr.Substring(cr.IndexOf('/') + 1).Trim(), out total)) it.Total = total;
            }
            else
            {
                it.AcceptRanges = false;
                if (resp.ContentLength > 0) it.Total = resp.ContentLength;
            }
            string cd = resp.Headers["Content-Disposition"];
            if (cd != null && cd.Contains("filename="))
            {
                string fn = cd.Substring(cd.IndexOf("filename=") + 9).Trim().Trim('"', ';', ' ');
                if (fn.Length > 0 && it.FileName == Util.FileNameFromUrl(it.Url))
                {
                    foreach (char c in Path.GetInvalidFileNameChars()) fn = fn.Replace(c, '_');
                    it.FileName = fn;
                }
            }
        }
    }

    public void Start(DownloadItem it)
    {
        it.LastTry = DateTime.Now;
        it.PauseRequested = false;
        it.CancelRequested = false;
        it.Status = "Downloading";
        it.Error = "";
        Thread t = new Thread(delegate() { if (it.IsYtDlp) RunYtDlp(it); else if (it.Url.StartsWith("ftp://", StringComparison.OrdinalIgnoreCase)) RunFtp(it); else Run(it); });
        t.IsBackground = true;
        t.Start();
    }

    public void StopYtDlp(DownloadItem it)
    {
        try { if (it.YtProcess != null && !it.YtProcess.HasExited) it.YtProcess.Kill(); }
        catch { }
    }

    void RunYtDlp(DownloadItem it)
    {
        try
        {
            Directory.CreateDirectory(it.SaveFolder);
            string exe = Util.FindYtDlp();
            if (exe == null) throw new Exception("yt-dlp.exe paoa jayni. GeoDownload.exe-r pashe rakho.");
            string format;
            if (it.YtFormat == "1080p") format = "bv*[height<=1080]+ba/b[height<=1080]/b";
            else if (it.YtFormat == "720p") format = "bv*[height<=720]+ba/b[height<=720]/b";
            else if (it.YtFormat == "480p") format = "bv*[height<=480]+ba/b[height<=480]/b";
            else format = "bv*+ba/b";
            string outTpl = Path.Combine(it.SaveFolder, "%(title).150s.%(ext)s");
            StringBuilder args = new StringBuilder();
            args.Append((it.Url.Contains("list=") || it.Url.Contains("/channel/") || it.Url.Contains("/@")) ? "--yes-playlist --continue --newline --progress " : "--no-playlist --continue --newline --progress ");
            args.Append("--write-thumbnail --convert-thumbnails jpg ");
            if (Cfg.DownloadSubtitles) args.Append("--write-subs --write-auto-subs --sub-langs \"en.*,bn.*\" ");
            if (it.YtFormat == "Audio MP3")
                args.Append("-x --audio-format mp3 ");
            else
                args.Append("-f \"").Append(format).Append("\" --merge-output-format mp4 ");
            if (Cfg.SpeedLimitKB > 0) args.Append("--limit-rate ").Append(Cfg.SpeedLimitKB).Append("K ");
            args.Append("-o \"").Append(outTpl).Append("\" \"").Append(it.Url).Append("\"");

            ProcessStartInfo psi = new ProcessStartInfo(exe, args.ToString());
            psi.UseShellExecute = false;
            psi.CreateNoWindow = true;
            psi.RedirectStandardOutput = true;
            psi.RedirectStandardError = true;
            psi.StandardOutputEncoding = Encoding.UTF8;
            psi.StandardErrorEncoding = Encoding.UTF8;
            Process proc = new Process();
            proc.StartInfo = psi;
            it.YtProcess = proc;
            string lastError = "";
            proc.Start();
            Thread errThread = new Thread(delegate()
            {
                try
                {
                    string line;
                    while ((line = proc.StandardError.ReadLine()) != null)
                        if (line.Trim().Length > 0) lastError = line.Trim();
                }
                catch { }
            });
            errThread.IsBackground = true;
            errThread.Start();
            string outLine;
            while ((outLine = proc.StandardOutput.ReadLine()) != null)
                ParseYtLine(it, outLine);
            proc.WaitForExit();
            it.YtProcess = null;
            it.SpeedBps = 0;
            if (it.CancelRequested) { it.Status = "Cancelled"; return; }
            if (it.PauseRequested) { it.Status = "Paused"; return; }
            if (proc.ExitCode != 0)
                throw new Exception(lastError.Length > 0 ? lastError : "yt-dlp exit " + proc.ExitCode);
            it.YtPercent = 100;
            if (File.Exists(it.FinalPath))
            {
                it.Total = new FileInfo(it.FinalPath).Length;
                it.Downloaded = it.Total;
            }
            FinishItem(it);
        }
        catch (Exception ex)
        {
            it.YtProcess = null;
            it.SpeedBps = 0;
            if (it.PauseRequested) it.Status = "Paused";
            else if (it.CancelRequested) it.Status = "Cancelled";
            else
            {
                it.Status = "Error";
                it.Error = ex.Message;
                if (OnError != null) OnError(it);
            }
        }
    }

    void ParseYtLine(DownloadItem it, string line)
    {
        try
        {
            Match m = Regex.Match(line, @"\[download\]\s+([0-9]+(?:\.[0-9]+)?)%");
            if (m.Success)
            {
                double pct;
                if (double.TryParse(m.Groups[1].Value, NumberStyles.Any, CultureInfo.InvariantCulture, out pct))
                    it.YtPercent = pct;
                Match sm = Regex.Match(line, @"at\s+([0-9.]+)(KiB|MiB|GiB)/s");
                if (sm.Success)
                {
                    double v = double.Parse(sm.Groups[1].Value, CultureInfo.InvariantCulture);
                    string unit = sm.Groups[2].Value;
                    it.SpeedBps = v * (unit == "GiB" ? 1073741824.0 : unit == "MiB" ? 1048576.0 : 1024.0);
                }
                Match tm = Regex.Match(line, @"of\s+~?\s*([0-9.]+)(KiB|MiB|GiB)");
                if (tm.Success)
                {
                    double v = double.Parse(tm.Groups[1].Value, CultureInfo.InvariantCulture);
                    string unit = tm.Groups[2].Value;
                    it.Total = (long)(v * (unit == "GiB" ? 1073741824.0 : unit == "MiB" ? 1048576.0 : 1024.0));
                    it.Downloaded = (long)(it.Total * it.YtPercent / 100.0);
                }
            }
            int d = line.IndexOf("Destination:");
            if (d >= 0)
            {
                string path = line.Substring(d + 12).Trim();
                if (path.Length > 0)
                {
                    it.FileName = Path.GetFileName(path);
                    string dir = Path.GetDirectoryName(path);
                    if (!string.IsNullOrEmpty(dir)) it.SaveFolder = dir;
                }
            }
            if (line.Contains("has already been downloaded"))
            {
                string path = line.Replace("[download]", "").Trim();
                int h = path.IndexOf(" has already");
                if (h > 0)
                {
                    path = path.Substring(0, h).Trim();
                    it.FileName = Path.GetFileName(path);
                }
                it.YtPercent = 100;
            }
        }
        catch { }
    }

    bool VerifyChecksum(DownloadItem it)
    {
        string expected = (it.Checksum ?? "").Trim().ToLowerInvariant();
        if (expected.Length == 0) { it.ChecksumResult = ""; return true; }
        try
        {
            HashAlgorithm algo = expected.Length == 32 ? (HashAlgorithm)MD5.Create()
                : expected.Length == 64 ? (HashAlgorithm)SHA256.Create() : null;
            if (algo == null) { it.ChecksumResult = "Checksum invalid (MD5/SHA256 dao)"; return false; }
            using (algo)
            using (FileStream fs = File.OpenRead(it.FinalPath))
            {
                byte[] hash = algo.ComputeHash(fs);
                StringBuilder sb = new StringBuilder();
                foreach (byte b in hash) sb.Append(b.ToString("x2"));
                bool ok = sb.ToString() == expected;
                it.ChecksumResult = ok ? "Checksum OK" : "Checksum MISMATCH";
                return ok;
            }
        }
        catch (Exception ex) { it.ChecksumResult = "Checksum error: " + ex.Message; return false; }
    }

    void FinishItem(DownloadItem it)
    {
        if (!VerifyChecksum(it))
        {
            it.Status = "Error"; it.Error = it.ChecksumResult;
            if (OnError != null) OnError(it);
            return;
        }
        it.Status = "Completed";
        if (OnComplete != null) OnComplete(it);
    }

    void RunFtp(DownloadItem it)
    {
        try
        {
            Directory.CreateDirectory(it.SaveFolder);
            it.SegmentCount = 1;
            string part = it.PartPath(0);
            long have = File.Exists(part) ? new FileInfo(part).Length : 0;
            it.Downloaded = have;
            // size probe
            try
            {
                FtpWebRequest sizeReq = (FtpWebRequest)WebRequest.Create(it.Url);
                sizeReq.Method = WebRequestMethods.Ftp.GetFileSize;
                ApplyProxy(sizeReq);
                SetFtpCred(sizeReq, it.Url);
                using (FtpWebResponse r = (FtpWebResponse)sizeReq.GetResponse())
                    if (r.ContentLength > 0) it.Total = r.ContentLength;
            }
            catch { }
            if (it.Total > 0 && have >= it.Total) { Merge(it); FinishItem(it); return; }

            FtpWebRequest req = (FtpWebRequest)WebRequest.Create(it.Url);
            req.Method = WebRequestMethods.Ftp.DownloadFile;
            req.UseBinary = true;
            req.Timeout = 30000;
            req.ReadWriteTimeout = 30000;
            ApplyProxy(req);
            SetFtpCred(req, it.Url);
            if (have > 0) req.ContentOffset = have;
            try
            {
                using (FtpWebResponse resp = (FtpWebResponse)req.GetResponse())
                using (Stream src = resp.GetResponseStream())
                using (FileStream dst = new FileStream(part, FileMode.Append, FileAccess.Write, FileShare.Read))
                {
                    byte[] buf = new byte[65536];
                    int read;
                    while ((read = src.Read(buf, 0, buf.Length)) > 0)
                    {
                        if (it.PauseRequested || it.CancelRequested) { dst.Flush(); it.Status = it.CancelRequested ? "Cancelled" : "Paused"; return; }
                        dst.Write(buf, 0, read);
                        Interlocked.Add(ref it.Downloaded, read);
                    }
                    dst.Flush();
                }
            }
            catch (WebException)
            {
                if (have <= 0) throw;
                // server may not support resume: restart from scratch once
                File.Delete(part);
                it.Downloaded = 0;
                RunFtp(it);
                return;
            }
            long sum = File.Exists(part) ? new FileInfo(part).Length : 0;
            it.Downloaded = sum;
            if (it.Total <= 0) it.Total = sum;
            Merge(it);
            FinishItem(it);
        }
        catch (Exception ex)
        {
            if (it.PauseRequested) it.Status = "Paused";
            else if (it.CancelRequested) it.Status = "Cancelled";
            else { it.Status = "Error"; it.Error = ex.Message; if (OnError != null) OnError(it); }
        }
    }

    void SetFtpCred(FtpWebRequest req, string url)
    {
        try
        {
            Uri uri = new Uri(url);
            if (!string.IsNullOrEmpty(uri.UserInfo))
            {
                string ui = Uri.UnescapeDataString(uri.UserInfo);
                int c = ui.IndexOf(':');
                req.Credentials = c >= 0
                    ? new NetworkCredential(ui.Substring(0, c), ui.Substring(c + 1))
                    : new NetworkCredential(ui, "");
            }
            else req.Credentials = new NetworkCredential("anonymous", "geodownload@example.com");
        }
        catch { }
    }

    void Run(DownloadItem it)
    {
        try
        {
            Directory.CreateDirectory(it.SaveFolder);
            it.Segs.Clear();
            if (!LoadState(it)) Probe(it);
            if (it.Total <= 0) it.AcceptRanges = false;
            if (!it.AcceptRanges || it.Total <= 0 || it.Total < 1024 * 1024)
            {
                if (it.Segs.Count == 0)
                    it.Segs.Add(new Seg(0, 0, it.Total > 0 ? it.Total - 1 : -1));
                it.SegmentCount = 1;
            }
            else if (it.Segs.Count == 0)
            {
                it.SegmentCount = Cfg.Segments;
                long segSize = (long)Math.Ceiling((double)it.Total / it.SegmentCount);
                for (int i = 0; i < it.SegmentCount; i++)
                {
                    long st = segSize * i;
                    if (st >= it.Total) break;
                    it.Segs.Add(new Seg(i, st, Math.Min(it.Total - 1, st + segSize - 1)));
                }
            }
            SaveState(it);
            it.Downloaded = 0;
            foreach (Seg sg in it.Segs)
            {
                sg.DownloadedBytes = File.Exists(it.PartPath(sg.Idx))
                    ? new FileInfo(it.PartPath(sg.Idx)).Length : 0;
                if (sg.Length > 0 && sg.DownloadedBytes > sg.Length)
                    sg.DownloadedBytes = sg.Length;
                sg.Done = sg.Length > 0 && sg.DownloadedBytes >= sg.Length;
                sg.Active = false;
                it.Downloaded += sg.DownloadedBytes;
            }
            int workers = it.AcceptRanges ? Math.Max(1, Cfg.Segments) : 1;
            it.ActiveThreads = workers;
            ManualResetEvent done = new ManualResetEvent(false);
            int remainingWorkers = workers;
            string firstError = null;
            for (int w = 0; w < workers; w++)
            {
                Thread th = new Thread(delegate()
                {
                    try { SegmentWorker(it); }
                    catch (Exception ex)
                    {
                        if (!it.PauseRequested && !it.CancelRequested && firstError == null)
                            firstError = ex.Message;
                    }
                    finally
                    {
                        if (Interlocked.Decrement(ref remainingWorkers) == 0) done.Set();
                    }
                });
                th.IsBackground = true;
                th.Start();
            }
            done.WaitOne();
            it.ActiveThreads = 0;
            SaveState(it);
            if (it.CancelRequested) { it.Status = "Cancelled"; return; }
            if (it.PauseRequested) { it.Status = "Paused"; return; }
            if (firstError != null) throw new Exception(firstError);
            long sum = 0;
            foreach (Seg sg in it.Segs)
                if (File.Exists(it.PartPath(sg.Idx))) sum += new FileInfo(it.PartPath(sg.Idx)).Length;
            if (it.Total > 0 && sum < it.Total) throw new Exception("Incomplete: " + sum + " / " + it.Total);
            it.Downloaded = sum;
            if (it.Total <= 0) it.Total = sum;
            Merge(it);
            FinishItem(it);
        }
        catch (Exception ex)
        {
            it.ActiveThreads = 0;
            if (it.PauseRequested) it.Status = "Paused";
            else if (it.CancelRequested) it.Status = "Cancelled";
            else
            {
                it.Status = "Error";
                it.Error = ex.Message;
                if (OnError != null) OnError(it);
            }
        }
    }

    // Work-stealing: an idle worker splits the largest remaining active segment.
    void SegmentWorker(DownloadItem it)
    {
        while (!it.PauseRequested && !it.CancelRequested)
        {
            Seg next = null;
            lock (it.SegLock)
            {
                foreach (Seg sg in it.Segs)
                    if (!sg.Done && !sg.Active && sg.Remaining > 0) { next = sg; break; }
                if (next == null && it.AcceptRanges)
                {
                    Seg victim = null;
                    foreach (Seg sg in it.Segs)
                        if (sg.Active && !sg.Done && sg.Remaining > 1024 * 1024
                            && (victim == null || sg.Remaining > victim.Remaining))
                            victim = sg;
                    if (victim != null)
                    {
                        long splitAt = victim.Start + victim.DownloadedBytes + victim.Remaining / 2;
                        if (splitAt > victim.Start + victim.DownloadedBytes && splitAt <= victim.End)
                        {
                            int newIdx = 0;
                            foreach (Seg sg in it.Segs) if (sg.Idx >= newIdx) newIdx = sg.Idx + 1;
                            next = new Seg(newIdx, splitAt, victim.End);
                            victim.End = splitAt - 1;
                            it.Segs.Add(next);
                            SaveState(it);
                        }
                    }
                }
                if (next != null) next.Active = true;
            }
            if (next == null)
            {
                bool anyActive = false;
                lock (it.SegLock)
                    foreach (Seg sg in it.Segs) if (sg.Active && !sg.Done) anyActive = true;
                if (!anyActive) return;
                Thread.Sleep(200);
                continue;
            }
            try { DownloadSegment(it, next); }
            finally
            {
                lock (it.SegLock)
                {
                    next.Active = false;
                    if (next.Length > 0 && next.DownloadedBytes >= next.Length) next.Done = true;
                }
                SaveState(it);
            }
        }
    }

    void DownloadSegment(DownloadItem it, Seg seg)
    {
        string part = it.PartPath(seg.Idx);
        long have = File.Exists(part) ? new FileInfo(part).Length : 0;
        if (seg.Length > 0 && have > seg.Length)
        {
            using (FileStream fs = new FileStream(part, FileMode.Open, FileAccess.Write))
                fs.SetLength(seg.Length);
            have = seg.Length;
        }
        seg.DownloadedBytes = have;
        if (seg.Length > 0 && have >= seg.Length) { seg.Done = true; return; }
        HttpWebRequest req = CreateHttp(it.Url);
        if (it.AcceptRanges && seg.End >= 0)
            req.AddRange(seg.Start + have, seg.End);
        else if (have > 0 && it.AcceptRanges)
            req.AddRange(have);
        using (HttpWebResponse resp = (HttpWebResponse)req.GetResponse())
        {
            if (have > 0 && resp.StatusCode != HttpStatusCode.PartialContent)
            {
                Interlocked.Add(ref it.Downloaded, -have);
                have = 0;
                seg.DownloadedBytes = 0;
                File.Delete(part);
            }
            using (Stream src = resp.GetResponseStream())
            using (FileStream dst = new FileStream(part, FileMode.Append, FileAccess.Write, FileShare.Read))
            {
                byte[] buf = new byte[65536];
                int read;
                DateTime windowStart = DateTime.Now;
                long windowBytes = 0;
                while ((read = src.Read(buf, 0, buf.Length)) > 0)
                {
                    if (it.PauseRequested || it.CancelRequested) { dst.Flush(); return; }
                    long allowed = seg.Length > 0 ? seg.Length - seg.DownloadedBytes : read;
                    if (allowed <= 0) { dst.Flush(); return; }
                    int write = (int)Math.Min(read, allowed);
                    dst.Write(buf, 0, write);
                    seg.DownloadedBytes += write;
                    Interlocked.Add(ref it.Downloaded, write);
                    windowBytes += write;
                    if (write < read) { dst.Flush(); return; }
                    if (Cfg.SpeedLimitKB > 0)
                    {
                        double limitPerThread = Cfg.SpeedLimitKB * 1024.0 / Math.Max(1, Cfg.Segments);
                        double elapsed = (DateTime.Now - windowStart).TotalSeconds;
                        double expected = windowBytes / limitPerThread;
                        if (expected > elapsed)
                            Thread.Sleep((int)Math.Min(1000, (expected - elapsed) * 1000));
                        if (elapsed > 2) { windowStart = DateTime.Now; windowBytes = 0; }
                    }
                }
                dst.Flush();
            }
        }
        if (seg.Length > 0 && seg.DownloadedBytes >= seg.Length) seg.Done = true;
    }

    void Merge(DownloadItem it)
    {
        List<Seg> ordered = new List<Seg>(it.Segs);
        if (ordered.Count == 0)
            for (int i = 0; i < it.SegmentCount; i++) ordered.Add(new Seg(i, i, i));
        ordered.Sort(delegate(Seg a, Seg b) { return a.Start.CompareTo(b.Start); });
        string tmp = it.FinalPath + ".merging";
        using (FileStream outFs = new FileStream(tmp, FileMode.Create, FileAccess.Write))
        {
            foreach (Seg sg in ordered)
            {
                string part = it.PartPath(sg.Idx);
                if (!File.Exists(part)) continue;
                using (FileStream inFs = new FileStream(part, FileMode.Open, FileAccess.Read))
                {
                    if (sg.Length > 0 && inFs.Length > sg.Length)
                    {
                        byte[] buf = new byte[65536];
                        long left = sg.Length;
                        int read;
                        while (left > 0 && (read = inFs.Read(buf, 0, (int)Math.Min(buf.Length, left))) > 0)
                        { outFs.Write(buf, 0, read); left -= read; }
                    }
                    else inFs.CopyTo(outFs);
                }
            }
        }
        if (File.Exists(it.FinalPath)) File.Delete(it.FinalPath);
        File.Move(tmp, it.FinalPath);
        foreach (Seg sg in ordered)
            try { File.Delete(it.PartPath(sg.Idx)); } catch { }
        try { File.Delete(it.StatePath); } catch { }
    }

    public void DeleteParts(DownloadItem it)
    {
        for (int i = 0; i < 256; i++)
            try { File.Delete(it.PartPath(i)); } catch { }
        try { File.Delete(it.StatePath); } catch { }
    }
}

class AddUrlDialog : Form
{
    public TextBox UrlBox, FolderBox, NameBox;
    public CheckBox StartNowBox;
    public ComboBox QueueBox;
    public TextBox ChecksumBox;
    public AddUrlDialog(string url, string folder)
    {
        Text = "Add Download - GeoDownload";
        Width = 560; Height = 340;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false; MinimizeBox = false;
        StartPosition = FormStartPosition.CenterParent;

        Label l1 = new Label(); l1.Text = "URL:"; l1.Left = 12; l1.Top = 14; l1.Width = 80;
        UrlBox = new TextBox(); UrlBox.Left = 100; UrlBox.Top = 12; UrlBox.Width = 430; UrlBox.Text = url;
        Label l2 = new Label(); l2.Text = "File name:"; l2.Left = 12; l2.Top = 50; l2.Width = 80;
        NameBox = new TextBox(); NameBox.Left = 100; NameBox.Top = 48; NameBox.Width = 430;
        NameBox.Text = Util.IsUrl(url) ? Util.FileNameFromUrl(url) : "";
        UrlBox.TextChanged += delegate { NameBox.Text = Util.FileNameFromUrl(UrlBox.Text.Trim()); };
        Label l3 = new Label(); l3.Text = "Save to:"; l3.Left = 12; l3.Top = 86; l3.Width = 80;
        FolderBox = new TextBox(); FolderBox.Left = 100; FolderBox.Top = 84; FolderBox.Width = 340; FolderBox.Text = folder;
        Button browse = new Button(); browse.Text = "Browse"; browse.Left = 448; browse.Top = 82; browse.Width = 82;
        browse.Click += delegate
        {
            using (FolderBrowserDialog d = new FolderBrowserDialog())
            {
                d.SelectedPath = FolderBox.Text;
                if (d.ShowDialog() == DialogResult.OK) FolderBox.Text = d.SelectedPath;
            }
        };
        StartNowBox = new CheckBox(); StartNowBox.Text = "Start download now";
        StartNowBox.Left = 100; StartNowBox.Top = 122; StartNowBox.Width = 220; StartNowBox.Checked = true;

        Label l4 = new Label(); l4.Text = "Queue:"; l4.Left = 12; l4.Top = 156; l4.Width = 80;
        QueueBox = new ComboBox(); QueueBox.Left = 100; QueueBox.Top = 152; QueueBox.Width = 160;
        QueueBox.DropDownStyle = ComboBoxStyle.DropDownList;
        QueueBox.Items.AddRange(new object[] { "Queue 1", "Queue 2" });
        QueueBox.SelectedIndex = 0;
        Controls.AddRange(new Control[] { l4, QueueBox });
        Label l5 = new Label(); l5.Text = "Checksum:"; l5.Left = 12; l5.Top = 190; l5.Width = 80;
        ChecksumBox = new TextBox(); ChecksumBox.Left = 100; ChecksumBox.Top = 186; ChecksumBox.Width = 430;
        Label l6 = new Label(); l6.Text = "Optional SHA256/MD5 - seshe miliye dekhbe";
        l6.Left = 100; l6.Top = 212; l6.Width = 400;
        Controls.AddRange(new Control[] { l5, ChecksumBox, l6 });
        Button ok = new Button(); ok.Text = "Download"; ok.Left = 350; ok.Top = 245; ok.Width = 90;
        ok.DialogResult = DialogResult.OK;
        Button cancel = new Button(); cancel.Text = "Cancel"; cancel.Left = 448; cancel.Top = 245; cancel.Width = 82;
        cancel.DialogResult = DialogResult.Cancel;
        AcceptButton = ok; CancelButton = cancel;
        Controls.AddRange(new Control[] { l1, UrlBox, l2, NameBox, l3, FolderBox, browse, StartNowBox, ok, cancel });
    }
}

class SettingsDialog : Form
{
    public TextBox FolderBox;
    public NumericUpDown SpeedBox, ConcurrentBox, SegmentsBox;
    public CheckBox CategoriesBox, SchedulerBox, StartWindowsBox;
    public DateTimePicker TimePicker;
    public TextBox ProxyHostBox, ProxyUserBox, ProxyPassBox, FinishFileBox;
    public NumericUpDown ProxyPortBox;
    public CheckBox DarkBox, AntivirusBox, ClipboardBox;
    public ComboBox FinishActionBox;
    public TextBox AutoCatchBox, ExceptionsBox, UpdateUrlBox;
    public CheckBox ShowGrabberBox, ShowBatchBox, ShowSettingsBox;
    public ComboBox LanguageBox;

    public SettingsDialog(Settings cfg)
    {
        Text = "Settings - GeoDownload";
        Width = 560; Height = 820;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false; MinimizeBox = false;
        StartPosition = FormStartPosition.CenterParent;

        int y = 14;
        Label l = new Label(); l.Text = "Save folder:"; l.Left = 12; l.Top = y; l.Width = 130;
        FolderBox = new TextBox(); FolderBox.Left = 150; FolderBox.Top = y - 2; FolderBox.Width = 260; FolderBox.Text = cfg.SaveFolder;
        Button browse = new Button(); browse.Text = "Browse"; browse.Left = 418; browse.Top = y - 4; browse.Width = 78;
        browse.Click += delegate
        {
            using (FolderBrowserDialog d = new FolderBrowserDialog())
            {
                d.SelectedPath = FolderBox.Text;
                if (d.ShowDialog() == DialogResult.OK) FolderBox.Text = d.SelectedPath;
            }
        };
        Controls.AddRange(new Control[] { l, FolderBox, browse });

        y += 38;
        l = new Label(); l.Text = "Speed limit KB/s (0=off):"; l.Left = 12; l.Top = y; l.Width = 170;
        SpeedBox = new NumericUpDown(); SpeedBox.Left = 200; SpeedBox.Top = y - 2; SpeedBox.Width = 100;
        SpeedBox.Minimum = 0; SpeedBox.Maximum = 102400; SpeedBox.Value = cfg.SpeedLimitKB;
        Controls.AddRange(new Control[] { l, SpeedBox });

        y += 36;
        l = new Label(); l.Text = "Max concurrent:"; l.Left = 12; l.Top = y; l.Width = 170;
        ConcurrentBox = new NumericUpDown(); ConcurrentBox.Left = 200; ConcurrentBox.Top = y - 2; ConcurrentBox.Width = 100;
        ConcurrentBox.Minimum = 1; ConcurrentBox.Maximum = 5; ConcurrentBox.Value = cfg.MaxConcurrent;
        Controls.AddRange(new Control[] { l, ConcurrentBox });

        y += 36;
        l = new Label(); l.Text = "Segments per file:"; l.Left = 12; l.Top = y; l.Width = 170;
        SegmentsBox = new NumericUpDown(); SegmentsBox.Left = 200; SegmentsBox.Top = y - 2; SegmentsBox.Width = 100;
        SegmentsBox.Minimum = 1; SegmentsBox.Maximum = 16; SegmentsBox.Value = cfg.Segments;
        Controls.AddRange(new Control[] { l, SegmentsBox });

        y += 40;
        CategoriesBox = new CheckBox(); CategoriesBox.Text = "Save into category folders (Video/Music/...)";
        CategoriesBox.Left = 12; CategoriesBox.Top = y; CategoriesBox.Width = 420; CategoriesBox.Checked = cfg.UseCategories;
        Controls.Add(CategoriesBox);

        y += 30;
        SchedulerBox = new CheckBox(); SchedulerBox.Text = "Scheduler: start queue at";
        SchedulerBox.Left = 12; SchedulerBox.Top = y; SchedulerBox.Width = 200; SchedulerBox.Checked = cfg.SchedulerEnabled;
        TimePicker = new DateTimePicker(); TimePicker.Left = 220; TimePicker.Top = y - 2; TimePicker.Width = 110;
        TimePicker.Format = DateTimePickerFormat.Time; TimePicker.ShowUpDown = true;
        DateTime t;
        if (DateTime.TryParse(cfg.SchedulerTime, out t)) TimePicker.Value = t;
        Controls.AddRange(new Control[] { SchedulerBox, TimePicker });

        y += 32;
        StartWindowsBox = new CheckBox(); StartWindowsBox.Text = "Start with Windows";
        StartWindowsBox.Left = 12; StartWindowsBox.Top = y; StartWindowsBox.Width = 300;
        using (RegistryKey key = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Run"))
            StartWindowsBox.Checked = key != null && key.GetValue("GeoDownload") != null;
        Controls.Add(StartWindowsBox);
        ClipboardBox = new CheckBox(); ClipboardBox.Text = "Watch clipboard for download links";
        ClipboardBox.Left = 310; ClipboardBox.Top = y; ClipboardBox.Width = 220; ClipboardBox.Checked = cfg.ClipboardMonitor;
        Controls.Add(ClipboardBox);

        y += 36;
        l = new Label(); l.Text = "Proxy host (blank=off):"; l.Left = 12; l.Top = y; l.Width = 170;
        ProxyHostBox = new TextBox(); ProxyHostBox.Left = 200; ProxyHostBox.Top = y - 2; ProxyHostBox.Width = 180; ProxyHostBox.Text = cfg.ProxyHost;
        ProxyPortBox = new NumericUpDown(); ProxyPortBox.Left = 390; ProxyPortBox.Top = y - 2; ProxyPortBox.Width = 90;
        ProxyPortBox.Minimum = 1; ProxyPortBox.Maximum = 65535; ProxyPortBox.Value = Math.Max(1, Math.Min(65535, cfg.ProxyPort));
        Controls.AddRange(new Control[] { l, ProxyHostBox, ProxyPortBox });
        y += 34;
        l = new Label(); l.Text = "Proxy user / pass:"; l.Left = 12; l.Top = y; l.Width = 170;
        ProxyUserBox = new TextBox(); ProxyUserBox.Left = 200; ProxyUserBox.Top = y - 2; ProxyUserBox.Width = 130; ProxyUserBox.Text = cfg.ProxyUser;
        ProxyPassBox = new TextBox(); ProxyPassBox.Left = 340; ProxyPassBox.Top = y - 2; ProxyPassBox.Width = 130; ProxyPassBox.Text = cfg.ProxyPass;
        ProxyPassBox.UseSystemPasswordChar = true;
        Controls.AddRange(new Control[] { l, ProxyUserBox, ProxyPassBox });
        y += 34;
        DarkBox = new CheckBox(); DarkBox.Text = "Dark theme"; DarkBox.Left = 12; DarkBox.Top = y; DarkBox.Width = 200; DarkBox.Checked = cfg.DarkTheme;
        AntivirusBox = new CheckBox(); AntivirusBox.Text = "Antivirus scan after download (Defender)";
        AntivirusBox.Left = 220; AntivirusBox.Top = y; AntivirusBox.Width = 320; AntivirusBox.Checked = cfg.AntivirusScan;
        Controls.AddRange(new Control[] { DarkBox, AntivirusBox });
        y += 34;
        l = new Label(); l.Text = "When queue finishes:"; l.Left = 12; l.Top = y; l.Width = 170;
        FinishActionBox = new ComboBox(); FinishActionBox.Left = 200; FinishActionBox.Top = y - 2; FinishActionBox.Width = 180;
        FinishActionBox.DropDownStyle = ComboBoxStyle.DropDownList;
        FinishActionBox.Items.AddRange(new object[] { "None", "Shutdown", "Logoff", "OpenFile" });
        FinishActionBox.SelectedItem = cfg.FinishAction;
        if (FinishActionBox.SelectedIndex < 0) FinishActionBox.SelectedIndex = 0;
        Controls.AddRange(new Control[] { l, FinishActionBox });
        y += 34;
        l = new Label(); l.Text = "File to open:"; l.Left = 12; l.Top = y; l.Width = 170;
        FinishFileBox = new TextBox(); FinishFileBox.Left = 200; FinishFileBox.Top = y - 2; FinishFileBox.Width = 280; FinishFileBox.Text = cfg.FinishFile;
        Controls.AddRange(new Control[] { l, FinishFileBox });

        y += 38;
        l = new Label(); l.Text = "Auto-catch types:"; l.Left = 12; l.Top = y; l.Width = 170;
        AutoCatchBox = new TextBox(); AutoCatchBox.Left = 200; AutoCatchBox.Top = y - 2; AutoCatchBox.Width = 300;
        AutoCatchBox.Text = cfg.AutoCatchExtensions;
        Controls.AddRange(new Control[] { l, AutoCatchBox });
        y += 34;
        l = new Label(); l.Text = "Site exceptions:"; l.Left = 12; l.Top = y; l.Width = 170;
        ExceptionsBox = new TextBox(); ExceptionsBox.Left = 200; ExceptionsBox.Top = y - 2; ExceptionsBox.Width = 300;
        ExceptionsBox.Text = cfg.SiteExceptions;
        Controls.AddRange(new Control[] { l, ExceptionsBox });
        y += 34;
        ShowGrabberBox = new CheckBox(); ShowGrabberBox.Text = "Show Site Grabber";
        ShowGrabberBox.Left = 12; ShowGrabberBox.Top = y; ShowGrabberBox.Width = 170; ShowGrabberBox.Checked = cfg.ShowSiteGrabber;
        ShowBatchBox = new CheckBox(); ShowBatchBox.Text = "Show Batch";
        ShowBatchBox.Left = 190; ShowBatchBox.Top = y; ShowBatchBox.Width = 130; ShowBatchBox.Checked = cfg.ShowBatch;
        ShowSettingsBox = new CheckBox(); ShowSettingsBox.Text = "Show Settings";
        ShowSettingsBox.Left = 330; ShowSettingsBox.Top = y; ShowSettingsBox.Width = 170; ShowSettingsBox.Checked = cfg.ShowSettings;
        Controls.AddRange(new Control[] { ShowGrabberBox, ShowBatchBox, ShowSettingsBox });
        y += 34;
        l = new Label(); l.Text = "Language:"; l.Left = 12; l.Top = y; l.Width = 170;
        LanguageBox = new ComboBox(); LanguageBox.Left = 200; LanguageBox.Top = y - 2; LanguageBox.Width = 160;
        LanguageBox.DropDownStyle = ComboBoxStyle.DropDownList;
        LanguageBox.Items.AddRange(new object[] { "English", "Bangla" });
        LanguageBox.SelectedItem = cfg.Language;
        if (LanguageBox.SelectedIndex < 0) LanguageBox.SelectedIndex = 0;
        Controls.AddRange(new Control[] { l, LanguageBox });
        y += 34;
        l = new Label(); l.Text = "Update check URL:"; l.Left = 12; l.Top = y; l.Width = 170;
        UpdateUrlBox = new TextBox(); UpdateUrlBox.Left = 200; UpdateUrlBox.Top = y - 2; UpdateUrlBox.Width = 300;
        UpdateUrlBox.Text = cfg.UpdateUrl;
        Controls.AddRange(new Control[] { l, UpdateUrlBox });
        y += 36;
        Button upd = new Button(); upd.Text = "Check for updates"; upd.Left = 200; upd.Top = y; upd.Width = 160;
        upd.Click += delegate { MainForm.CheckForUpdates(UpdateUrlBox.Text.Trim(), true); };
        Label ver = new Label(); ver.Text = "Version " + Util.Version; ver.Left = 370; ver.Top = y + 4; ver.Width = 120;
        Controls.AddRange(new Control[] { upd, ver });
        Button ok = new Button(); ok.Text = "Save"; ok.Left = 356; ok.Top = 740; ok.Width = 85;
        ok.DialogResult = DialogResult.OK;
        Button cancel = new Button(); cancel.Text = "Cancel"; cancel.Left = 451; cancel.Top = 740; cancel.Width = 85;
        cancel.DialogResult = DialogResult.Cancel;
        AcceptButton = ok; CancelButton = cancel;
        Controls.AddRange(new Control[] { ok, cancel });
    }
}

class YtFormatDialog : Form
{
    public string SelectedFormat = "Best MP4";
    public YtFormatDialog()
    {
        Text = "Video Quality - GeoDownload";
        Width = 360; Height = 314;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false; MinimizeBox = false;
        StartPosition = FormStartPosition.CenterParent;
        Label l = new Label();
        l.Text = "YouTube/Facebook video - quality beche nao:";
        l.Left = 16; l.Top = 14; l.Width = 320;
        Controls.Add(l);
        string[] opts = new string[] { "Best MP4", "1080p", "720p", "480p", "Audio MP3" };
        RadioButton first = null;
        for (int i = 0; i < opts.Length; i++)
        {
            RadioButton rb = new RadioButton();
            rb.Text = opts[i]; rb.Left = 28; rb.Top = 48 + i * 34; rb.Width = 200;
            rb.Tag = opts[i];
            if (i == 0) { rb.Checked = true; first = rb; }
            rb.CheckedChanged += delegate(object s, EventArgs e)
            {
                RadioButton r = (RadioButton)s;
                if (r.Checked) SelectedFormat = (string)r.Tag;
            };
            Controls.Add(rb);
        }
        Label note = new Label();
        note.Text = "Shudhu nijer ba permission ache emon video download koro.";
        note.Left = 16; note.Top = 224; note.Width = 320;
        Controls.Add(note);
        Button ok = new Button(); ok.Text = "Download"; ok.Left = 150; ok.Top = 250; ok.Width = 90;
        ok.DialogResult = DialogResult.OK;
        Button cancel = new Button(); cancel.Text = "Cancel"; cancel.Left = 248; cancel.Top = 250; cancel.Width = 82;
        cancel.DialogResult = DialogResult.Cancel;
        AcceptButton = ok; CancelButton = cancel;
        Controls.AddRange(new Control[] { ok, cancel });
    }
}

class PromptDialog : Form
{
    public TextBox InputBox;
    public PromptDialog(string title, string label, string value)
    {
        Text = title; Width = 560; Height = 180;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false; MinimizeBox = false;
        StartPosition = FormStartPosition.CenterParent;
        Label l = new Label(); l.Text = label; l.Left = 12; l.Top = 12; l.Width = 520;
        InputBox = new TextBox(); InputBox.Left = 12; InputBox.Top = 38; InputBox.Width = 520; InputBox.Text = value;
        Button ok = new Button(); ok.Text = "OK"; ok.Left = 356; ok.Top = 90; ok.Width = 85; ok.DialogResult = DialogResult.OK;
        Button cancel = new Button(); cancel.Text = "Cancel"; cancel.Left = 451; cancel.Top = 90; cancel.Width = 85; cancel.DialogResult = DialogResult.Cancel;
        AcceptButton = ok; CancelButton = cancel;
        Controls.AddRange(new Control[] { l, InputBox, ok, cancel });
    }
}

class SiteGrabberDialog : Form
{
    public TextBox UrlBox;
    public NumericUpDown DepthBox;
    public ComboBox FilterBox, QueueBox;
    public SiteGrabberDialog()
    {
        Text = "Site Grabber - GeoDownload"; Width = 560; Height = 300;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false; MinimizeBox = false;
        StartPosition = FormStartPosition.CenterParent;
        Label l = new Label(); l.Text = "Site/page URL:"; l.Left = 12; l.Top = 14; l.Width = 120;
        UrlBox = new TextBox(); UrlBox.Left = 140; UrlBox.Top = 12; UrlBox.Width = 392;
        Label l2 = new Label(); l2.Text = "Depth (1-2):"; l2.Left = 12; l2.Top = 52; l2.Width = 120;
        DepthBox = new NumericUpDown(); DepthBox.Left = 140; DepthBox.Top = 50; DepthBox.Width = 70;
        DepthBox.Minimum = 1; DepthBox.Maximum = 2; DepthBox.Value = 1;
        Label l3 = new Label(); l3.Text = "File type:"; l3.Left = 12; l3.Top = 90; l3.Width = 120;
        FilterBox = new ComboBox(); FilterBox.Left = 140; FilterBox.Top = 88; FilterBox.Width = 200;
        FilterBox.DropDownStyle = ComboBoxStyle.DropDownList;
        FilterBox.Items.AddRange(new object[] { "All files", "Images", "Video", "Audio", "Documents", "Archives" });
        FilterBox.SelectedIndex = 0;
        Label l4 = new Label(); l4.Text = "Queue:"; l4.Left = 12; l4.Top = 128; l4.Width = 120;
        QueueBox = new ComboBox(); QueueBox.Left = 140; QueueBox.Top = 126; QueueBox.Width = 200;
        QueueBox.DropDownStyle = ComboBoxStyle.DropDownList;
        QueueBox.Items.AddRange(new object[] { "Queue 1", "Queue 2" });
        QueueBox.SelectedIndex = 0;
        Label note = new Label();
        note.Text = "Same site-er link khuje matching file download queue-te add korbe (max 200).";
        note.Left = 12; note.Top = 166; note.Width = 520;
        Button ok = new Button(); ok.Text = "Grab"; ok.Left = 356; ok.Top = 210; ok.Width = 85; ok.DialogResult = DialogResult.OK;
        Button cancel = new Button(); cancel.Text = "Cancel"; cancel.Left = 451; cancel.Top = 210; cancel.Width = 85; cancel.DialogResult = DialogResult.Cancel;
        AcceptButton = ok; CancelButton = cancel;
        Controls.AddRange(new Control[] { l, UrlBox, l2, DepthBox, l3, FilterBox, l4, QueueBox, note, ok, cancel });
    }
}

class BatchDialog : Form
{
    public TextBox PatternBox;
    public NumericUpDown FromBox, ToBox;
    public ComboBox QueueBox;
    public BatchDialog()
    {
        Text = "Batch Download - GeoDownload"; Width = 560; Height = 300;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false; MinimizeBox = false;
        StartPosition = FormStartPosition.CenterParent;
        Label l = new Label(); l.Text = "URL pattern [*]:"; l.Left = 12; l.Top = 14; l.Width = 120;
        PatternBox = new TextBox(); PatternBox.Left = 140; PatternBox.Top = 12; PatternBox.Width = 392;
        PatternBox.Text = "https://example.com/file[*].zip";
        Label l2 = new Label(); l2.Text = "Number from / to:"; l2.Left = 12; l2.Top = 52; l2.Width = 120;
        FromBox = new NumericUpDown(); FromBox.Left = 140; FromBox.Top = 50; FromBox.Width = 90;
        FromBox.Minimum = 0; FromBox.Maximum = 99999; FromBox.Value = 1;
        ToBox = new NumericUpDown(); ToBox.Left = 250; ToBox.Top = 50; ToBox.Width = 90;
        ToBox.Minimum = 0; ToBox.Maximum = 99999; ToBox.Value = 10;
        Label l4 = new Label(); l4.Text = "Queue:"; l4.Left = 12; l4.Top = 90; l4.Width = 120;
        QueueBox = new ComboBox(); QueueBox.Left = 140; QueueBox.Top = 88; QueueBox.Width = 200;
        QueueBox.DropDownStyle = ComboBoxStyle.DropDownList;
        QueueBox.Items.AddRange(new object[] { "Queue 1", "Queue 2" });
        QueueBox.SelectedIndex = 0;
        Label note = new Label();
        note.Text = "[*] jaygay number bosbe. 01, 02 style chaile pattern-e [**] dao.";
        note.Left = 12; note.Top = 128; note.Width = 520;
        Button ok = new Button(); ok.Text = "Add All"; ok.Left = 356; ok.Top = 210; ok.Width = 85; ok.DialogResult = DialogResult.OK;
        Button cancel = new Button(); cancel.Text = "Cancel"; cancel.Left = 451; cancel.Top = 210; cancel.Width = 85; cancel.DialogResult = DialogResult.Cancel;
        AcceptButton = ok; CancelButton = cancel;
        Controls.AddRange(new Control[] { l, PatternBox, l2, FromBox, ToBox, l4, QueueBox, note, ok, cancel });
    }
}

class FinishCountdownDialog : Form
{
    int secondsLeft = 30;
    Label msg;
    System.Windows.Forms.Timer countTimer;
    public FinishCountdownDialog(string action)
    {
        Text = "GeoDownload";
        Width = 420; Height = 170;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false; MinimizeBox = false;
        StartPosition = FormStartPosition.CenterParent;
        TopMost = true;
        msg = new Label();
        msg.Left = 16; msg.Top = 18; msg.Width = 380; msg.Height = 60;
        string what = action == "Shutdown" ? "PC shutdown" : "log off";
        msg.Text = "All downloads finished. " + what + " in " + secondsLeft + " seconds.";
        Controls.Add(msg);
        Button now = new Button(); now.Text = action == "Shutdown" ? "Shutdown now" : "Log off now";
        now.Left = 120; now.Top = 92; now.Width = 130; now.DialogResult = DialogResult.OK;
        Button cancel = new Button(); cancel.Text = "Cancel";
        cancel.Left = 262; cancel.Top = 92; cancel.Width = 110; cancel.DialogResult = DialogResult.Cancel;
        AcceptButton = cancel; CancelButton = cancel;
        Controls.AddRange(new Control[] { now, cancel });
        countTimer = new System.Windows.Forms.Timer();
        countTimer.Interval = 1000;
        countTimer.Tick += delegate
        {
            secondsLeft--;
            if (secondsLeft <= 0) { countTimer.Stop(); DialogResult = DialogResult.OK; Close(); return; }
            msg.Text = "All downloads finished. " + what + " in " + secondsLeft + " seconds.";
        };
        countTimer.Start();
        FormClosed += delegate { countTimer.Stop(); };
    }
}

class MainForm : Form
{
    Settings cfg = new Settings();
    DownloadEngine engine;
    List<DownloadItem> items = new List<DownloadItem>();
    ListView list;
    Panel segPanel; ListView segList;
    TreeView catTree;
    string selectedCategory = "All";
    MenuStrip mainMenu;
    ToolStripMenuItem mnuTasks, mnuDownloads, mnuView, mnuHelp, mnuDark, mnuBangla;
    ToolStripProgressBar bar;
    ToolStripStatusLabel statusLabel;
    NotifyIcon tray;
    System.Windows.Forms.Timer timer;
    string lastClipboard = "";
    TextBox searchBox;
    ComboBox queueFilter;
    bool finishActionDone = false;
    bool suppressDuplicateMsg = false;
    HttpListener listener;
    volatile bool listenerRunning = false;
    ToolStripButton btnAdd, btnPause, btnResume, btnCancel, btnDelete, btnOpenFile, btnOpenFolder,
        btnSettings, btnGrabber, btnBatch, btnRefresh, btnUpdates, btnStopAll, btnScheduler, btnTell;
    Label searchLabel, queueLabel;

    string HistoryPath { get { return Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "GeoDownload-history.txt"); } }

    [STAThread]
    static void Main(string[] args)
    {
        ServicePointManager.DefaultConnectionLimit = 64;
        try { ServicePointManager.SecurityProtocol = SecurityProtocolType.Tls12; } catch { }
        Application.EnableVisualStyles();
        Application.SetCompatibleTextRenderingDefault(false);
        try { RegistryKey k = Registry.CurrentUser.CreateSubKey("Software\\Classes\\geodownload"); k.SetValue("", "URL:GeoDownload"); k.SetValue("URL Protocol", ""); RegistryKey c = k.CreateSubKey("shell\\open\\command"); c.SetValue("", "\"" + Application.ExecutablePath + "\" \"%1\""); c.Close(); k.Close(); } catch { }
        MainForm f = new MainForm();
        if (args.Length > 0) {
            string a = args[0];
            if (a.StartsWith("geodownload://", StringComparison.OrdinalIgnoreCase)) {
                try { Uri u = new Uri(a); string q = u.Query.TrimStart('?'); foreach (string part in q.Split('&')) { string[] kv = part.Split(new char[]{'='},2); if (kv.Length==2 && kv[0]=="url") f.AddUrl(Uri.UnescapeDataString(kv[1]), true, false, "Queue 1", null); } } catch { }
            } else if (Util.IsUrl(a)) f.AddUrl(a, true, false);
        }
        Application.Run(f);
    }

    public MainForm()
    {
        cfg.Load();
        engine = new DownloadEngine(cfg);
        engine.OnComplete = delegate(DownloadItem it)
        {
            SafeUi(delegate
            {
                SaveHistory();
                try { if (cfg.FinishSound) System.Media.SystemSounds.Asterisk.Play(); } catch { }
                tray.ShowBalloonTip(3000, "GeoDownload", "Download complete: " + it.FileName, ToolTipIcon.Info);
                if (cfg.AntivirusScan) ScanWithDefender(it);
                try { if (it.FinalPath.ToLower().EndsWith(".zip") && File.Exists(it.FinalPath)) System.IO.Compression.ZipFile.ExtractToDirectory(it.FinalPath, Path.Combine(it.SaveFolder, Path.GetFileNameWithoutExtension(it.FileName))); } catch { }
                CheckQueueFinished();
            });
        };
        engine.OnError = delegate(DownloadItem it)
        {
            SafeUi(delegate
            {
                SaveHistory();
                tray.ShowBalloonTip(3000, "GeoDownload", "Error: " + it.FileName + " - " + it.Error, ToolTipIcon.Error);
            });
        };

        Text = "GeoDownload";
        Width = 1080; Height = 580;
        StartPosition = FormStartPosition.CenterScreen;
        Font = new Font("Tahoma", 8.25f);
        BackColor = Color.FromArgb(240, 240, 240); // classic light-gray Windows look

        // --- Menu bar (classic IDM-like) ---
        mainMenu = new MenuStrip();
        mainMenu.RenderMode = ToolStripRenderMode.System;
        mainMenu.BackColor = Color.FromArgb(240, 240, 240);
        mainMenu.Font = new Font("Tahoma", 8.25f);
        mnuTasks = new ToolStripMenuItem("Tasks");
        mnuTasks.DropDownItems.Add("Add URL", null, delegate { ShowAddDialog(""); });
        mnuTasks.DropDownItems.Add("Batch Download", null, delegate { ShowBatch(); });
        mnuTasks.DropDownItems.Add("Site Grabber", null, delegate { ShowSiteGrabber(); });
        mnuTasks.DropDownItems.Add(new ToolStripSeparator());
        mnuTasks.DropDownItems.Add("Stop All", null, delegate { StopAll(); });
        mnuTasks.DropDownItems.Add("Scheduler / Options", null, delegate { ShowSettings(); });
        mnuTasks.DropDownItems.Add(new ToolStripSeparator());
        mnuTasks.DropDownItems.Add("Exit", null, delegate { tray.Visible = false; StopListener(); Application.Exit(); });
        mnuDownloads = new ToolStripMenuItem("Downloads");
        mnuDownloads.DropDownItems.Add("Add URL", null, delegate { ShowAddDialog(""); });
        mnuDownloads.DropDownItems.Add("Resume", null, delegate { ResumeSelected(); });
        mnuDownloads.DropDownItems.Add("Stop", null, delegate { PauseSelected(); });
        mnuDownloads.DropDownItems.Add("Stop All", null, delegate { StopAll(); });
        mnuDownloads.DropDownItems.Add("Cancel", null, delegate { CancelSelected(); });
        mnuDownloads.DropDownItems.Add("Delete", null, delegate { DeleteSelected(); });
        mnuDownloads.DropDownItems.Add(new ToolStripSeparator());
        mnuDownloads.DropDownItems.Add("Open File", null, delegate { OpenSelected(false); });
        mnuDownloads.DropDownItems.Add("Open Folder", null, delegate { OpenSelected(true); });
        mnuDownloads.DropDownItems.Add("Refresh Link", null, delegate { RefreshLink(); });
        mnuDownloads.DropDownItems.Add("Site Grabber", null, delegate { ShowSiteGrabber(); });
        mnuDownloads.DropDownItems.Add("Batch Download", null, delegate { ShowBatch(); });
        mnuDownloads.DropDownItems.Add(new ToolStripSeparator());
        mnuDownloads.DropDownItems.Add("Exit", null, delegate { tray.Visible = false; StopListener(); Application.Exit(); });
        mnuView = new ToolStripMenuItem("View");
        mnuDark = new ToolStripMenuItem("Dark Theme");
        mnuDark.Checked = cfg.DarkTheme;
        mnuDark.Click += delegate
        {
            cfg.DarkTheme = !cfg.DarkTheme;
            mnuDark.Checked = cfg.DarkTheme;
            cfg.Save();
            ApplyTheme();
        };
        mnuBangla = new ToolStripMenuItem("Bangla Language");
        mnuBangla.Checked = cfg.Language == "Bangla";
        mnuBangla.Click += delegate
        {
            cfg.Language = cfg.Language == "Bangla" ? "English" : "Bangla";
            mnuBangla.Checked = cfg.Language == "Bangla";
            cfg.Save();
            ApplyLanguage();
        };
        mnuView.DropDownItems.Add(mnuDark);
        mnuView.DropDownItems.Add(mnuBangla);
        mnuDownloads.DropDownItems.Add("Convert to MP3/MP4 (ffmpeg)", null, delegate { ConvertSelected(); });
        mnuDownloads.DropDownItems.Add("Speed Limit 1 MB/s", null, delegate { cfg.SpeedLimitKB = 1024; cfg.Save(); MessageBox.Show("Speed limit 1 MB/s set.", "GeoDownload"); });
        mnuDownloads.DropDownItems.Add("Leave Bandwidth for Browser (limit 2 MB/s)", null, delegate { cfg.SpeedLimitKB = 2048; cfg.Save(); });
        mnuDownloads.DropDownItems.Add("Speed Limit Off", null, delegate { cfg.SpeedLimitKB = 0; cfg.Save(); });
        mnuDownloads.DropDownItems.Add("Add Date to Name", null, delegate { DownloadItem x=Selected(); if(x!=null) x.FileName=DateTime.Now.ToString("yyyy-MM-dd")+"-"+x.FileName; RefreshList(); });
        mnuDownloads.DropDownItems.Add("Move Up (Priority)", null, delegate { DownloadItem x=Selected(); if(x!=null){int i=items.IndexOf(x); if(i>0){items.RemoveAt(i); items.Insert(i-1,x);} RefreshList();} });
        mnuDownloads.DropDownItems.Add("Move Down", null, delegate { DownloadItem x=Selected(); if(x!=null){int i=items.IndexOf(x); if(i>=0 && i<items.Count-1){items.RemoveAt(i); items.Insert(i+1,x);} RefreshList();} });
        mnuDownloads.DropDownItems.Add("Download First", null, delegate { DownloadItem x=Selected(); if(x!=null){items.Remove(x); items.Insert(0,x); if(x.Status=="Paused")x.Status="Queued"; RefreshList();} });
        mnuDownloads.DropDownItems.Add("Export History", null, delegate { SaveFileDialog d=new SaveFileDialog(); d.Filter="CSV|*.csv"; if(d.ShowDialog()==DialogResult.OK){ System.Text.StringBuilder sb=new System.Text.StringBuilder(); sb.AppendLine("Name,URL,Status,Size"); foreach(DownloadItem x in items) sb.AppendLine("\""+x.FileName+"\",\""+x.Url+"\","+x.Status+","+x.Total); File.WriteAllText(d.FileName, sb.ToString()); } });
        mnuDownloads.DropDownItems.Add("Export Download List...", null, delegate { ExportDownloadList(); });
        mnuDownloads.DropDownItems.Add("Import Download List...", null, delegate { ImportDownloadList(); });
        ToolStripMenuItem mnuShutdown = new ToolStripMenuItem("Shutdown PC when all downloads finish");
        mnuShutdown.Checked = cfg.FinishAction == "Shutdown";
        mnuShutdown.Click += delegate { cfg.FinishAction = mnuShutdown.Checked ? "None" : "Shutdown"; mnuShutdown.Checked = cfg.FinishAction == "Shutdown"; finishActionDone = false; cfg.Save(); };
        mnuDownloads.DropDownItems.Add(mnuShutdown);
        mnuDownloads.DropDownItems.Add("Lock File (Read-only)", null, delegate { DownloadItem x=Selected(); if(x!=null && File.Exists(x.FinalPath)) File.SetAttributes(x.FinalPath, FileAttributes.ReadOnly); });
        mnuDownloads.DropDownItems.Add("Unlock File", null, delegate { DownloadItem x=Selected(); if(x!=null && File.Exists(x.FinalPath)) File.SetAttributes(x.FinalPath, FileAttributes.Normal); });
        mnuDownloads.DropDownItems.Add("Clear History", null, delegate { items.RemoveAll(delegate(DownloadItem x){return x.Status=="Completed"||x.Status=="Error"||x.Status=="Cancelled";}); SaveHistory(); RefreshList(); });
        mnuDownloads.DropDownItems.Add("Pause All", null, delegate { foreach(DownloadItem x in items) if(x.Status=="Downloading") x.PauseRequested=true; });
        mnuDownloads.DropDownItems.Add("Resume All", null, delegate { foreach(DownloadItem x in items) if(x.Status=="Paused"||x.Status=="Error"){x.PauseRequested=false;x.Status="Queued";} RefreshList(); });
        mnuDownloads.DropDownItems.Add("Hash Check (SHA256)", null, delegate { DownloadItem x=Selected(); if(x!=null && File.Exists(x.FinalPath)){ using(SHA256 h=SHA256.Create()) using(FileStream fs=File.OpenRead(x.FinalPath)){ byte[] b=h.ComputeHash(fs); MessageBox.Show(BitConverter.ToString(b).Replace("-","").ToLower(), "SHA256"); } } });
        mnuDownloads.DropDownItems.Add("Retry Failed", null, delegate { foreach(DownloadItem x in items) if(x.Status=="Error"){x.Status="Queued"; x.Error="";} RefreshList(); });
        mnuDownloads.DropDownItems.Add("Open Download Folder", null, delegate { try{Process.Start(cfg.SaveFolder);}catch{} });
        mnuDownloads.DropDownItems.Add("Data Usage", null, delegate { long tot=0; foreach(DownloadItem x in items) if(x.Status=="Completed") tot+=Math.Max(0,x.Total); MessageBox.Show("Total downloaded: " + Util.Human(tot), "GeoDownload"); });
        mnuView.DropDownItems.Add("Speed Graph", null, delegate { ShowSpeedGraph(); });
        mnuHelp = new ToolStripMenuItem("Help");
        mnuHelp.DropDownItems.Add("Tell a Friend", null, delegate { TellAFriend(); });
        mnuHelp.DropDownItems.Add("Check for Updates", null, delegate { CheckForUpdates(cfg.UpdateUrl, true); });
        mnuHelp.DropDownItems.Add("About GeoDownload", null, delegate
        {
            MessageBox.Show("GeoDownload " + Util.Version + "\nDownload manager - multi-connection, YouTube/Facebook, Site Grabber.",
                "About GeoDownload");
        });
        mainMenu.Items.AddRange(new ToolStripItem[] { mnuTasks, mnuDownloads, mnuView, mnuHelp });
        MainMenuStrip = mainMenu;

        // --- Toolbar ---
        ToolStrip tools = new ToolStrip();
        tools.RenderMode = ToolStripRenderMode.System; // classic button borders
        tools.GripStyle = ToolStripGripStyle.Hidden;
        tools.BackColor = Color.FromArgb(240, 240, 240);
        tools.Font = new Font("Tahoma", 8.25f);
        tools.Padding = new Padding(2, 2, 2, 2);
        btnAdd = MakeButton("Add URL", delegate { ShowAddDialog(""); });
        btnResume = MakeButton("Resume", delegate { ResumeSelected(); });
        btnPause = MakeButton("Stop", delegate { PauseSelected(); });
        btnStopAll = MakeButton("Stop All", delegate { StopAll(); });
        btnDelete = MakeButton("Delete", delegate { DeleteSelected(); });
        btnSettings = MakeButton("Options", delegate { ShowSettings(); });
        btnScheduler = MakeButton("Scheduler", delegate { ShowSettings(); });
        btnScheduler.ToolTipText = "Scheduler / Options (Settings-e scheduler time dao)";
        btnGrabber = MakeButton("Grabber", delegate { ShowSiteGrabber(); });
        btnGrabber.ToolTipText = "Site Grabber";
        btnTell = MakeButton("Tell a Friend", delegate { TellAFriend(); });
        btnBatch = MakeButton("Batch", delegate { ShowBatch(); });
        btnCancel = MakeButton("Cancel", delegate { CancelSelected(); });
        btnOpenFile = MakeButton("Open File", delegate { OpenSelected(false); });
        btnOpenFolder = MakeButton("Open Folder", delegate { OpenSelected(true); });
        btnRefresh = MakeButton("Refresh Link", delegate { RefreshLink(); });
        btnUpdates = MakeButton("Check Updates", delegate { CheckForUpdates(cfg.UpdateUrl, true); });
        tools.Items.AddRange(new ToolStripItem[] { btnAdd, btnResume, btnPause, btnStopAll, btnDelete,
            new ToolStripSeparator(), btnSettings, btnScheduler, btnGrabber, btnTell,
            new ToolStripSeparator(), btnBatch, btnCancel, btnOpenFile, btnOpenFolder, btnRefresh, btnUpdates });

        // --- Search / queue row ---
        Panel topPanel = new Panel();
        topPanel.Dock = DockStyle.Top;
        topPanel.Height = 30;
        topPanel.BackColor = Color.FromArgb(240, 240, 240);
        searchLabel = new Label(); Label sl = searchLabel; sl.Text = "Search:"; sl.Left = 8; sl.Top = 8; sl.Width = 55;
        searchBox = new TextBox(); searchBox.Left = 66; searchBox.Top = 5; searchBox.Width = 320;
        searchBox.TextChanged += delegate { RefreshList(); };
        queueLabel = new Label(); Label ql = queueLabel; ql.Text = "Queue:"; ql.Left = 400; ql.Top = 8; ql.Width = 50;
        queueFilter = new ComboBox(); queueFilter.Left = 454; queueFilter.Top = 5; queueFilter.Width = 140;
        queueFilter.DropDownStyle = ComboBoxStyle.DropDownList;
        queueFilter.Items.AddRange(new object[] { "All Queues", "Queue 1", "Queue 2" });
        queueFilter.SelectedIndex = 0;
        queueFilter.SelectedIndexChanged += delegate { RefreshList(); };
        topPanel.Controls.AddRange(new Control[] { sl, searchBox, ql, queueFilter });

        // --- Category tree (left) + download table (right) ---
        catTree = new TreeView();
        catTree.Dock = DockStyle.Fill;
        catTree.HideSelection = false;
        catTree.ShowLines = true;
        catTree.ShowPlusMinus = true;
        catTree.BorderStyle = BorderStyle.Fixed3D;
        catTree.Font = new Font("Tahoma", 8.25f);
        TreeNode root = new TreeNode("All Downloads");
        root.Tag = "All";
        string[] cats = new string[] { "Compressed", "Documents", "Music", "Programs", "Video", "Other" };
        foreach (string c in cats)
        {
            TreeNode n = new TreeNode(c);
            n.Tag = c;
            root.Nodes.Add(n);
        }
        catTree.Nodes.Add(root);
        root.Expand();
        catTree.SelectedNode = root;
        catTree.AfterSelect += delegate(object sender, TreeViewEventArgs e)
        {
            selectedCategory = e.Node.Tag != null ? e.Node.Tag.ToString() : "All";
            RefreshList();
        };

        list = new ListView();
        list.Dock = DockStyle.Fill;
        list.View = View.Details;
        list.FullRowSelect = true;
        list.GridLines = true;
        list.BorderStyle = BorderStyle.Fixed3D;
        list.Font = new Font("Tahoma", 8.25f);
        list.HeaderStyle = ColumnHeaderStyle.Clickable;
        list.Columns.Add("File Name", 260);
        list.Columns.Add("Size", 90);
        list.Columns.Add("Status", 130);
        list.Columns.Add("Time Left", 85);
        list.Columns.Add("Transfer Rate", 110);
        list.Columns.Add("Progress", 150);
        list.Columns.Add("Last Try Date", 120);
        list.Columns.Add("Checksum", 110);
        list.DoubleClick += delegate { OpenSelected(false); };

        SplitContainer split = new SplitContainer();
        split.Dock = DockStyle.Fill;
        split.FixedPanel = FixedPanel.Panel1;
        split.SplitterDistance = 180;
        split.Panel1.Controls.Add(catTree);
        segPanel = new Panel(); segPanel.Dock = DockStyle.Bottom; segPanel.Height = 120; segPanel.BackColor = Color.White; segPanel.BorderStyle = BorderStyle.FixedSingle;
        segPanel.Paint += delegate(object snd, PaintEventArgs e) {
            DownloadItem it = Selected();
            if (it == null) foreach (DownloadItem x in items) if (x.Status == "Downloading") { it = x; break; }
            e.Graphics.DrawString(it == null ? "Segments: download select koro" : "Segments (" + it.SegmentCount + " parts)  " + it.FileName + "  " + it.Percent + "%", Font, Brushes.Black, 8, 6);
            if (it == null) return;
            int n = Math.Max(1, it.SegmentCount); int w = Math.Max(20, (segPanel.Width - 16 - (n-1)*4) / n);
            for (int i=0;i<n;i++) {
                double frac = 0;
                lock (it.SegLock) { if (i < it.Segs.Count && it.Segs[i].Length>0) frac = (double)it.Segs[i].DownloadedBytes / it.Segs[i].Length; }
                if (it.IsYtDlp) frac = it.Percent/100.0;
                int x = 8 + i*(w+4);
                e.Graphics.FillRectangle(Brushes.LightGray, x, 30, w, 22);
                e.Graphics.FillRectangle(Brushes.MediumSeaGreen, x, 30, (int)(w*Math.Min(1,frac)), 22);
                e.Graphics.DrawRectangle(Pens.Gray, x, 30, w, 22);
                e.Graphics.DrawString((i+1).ToString(), Font, Brushes.Black, x+4, 33);
            }
        };
        segList = new ListView(); segList.Dock = DockStyle.Fill; segList.View = View.Details; segList.FullRowSelect = true; segList.GridLines = true; segList.Font = new Font("Tahoma", 8.25f);
        segList.Columns.Add("Part", 70); segList.Columns.Add("From", 130); segList.Columns.Add("To", 130); segList.Columns.Add("Downloaded", 130); segList.Columns.Add("Progress", 110); segList.Columns.Add("Status", 110);
        segPanel.Controls.Add(segList);
        split.Panel2.Controls.Add(list);
        split.Panel2.Controls.Add(segPanel);

        // --- Status bar ---
        StatusStrip statusStrip = new StatusStrip();
        statusStrip.RenderMode = ToolStripRenderMode.System;
        statusStrip.BackColor = Color.FromArgb(240, 240, 240);
        statusStrip.Font = new Font("Tahoma", 8.25f);
        statusStrip.SizingGrip = true;
        bar = new ToolStripProgressBar();
        bar.Width = 220;
        statusLabel = new ToolStripStatusLabel();
        statusLabel.Text = "Ready";
        statusLabel.Spring = true;
        statusLabel.TextAlign = ContentAlignment.MiddleLeft;
        statusStrip.Items.Add(bar);
        statusStrip.Items.Add(statusLabel);

        // Dock order: last added is docked first (outermost).
        Controls.Add(split);
        Controls.Add(topPanel);
        Controls.Add(tools);
        Controls.Add(mainMenu);
        Controls.Add(statusStrip);

        tray = new NotifyIcon();
        tray.Icon = SystemIcons.Application;
        tray.Text = "GeoDownload";
        tray.Visible = true;
        ContextMenuStrip menu = new ContextMenuStrip();
        menu.Items.Add("Open GeoDownload", null, delegate { Show(); WindowState = FormWindowState.Normal; Activate(); });
        menu.Items.Add("Add URL", null, delegate { Show(); ShowAddDialog(""); });
        menu.Items.Add("Exit", null, delegate { tray.Visible = false; StopListener(); Application.Exit(); });
        tray.ContextMenuStrip = menu;
        tray.DoubleClick += delegate { Show(); WindowState = FormWindowState.Normal; Activate(); };

        Resize += delegate { if (WindowState == FormWindowState.Minimized) Hide(); };
        FormClosing += delegate(object s, FormClosingEventArgs e)
        {
            SaveHistory();
            cfg.Save();
        };

        AllowDrop = true;
        DragEnter += OnDragEnter;
        DragDrop += OnDragDrop;
        list.AllowDrop = true;
        list.DragEnter += OnDragEnter;
        list.DragDrop += OnDragDrop;
        catTree.AllowDrop = true;
        catTree.DragEnter += OnDragEnter;
        catTree.DragDrop += OnDragDrop;
        list.ItemDrag += delegate(object snd, ItemDragEventArgs e)
        {
            DownloadItem it = Selected();
            if (it != null && File.Exists(it.FinalPath))
            {
                System.Collections.Specialized.StringCollection files = new System.Collections.Specialized.StringCollection();
                files.Add(it.FinalPath);
                DataObject data = new DataObject();
                data.SetFileDropList(files);
                list.DoDragDrop(data, DragDropEffects.Copy);
            }
        };
        LoadHistory();
        ApplyTheme();
        ApplyToolbar();
        ApplyLanguage();
        RefreshList();

        KeyPreview = true; KeyDown += delegate(object snd, KeyEventArgs e) { if (e.Control && e.Shift && e.KeyCode == Keys.D) { string u = Clipboard.ContainsText() ? Clipboard.GetText().Trim() : ""; if (Util.IsUrl(u)) AddUrl(u, true, false); } };
        try { System.Net.NetworkInformation.NetworkChange.NetworkAvailabilityChanged += delegate(object snd, System.Net.NetworkInformation.NetworkAvailabilityEventArgs e){ if(e.IsAvailable) SafeUi(delegate{ foreach(DownloadItem x in items) if(x.Status=="Error"){x.Status="Queued";x.Error="";} RefreshList(); }); }; } catch { }
        timer = new System.Windows.Forms.Timer();
        timer.Interval = 500;
        timer.Tick += delegate { Tick(); };
        timer.Start();
        try { string ytd = Util.FindYtDlp(); if (ytd != null && (DateTime.Now - File.GetLastWriteTime(ytd)).TotalDays > 7) { ProcessStartInfo up = new ProcessStartInfo(ytd, "-U"); up.UseShellExecute = false; up.CreateNoWindow = true; Process.Start(up); } } catch { }

        StartListener();
    }

    ToolStripButton MakeButton(string text, EventHandler onClick)
    {
        ToolStripButton b = new ToolStripButton(text);
        b.DisplayStyle = ToolStripItemDisplayStyle.Text;
        b.Padding = new Padding(6, 4, 6, 4);
        b.Click += onClick;
        return b;
    }

    // Classic "Stop All": same pause logic as PauseSelected, applied to every item.
    void StopAll()
    {
        foreach (DownloadItem it in items)
        {
            if (it.Status == "Downloading") { it.PauseRequested = true; it.Status = "Pausing"; if (it.IsYtDlp) engine.StopYtDlp(it); }
            else if (it.Status == "Queued" || it.Status == "Scheduled") it.Status = "Paused";
        }
        SaveHistory();
        RefreshList();
    }

    void TellAFriend()
    {
        string msg = "GeoDownload try kore dekho - multi-connection download manager, "
            + "pause/resume, queue, scheduler ar Site Grabber shoho. (Version " + Util.Version + ")";
        try { Clipboard.SetText(msg); } catch { }
        MessageBox.Show(msg + "\n\nMessage-ta clipboard-e copy hoyeche, friend-ke paste kore pathao.",
            "GeoDownload - Tell a Friend");
    }

    string CategoryLabel(string key)
    {
        if (key == "All") return L("All Downloads", "\u09b8\u09ac \u09a1\u09be\u0989\u09a8\u09b2\u09cb\u09a1");
        if (key == "Compressed") return L("Compressed", "\u0995\u09ae\u09aa\u09cd\u09b0\u09c7\u09b8\u09a1");
        if (key == "Documents") return L("Documents", "\u09a1\u0995\u09c1\u09ae\u09c7\u09a8\u09cd\u099f");
        if (key == "Music") return L("Music", "\u0997\u09be\u09a8");
        if (key == "Programs") return L("Programs", "\u09aa\u09cd\u09b0\u09cb\u0997\u09cd\u09b0\u09be\u09ae");
        if (key == "Video") return L("Video", "\u09ad\u09bf\u09a1\u09bf\u0993");
        return L("Other", "\u0985\u09a8\u09cd\u09af\u09be\u09a8\u09cd\u09af");
    }

    // Left tree labels with per-category counts, e.g. "Video (3)".
    void UpdateCategoryCounts()
    {
        if (catTree == null || catTree.Nodes.Count == 0) return;
        TreeNode root = catTree.Nodes[0];
        root.Text = CategoryLabel("All") + " (" + items.Count + ")";
        foreach (TreeNode n in root.Nodes)
        {
            string key = n.Tag != null ? n.Tag.ToString() : "Other";
            int count = 0;
            foreach (DownloadItem it in items)
                if (Util.CategoryFolder(it.FileName) == key) count++;
            n.Text = CategoryLabel(key) + " (" + count + ")";
        }
    }

    void ApplyToolbar()
    {
        if (btnGrabber != null) btnGrabber.Visible = cfg.ShowSiteGrabber;
        if (btnBatch != null) btnBatch.Visible = cfg.ShowBatch;
        if (btnSettings != null) btnSettings.Visible = cfg.ShowSettings;
    }

    string L(string en, string bn) { return cfg.Language == "Bangla" ? bn : en; }

    void ApplyLanguage()
    {
        if (btnAdd == null) return;
        btnAdd.Text = L("Add URL", "URL যোগ");
        btnPause.Text = L("Stop", "থামাও");
        btnResume.Text = L("Resume", "আবার শুরু");
        btnCancel.Text = L("Cancel", "বাতিল");
        btnDelete.Text = L("Delete", "মুছো");
        btnOpenFile.Text = L("Open File", "ফাইল খোলো");
        btnOpenFolder.Text = L("Open Folder", "ফোল্ডার খোলো");
        btnSettings.Text = L("Options", "অপশন");
        btnGrabber.Text = L("Grabber", "গ্র্যাবার");
        if (btnStopAll != null) btnStopAll.Text = L("Stop All", "সব থামাও");
        if (btnScheduler != null) btnScheduler.Text = L("Scheduler", "শিডিউলার");
        if (btnTell != null) btnTell.Text = L("Tell a Friend", "বন্ধুকে বলো");
        btnBatch.Text = L("Batch", "ব্যাচ");
        btnRefresh.Text = L("Refresh Link", "লিংক বদলাও");
        btnUpdates.Text = L("Check Updates", "আপডেট দেখো");
        if (searchLabel != null) searchLabel.Text = L("Search:", "খুঁজো:");
        if (queueLabel != null) queueLabel.Text = L("Queue:", "কিউ:");
        string[] cols = cfg.Language == "Bangla"
            ? new string[] { "ফাইলের নাম", "সাইজ", "অবস্থা", "বাকি সময়", "গতি", "অগ্রগতি", "শেষ চেষ্টা", "Checksum" }
            : new string[] { "File Name", "Size", "Status", "Time Left", "Transfer Rate", "Progress", "Last Try Date", "Checksum" };
        for (int i = 0; i < cols.Length && i < list.Columns.Count; i++)
            list.Columns[i].Text = cols[i];
        if (mnuDownloads != null)
        {
            if (mnuTasks != null) mnuTasks.Text = L("Tasks", "কাজ");
            mnuDownloads.Text = L("Downloads", "ডাউনলোড");
            mnuView.Text = L("View", "দেখো");
            mnuHelp.Text = L("Help", "সাহায্য");
            mnuDark.Text = L("Dark Theme", "ডার্ক থিম");
            mnuBangla.Text = L("Bangla Language", "বাংলা ভাষা");
        }
        UpdateCategoryCounts();
        if (mnuDark != null) mnuDark.Checked = cfg.DarkTheme;
        if (mnuBangla != null) mnuBangla.Checked = cfg.Language == "Bangla";
    }

    public static void CheckForUpdates(string url, bool showDialog)
    {
        Thread t = new Thread(delegate()
        {
            string msg;
            try
            {
                if (string.IsNullOrEmpty(url)) throw new Exception("Update URL khali.");
                using (WebClient wc = new WebClient())
                {
                    wc.Headers.Add("User-Agent", "GeoDownload/" + Util.Version);
                    string latest = wc.DownloadString(url).Trim();
                    if (latest.Length > 50) latest = latest.Substring(0, 50);
                    msg = latest == Util.Version
                        ? "GeoDownload " + Util.Version + " - latest version-i ache."
                        : "Current: " + Util.Version + "\nServer-e: " + latest;
                }
            }
            catch (Exception ex)
            {
                msg = "GeoDownload " + Util.Version + "\nUpdate check holo na: " + ex.Message;
            }
            if (showDialog)
                MessageBox.Show(msg, "GeoDownload - Check for updates");
        });
        t.IsBackground = true;
        t.Start();
    }

    string JsonArray(string csv)
    {
        List<string> parts = new List<string>();
        foreach (string x in (csv ?? "").Split(','))
        {
            string v = x.Trim().ToLowerInvariant();
            if (v.Length > 0) parts.Add("\"" + v.Replace("\\", "").Replace("\"", "") + "\"");
        }
        return "[" + string.Join(",", parts.ToArray()) + "]";
    }

    string ExtractField(string body, string field)
    {
        if (string.IsNullOrEmpty(body)) return null;
        foreach (string pair in body.Split('&'))
            if (pair.StartsWith(field + "="))
                return Uri.UnescapeDataString(pair.Substring(field.Length + 1).Replace("+", " "));
        int i = body.IndexOf("\"" + field + "\"");
        if (i >= 0)
        {
            int q1 = body.IndexOf('"', body.IndexOf(':', i) + 1);
            int q2 = q1 >= 0 ? body.IndexOf('"', q1 + 1) : -1;
            if (q1 >= 0 && q2 > q1) return body.Substring(q1 + 1, q2 - q1 - 1);
        }
        return null;
    }

    string NormalizeQuality(string q)
    {
        if (string.IsNullOrEmpty(q)) return null;
        q = q.Trim().ToLowerInvariant();
        if (q == "best" || q == "best mp4") return "Best MP4";
        if (q == "1080" || q == "1080p") return "1080p";
        if (q == "720" || q == "720p") return "720p";
        if (q == "480" || q == "480p") return "480p";
        if (q == "audio" || q == "mp3" || q == "audio mp3") return "Audio MP3";
        return null;
    }

    void SafeUi(MethodInvoker action)
    {
        try
        {
            if (InvokeRequired) BeginInvoke(action);
            else action();
        }
        catch { }
    }

    // ---- localhost listener for Chrome extension ----
    void StartListener()
    {
        try
        {
            listener = new HttpListener();
            listener.Prefixes.Add("http://127.0.0.1:8765/");
            listener.Start();
            listenerRunning = true;
            Thread t = new Thread(ListenerLoop);
            t.IsBackground = true;
            t.Start();
        }
        catch { listenerRunning = false; }
    }

    void StopListener()
    {
        listenerRunning = false;
        try { if (listener != null) listener.Stop(); } catch { }
    }

    void ListenerLoop()
    {
        while (listenerRunning)
        {
            HttpListenerContext ctx;
            try { ctx = listener.GetContext(); }
            catch { break; }
            try
            {
                ctx.Response.Headers.Add("Access-Control-Allow-Origin", "*");
                ctx.Response.Headers.Add("Access-Control-Allow-Methods", "GET, POST, OPTIONS");
                ctx.Response.Headers.Add("Access-Control-Allow-Headers", "Content-Type");
                if (ctx.Request.HttpMethod == "OPTIONS")
                {
                    ctx.Response.StatusCode = 204;
                    ctx.Response.Close();
                    continue;
                }
                string reqPath = ctx.Request.Url != null ? ctx.Request.Url.AbsolutePath : "";
                string reply;
                if (reqPath == "/settings")
                {
                    reply = "{\"ok\":true,\"version\":\"" + Util.Version
                        + "\",\"autoCatchExtensions\":" + JsonArray(cfg.AutoCatchExtensions)
                        + ",\"siteExceptions\":" + JsonArray(cfg.SiteExceptions) + "}";
                }
                else if (reqPath == "/addmany")
                {
                    string body = "";
                    if (ctx.Request.HasEntityBody)
                        using (StreamReader r = new StreamReader(ctx.Request.InputStream, Encoding.UTF8)) body = r.ReadToEnd();
                    List<string> urls = ExtractUrls(body);
                    int added = 0;
                    foreach (string u in urls)
                    {
                        string uu = u;
                        SafeUi(delegate { suppressDuplicateMsg = true; try { AddUrl(uu, true, false, "Queue 1", "Best MP4"); } finally { suppressDuplicateMsg = false; } });
                        added++;
                    }
                    if (added > 0) SafeUi(delegate { Show(); WindowState = FormWindowState.Normal; });
                    reply = "{\"ok\":" + (added > 0 ? "true" : "false") + ",\"count\":" + added + "}";
                }
                else
                {
                    string url = ctx.Request.QueryString["url"];
                    string quality = ctx.Request.QueryString["quality"];
                    if (ctx.Request.HasEntityBody)
                    {
                        using (StreamReader r = new StreamReader(ctx.Request.InputStream, Encoding.UTF8))
                        {
                            string body = r.ReadToEnd();
                            if (string.IsNullOrEmpty(url)) url = ExtractUrl(body);
                            if (string.IsNullOrEmpty(quality)) quality = ExtractField(body, "quality");
                        }
                    }
                    if (Util.IsUrl(url))
                    {
                        string u = url.Trim();
                        string q = NormalizeQuality(quality);
                        SafeUi(delegate { AddUrl(u, true, false, "Queue 1", q); Show(); WindowState = FormWindowState.Normal; });
                        reply = "{\"ok\":true}";
                    }
                    else reply = "{\"ok\":false,\"error\":\"no url\"}";
                }
                byte[] bytes = Encoding.UTF8.GetBytes(reply);
                ctx.Response.ContentType = "application/json";
                ctx.Response.ContentLength64 = bytes.Length;
                ctx.Response.OutputStream.Write(bytes, 0, bytes.Length);
                ctx.Response.Close();
            }
            catch
            {
                try { ctx.Response.Close(); } catch { }
            }
        }
    }

    string ExtractUrl(string body)
    {
        if (string.IsNullOrEmpty(body)) return null;
        body = body.Trim();
        if (Util.IsUrl(body)) return body;
        // form: url=...
        foreach (string pair in body.Split('&'))
        {
            if (pair.StartsWith("url=")) return Uri.UnescapeDataString(pair.Substring(4).Replace("+", " "));
        }
        // json: "url":"..."
        int i = body.IndexOf("\"url\"");
        if (i >= 0)
        {
            int q1 = body.IndexOf('"', body.IndexOf(':', i) + 1);
            int q2 = q1 >= 0 ? body.IndexOf('"', q1 + 1) : -1;
            if (q1 >= 0 && q2 > q1) return body.Substring(q1 + 1, q2 - q1 - 1).Replace("\\/", "/");
        }
        return null;
    }

    List<string> ExtractUrls(string body)
    {
        List<string> urls = new List<string>();
        if (string.IsNullOrEmpty(body)) return urls;
        foreach (Match m in Regex.Matches(body, "https?://[^\\s\\\"<>]+|ftp://[^\\s\\\"<>]+"))
        {
            string u = m.Value.TrimEnd('.', ',', ')', ']', ';').Replace("\\/", "/");
            if (Util.IsUrl(u) && !urls.Contains(u)) urls.Add(u);
            if (urls.Count >= 200) break;
        }
        return urls;
    }

    // ---- download management ----
    bool PrepareYtDlp(DownloadItem it) { return PrepareYtDlp(it, null); }

    bool PrepareYtDlp(DownloadItem it, string quality)
    {
        if (Util.FindYtDlp() == null)
        {
            DialogResult r = MessageBox.Show(
                "YouTube/Facebook/Drive download korte yt-dlp.exe lagbe, ekhon paoa jacche na.\n\n"
                + "Official page theke yt-dlp.exe download kore GeoDownload.exe-r pashe rakho:\n"
                + "https://github.com/yt-dlp/yt-dlp/releases\n\n"
                + "Ekhon oi page khulba?",
                "GeoDownload - yt-dlp lagbe", MessageBoxButtons.YesNo, MessageBoxIcon.Information);
            if (r == DialogResult.Yes)
                try { Process.Start("https://github.com/yt-dlp/yt-dlp/releases"); } catch { }
            return false;
        }
        if (!string.IsNullOrEmpty(quality)) it.YtFormat = quality;
        else
        {
            using (YtFormatDialog d = new YtFormatDialog())
            {
                if (d.ShowDialog() != DialogResult.OK) return false;
                it.YtFormat = d.SelectedFormat;
            }
        }
        it.IsYtDlp = true;
        it.FileName = (it.Url.Contains("facebook") || it.Url.Contains("fb.watch")
            ? "Facebook video" : (it.Url.Contains("drive.google")||it.Url.Contains("docs.google") ? "Google Drive file" : "YouTube video")) + " (" + it.YtFormat + ")";
        if (cfg.UseCategories)
            try { it.SaveFolder = Path.Combine(cfg.SaveFolder, new Uri(it.Url).Host.Replace("www.",""), it.YtFormat == "Audio MP3" ? "Music" : "Video"); } catch { it.SaveFolder = Path.Combine(cfg.SaveFolder, "Video"); }
        else
            it.SaveFolder = cfg.SaveFolder;
        return true;
    }

    public void AddUrl(string url, bool startNow, bool askFolder) { AddUrl(url, startNow, askFolder, "Queue 1"); }

    public void AddUrl(string url, bool startNow, bool askFolder, string queue)
    { AddUrl(url, startNow, askFolder, queue, null); }

    public void AddUrl(string url, bool startNow, bool askFolder, string queue, string quality)
    {
        string folder = cfg.SaveFolder;
        string name = Util.FileNameFromUrl(url);
        if (cfg.UseCategories) folder = Path.Combine(folder, Util.CategoryFolder(name));
        DownloadItem it = new DownloadItem();
        it.Url = url.Trim();
        it.FileName = name;
        it.SaveFolder = folder;
        if (it.Url.StartsWith("magnet:", StringComparison.OrdinalIgnoreCase) || it.Url.ToLower().EndsWith(".torrent"))
        { try { Process.Start(it.Url); MessageBox.Show("Torrent/magnet link default torrent app-e khola hoyeche.", "GeoDownload"); } catch { MessageBox.Show("Torrent app paoa jayni. qBittorrent install kore abar try koro.", "GeoDownload"); } return; }
        if (Util.IsVideoSite(it.Url) && !PrepareYtDlp(it, quality)) return;
        it.SegmentCount = cfg.Segments;
        it.Queue = queue;
        finishActionDone = false;
        it.Status = startNow ? "Queued" : "Paused";
        if (cfg.SchedulerEnabled && startNow && !SchedulerDue()) it.Status = "Scheduled";
try { string baseName=Path.GetFileNameWithoutExtension(it.FileName), extn=Path.GetExtension(it.FileName); int n=1; while(File.Exists(Path.Combine(it.SaveFolder,it.FileName))){ it.FileName=baseName+" ("+n+")"+extn; n++; } } catch { }
        foreach (DownloadItem ex in items) if (ex.Url == it.Url && ex.Status != "Completed") { ex.PauseRequested=false; ex.CancelRequested=false; ex.Status="Queued"; RefreshList(); if (!suppressDuplicateMsg) MessageBox.Show("Same link resume hoyeche.", "GeoDownload"); return; }
        items.Add(it);
        SaveHistory();
        RefreshList();
    }

    bool SchedulerDue()
    {
        DateTime t;
        if (!DateTime.TryParse(cfg.SchedulerTime, out t)) return true;
        DateTime due = DateTime.Today.Add(t.TimeOfDay);
        return DateTime.Now >= due;
    }

    void ShowAddDialog(string url)
    {
        using (AddUrlDialog d = new AddUrlDialog(url, cfg.SaveFolder))
        {
            if (d.ShowDialog(this) != DialogResult.OK) return;
            string u = d.UrlBox.Text.Trim();
            if (!Util.IsUrl(u)) { MessageBox.Show("Valid http/https URL dao."); return; }
            DownloadItem it = new DownloadItem();
            it.Url = u;
            it.FileName = string.IsNullOrEmpty(d.NameBox.Text.Trim()) ? Util.FileNameFromUrl(u) : d.NameBox.Text.Trim();
            string folder = d.FolderBox.Text.Trim();
            if (cfg.UseCategories && folder == cfg.SaveFolder)
                folder = Path.Combine(folder, Util.CategoryFolder(it.FileName));
            it.SaveFolder = folder;
            if (Util.IsVideoSite(it.Url))
            {
                string chosenFolder = folder;
                if (!PrepareYtDlp(it)) return;
                if (chosenFolder != cfg.SaveFolder) it.SaveFolder = chosenFolder;
            }
            it.Checksum = d.ChecksumBox.Text.Trim();
            it.SegmentCount = cfg.Segments;
            it.Queue = d.QueueBox.SelectedItem.ToString();
            finishActionDone = false;
            it.Status = d.StartNowBox.Checked ? "Queued" : "Paused";
            if (cfg.SchedulerEnabled && d.StartNowBox.Checked && !SchedulerDue()) it.Status = "Scheduled";
    try { string baseName=Path.GetFileNameWithoutExtension(it.FileName), extn=Path.GetExtension(it.FileName); int n=1; while(File.Exists(Path.Combine(it.SaveFolder,it.FileName))){ it.FileName=baseName+" ("+n+")"+extn; n++; } } catch { }
        foreach (DownloadItem ex in items) if (ex.Url == it.Url && ex.Status != "Completed") { ex.PauseRequested=false; ex.CancelRequested=false; ex.Status="Queued"; RefreshList(); if (!suppressDuplicateMsg) MessageBox.Show("Same link resume hoyeche.", "GeoDownload"); return; }
        items.Add(it);
            SaveHistory();
            RefreshList();
        }
    }

    DownloadItem Selected()
    {
        if (list.SelectedItems.Count == 0) return null;
        return list.SelectedItems[0].Tag as DownloadItem;
    }

    void PauseSelected()
    {
        DownloadItem it = Selected();
        if (it == null) return;
        if (it.Status == "Downloading") { it.PauseRequested = true; it.Status = "Pausing"; if (it.IsYtDlp) engine.StopYtDlp(it); }
        else if (it.Status == "Queued" || it.Status == "Scheduled") it.Status = "Paused";
        RefreshList();
    }

    void ResumeSelected()
    {
        DownloadItem it = Selected();
        if (it == null) return;
        if (it.Status == "Paused" || it.Status == "Error" || it.Status == "Cancelled")
        {
            it.CancelRequested = false;
            it.PauseRequested = false;
            it.Status = "Queued";
        }
        RefreshList();
    }

    void CancelSelected()
    {
        DownloadItem it = Selected();
        if (it == null) return;
        it.CancelRequested = true;
        if (it.IsYtDlp) engine.StopYtDlp(it);
        if (it.Status != "Downloading") it.Status = "Cancelled";
        RefreshList();
    }

    void DeleteSelected()
    {
        DownloadItem it = Selected();
        if (it == null) return;
        DialogResult r = MessageBox.Show("List theke delete korba? Part file-o muche jabe.\n" + it.FileName,
            "GeoDownload", MessageBoxButtons.YesNo);
        if (r != DialogResult.Yes) return;
        it.CancelRequested = true;
        it.PauseRequested = true;
        if (it.IsYtDlp) engine.StopYtDlp(it);
        items.Remove(it);
        ThreadPool.QueueUserWorkItem(delegate { Thread.Sleep(800); engine.DeleteParts(it); });
        SaveHistory();
        RefreshList();
    }

    void OpenSelected(bool folder)
    {
        DownloadItem it = Selected();
        if (it == null) return;
        try
        {
            if (folder)
            {
                Directory.CreateDirectory(it.SaveFolder);
                Process.Start("explorer.exe", "\"" + it.SaveFolder + "\"");
            }
            else if (File.Exists(it.FinalPath)) Process.Start(it.FinalPath);
            else MessageBox.Show("File ekhono complete hoyni.");
        }
        catch (Exception ex) { MessageBox.Show(ex.Message); }
    }

    void ShowSettings()
    {
        using (SettingsDialog d = new SettingsDialog(cfg))
        {
            if (d.ShowDialog(this) != DialogResult.OK) return;
            cfg.SaveFolder = d.FolderBox.Text.Trim();
            cfg.SpeedLimitKB = (int)d.SpeedBox.Value;
            cfg.MaxConcurrent = (int)d.ConcurrentBox.Value;
            cfg.Segments = (int)d.SegmentsBox.Value;
            cfg.UseCategories = d.CategoriesBox.Checked;
            cfg.SchedulerEnabled = d.SchedulerBox.Checked;
            cfg.SchedulerTime = d.TimePicker.Value.ToString("HH:mm");
            cfg.ProxyHost = d.ProxyHostBox.Text.Trim();
            cfg.ProxyPort = (int)d.ProxyPortBox.Value;
            cfg.ProxyUser = d.ProxyUserBox.Text.Trim();
            cfg.ProxyPass = d.ProxyPassBox.Text;
            cfg.DarkTheme = d.DarkBox.Checked;
            cfg.AntivirusScan = d.AntivirusBox.Checked;
            cfg.ClipboardMonitor = d.ClipboardBox.Checked;
            cfg.FinishAction = d.FinishActionBox.SelectedItem.ToString();
            cfg.FinishFile = d.FinishFileBox.Text.Trim();
            cfg.AutoCatchExtensions = d.AutoCatchBox.Text.Trim();
            cfg.SiteExceptions = d.ExceptionsBox.Text.Trim();
            cfg.ShowSiteGrabber = d.ShowGrabberBox.Checked;
            cfg.ShowBatch = d.ShowBatchBox.Checked;
            cfg.ShowSettings = d.ShowSettingsBox.Checked;
            cfg.Language = d.LanguageBox.SelectedItem.ToString();
            cfg.UpdateUrl = d.UpdateUrlBox.Text.Trim();
            finishActionDone = false;
            cfg.Save();
            ApplyTheme();
            ApplyToolbar();
            ApplyLanguage();
            try
            {
                using (RegistryKey key = Registry.CurrentUser.CreateSubKey(@"Software\Microsoft\Windows\CurrentVersion\Run"))
                {
                    if (d.StartWindowsBox.Checked) key.SetValue("GeoDownload", "\"" + Application.ExecutablePath + "\"");
                    else key.DeleteValue("GeoDownload", false);
                }
            }
            catch { }
        }
    }

    void ConvertSelected()
    {
        DownloadItem it = Selected(); if (it == null) { MessageBox.Show("Age ekta download select koro.", "GeoDownload"); return; }
        string src = it.FinalPath; if (!File.Exists(src)) { MessageBox.Show("File paoa jayni.", "GeoDownload"); return; }
        string ext = Path.GetExtension(src).ToLower() == ".mp3" ? ".mp4" : ".mp3";
        string dst = Path.ChangeExtension(src, ext);
        string ff = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "ffmpeg.exe");
        if (!File.Exists(ff)) { MessageBox.Show("ffmpeg.exe GeoDownload.exe-r pashe lagbe.", "GeoDownload"); return; }
        ProcessStartInfo psi = new ProcessStartInfo(ff, "-y -i \"" + src + "\" \"" + dst + "\"");
        psi.UseShellExecute = false; psi.CreateNoWindow = true;
        Process.Start(psi);
        MessageBox.Show("Convert hocche: " + dst, "GeoDownload");
    }
    List<double> speedHist = new List<double>();
    void ShowSpeedGraph()
    {
        Form f = new Form(); f.Text = "GeoDownload Speed Graph"; f.Size = new Size(560, 260); f.TopMost = true;
        Panel pan = new Panel(); pan.Dock = DockStyle.Fill; pan.BackColor = Color.White;
        pan.Paint += delegate(object snd, PaintEventArgs e) {
            double max = 1024; foreach (double v in speedHist) if (v > max) max = v;
            using (Pen pen = new Pen(Color.Green, 2)) {
                for (int i = 1; i < speedHist.Count; i++) {
                    float x1 = (float)(i-1)/119f*pan.Width, x2 = (float)i/119f*pan.Width;
                    float y1 = pan.Height - (float)(speedHist[i-1]/max)*(pan.Height-30) - 5;
                    float y2 = pan.Height - (float)(speedHist[i]/max)*(pan.Height-30) - 5;
                    e.Graphics.DrawLine(pen, x1, y1, x2, y2);
                }
            }
            e.Graphics.DrawString("Max " + Util.HumanSpeed(max), Font, Brushes.Gray, 6, 4);
        };
        System.Windows.Forms.Timer gt = new System.Windows.Forms.Timer(); gt.Interval = 500;
        gt.Tick += delegate { pan.Invalidate(); }; gt.Start();
        f.FormClosed += delegate { gt.Stop(); };
        f.Controls.Add(pan); f.Show();
    }
    void Tick()
    {
        // scheduler release
        if (cfg.SchedulerEnabled && SchedulerDue())
            foreach (DownloadItem it in items)
                if (it.Status == "Scheduled") it.Status = "Queued";

        // queue
        int active = 0;
        foreach (DownloadItem it in items) if (it.Status == "Downloading" || it.Status == "Pausing") active++;
        foreach (DownloadItem it in items)
        {
            if (active >= cfg.MaxConcurrent) break;
            if (it.Status == "Queued") { engine.Start(it); active++; }
        }

        // speed calc
        foreach (DownloadItem it in items)
        {
            double secs = (DateTime.Now - it.LastTick).TotalSeconds;
            if (secs >= 0.5)
            {
                it.SpeedBps = it.Status == "Downloading" ? (it.Downloaded - it.LastBytes) / secs : 0;
                if (it.SpeedBps < 0) it.SpeedBps = 0;
                it.LastBytes = it.Downloaded;
                it.LastTick = DateTime.Now;
            }
        }

        double tot=0; int pct=0,cnt=0; foreach (DownloadItem it in items){tot+=it.SpeedBps; if(it.Status=="Downloading"){pct+=it.Percent;cnt++;}} Text = cnt>0 ? "GeoDownload - " + (pct/cnt) + "% - " + Util.HumanSpeed(tot) : "GeoDownload"; speedHist.Add(tot); while(speedHist.Count>120) speedHist.RemoveAt(0);
        if (segList != null) { DownloadItem sit = Selected(); if (sit == null) foreach (DownloadItem x in items) if (x.Status=="Downloading"){sit=x;break;} segList.BeginUpdate(); segList.Items.Clear(); if (sit != null) { lock(sit.SegLock){ for(int i=0;i<sit.Segs.Count;i++){ Seg sg=sit.Segs[i]; int pc=sg.Length>0?(int)(sg.DownloadedBytes*100/sg.Length):0; segList.Items.Add(new ListViewItem(new string[]{"Part "+(i+1), Util.Human(sg.Start), Util.Human(sg.End), Util.Human(sg.DownloadedBytes), pc+"%", sg.Done?"Completed":(sg.Active?"Downloading":"Waiting")})); } } if(sit.Segs.Count==0){ int n=Math.Max(1,sit.SegmentCount); for(int i=0;i<n;i++){ double partPct=Math.Max(0,Math.Min(100, sit.Percent*n - i*100)); string st=partPct>=100?"Completed":(partPct>0?"Downloading":"Waiting"); segList.Items.Add(new ListViewItem(new string[]{"Part "+(i+1),"-","-",sit.Percent+"% total",((int)partPct)+"%",st})); } } } segList.EndUpdate(); }
        CheckClipboard();
        RefreshList();
    }

    void CheckClipboard()
    {
        if (!cfg.ClipboardMonitor) return;
        try
        {
            if (!Clipboard.ContainsText()) return;
            string text = Clipboard.GetText().Trim();
            if (text == lastClipboard) return;
            lastClipboard = text;
            List<string> found = ExtractUrls(text);
            List<string> fresh = new List<string>();
            string[] known = new string[] { ".zip", ".rar", ".7z", ".exe", ".msi", ".mp4", ".mkv", ".mp3", ".pdf", ".iso", ".apk" };
            foreach (string u in found)
            {
                bool dup = false;
                foreach (DownloadItem it in items) if (it.Url == u) dup = true;
                if (dup) continue;
                string ext = Path.GetExtension(Util.FileNameFromUrl(u)).ToLowerInvariant();
                bool isFile = false;
                foreach (string e in known) if (ext == e) isFile = true;
                if (isFile || Util.IsVideoSite(u)) fresh.Add(u);
            }
            if (fresh.Count == 0) return;
            tray.ShowBalloonTip(4000, "GeoDownload", "Download link paoa geche. Click kore add koro.", ToolTipIcon.Info);
            string preview = fresh.Count == 1 ? fresh[0] : fresh.Count + " download links";
            DialogResult r = MessageBox.Show("Clipboard-e download link ache:\n" + preview + "\n\nGeoDownload-e add korba?",
                "GeoDownload", MessageBoxButtons.YesNo);
            if (r == DialogResult.Yes)
            {
                suppressDuplicateMsg = true;
                try { foreach (string u in fresh) AddUrl(u, true, false); }
                finally { suppressDuplicateMsg = false; }
            }
        }
        catch { }
    }

    void RefreshList()
    {
        if (list == null) return;
        DownloadItem prevSel = Selected();
        string q = searchBox != null ? searchBox.Text.Trim().ToLowerInvariant() : "";
        string qf = queueFilter != null && queueFilter.SelectedItem != null ? queueFilter.SelectedItem.ToString() : "All Queues";
        List<DownloadItem> visible = new List<DownloadItem>();
        foreach (DownloadItem it in items)
        {
            if (qf != "All Queues" && it.Queue != qf) continue;
            if (selectedCategory != "All" && Util.CategoryFolder(it.FileName) != selectedCategory) continue;
            if (q.Length > 0 && it.FileName.ToLowerInvariant().IndexOf(q) < 0
                && it.Url.ToLowerInvariant().IndexOf(q) < 0
                && it.Status.ToLowerInvariant().IndexOf(q) < 0) continue;
            visible.Add(it);
        }
        list.BeginUpdate();
        while (list.Items.Count < visible.Count)
            list.Items.Add(new ListViewItem(new string[8]));
        while (list.Items.Count > visible.Count)
            list.Items.RemoveAt(list.Items.Count - 1);
        long totalAll = 0, doneAll = 0;
        for (int i = 0; i < visible.Count; i++)
        {
            DownloadItem it = visible[i];
            ListViewItem row = list.Items[i];
            row.Tag = it;
            row.SubItems[0].Text = it.FileName;
            row.SubItems[1].Text = Util.Human(it.Total);
            row.SubItems[2].Text = it.Status + (it.Error.Length > 0 && it.Status == "Error" ? " (" + it.Error + ")" : "");
            row.SubItems[3].Text = Util.Eta(it);
            row.SubItems[4].Text = Util.HumanSpeed(it.SpeedBps);
            row.SubItems[5].Text = it.Percent + "% (" + Util.Human(it.Downloaded) + " / " + Util.Human(it.Total) + ")";
            row.SubItems[6].Text = it.LastTry == DateTime.MinValue ? "-" : it.LastTry.ToString("yyyy-MM-dd HH:mm");
            row.SubItems[7].Text = it.ChecksumResult;
            if (it.Total > 0) { totalAll += it.Total; doneAll += Math.Min(it.Downloaded, it.Total); }
        }
        list.EndUpdate();
        if (prevSel != null)
            for (int i = 0; i < list.Items.Count; i++)
                if (list.Items[i].Tag == prevSel) { list.Items[i].Selected = true; break; }

        // Totals for the classic status bar (all items, not just visible rows).
        int nActive = 0, nQueued = 0, nDone = 0;
        long grandTotal = 0, grandDone = 0;
        double grandSpeed = 0;
        foreach (DownloadItem it in items)
        {
            if (it.Status == "Downloading" || it.Status == "Pausing") nActive++;
            else if (it.Status == "Queued" || it.Status == "Scheduled") nQueued++;
            else if (it.Status == "Completed") nDone++;
            if (it.Total > 0) { grandTotal += it.Total; grandDone += Math.Min(it.Downloaded, it.Total); }
            grandSpeed += it.SpeedBps;
        }
        string totals = items.Count + " download(s): " + nActive + " active, " + nQueued + " queued, "
            + nDone + " completed | " + Util.Human(grandDone) + " / " + Util.Human(grandTotal)
            + " | " + Util.HumanSpeed(grandSpeed);
        DownloadItem sel = Selected();
        if (sel != null)
        {
            bar.Value = sel.Percent;
            statusLabel.Text = sel.FileName + "  " + sel.Percent + "%  " + Util.Human(sel.Downloaded)
                + " / " + Util.Human(sel.Total) + "  " + Util.HumanSpeed(sel.SpeedBps) + "  ETA " + Util.Eta(sel)
                + "   ||   " + totals;
        }
        else
        {
            bar.Value = totalAll > 0 ? (int)(doneAll * 100 / totalAll) : 0;
            statusLabel.Text = totals + " | Save: " + cfg.SaveFolder
                + (cfg.SpeedLimitKB > 0 ? " | Limit " + cfg.SpeedLimitKB + " KB/s" : "");
        }
        UpdateCategoryCounts();
    }

    void ApplyTheme()
    {
        Color bg = cfg.DarkTheme ? Color.FromArgb(32, 32, 32) : Color.FromArgb(240, 240, 240);
        Color fg = cfg.DarkTheme ? Color.White : SystemColors.ControlText;
        Color panelBg = cfg.DarkTheme ? Color.FromArgb(45, 45, 45) : SystemColors.Window;
        ApplyThemeTo(this, bg, fg, panelBg);
        if (mainMenu != null)
        {
            mainMenu.BackColor = bg;
            foreach (ToolStripItem mi in mainMenu.Items) mi.ForeColor = fg;
        }
        foreach (Control c in Controls)
        {
            ToolStrip ts = c as ToolStrip;
            if (ts != null)
            {
                ts.BackColor = bg;
                foreach (ToolStripItem ti in ts.Items) ti.ForeColor = fg;
            }
        }
        if (statusLabel != null) statusLabel.ForeColor = fg;
    }

    void ApplyThemeTo(Control c, Color bg, Color fg, Color panelBg)
    {
        if (c is TextBox || c is ListView || c is ComboBox || c is TreeView) c.BackColor = panelBg;
        else c.BackColor = bg;
        c.ForeColor = fg;
        foreach (Control child in c.Controls) ApplyThemeTo(child, bg, fg, panelBg);
    }

    void ScanWithDefender(DownloadItem it)
    {
        ThreadPool.QueueUserWorkItem(delegate
        {
            try
            {
                string mp = FindMpCmdRun();
                if (mp == null || !File.Exists(it.FinalPath)) return;
                ProcessStartInfo psi = new ProcessStartInfo(mp,
                    "-Scan -ScanType 3 -File \"" + it.FinalPath + "\"");
                psi.CreateNoWindow = true;
                psi.UseShellExecute = false;
                Process proc = Process.Start(psi);
                proc.WaitForExit();
                SafeUi(delegate
                {
                    tray.ShowBalloonTip(3000, "GeoDownload",
                        proc.ExitCode == 0 ? "Antivirus scan clean: " + it.FileName
                                           : "Antivirus scan warning (" + proc.ExitCode + "): " + it.FileName,
                        proc.ExitCode == 0 ? ToolTipIcon.Info : ToolTipIcon.Warning);
                });
            }
            catch { }
        });
    }

    static string FindMpCmdRun()
    {
        string[] roots = new string[] {
            Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),
            Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86)
        };
        foreach (string root in roots)
        {
            try
            {
                string cand = Path.Combine(root, @"Windows Defender\MpCmdRun.exe");
                if (File.Exists(cand)) return cand;
            }
            catch { }
        }
        try
        {
            string platform = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData),
                @"Microsoft\Windows Defender\Platform");
            if (Directory.Exists(platform))
            {
                string[] dirs = Directory.GetDirectories(platform);
                Array.Sort(dirs);
                for (int i = dirs.Length - 1; i >= 0; i--)
                {
                    string cand = Path.Combine(dirs[i], "MpCmdRun.exe");
                    if (File.Exists(cand)) return cand;
                }
            }
        }
        catch { }
        return null;
    }

    void CheckQueueFinished()
    {
        if (finishActionDone || cfg.FinishAction == "None") return;
        foreach (DownloadItem it in items)
            if (it.Status == "Queued" || it.Status == "Downloading" || it.Status == "Scheduled" || it.Status == "Pausing")
                return;
        finishActionDone = true;
        string action = cfg.FinishAction;
        if (action == "OpenFile")
        {
            try { if (cfg.FinishFile.Length > 0) Process.Start(cfg.FinishFile); } catch { }
            return;
        }
        using (FinishCountdownDialog d = new FinishCountdownDialog(action))
        {
            if (d.ShowDialog(this) != DialogResult.OK) return;
        }
        try
        {
            if (action == "Shutdown") Process.Start("shutdown.exe", "/s /t 0");
            else if (action == "Logoff") Process.Start("shutdown.exe", "/l");
        }
        catch { }
    }

    void OnDragEnter(object sender, DragEventArgs e)
    {
        if (e.Data.GetDataPresent(DataFormats.FileDrop) || e.Data.GetDataPresent(DataFormats.Text)
            || e.Data.GetDataPresent("UniformResourceLocator") || e.Data.GetDataPresent(DataFormats.Html))
            e.Effect = DragDropEffects.Copy;
        else e.Effect = DragDropEffects.None;
    }

    void OnDragDrop(object sender, DragEventArgs e)
    {
        try
        {
            int added = 0;
            suppressDuplicateMsg = true;
            try
            {
                if (e.Data.GetDataPresent(DataFormats.FileDrop))
                {
                    foreach (string path in (string[])e.Data.GetData(DataFormats.FileDrop))
                    {
                        string ext = Path.GetExtension(path).ToLowerInvariant();
                        if (ext == ".txt" || ext == ".json" || ext == ".csv" || ext == ".url")
                            added += ImportUrlsFromFile(path);
                    }
                }
                string text = "";
                if (e.Data.GetDataPresent("UniformResourceLocator"))
                {
                    object o = e.Data.GetData("UniformResourceLocator");
                    if (o is string) text = (string)o;
                    else if (o is System.IO.MemoryStream)
                        text = Encoding.Default.GetString(((System.IO.MemoryStream)o).ToArray()).TrimEnd('\0');
                }
                if (text.Length == 0 && e.Data.GetDataPresent(DataFormats.Text))
                    text = (string)e.Data.GetData(DataFormats.Text);
                foreach (string u in ExtractUrls(text)) { AddUrl(u, true, false, "Queue 1", "Best MP4"); added++; }
            }
            finally { suppressDuplicateMsg = false; }
            if (added > 0) tray.ShowBalloonTip(3000, "GeoDownload", added + " download(s) added.", ToolTipIcon.Info);
        }
        catch { }
    }

    static string JsonEscape(string v)
    {
        return (v ?? "").Replace("\\", "\\\\").Replace("\"", "\\\"").Replace("\r", "\\r").Replace("\n", "\\n");
    }

    void ExportDownloadList()
    {
        using (SaveFileDialog d = new SaveFileDialog())
        {
            d.Filter = "JSON list|*.json|Text list|*.txt|CSV list|*.csv";
            d.FileName = "geodownload-list.json";
            if (d.ShowDialog(this) != DialogResult.OK) return;
            string ext = Path.GetExtension(d.FileName).ToLowerInvariant();
            StringBuilder sb = new StringBuilder();
            if (ext == ".json")
            {
                sb.AppendLine("{\"app\":\"GeoDownload\",\"version\":\"" + Util.Version + "\",\"downloads\":[");
                for (int i = 0; i < items.Count; i++)
                {
                    DownloadItem x = items[i];
                    sb.Append(" {\"url\":\"" + JsonEscape(x.Url) + "\",\"fileName\":\"" + JsonEscape(x.FileName)
                        + "\",\"status\":\"" + JsonEscape(x.Status) + "\",\"queue\":\"" + JsonEscape(x.Queue) + "\"}");
                    sb.AppendLine(i < items.Count - 1 ? "," : "");
                }
                sb.AppendLine("]}");
            }
            else if (ext == ".csv")
            {
                sb.AppendLine("FileName,URL,Status,Queue");
                foreach (DownloadItem x in items)
                    sb.AppendLine("\"" + x.FileName.Replace("\"", "\"\"") + "\",\"" + x.Url.Replace("\"", "\"\"") + "\"," + x.Status + "," + x.Queue);
            }
            else foreach (DownloadItem x in items) sb.AppendLine(x.Url);
            File.WriteAllText(d.FileName, sb.ToString(), Encoding.UTF8);
            MessageBox.Show(items.Count + " download(s) exported.", "GeoDownload");
        }
    }

    int ImportUrlsFromFile(string path)
    {
        int added = 0;
        try
        {
            string text = File.ReadAllText(path);
            foreach (string u in ExtractUrls(text))
            {
                bool dup = false;
                foreach (DownloadItem x in items) if (x.Url == u && x.Status != "Completed") dup = true;
                if (!dup) { AddUrl(u, true, false, "Queue 1", "Best MP4"); added++; }
            }
        }
        catch { }
        return added;
    }

    void ImportDownloadList()
    {
        using (OpenFileDialog d = new OpenFileDialog())
        {
            d.Filter = "Download list (*.json;*.txt;*.csv)|*.json;*.txt;*.csv|All files|*.*";
            if (d.ShowDialog(this) != DialogResult.OK) return;
            suppressDuplicateMsg = true;
            int added;
            try { added = ImportUrlsFromFile(d.FileName); }
            finally { suppressDuplicateMsg = false; }
            MessageBox.Show(added + " download(s) imported.", "GeoDownload");
        }
    }

    void RefreshLink()
    {
        DownloadItem it = Selected();
        if (it == null) { MessageBox.Show("Age list theke download select koro."); return; }
        if (it.Status == "Downloading") { MessageBox.Show("Download cholche, age Pause koro."); return; }
        using (PromptDialog d = new PromptDialog("Refresh Link", "Notun URL dao (expired link bodle):", it.Url))
        {
            if (d.ShowDialog(this) != DialogResult.OK) return;
            string u = d.InputBox.Text.Trim();
            if (!Util.IsUrl(u)) { MessageBox.Show("Valid URL dao."); return; }
            it.Url = u;
            it.Error = "";
            if (it.Status == "Error" || it.Status == "Cancelled") it.Status = "Paused";
            SaveHistory();
            RefreshList();
            tray.ShowBalloonTip(2000, "GeoDownload", "Link refresh hoyeche. Resume chap dao.", ToolTipIcon.Info);
        }
    }

    void ShowBatch()
    {
        using (BatchDialog d = new BatchDialog())
        {
            if (d.ShowDialog(this) != DialogResult.OK) return;
            string pattern = d.PatternBox.Text.Trim();
            int from = (int)d.FromBox.Value, to = (int)d.ToBox.Value;
            if (!pattern.Contains("[*]") && !pattern.Contains("[**]"))
            { MessageBox.Show("Pattern-e [*] ba [**] thakte hobe."); return; }
            if (to < from) { int tmp = from; from = to; to = tmp; }
            if (to - from > 500) { MessageBox.Show("Ekbare max 501 file."); return; }
            string queue = d.QueueBox.SelectedItem.ToString();
            int added = 0;
            for (int n = from; n <= to; n++)
            {
                string url = pattern.Replace("[**]", n.ToString("00")).Replace("[*]", n.ToString());
                if (Util.IsUrl(url)) { AddUrl(url, true, false, queue); added++; }
            }
            MessageBox.Show(added + " download add hoyeche.");
        }
    }

    void ShowSiteGrabber()
    {
        using (SiteGrabberDialog d = new SiteGrabberDialog())
        {
            if (d.ShowDialog(this) != DialogResult.OK) return;
            string startUrl = d.UrlBox.Text.Trim();
            if (!Util.IsUrl(startUrl)) { MessageBox.Show("Valid site URL dao."); return; }
            int depth = (int)d.DepthBox.Value;
            string filter = d.FilterBox.SelectedItem.ToString();
            string queue = d.QueueBox.SelectedItem.ToString();
            statusLabel.Text = "Site grabber khujche...";
            Thread t = new Thread(delegate() { GrabSite(startUrl, depth, filter, queue); });
            t.IsBackground = true;
            t.Start();
        }
    }

    bool MatchesFilter(string url, string filter)
    {
        string ext = Path.GetExtension(Util.FileNameFromUrl(url)).ToLowerInvariant();
        if (ext.Length == 0) return false;
        string[] images = new string[] { ".jpg", ".jpeg", ".png", ".gif", ".webp", ".bmp", ".svg" };
        string[] video = new string[] { ".mp4", ".mkv", ".avi", ".mov", ".wmv", ".webm", ".flv" };
        string[] audio = new string[] { ".mp3", ".wav", ".flac", ".aac", ".ogg", ".m4a" };
        string[] docs = new string[] { ".pdf", ".doc", ".docx", ".xls", ".xlsx", ".ppt", ".pptx", ".txt", ".epub" };
        string[] arch = new string[] { ".zip", ".rar", ".7z", ".tar", ".gz", ".iso" };
        string[] all = new string[] { ".jpg", ".jpeg", ".png", ".gif", ".webp", ".bmp", ".svg",
            ".mp4", ".mkv", ".avi", ".mov", ".wmv", ".webm", ".flv",
            ".mp3", ".wav", ".flac", ".aac", ".ogg", ".m4a",
            ".pdf", ".doc", ".docx", ".xls", ".xlsx", ".ppt", ".pptx", ".txt", ".epub",
            ".zip", ".rar", ".7z", ".tar", ".gz", ".iso", ".exe", ".msi", ".apk" };
        string[] set = filter == "Images" ? images : filter == "Video" ? video
            : filter == "Audio" ? audio : filter == "Documents" ? docs
            : filter == "Archives" ? arch : all;
        foreach (string e in set) if (ext == e) return true;
        return false;
    }

    void GrabSite(string startUrl, int depth, string filter, string queue)
    {
        HashSet<string> visited = new HashSet<string>();
        HashSet<string> found = new HashSet<string>();
        List<string> level = new List<string>();
        level.Add(startUrl);
        string host = "";
        try { host = new Uri(startUrl).Host.ToLowerInvariant(); } catch { }
        for (int d = 0; d < depth && level.Count > 0; d++)
        {
            List<string> next = new List<string>();
            foreach (string pageUrl in level)
            {
                if (visited.Contains(pageUrl) || visited.Count > 50) continue;
                visited.Add(pageUrl);
                string html = "";
                try
                {
                    HttpWebRequest req = engine.CreateHttp(pageUrl);
                    using (HttpWebResponse resp = (HttpWebResponse)req.GetResponse())
                    using (StreamReader r = new StreamReader(resp.GetResponseStream()))
                        html = r.ReadToEnd();
                }
                catch { continue; }
                foreach (Match m in Regex.Matches(html, "(?:href|src)\\s*=\\s*[\"']([^\"'#]+)[\"']", RegexOptions.IgnoreCase))
                {
                    string href = m.Groups[1].Value.Trim();
                    if (href.Length == 0 || href.StartsWith("javascript:") || href.StartsWith("mailto:") || href.StartsWith("data:")) continue;
                    string abs;
                    try { abs = new Uri(new Uri(pageUrl), href).ToString(); }
                    catch { continue; }
                    try { if (new Uri(abs).Host.ToLowerInvariant() != host) continue; } catch { continue; }
                    if (MatchesFilter(abs, filter)) found.Add(abs);
                    else if (d + 1 < depth && !visited.Contains(abs)
                        && (abs.EndsWith("/") || abs.ToLowerInvariant().Contains(".htm") || !Path.HasExtension(Util.FileNameFromUrl(abs))))
                        next.Add(abs);
                    if (found.Count >= 200) break;
                }
                if (found.Count >= 200) break;
            }
            level = next;
        }
        List<string> urls = new List<string>(found);
        SafeUi(delegate
        {
            foreach (string u in urls) AddUrl(u, true, false, queue);
            statusLabel.Text = "Site grabber: " + urls.Count + " file add hoyeche.";
            tray.ShowBalloonTip(3000, "GeoDownload", "Site grabber " + urls.Count + " file add koreche.", ToolTipIcon.Info);
        });
    }

    void SaveHistory()
    {
        try
        {
            List<string> lines = new List<string>();
            foreach (DownloadItem it in items)
            {
                string status = it.Status;
                if (status == "Downloading" || status == "Pausing") status = "Paused";
                lines.Add(string.Join("\t", new string[] {
                    it.Url, it.FileName, it.SaveFolder, it.Total.ToString(),
                    it.Downloaded.ToString(), status, it.Added.ToString("yyyy-MM-dd HH:mm"),
                    it.IsYtDlp ? "1" : "0", it.YtFormat, it.Queue, it.Checksum, it.ChecksumResult,
                    it.LastTry == DateTime.MinValue ? "" : it.LastTry.ToString("yyyy-MM-dd HH:mm")
                }));
            }
            File.WriteAllLines(HistoryPath, lines.ToArray());
        }
        catch { }
    }

    void LoadHistory()
    {
        try
        {
            if (!File.Exists(HistoryPath)) return;
            foreach (string line in File.ReadAllLines(HistoryPath))
            {
                string[] p = line.Split('\t');
                if (p.Length < 6) continue;
                DownloadItem it = new DownloadItem();
                it.Url = p[0]; it.FileName = p[1]; it.SaveFolder = p[2];
                long.TryParse(p[3], out it.Total);
                long.TryParse(p[4], out it.Downloaded);
                it.Status = p[5];
                if (p.Length > 7) it.IsYtDlp = p[7] == "1";
                if (p.Length > 8 && p[8].Length > 0) it.YtFormat = p[8];
                if (p.Length > 9 && p[9].Length > 0) it.Queue = p[9];
                if (p.Length > 10) it.Checksum = p[10];
                if (p.Length > 11) it.ChecksumResult = p[11];
                DateTime dt;
                if (p.Length > 6 && DateTime.TryParse(p[6], out dt)) it.Added = dt;
                if (p.Length > 12 && DateTime.TryParse(p[12], out dt)) it.LastTry = dt;
                if (it.IsYtDlp && it.Status == "Completed") it.YtPercent = 100;
                if (it.Status == "Downloading") it.Status = "Paused";
                if (it.Status == "Completed" && File.Exists(it.FinalPath))
                    it.Downloaded = new FileInfo(it.FinalPath).Length;
        try { string baseName=Path.GetFileNameWithoutExtension(it.FileName), extn=Path.GetExtension(it.FileName); int n=1; while(File.Exists(Path.Combine(it.SaveFolder,it.FileName))){ it.FileName=baseName+" ("+n+")"+extn; n++; } } catch { }
        foreach (DownloadItem ex in items) if (ex.Url == it.Url && ex.Status != "Completed") { ex.PauseRequested=false; ex.CancelRequested=false; ex.Status="Queued"; RefreshList(); if (!suppressDuplicateMsg) MessageBox.Show("Same link resume hoyeche.", "GeoDownload"); return; }
        items.Add(it);
            }
        }
        catch { }
    }
}
