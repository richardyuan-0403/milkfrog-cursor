using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using Microsoft.Win32;

namespace MilkFrog
{
    internal sealed class RegValue
    {
        internal object Data;
        internal RegistryValueKind Kind;
        internal static RegValue Read(RegistryKey k, string name)
        {
            if (k == null) return null;
            object v = k.GetValue(name, null, RegistryValueOptions.DoNotExpandEnvironmentNames);
            return v == null ? null : new RegValue { Data = v, Kind = k.GetValueKind(name) };
        }
        internal static void Write(RegistryKey k, string name, RegValue v)
        {
            if (v == null) k.DeleteValue(name, false);
            else k.SetValue(name, v.Data, v.Kind);
        }
    }

    internal static class Settings
    {
        internal const string Product = "奶蛙鼠标指针";
        internal const string AppVersion = "1.4.0";
        internal const string CursorKey = @"Control Panel\Cursors";
        internal const string StateKey = @"Software\MilkFrog\PointerSetup";
        private const string StartupKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
        private const string StartupName = "MilkFrogShakeLocator";
        private const string Instance = @"Local\MilkFrog.ShakeLocator.1";
        internal static readonly string Base = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Programs", "MilkFrogCursor");
        internal static readonly string Worker = Path.Combine(Base, "MilkFrogLocator.exe");
        internal static readonly string Manager = Path.Combine(Base, "MilkFrogApp.exe");
        internal static bool IsInstalled { get { return File.Exists(Manager) && File.Exists(Worker); } }
        internal static bool ShakeEnabled
        {
            get
            {
                using (var run = Registry.CurrentUser.OpenSubKey(StartupKey))
                    return OwnedProgram(RawString(run, StartupName)) != null;
            }
        }
        internal static readonly string[] Roles = { "Arrow","Help","AppStarting","Wait","Crosshair","IBeam","NWPen","No","SizeNS",
            "SizeWE","SizeNWSE","SizeNESW","SizeAll","UpArrow","Hand","Pin","Person" };
        private static readonly string[] Values = Roles.Concat(new[] { "", "Scheme Source" }).ToArray();
        private static readonly string[] StockFiles = { "aero_arrow.cur","aero_helpsel.cur","aero_working.ani","aero_busy.ani","","",
            "aero_pen.cur","aero_unavail.cur","aero_ns.cur","aero_ew.cur","aero_nwse.cur","aero_nesw.cur","aero_move.cur",
            "aero_up.cur","aero_link.cur","aero_pin.cur","aero_person.cur" };
        [DllImport("user32.dll", SetLastError=true)] private static extern bool SystemParametersInfoW(uint action,uint param,IntPtr objectPtr,uint flags);
        [DllImport("shlwapi.dll", CharSet=CharSet.Unicode)] private static extern int SHLoadIndirectString(string source,StringBuilder text,uint length,IntPtr unused);
        private static string ResourcePath(string role) { return Path.Combine(Base, "Cursors", role + ".cur"); }
        private static bool Same(string a, string b) { return String.Equals(a, b, StringComparison.OrdinalIgnoreCase); }
        private static string RawString(RegistryKey k, string name) { return k == null ? null : k.GetValue(name) as string; }
        private static string SnapshotName(string name) { return name == "" ? "SchemeName" : "Value-" + name; }

        private static Dictionary<string,RegValue> Capture(RegistryKey key)
        {
            return Values.ToDictionary(name => name, name => RegValue.Read(key, name));
        }
        private static void Save(RegistryKey destination, Dictionary<string,RegValue> data)
        {
            foreach (var entry in data) RegValue.Write(destination, SnapshotName(entry.Key), entry.Value);
            destination.Flush();
        }
        private static void Revert(RegistryKey key, Dictionary<string,RegValue> data)
        {
            foreach (var e in data) RegValue.Write(key, e.Key, e.Value);
            Reload(key);
        }
        private static void Reload(RegistryKey key)
        {
            key.Flush();
            if (!SystemParametersInfoW(0x57, 0, IntPtr.Zero, 2))
                throw new System.ComponentModel.Win32Exception(Marshal.GetLastWin32Error(), "Windows 未能刷新鼠标指针。");
            // Some builds omit Person from SPI_SETCURSORS. Older Windows 10 builds have no such role.
            Native.Geometry geo;
            if (!Native.Measure(Native.LoadCursorW(IntPtr.Zero, new IntPtr(32672)), out geo)) return;
            string file = RawString(key, "Person");
            if (String.IsNullOrEmpty(file)) file = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), "Cursors", "aero_person.cur");
            IntPtr image = Native.LoadImageW(IntPtr.Zero, Environment.ExpandEnvironmentVariables(file), 2, geo.Width, geo.Height, 0x10);
            if (image != IntPtr.Zero && !Native.SetSystemCursor(image, 32672)) Native.DestroyCursor(image);
        }

        internal static string CurrentScheme()
        {
            using (var key = Registry.CurrentUser.OpenSubKey(CursorKey))
            { string v = RawString(key, ""); return String.IsNullOrWhiteSpace(v) ? "系统指针" : v; }
        }

        internal static void ApplyFrog()
        {
            foreach (string role in Roles) if (!File.Exists(ResourcePath(role))) throw new IOException("指针文件不完整，请重新运行安装包。");
            using (var key = Registry.CurrentUser.CreateSubKey(CursorKey))
            using (var schemes = key.CreateSubKey("Schemes"))
            using (var state = Registry.CurrentUser.CreateSubKey(StateKey))
            {
                var before = Capture(key);
                string all = String.Join(",", Roles.Select(ResourcePath));
                string name = RawString(state, "ThemeName") ?? "奶蛙";
                int n = 2;
                while (schemes.GetValue(name) != null && !Same(RawString(schemes, name), all))
                    name = "奶蛙 " + n++;
                RegValue previousScheme = RegValue.Read(schemes, name);
                bool ours = Roles.Any(r => Same(RawString(key, r), ResourcePath(r)));
                if (!ours || !Object.Equals(state.GetValue("HasThemeBackup"), 1))
                {
                    using (var old = state.CreateSubKey("BeforeTheme")) Save(old, before);
                    state.SetValue("HasThemeBackup", 1);
                }
                if (!Same(RawString(state, "ThemeName"), name) || previousScheme == null)
                    state.SetValue("OwnsScheme", previousScheme == null ? 1 : 0);
                state.SetValue("ThemeName", name);
                try
                {
                    schemes.SetValue(name, all);
                    foreach (string role in Roles) key.SetValue(role, ResourcePath(role));
                    key.SetValue("", name); key.SetValue("Scheme Source", 1);
                    Reload(key);
                }
                catch { RegValue.Write(schemes, name, previousScheme); Revert(key, before); throw; }
            }
        }

        internal static void WindowsDefault()
        {
            string cursorDir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), "Cursors");
            string name = "Windows Default", resource = @"@%SystemRoot%\System32\main.cpl,-1020";
            string[] fields = new string[0];
            var view = Environment.Is64BitOperatingSystem ? RegistryView.Registry64 : RegistryView.Registry32;
            using (var machine = RegistryKey.OpenBaseKey(RegistryHive.LocalMachine, view))
            using (var defaults = machine.OpenSubKey(@"SOFTWARE\Microsoft\Windows\CurrentVersion\Control Panel\Cursors\Schemes"))
            {
                string raw = RawString(defaults, "Windows Aero");
                if (!String.IsNullOrEmpty(raw))
                {
                    string[] parts = raw.Split(',');
                    int marker = Array.FindIndex(parts, s => s.StartsWith("@", StringComparison.Ordinal));
                    if (marker >= 0) resource = String.Join(",", parts.Skip(marker));
                    fields = marker < 0 ? parts : parts.Take(marker).ToArray();
                }
            }
            var text = new StringBuilder(256);
            if (SHLoadIndirectString(Environment.ExpandEnvironmentVariables(resource), text, 256, IntPtr.Zero) == 0 && text.Length > 0) name = text.ToString();
            using (var key = Registry.CurrentUser.CreateSubKey(CursorKey))
            {
                var before = Capture(key);
                try
                {
                    for (int i=0; i<Roles.Length; i++)
                    {
                        string file = i < fields.Length ? Environment.ExpandEnvironmentVariables(fields[i]) :
                            StockFiles[i].Length == 0 ? "" : Path.Combine(cursorDir, StockFiles[i]);
                        key.SetValue(Roles[i], File.Exists(file) ? file : "");
                    }
                    key.SetValue("", name); key.SetValue("Scheme Source", 2);
                    Reload(key);
                }
                catch { Revert(key, before); throw; }
            }
        }

        private static void RemoveOwnedTheme(RegistryKey state)
        {
            using (var key = Registry.CurrentUser.CreateSubKey(CursorKey))
            using (var old = state.OpenSubKey("BeforeTheme"))
            using (var schemes = key.OpenSubKey("Schemes",true))
            {
                string name = RawString(state,"ThemeName");
                bool changed = false;
                if (old != null && Object.Equals(state.GetValue("HasThemeBackup"),1))
                {
                    foreach (string role in Roles)
                        if (Same(RawString(key,role),ResourcePath(role)))
                        { RegValue.Write(key,role,RegValue.Read(old,SnapshotName(role))); changed=true; }
                    if (name != null && Same(RawString(key,""),name))
                    {
                        RegValue.Write(key,"",RegValue.Read(old,SnapshotName("")));
                        RegValue.Write(key,"Scheme Source",RegValue.Read(old,SnapshotName("Scheme Source"))); changed=true;
                    }
                }
                if (changed) Reload(key);
                if (schemes != null && name != null && Object.Equals(state.GetValue("OwnsScheme"),1)
                    && Same(RawString(schemes,name),String.Join(",",Roles.Select(ResourcePath)))) schemes.DeleteValue(name,false);
            }
        }

        internal static bool Ready()
        {
            try { using (var e=EventWaitHandle.OpenExisting(Instance+".Ready")) return e.WaitOne(0); }
            catch (WaitHandleCannotBeOpenedException) { return false; }
        }
        private static void Stop()
        {
            var workers = new List<Process>();
            try
            {
                int session;
                using (var self = Process.GetCurrentProcess()) session = self.SessionId;
                foreach (var candidate in Process.GetProcessesByName("MilkFrogLocator"))
                {
                    bool owned = false;
                    try
                    {
                        if (candidate.SessionId == session && !candidate.HasExited)
                        {
                            var module = candidate.MainModule;
                            owned = module != null && OwnedProgram(module.FileName) != null;
                        }
                    }
                    catch (InvalidOperationException) { }
                    catch (System.ComponentModel.Win32Exception) { }
                    if (owned) workers.Add(candidate);
                    else candidate.Dispose();
                }
                var clock = Stopwatch.StartNew();
                for (;;)
                {
                    try { using (var stop = EventWaitHandle.OpenExisting(Instance + ".Stop")) stop.Set(); }
                    catch (WaitHandleCannotBeOpenedException) { }
                    try
                    {
                        using (var mutex = Mutex.OpenExisting(Instance))
                        {
                            bool acquired;
                            try { acquired = mutex.WaitOne(80); } catch (AbandonedMutexException) { acquired = true; }
                            if (acquired) { mutex.ReleaseMutex(); break; }
                        }
                    }
                    catch (WaitHandleCannotBeOpenedException) { break; }
                    if (clock.ElapsedMilliseconds >= 5000) throw new IOException("甩动放大程序正在退出，请稍后重试。");
                }
                // The CLR can keep the executable mapped briefly after releasing the instance mutex.
                foreach (var worker in workers)
                    if (!worker.WaitForExit(5000)) throw new IOException("甩动放大程序正在退出，请稍后重试。");
            }
            finally { foreach (var worker in workers) worker.Dispose(); }
        }
        private static string Quoted(string p) { return "\"" + p + "\""; }
        private static string OwnedProgram(string command)
        {
            if (String.IsNullOrWhiteSpace(command)) return null;
            string p=command.Trim().Trim('"');
            if (Same(p,Worker)) return Worker;
            string root=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"Cursors","MilkFrog-Laugh","Locator");
            if (!String.Equals(Path.GetFileName(p),"MilkFrogLocator.exe",StringComparison.OrdinalIgnoreCase)) return null;
            string folder=Path.GetDirectoryName(p);
            if (String.IsNullOrEmpty(folder) || !Same(Path.GetDirectoryName(folder),root)) return null;
            string hash=Path.GetFileName(folder);
            return hash.Length==12 && hash.All(Uri.IsHexDigit) ? p : null;
        }
        private static void StartWorker(string path)
        {
            if (String.IsNullOrEmpty(path) || !File.Exists(path)) return;
            using (Process p=Process.Start(new ProcessStartInfo(path) {UseShellExecute=false,CreateNoWindow=true,WorkingDirectory=Path.GetDirectoryName(path)}))
            {
                var clock=Stopwatch.StartNew();
                while (!Ready() && !p.HasExited && clock.ElapsedMilliseconds<4500) Thread.Sleep(35);
                if (!Ready()) throw new IOException("甩动放大程序未能启动。");
            }
        }
        private static void CloseInstalledWindow()
        {
            foreach (var p in Process.GetProcessesByName("MilkFrogApp")) using(p)
            {
                if (p.Id==Process.GetCurrentProcess().Id || p.SessionId!=Process.GetCurrentProcess().SessionId) continue;
                try { if (p.HasExited || !Same(p.MainModule.FileName,Manager) || p.MainWindowHandle==IntPtr.Zero) continue; }
                catch (System.ComponentModel.Win32Exception) { continue; }
                catch (InvalidOperationException) { continue; }
                p.CloseMainWindow();
                if (!p.WaitForExit(3500)) throw new IOException("请关闭已打开的奶蛙指针窗口后重试。");
            }
        }

        private static void WaitForReplacement(string file)
        {
            var clock = Stopwatch.StartNew();
            while (File.Exists(file))
            {
                try { using (File.Open(file, FileMode.Open, FileAccess.Write, FileShare.Read)) return; }
                catch (IOException error)
                {
                    if (clock.ElapsedMilliseconds >= 4500)
                        throw new IOException("程序文件仍在使用中，请稍后重试。", error);
                    Thread.Sleep(45);
                }
            }
        }

        internal static void Prepare()
        {
            CloseInstalledWindow();
            using (var run=Registry.CurrentUser.CreateSubKey(StartupKey))
            using (var state=Registry.CurrentUser.CreateSubKey(StateKey))
            {
                var current=RegValue.Read(run,StartupName);
                string path=OwnedProgram(current==null?null:current.Data as string);
                if (current!=null && path==null) throw new IOException("现有同名启动项属于其他程序。");
                if (!Object.Equals(state.GetValue("BootCaptured"),1))
                {
                    RegValue.Write(state,"PriorStartup",current);
                    state.SetValue("PriorRunning",Ready()?1:0);
                    state.SetValue("BootCaptured",1);
                }
                RegValue.Write(state,"UpdateStartup",current);
                state.SetValue("UpdateRunning",Ready()?1:0);
                // Read the old install before NSIS replaces the files. A fresh install defaults to on.
                state.SetValue("UpdateShakeEnabled", current != null || !IsInstalled ? 1 : 0);
                state.Flush();
            }
            try { Stop(); WaitForReplacement(Manager); WaitForReplacement(Worker); }
            catch { Recover(); throw; }
        }

        internal static void SetShakeEnabled(bool enabled)
        {
            if (enabled && !File.Exists(Worker)) throw new IOException("请重新运行安装包。");
            using (var run = Registry.CurrentUser.CreateSubKey(StartupKey))
            {
                var old = RegValue.Read(run, StartupName);
                string previous = old == null ? null : OwnedProgram(old.Data as string);
                if (old != null && previous == null) throw new IOException("现有同名启动项属于其他程序。");
                bool running = Ready();
                try
                {
                    if (enabled)
                    {
                        run.SetValue(StartupName, Quoted(Worker));
                        if (!running) StartWorker(Worker);
                    }
                    else
                    {
                        run.DeleteValue(StartupName, false);
                        Stop();
                    }
                }
                catch
                {
                    RegValue.Write(run, StartupName, old);
                    if (running && !Ready()) StartWorker(previous ?? Worker);
                    throw;
                }
            }
        }
        internal static void Configure(bool frog, bool? shake)
        {
            if (!shake.HasValue)
            {
                using (var state = Registry.CurrentUser.OpenSubKey(StateKey))
                    shake = state == null || !Object.Equals(state.GetValue("UpdateShakeEnabled"), 0);
            }
            SetShakeEnabled(shake.Value);
            if (frog) ApplyFrog();
        }
        internal static void Recover()
        {
            using(var state=Registry.CurrentUser.OpenSubKey(StateKey))
            using(var run=Registry.CurrentUser.CreateSubKey(StartupKey))
            {
                if(state==null || state.GetValue("UpdateRunning")==null) return;
                var old=RegValue.Read(state,"UpdateStartup");
                Stop(); RegValue.Write(run,StartupName,old);
                if(Object.Equals(state.GetValue("UpdateRunning"),1) && old!=null) StartWorker(OwnedProgram(old.Data as string));
            }
        }
        internal static void Unconfigure()
        {
            CloseInstalledWindow();
            using(var state=Registry.CurrentUser.OpenSubKey(StateKey))
            using(var run=Registry.CurrentUser.CreateSubKey(StartupKey))
            {
                if(state==null) return;
                bool enabled=Same(RawString(run,StartupName),Quoted(Worker));
                if(enabled || run.GetValue(StartupName)==null) Stop();
                RemoveOwnedTheme(state);
                if(enabled)
                {
                    var prior=RegValue.Read(state,"PriorStartup");
                    string p=prior==null?null:OwnedProgram(prior.Data as string);
                    if(Same(p,Worker) || (p!=null && !File.Exists(p))) { p=null; prior=null; }
                    RegValue.Write(run,StartupName,prior);
                    if(p!=null && Object.Equals(state.GetValue("PriorRunning"),1)) StartWorker(p);
                }
            }
            Registry.CurrentUser.DeleteSubKeyTree(StateKey,false);
        }
    }
}
