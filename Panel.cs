using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Markup;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;
using System.Windows.Threading;
using Forms=System.Windows.Forms;

namespace Dove4 {
    class PanelApp {
        Window w;
        List<Reading> history = new List<Reading>();
        Observation observation=new Observation();
        bool busy;
        bool warnSent;
        bool uncertain;
        string autoMode="off";
        static string[] Entries(){
            try{
                if(Policy.SafeFolder() && File.Exists(Policy.Log))return File.ReadAllLines(Policy.Log);
            }catch{}
            return new string[0];
        }
        void RefreshMode(){
            try{autoMode=Policy.Mode();}catch{autoMode="error";}
            bool on=autoMode=="auto",probe=autoMode=="check",off=autoMode=="off";
            Label("AutoStatus").Text=on?"自动 80%":probe?"仅记录":off?"未开启":autoMode=="blocked"?"写入已暂停":"请核对安装";
            Label("AutoHint").Text=on?"登录、插电、睡眠、唤醒及每 10 分钟检查。电池供电也会恢复 0 / 0 至 79 / 80。":
                probe?"按事件和每 10 分钟记录阈值，不发送写入。切换为自动后才会限充。":
                off?"登录、插电、睡眠、唤醒及每 10 分钟检查。可先只读演练，确认触发后再开启。":"请先读取当前阈值并检查记录。自动写入已阻止，可尝试关闭并重新开启。";
            string[] lines=Entries();
            Label("LastEvent").Text=lines.Length==0?"暂无记录。启用只读演练或自动限充后，在这里查看最近的执行结果。":lines.Last().Replace("  ","\n");
            string[] actions={"AutoOff","AutoCheck","AutoOn"};
            foreach(string id in actions){
                bool active=(id=="AutoOff" && off) || (id=="AutoCheck" && probe) || (id=="AutoOn" && on);
                Btn(id).Background=ColorBrush(active?"#116756":"#E6F1EF");
                Btn(id).Foreground=ColorBrush(active?"#FFFFFF":"#16554D");
                Btn(id).IsEnabled=!busy && (id=="AutoOff" || ((on||probe||off) && !uncertain));
                Btn(id).IsHitTestVisible=!active;
                Btn(id).Focusable=!active;
            }
            Btn("Full").IsEnabled=!busy && !uncertain && (probe || off);
            Btn("Full").ToolTip=on?"请先关闭自动限充":"设置 99 / 100，尚未验证实际充满";
            Btn("Cap").IsEnabled=!busy && !uncertain && (on || off || probe);
            Btn("Query").IsEnabled=Btn("HideTray").IsEnabled=!busy;
        }
        void ShowLogs(){
            string[] entries=Entries();
            if(entries.Length==0){MessageBox.Show(w,"尚无自动运行记录。","自动记录");return;}
            var box=new TextBox{Text=String.Join("\r\n\r\n",entries.Reverse()),IsReadOnly=true,TextWrapping=TextWrapping.Wrap,
                Padding=new Thickness(18),VerticalScrollBarVisibility=ScrollBarVisibility.Auto};
            new Window{Title="自动记录 · 最近 100 条",Owner=w,Width=570,Height=405,WindowStartupLocation=WindowStartupLocation.CenterOwner,Content=box}.ShowDialog();
        }
        DispatcherTimer timer;
        Forms.NotifyIcon tray;
        Forms.ContextMenuStrip menu;
        bool alertOpen;
        bool smoke;
        TextBlock Label(string id) {return (TextBlock)w.FindName(id);}
        Button Btn(string id) {return (Button)w.FindName(id);}
        static Brush ColorBrush(string hex) {return (Brush)new BrushConverter().ConvertFromString(hex);}
        PanelApp() {
            using(var stream=Assembly.GetExecutingAssembly().GetManifestResourceStream("Panel.xaml"))
                w=(Window)XamlReader.Load(stream);
            Btn("AutoOn").Click+=delegate{Request(102);};
            Btn("AutoOff").Click+=delegate{Request(101);};
            Btn("AutoCheck").Click+=delegate{Request(103);};
            Btn("Help").Click+=delegate{MessageBox.Show(w,"想回到原始状态时，先选「关闭」并确认，再拔掉电源，完整关机后开机，点击「读取阈值」。本机已验证过一次 0 / 0。普通重启和睡眠的效果未确认。\n\n关闭自动任务不会撤销已经写入的阈值。100% 按钮只在 79 / 80 时可用，预计变成 99 / 100，尚未验证充满。\n\n只读演练会创建事件和定时任务，但不会写入。结束演练请选择「关闭」。自动功能只在本账户登录后生效，睡眠事件可能来不及执行，休眠和关机期间软件无法运行。","恢复与外出充电");};
            Btn("Logs").Click+=delegate{ShowLogs();};
            Btn("Export").Click+=delegate{Save();};
            Btn("HideTray").Click+=delegate{Hide();};
            Btn("Query").Click+=delegate{Request(0);};
            Btn("Cap").Click+=delegate{Request(80);};
            Btn("Full").Click+=delegate{Request(100);};
            w.Closing+=delegate(object s,System.ComponentModel.CancelEventArgs a){a.Cancel=busy;};
            w.MaxHeight=SystemParameters.WorkArea.Height;
            w.Closed+=delegate {
                if(timer!=null)timer.Stop();
                if(tray!=null)tray.Dispose();
                if(menu!=null)menu.Dispose();
                if(Application.Current!=null)Application.Current.Shutdown();
            };
        }
        async void Request(int target) {
            if(busy || (uncertain && target!=0 && target!=101))return;
            bool manage=target>100;
            if(target==100 && autoMode=="auto")return;
            busy=true;
            RefreshMode();
            Label("Result").Text=manage?"等待确认任务设置…":target==0?"等待读取阈值…":"等待管理员权限和一次性写入确认…";
            Label("CheckedAt").Text="请保持电源连接";
            try{
                int code=await System.Threading.Tasks.Task.Run(delegate{
                    var info=new System.Diagnostics.ProcessStartInfo(Assembly.GetExecutingAssembly().Location,
                        target==101?"--setup-off":target==102?"--setup-auto":target==103?"--setup-check":target==0?"--fw-read":target==80?"--fw-80":"--fw-100"){UseShellExecute=true,Verb="runas"};
                    using(var child=System.Diagnostics.Process.Start(info)){child.WaitForExit();return child.ExitCode;}
                });
                Label("Result").Text=Setup.Explain(code);
                if(manage)return;
                int kind=code&~65535;
                if(kind==Firmware.Applied || kind==Firmware.Read)uncertain=false;
                else if(code==12 || kind==Firmware.Unconfirmed || code<2 || code>12)uncertain=true;
                if(kind==Firmware.Applied || uncertain){observation=new Observation();warnSent=false;}
            }catch(System.ComponentModel.Win32Exception e){
                Label("Result").Text=e.NativeErrorCode==1223?"权限请求已取消。":"无法启动管理员操作，请重新读取。";
            }catch(Exception){uncertain=true;Label("Result").Text="操作结果未知，请先读取阈值。";}
            finally{
                Label("CheckedAt").Text="上次操作  "+DateTime.Now.ToString("HH:mm:ss");
                busy=false;
                RefreshMode();
                Tick();
            }
        }
        void Restore() {
            w.Show();w.WindowState=WindowState.Normal;if(!smoke)w.Activate();
            if(tray!=null)tray.Visible=false;
        }
        void Hide() {
            try {
                if(tray==null) {
                    menu=new Forms.ContextMenuStrip();
                    menu.Items.Add("打开充电控制",null,delegate{Restore();});
                    menu.Items.Add("退出监测",null,delegate{w.Close();});
                    tray=new Forms.NotifyIcon{Text="无界 · 充电控制", Icon=System.Drawing.SystemIcons.Information,ContextMenuStrip=menu};
                    tray.MouseClick+=delegate(object s,Forms.MouseEventArgs e){if(e.Button==Forms.MouseButtons.Left)Restore();};
                }
                tray.Visible=true;w.Hide();
            }catch(Exception){if(smoke)throw;MessageBox.Show(w,"托盘不可用，请保留窗口。");}
        }
        void Save() {
            var d=new Microsoft.Win32.SaveFileDialog{FileName="Dove4-"+DateTime.Now.ToString("yyyyMMdd-HHmmss")+".csv",Filter="电池记录 (*.csv)|*.csv",DefaultExt=".csv",OverwritePrompt=true};
            if(d.ShowDialog(w)!=true)return;
            try{
                var data=history.Select(x=>x.Csv).ToArray();
                File.WriteAllLines(d.FileName,new[]{"采样时间,电量百分比,外接电源(1为有),电池功率mW(正充负放),状态"}.Concat(data),new UTF8Encoding(true));
            } catch(Exception ex){MessageBox.Show(w,ex.Message,"保存失败");}
        }
        void Paint(Reading x) {
            Label("Time").Text=x.When.ToString("HH:mm:ss")+" 更新";
            Label("Mode").Text=x.Mode;
            Label("Level").Text=x.Level<0?"—":x.Level+"%";
            Label("RateLabel").Text=x.Rate>0?"充电功率":x.Rate<0?"放电功率":"电池功率";
            Label("Watts").Text=x.Watts;
            Label("Advice").Text=observation.Update(x);
            ((Border)w.FindName("Bar")).Width=((Grid)w.FindName("Meter")).ActualWidth*Math.Max(0,x.Level)/100.0;
            Label("Count").Text="已记录 "+history.Count+" 次  ·  每 20 秒";
            if(tray!=null)tray.Text="无界 · "+Label("Level").Text+"  "+x.Mode+"  "+x.Watts;
            Plot(x);
        // The chart shows absolute watts. Keep the sign in the CSV (mW) and
        // break the line at direction changes so the colors stay unambiguous.
        }
        void Plot(Reading last) {
            var canvas=(Canvas)w.FindName("Chart");
            canvas.Children.Clear();
            var list=history.Where(t=>(last.When-t.When).TotalSeconds<=1800).ToList();
            var values=list.Where(t=>t.Rate.HasValue).ToArray();
            double peak=values.Length==0?0:values.Max(t=>Math.Abs(t.Rate.Value)/1000.0);
            double top=Math.Max(5,Math.Ceiling(peak/5)*5);
            double span=Math.Max(60,Math.Ceiling((last.When-list[0].When).TotalSeconds/60)*60);
            Label("Span").Text="近 "+(span/60)+" 分钟";
            Label("Scale").Text="0 – "+top+" W";
            Label("ChartNote").Text=values.Length==0?"暂无功率读数":values.Length==1?"等待下一次采样":"";
            Label("ChartNote").Visibility=values.Length>=2?Visibility.Collapsed:Visibility.Visible;
            if(canvas.ActualWidth<10 || canvas.ActualHeight<10)return;
            var green=ColorBrush("#087B5D");var blue=ColorBrush("#4465A6");var neutral=ColorBrush("#768A88");
            Point prev=new Point();
            Reading previous=null;
            foreach(var v in list){
                if(!v.Rate.HasValue){previous=null;continue;}
                var brush=v.Rate==0?neutral:v.Rate>0?green:blue;
                double y=3+(canvas.ActualHeight-6)*(1-Math.Abs((double)v.Rate.Value)/1000/top);
                double p=3+(canvas.ActualWidth-6)*(1-(last.When-v.When).TotalSeconds/span);
                if(previous!=null && (v.When-previous.When).TotalSeconds<45 && (previous.Rate>=0)==(v.Rate>=0))
                    canvas.Children.Add(new Line{X1=prev.X,Y1=prev.Y,X2=p,Y2=y,Stroke=brush,StrokeThickness=2});
                var dot=new Ellipse{Width=4,Height=4,Fill=brush};
                Canvas.SetLeft(dot,p-2);Canvas.SetTop(dot,y-2);canvas.Children.Add(dot);
                prev=new Point(p,y);previous=v;
            }
        }
        void Tick() {
            Reading x;
            try{x=Power.Read();}catch(Exception){x=new Reading();}
            if(history.Count>0 && history[history.Count-1].When>x.When)history.Clear();
            history.Add(x);history.RemoveAll(z=>(x.When-z.When).TotalHours>=24);
            RefreshMode();Paint(x);
            if(x.AC==false || (x.Level>=0 && x.Level<80))warnSent=false;
            if(observation.Stopped && !busy && !alertOpen && !warnSent && !smoke){
                warnSent=true;
                alertOpen=true;
                try {
                    MessageBox.Show("本轮曾在 80% 以下充电，达到 80% 后连续两分钟读到 0 W。\n这符合停充表现，仍需观察电量是否继续上升。",
                        "无界 · 充电观察",MessageBoxButton.OK,MessageBoxImage.Information,MessageBoxResult.OK,MessageBoxOptions.DefaultDesktopOnly);
                }finally{alertOpen=false;}
            }
        }
        void Run() {
            timer=new DispatcherTimer{Interval=TimeSpan.FromSeconds(20)};
            timer.Tick+=delegate{Tick();};
            w.Loaded+=delegate{timer.Start(); Tick();};
            new Application{ShutdownMode=ShutdownMode.OnExplicitShutdown}.Run(w);
        }
        void Smoke() {
            smoke=true;
            w.Opacity=0; w.ShowInTaskbar=false; w.ShowActivated=false;
            var app=new Application{ShutdownMode=ShutdownMode.OnExplicitShutdown};
            w.Loaded+=delegate {
                w.Dispatcher.BeginInvoke(new Action(delegate {
                    Tick();
                    Hide();
                    if(w.IsVisible || !tray.Visible)throw new Exception("Hide");
                    Restore();
                    if(!w.IsVisible || tray.Visible)throw new Exception("Restore");
                    Hide();
                    w.Close();
                }));
            };
            app.Run(w);
        }
        void RenderTest() {
            Power.Test();
            RefreshMode();
            var root=(FrameworkElement)((ScrollViewer)w.Content).Content;
            root.DataContext=null;
            Action layout=delegate{
                root.Measure(new Size(810,1000));root.Arrange(new Rect(0,0,810,root.DesiredSize.Height));root.UpdateLayout();
            };
            layout();
            history.Add(new Reading());Paint(history.Last());layout();
            if(Label("Watts").Text!="暂无读数" || Label("Advice").Text!="等待插电和有效功率读数") throw new Exception("Unknown data");
            history.Clear();
            var now=DateTimeOffset.Now;
            for(int i=0;i<=90;i++) history.Add(new Reading{When=now.AddSeconds(20*(i-90)),AC=true,Level=80,Rate=(int)(15800+1950*Math.Sin(i*0.31)+240*Math.Cos(i*1.72))});
            Paint(history.Last());layout();
            if(Label("Advice").Text!="80% 时仍有充电功率")throw new Exception("Charge message");
            Label("Time").Text="模拟数据";
            if(root.DesiredSize.Height>665 || Btn("HideTray").ActualWidth<50) throw new Exception("Layout out of range "+root.DesiredSize);
            var bitmap=new RenderTargetBitmap(810,665,96,96,PixelFormats.Pbgra32);
            var frame=new DrawingVisual();
            using(var dc=frame.RenderOpen()){
                dc.DrawRectangle(w.Background,null,new Rect(0,0,810,665));
                dc.DrawRectangle(new VisualBrush(root),null,new Rect(24,18,root.ActualWidth,root.ActualHeight));
            }
            bitmap.Render(frame);var encoder=new PngBitmapEncoder();encoder.Frames.Add(BitmapFrame.Create(bitmap));
            using(var file=File.Create("preview-test.png"))encoder.Save(file);
        }
        [STAThread]
        public static int Main(string[] args) {
            try{
                if(args.Length==1){
                    if(args[0]=="--setup-check")return Setup.Request("check");
                    if(args[0]=="--setup-auto")return Setup.Request("auto");
                    if(args[0]=="--setup-off")return Setup.Request("off");
                    if(args[0]=="--fw-100" && Policy.Mode()!="off" && Policy.Mode()!="check")return 7;
                    if(args[0]=="--fw-read")return Firmware.Run(0);
                    if(args[0]=="--fw-80")return Firmware.Run(80);
                    if(args[0]=="--fw-100")return Firmware.Run(100);
                }
                var app=new PanelApp();
                if(args.Length==1 && args[0]=="--preview"){app.RenderTest();return 0;}
                if(args.Length==1 && args[0]=="--smoke"){app.Smoke();return 0;}
                if(args.Length>0)return 2;
                bool first;
                using(var m=new System.Threading.Mutex(true,@"Local\Dove4Daily80Rev02",out first)){
                    if(!first){MessageBox.Show("充电控制已运行，请查看任务栏或系统托盘。");return 0;}
                    app.Run();
                }
                return 0;
            }catch(Exception ex){
                if(args.Length!=0)Console.Error.WriteLine(ex);
                else MessageBox.Show(ex.Message,"打开无界电池管家失败");
                return 1;
            }
        }
    }
}
