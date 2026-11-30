using System;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Reflection;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;

[assembly: AssemblyTitle("奶蛙鼠标指针")]
[assembly: AssemblyProduct("奶蛙鼠标指针")]
[assembly: AssemblyDescription("安装奶蛙主题、开启甩动放大或恢复 Windows 默认指针")]
[assembly: AssemblyVersion("1.4.0.0")]

namespace MilkFrog
{
    internal sealed class ShakeSwitch : CheckBox
    {
        internal ShakeSwitch()
        {
            Name = "ShakeEnabled";
            AccessibleName = "甩动放大";
            AutoSize = false;
            FlatStyle = FlatStyle.Flat;
            Cursor = Cursors.Hand;
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
                     ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            e.Graphics.Clear(BackColor);
            float unit = ClientSize.Height / 36f;
            float height = 22 * unit, width = 40 * unit;
            float x = ClientSize.Width - width - 5 * unit, y = (ClientSize.Height - height) / 2;
            bool contrast = SystemInformation.HighContrast;
            Color track = Checked ? Color.FromArgb(50, 113, 73) : Color.FromArgb(110, 109, 103);
            if (contrast) track = Checked ? SystemColors.Highlight : SystemColors.WindowText;
            if (!Enabled) track = SystemColors.GrayText;
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            using (var path = new GraphicsPath())
            using (var fill = new SolidBrush(track))
            using (var thumb = new SolidBrush(contrast ? (Checked ? SystemColors.HighlightText : SystemColors.Window) : Color.White))
            {
                path.AddArc(x, y, height, height, 90, 180);
                path.AddArc(x + width - height, y, height, height, 270, 180);
                path.CloseFigure();
                e.Graphics.FillPath(fill, path);
                float inset = 3 * unit, diameter = height - 2 * inset;
                e.Graphics.FillEllipse(thumb, Checked ? x + width - inset - diameter : x + inset, y + inset, diameter, diameter);
            }
            var label = new Rectangle(0, 0, (int)(x - 8 * unit), ClientSize.Height);
            TextRenderer.DrawText(e.Graphics, Checked ? "已开启" : "已关闭", Font, label,
                Enabled ? (contrast ? SystemColors.WindowText : ForeColor) : SystemColors.GrayText,
                TextFormatFlags.Right | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.NoPadding);
            if (Focused && ShowFocusCues) ControlPaint.DrawFocusRectangle(e.Graphics, Rectangle.Inflate(ClientRectangle, -1, -1));
        }

        protected override void OnCheckedChanged(EventArgs e) { Invalidate(); base.OnCheckedChanged(e); }
    }

    internal sealed class MainWindow : Form
    {
        private readonly string installer;
        private readonly Button install, restore;
        private readonly CheckBox theme;
        private readonly ShakeSwitch shake;
        private readonly Label status;
        private bool busy, syncing, closeWhenIdle;
        private static readonly Color Ink=Color.FromArgb(48,43,37), Muted=Color.FromArgb(91,82,71);

        private static Label TextAt(Control parent, string text, int x,int y,int width,int height,float points, FontStyle weight,Color color)
        {
            var label=new Label { Text=text, Bounds=new Rectangle(x,y,width,height), AutoSize=false,
                TextAlign=ContentAlignment.MiddleLeft, Font=new Font("Microsoft YaHei UI",points,weight), ForeColor=color, BackColor=Color.Transparent };
            parent.Controls.Add(label); return label;
        }
        private static Button ActionButton(Control parent,string text,int x,int y,int width,bool primary)
        {
            var button=new Button { Text=text, Bounds=new Rectangle(x,y,width,43), FlatStyle=FlatStyle.Flat,
                BackColor=primary?Color.FromArgb(255,204,67):Color.White, ForeColor=Ink, Cursor=Cursors.Hand,
                Font=new Font("Microsoft YaHei UI",10,FontStyle.Bold), UseVisualStyleBackColor=false };
            button.FlatAppearance.BorderSize=1;
            button.FlatAppearance.BorderColor=primary?Color.FromArgb(229,174,39):Color.FromArgb(215,210,201);
            button.FlatAppearance.MouseOverBackColor=primary?Color.FromArgb(255,215,97):Color.FromArgb(249,247,241);
            parent.Controls.Add(button); return button;
        }
        internal MainWindow(string installationFile)
        {
            installer=installationFile;
            AutoScaleDimensions=new SizeF(96,96); AutoScaleMode=AutoScaleMode.Dpi;
            Font=new Font("Microsoft YaHei UI",9); Text=Settings.Product;
            int offset=installer==null?-35:0;
            ClientSize=new Size(532,484+offset); BackColor=Color.White;
            StartPosition=FormStartPosition.CenterScreen; FormBorderStyle=FormBorderStyle.FixedSingle;
            MaximizeBox=false; Icon=Icon.ExtractAssociatedIcon(Application.ExecutablePath);
            TextAt(this,"奶蛙鼠标指针",24,13,482,45,22,FontStyle.Bold,Ink);
            TextAt(this,"17 种静态指针   ·   Windows 10 及以上",26,60,480,24,9,FontStyle.Regular,Muted);
            var gallery=new Panel { Bounds=new Rectangle(24,99,484,132), BackColor=Color.FromArgb(255,248,228) };
            Controls.Add(gallery);
            string[] assets={"Arrow","Hand","Wait"}, names={"普通选择","链接选择","忙碌等待"};
            for(int i=0;i<assets.Length;i++)
            {
                var pic=new PictureBox { Bounds=new Rectangle(43+160*i,8,76,76), SizeMode=PictureBoxSizeMode.Zoom,
                    AccessibleName=names[i], TabStop=false };
                using(var stream=Assembly.GetExecutingAssembly().GetManifestResourceStream("preview."+assets[i]+".png"))
                using(var decoded=Image.FromStream(stream)) pic.Image=new Bitmap(decoded);
                gallery.Controls.Add(pic);
                TextAt(gallery,names[i],1+160*i,89,160,27,9,FontStyle.Regular,Muted).TextAlign=ContentAlignment.MiddleCenter;
            }
            theme=new CheckBox {Name="UseFrogTheme",Text="安装时使用奶蛙外观（取消勾选可保留当前主题）",Checked=true,
                Visible=installer!=null,Bounds=new Rectangle(25,241,479,26),
                ForeColor=Ink, Font=new Font("Microsoft YaHei UI",9.5f), TabIndex=0};
            Controls.Add(theme);
            install=ActionButton(this,"一键安装奶蛙指针",24,278+offset,240,true);
            restore=ActionButton(this,"恢复 Windows 默认指针",277,278+offset,231,false);
            install.Name="InstallFrog"; restore.Name="WindowsDefault";
            install.TabIndex=1; restore.TabIndex=2; AcceptButton=install;
            Controls.Add(new Panel { Bounds=new Rectangle(24,338+offset,484,1), BackColor=Color.FromArgb(231,225,215) });
            TextAt(this,"甩动放大",24,348+offset,260,30,12,FontStyle.Bold,Ink);
            shake=new ShakeSwitch { Bounds=new Rectangle(397,345+offset,115,36), Font=new Font("Microsoft YaHei UI",9.5f),
                Checked=!Settings.IsInstalled || Settings.ShakeEnabled, ForeColor=Ink, TabIndex=3 };
            Controls.Add(shake);
            var shakeHelp=TextAt(this,"快速甩动可让鼠标指针临时放大，方便定位鼠标指针在屏幕上的位置",25,381+offset,484,24,10,FontStyle.Regular,Ink);
            shake.AccessibleDescription=shakeHelp.Text;
            status=TextAt(this,"当前主题 · "+Settings.CurrentScheme(),25,414+offset,481,35,9,FontStyle.Regular,Muted);
            status.Name="Result"; status.AccessibleName="操作状态"; status.AutoEllipsis=true;
            TextAt(this,"图片来源于小红书博主 @豆冻球，本项目开源已获原作者授权。",25,451+offset,484,22,9,FontStyle.Regular,Muted);
            theme.CheckedChanged+=delegate { RefreshButton(); };
            RefreshButton();
            shake.CheckedChanged+=async delegate { await ToggleShake(); };
            Activated+=delegate { if(!busy) SyncInstalledSwitch(); };
            install.Click+=async delegate { await DoAction(true); };
            restore.Click+=async delegate { await DoAction(false); };
            FormClosing+=delegate(object s,FormClosingEventArgs e){
                if(busy && e.CloseReason==CloseReason.UserClosing) { closeWhenIdle=true; e.Cancel=true; }
            };
        }
        private void RefreshButton()
        {
            install.Text=installer==null?"应用奶蛙主题":theme.Checked?"一键安装奶蛙指针":"安装并保留当前主题";
        }
        private void SetBusy(bool value)
        {
            busy=value;
            install.Enabled=restore.Enabled=theme.Enabled=shake.Enabled=!value;
            if(!value && closeWhenIdle) BeginInvoke(new Action(Close));
        }
        private void SyncInstalledSwitch()
        {
            if(!Settings.IsInstalled) return;
            syncing=true;
            try { shake.Checked=Settings.ShakeEnabled; }
            finally { syncing=false; }
        }
        private void Report(string message, bool error)
        {
            status.ForeColor=error?Color.FromArgb(154,52,41):Color.FromArgb(42,99,62);
            status.Text=message;
        }
        private async Task ToggleShake()
        {
            if(syncing || busy) return;
            bool enabled=shake.Checked;
            if(!Settings.IsInstalled)
            {
                Report(enabled?"已选开启甩动放大，安装时生效。":"已选关闭甩动放大，安装时生效。",false);
                return;
            }
            SetBusy(true);
            status.Text=enabled?"正在开启甩动放大…":"正在关闭甩动放大…";
            try
            {
                await Task.Run(delegate { ManagerProgram.WithActionLock(delegate { Settings.SetShakeEnabled(enabled); }); });
                Report(enabled?"已开启甩动放大。":"已关闭甩动放大。",false);
            }
            catch(Exception error) { Report(error.Message,true); }
            finally { SyncInstalledSwitch(); SetBusy(false); }
        }
        private async Task DoAction(bool apply)
        {
            if(busy) return;
            bool frog=theme.Checked, enlarge=shake.Checked;
            SetBusy(true);
            status.Text=apply?"正在应用设置…":"正在恢复 Windows 默认指针…";
            try
            {
                await Task.Run(delegate {
                    if(!apply) { ManagerProgram.WithActionLock(Settings.WindowsDefault); return; }
                    if(installer==null) { ManagerProgram.WithActionLock(Settings.ApplyFrog); return; }
                    var started=DateTime.UtcNow.AddSeconds(-1);
                    string options="/S"+(frog?"":" /KEEPSTYLE")+(enlarge?" /SHAKEON":" /SHAKEOFF");
                    using(var child=Process.Start(new ProcessStartInfo(installer,options) {
                        UseShellExecute=false, CreateNoWindow=true, WorkingDirectory=Path.GetDirectoryName(installer) }))
                    {
                        child.WaitForExit();
                        if(child.ExitCode!=0)
                        {
                            string detail="安装未完成，请重新运行安装包。";
                            if(File.Exists(ManagerProgram.ErrorFile) && File.GetLastWriteTimeUtc(ManagerProgram.ErrorFile)>=started)
                                detail=File.ReadAllText(ManagerProgram.ErrorFile);
                            throw new IOException(detail);
                        }
                    }
                });
                if(!apply) Report("已恢复 Windows 默认指针。",false);
                else if(installer==null) Report("已应用奶蛙主题。",false);
                else Report((frog?"已安装奶蛙主题":"已安装并保留当前主题")+(enlarge?"，甩动放大已开启。":"，甩动放大已关闭。"),false);
            }
            catch(Exception error) { Report(error.Message,true); }
            finally { SyncInstalledSwitch(); SetBusy(false); }
        }
    }
    internal static class ManagerProgram
    {
        internal static readonly string ErrorFile=Path.Combine(Path.GetTempPath(),"MilkFrogPointer-install-error.txt");
        internal static void WithActionLock(Action action)
        {
            using(var gate=new Mutex(false,@"Local\MilkFrog.PointerSetup.Action"))
            {
                bool owned;
                try {owned=gate.WaitOne(4000);} catch(AbandonedMutexException) {owned=true;}
                if(!owned) throw new IOException("另一个安装操作正在进行，请稍后重试。");
                try {action();} finally {gate.ReleaseMutex();}
            }
        }
        [STAThread]
        internal static int Main(string[] args)
        {
            bool gui=args.Length==0 || args[0]=="--setup";
            try
            {
                if(Environment.OSVersion.Version.Major<10) throw new NotSupportedException("此应用需要 Windows 10 或更高版本。");
                if(gui)
                {
                    Application.EnableVisualStyles(); Application.SetCompatibleTextRenderingDefault(false);
                    using(var form=new MainWindow(args.Length==2?Path.GetFullPath(args[1]):null)) Application.Run(form);
                }
                else if(args[0]=="--prepare") Settings.Prepare();
                else if(args[0]=="--configure" && args.Length==3 && (args[1]=="frog" || args[1]=="keep")
                    && (args[2]=="on" || args[2]=="off" || args[2]=="previous"))
                    Settings.Configure(args[1]=="frog",args[2]=="previous"?(bool?)null:args[2]=="on");
                else if(args[0]=="--shake" && args.Length==2 && (args[1]=="on" || args[1]=="off"))
                    WithActionLock(delegate { Settings.SetShakeEnabled(args[1]=="on"); });
                else if(args[0]=="--recover") Settings.Recover();
                else if(args[0]=="--unconfigure") Settings.Unconfigure();
                else return 2;
                return 0;
            }
            catch(Exception e)
            {
                try {File.WriteAllText(ErrorFile,e.Message);} catch(IOException) { }
                if(gui) MessageBox.Show(e.Message,Settings.Product,MessageBoxButtons.OK,MessageBoxIcon.Error);
                return 1;
            }
        }
    }
}
