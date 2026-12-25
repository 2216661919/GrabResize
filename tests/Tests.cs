using System;
using System.Drawing;
using System.Windows.Forms;
using System.Runtime.InteropServices;
using System.Threading;
using System.IO;
namespace Palm {
internal class Tests {
    [DllImport("user32.dll",CharSet=CharSet.Unicode,SetLastError=true)] static extern IntPtr CreateDesktop(string name,IntPtr device,IntPtr devmode,int flags,uint access,IntPtr sa);
    [DllImport("user32.dll",SetLastError=true)] static extern bool SetThreadDesktop(IntPtr h);
    [DllImport("user32.dll")] static extern bool CloseDesktop(IntPtr h);
    static int count;
    static void Check(bool ok,string name) {
        Console.WriteLine((ok?"PASS ":"FAIL ")+name);if(!ok)throw new Exception(name);count++;
    }
    static Win.Mouse Event(Point p,int b,uint t) {return new Win.Mouse {pt=p,data=unchecked((uint)(b<<16)),time=t};}
    static void Pump(int ms=45) {
        for(int i=0;i<ms;i+=5){Application.DoEvents();Thread.Sleep(5);}
    }
    static IntPtr testDesktop;
    static void OtherThread() {
        IntPtr h=IntPtr.Zero;
        var ready=new ManualResetEvent(false);
        var stop=new ManualResetEvent(false);
        var thread=new Thread((ThreadStart)delegate {
            if(!SetThreadDesktop(testDesktop)){ready.Set();return;}
            using(Form f=new Form()){
                f.StartPosition=FormStartPosition.Manual;
                f.Bounds=new Rectangle(400,400,900,580);
                f.MinimumSize=new Size(440,310);
                f.Show();h=f.Handle;ready.Set();
                while(!stop.WaitOne(5))Application.DoEvents();
            }
        });
        thread.IsBackground=true;thread.Start();
        try{
            Check(ready.WaitOne(3000)&&h!=IntPtr.Zero,"second UI thread");
            Pump();Rectangle r=Win.Bounds(h);
            var p=new Point(560,480);
            Check(Win.At(p)==h,"foreign thread hit test");
            Check(Win.Minimum(h).Width==440,"thread min constraints");
            var resize=new Resize(h,p,false);
            resize.Update(new Point(650,600),0,false);Pump(80);
            Check(Win.Bounds(h)==new Rectangle(r.X,r.Y,r.Width+90,r.Height+120),"async resize");
            resize.Finish(new History(),true);Pump(80);
            Check(Win.Bounds(h)==r,"async restore");
            var z=new Resize(h,p,false);
            z.Update(p,-120,false);Pump();z.Update(new Point(590,510),120,false);Pump();
            Check(Win.Bounds(h)==r,"wheel reverse with cursor drift");
        }finally{stop.Set();thread.Join(2000);}
    }
    static void Preview(Form f,string name) {
        f.StartPosition=FormStartPosition.Manual;
        f.Location=new Point(20,20);f.Show();Pump();
        using(Bitmap image=new Bitmap(f.ClientSize.Width,f.ClientSize.Height)){
            using(Graphics g=Graphics.FromImage(image)){
                using(Bitmap whole=new Bitmap(f.Width,f.Height)){
                    f.DrawToBitmap(whole,new Rectangle(Point.Empty,f.Size));
                    Point offset=f.PointToScreen(Point.Empty);
                    g.DrawImageUnscaled(whole,f.Left-offset.X,f.Top-offset.Y);
                }
            }
            image.Save(@"..\out\"+name+".png");
        }
    }
    static void OptionsTests(Prefs prefs,string file) {
        string folder=Path.Combine(Path.GetTempPath(),"GrabResize-"+Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(folder);
        try {
            string exe=Application.ExecutablePath;
            var login=new Startup(folder,exe);
            Check(!login.Enabled&&!login.Previous,"no default login entry");
            login.Set(true);
            Check(login.Enabled&&File.Exists(Path.Combine(folder,"GrabResize.lnk")),"create isolated login shortcut");
            var second=new Startup(folder,exe);
            Check(second.Enabled,"read login shortcut");
            second.Set(false);
            Check(Directory.GetFiles(folder).Length==0,"remove login shortcut");
            string old=Path.Combine(folder,"随手调窗.lnk");
            new Startup(folder,Path.Combine(folder,"随手调窗.exe")).Set(true);
            File.Move(Path.Combine(folder,"GrabResize.lnk"),old);
            var migration=new Startup(folder,exe);
            Check(migration.Previous&&!migration.Enabled,"existing earlier version detected");
            migration.Set(true);
            Check(migration.Enabled&&Directory.GetFiles(folder).Length==1,"switch existing link in place");
            migration.Set(false);
            using(var dlg=new OptionsDialog(prefs,folder)){
                Preview(dlg,"options-zh");
                dlg.Append("Example.exe");dlg.Append("example.exe");
                Check(Array.IndexOf(Win.OpenApps(),"Tests.exe")<0,"picker excludes itself");
                ((Button)dlg.AcceptButton).PerformClick();
                Check(prefs.Excluded.Count==1&&prefs.Excluded.Contains("example.exe"),"picker deduplication and save");
                prefs.Excluded.Clear();
            }
            using(var dlg=new BindingDialog(prefs)){
                Preview(dlg,"binding-zh");
                dlg.SetChord(Keys.Control|Keys.Alt|Keys.D3);
                ((Button)dlg.AcceptButton).PerformClick();
                Check(prefs.Trigger=="Ctrl+Alt+3+左键","custom binding saved");
                prefs.Chord=Keys.None;prefs.Button=1;
            }
            Lang.Chinese=false;
            using(var dlg=new OptionsDialog(prefs,folder))Preview(dlg,"options-en");
            using(var dlg=new BindingDialog(prefs))Preview(dlg,"binding-en");
        } finally {
            foreach(string name in new[]{"GrabResize.lnk","随手调窗.lnk"}) File.Delete(Path.Combine(folder,name));
            Directory.Delete(folder);
        }
        Check(Prefs.Normalize("  Demo Game  ")=="Demo Game.exe"&&Prefs.Normalize("*.exe")==null&&Prefs.Normalize(@"x:\game.exe")==null,"normalize blacklist names");
        prefs.Excluded.Add("Game.exe");prefs.Excluded.Add("GAME.EXE");
        prefs.Chord=Keys.Control|Keys.Alt|Keys.F7;prefs.Button=Prefs.Left;prefs.SkipFullscreen=false;
        prefs.Save();var fresh=new Prefs(file);
        Check(!fresh.SkipFullscreen&&fresh.Excluded.Count==1&&fresh.Excluded.Contains("game.exe")&&fresh.Trigger=="Ctrl+Alt+F7+Left","persist gesture and exclusions");
        File.WriteAllLines(file,new[]{"button=4","chord=0"});
        Check(new Prefs(file).Button==Prefs.X1,"never bind bare left click");
        Check(!Prefs.ValidChord(Keys.Escape)&&!Prefs.ValidChord(Keys.LWin)&&Prefs.ValidChord(Keys.Alt),"validate chord");
        File.Delete(file);prefs.Chord=Keys.None;prefs.Button=1;prefs.SkipFullscreen=true;
        prefs.Excluded.Clear();Lang.Chinese=true;
    }
    static void Run(){
        Win.SetProcessDpiAwarenessContext((IntPtr)(-4));
        Application.EnableVisualStyles();
        Console.WriteLine("DPI: "+Win.GetDpiForSystem());
        string file=System.IO.Path.Combine(System.IO.Path.GetTempPath(),Guid.NewGuid()+".txt");
        Lang.Chinese=true;
        System.IO.File.WriteAllLines(file,new[]{"button=2","zones=True","noTap=True"});
        var prefs=new Prefs(file);
        Check(prefs.Button==2&&prefs.Zones&&prefs.NoTap&&Lang.Chinese,"legacy settings");
        prefs.Button=1;prefs.Zones=prefs.NoTap=false;
        var history=new History();
        using(PanelWindow panel=new PanelWindow(prefs,delegate{},delegate{},delegate{},history)) {
            panel.Show();Pump();
            using(Bitmap b=new Bitmap(panel.Width,panel.Height)){
                panel.DrawToBitmap(b,panel.ClientRectangle);b.Save(@"..\out\zh.png");
                panel.Choose(10);
                Check(panel.Text=="GrabResize · Settings"&&prefs.KeyName=="Back","switch to English");
                panel.DrawToBitmap(b,panel.ClientRectangle);b.Save(@"..\out\en.png");
                panel.Choose(11);
                Check(prefs.Button==Prefs.Middle&&prefs.Trigger=="Middle","middle selected in settings");
                panel.Choose(2);panel.Choose(4);panel.Choose(6);panel.Choose(7);
                Check(prefs.Save(),"save to isolated profile");
                Lang.Chinese=true;
                var copy=new Prefs(file);
                Check(!Lang.Chinese&&copy.Zones&&copy.NoTap&&copy.KeyName=="Forward"&&!copy.Paused,"language and preferences restored");
                panel.DrawToBitmap(b,panel.ClientRectangle);b.Save(@"..\out\zones.png");
                panel.Choose(1);panel.Choose(3);panel.Choose(5);panel.Choose(7);panel.Choose(10);
                Check(panel.Text=="随手调窗 · 设置"&&prefs.KeyName=="后退键","switch back");
                System.IO.File.Delete(file);
            }
        }
        OptionsTests(prefs,file);
        using(Practice sample=new Practice(prefs)){
            sample.Show();Pump();
            Lang.Chinese=false;sample.UpdateTitle();
            Check(sample.Text=="GrabResize · Practice","open practice switches language");
            sample.Size=sample.MinimumSize;
            using(Bitmap view=new Bitmap(sample.Width,sample.Height)) {
                sample.DrawToBitmap(view,sample.ClientRectangle);
                view.Save(@"..\out\practice.png");
            }
            Lang.Chinese=true;
        }
        var rect=new Rectangle(200,200,900,600);
        var area=new Rectangle(0,0,1920,1080);
        var min=new Size(250,160);
        Check(Geometry.Edges(rect,new Point(210,233),false)==10,"anywhere bottom-right");
        Check(Geometry.Edges(rect,new Point(210,233),true)==5,"top-left");
        Check(Geometry.Edges(rect,new Point(660,233),true)==4,"top only");
        Check(Geometry.Stretch(rect,area,min,5,80,70)==new Rectangle(280,270,820,530),"opposite corner anchored");
        Check(Geometry.Stretch(rect,area,min,10,-1000,-1000).Size==min,"min track");
        Check(Geometry.Stretch(rect,area,min,10,2000,2000).Bottom==1080,"work area");
        Check(Geometry.Zoom(rect,area,min,new Point(650,500),0.8)==new Rectangle(290,260,720,480),"pointer zoom");
        using(Form a=new Form())using(Form b=new Form())using(Dispatcher d=new Dispatcher())using(Hint hint=new Hint()) {
            a.StartPosition=b.StartPosition=FormStartPosition.Manual;
            a.Text="test A";b.Text="test B";a.Bounds=rect;b.Bounds=new Rectangle(500,250,900,650);
            a.MinimumSize=new Size(320,240);
            a.Show();b.Show();Pump(100);
            IntPtr h=a.Handle,k=b.Handle;
            Point p=new Point(390,380),q=new Point(660,420);
            Check(Win.At(p)==h&&Win.At(q)==k,"overlap precondition");
            int clicks=0;
            using(Controller c=new Controller(d,prefs,history,hint.Present,hint.Hide,delegate(int n){clicks+=n;})){
                c.Install();
                Check(Win.ImageName(h).Equals("Tests.exe",StringComparison.OrdinalIgnoreCase),"query image name");
                prefs.Excluded.Add("TESTS.EXE");
                Check(!c.Route(Win.Down,Event(p,1,2))&&!c.Route(Win.Up,Event(p,1,3)),"excluded process receives side click");
                Check(prefs.Bypass(IntPtr.Zero,h)&&prefs.Bypass(h,IntPtr.Zero),"check foreground and target");
                prefs.Excluded.Clear();
                using(var game=new Form()){
                    game.FormBorderStyle=FormBorderStyle.None;
                    game.StartPosition=FormStartPosition.Manual;
                    game.Bounds=Screen.FromHandle(h).Bounds;
                    game.Show();Pump();
                    Check(Win.Fullscreen(game.Handle)&&prefs.Bypass(h,game.Handle),"foreground full-screen guard");
                    Check(!c.Route(Win.Down,Event(p,1,5))&&!c.Route(Win.Wheel,Event(p,120,6)),"full screen passes mouse input through");
                    prefs.SkipFullscreen=false;
                    Check(!prefs.Bypass(game.Handle,game.Handle),"disable guard");
                    prefs.SkipFullscreen=true;
                }
                Pump();
                Check(!Win.Fullscreen(h),"ordinary window allowed");
                prefs.Button=Prefs.Middle;
                Check(c.Route(Win.MDown,Event(p,0,5))&&c.Route(Win.MUp,Event(p,0,6)),"middle click captured");
                Pump();Check(clicks==3,"middle click callback");clicks=0;
                Rectangle initial=Win.Bounds(h);
                c.Route(Win.MDown,Event(p,0,7));c.Route(Win.Move,Event(q,0,8));c.Route(Win.MUp,Event(q,0,9));Pump();
                Check(Win.Bounds(h).Width==initial.Width+270&&clicks==0,"middle resize without click");history.Undo();
                prefs.Button=Prefs.Left;prefs.Chord=Keys.Alt;
                c.KeyDown=delegate(int v){return false;};
                Check(!c.Route(Win.LDown,Event(p,0,10)),"unmodified left passes through");
                c.KeyDown=delegate(int v){return v==18;};
                Check(c.Route(Win.LDown,Event(p,0,11)),"custom Alt plus left");
                c.KeyDown=delegate(int v){return false;};
                Check(c.Route(Win.LUp,Event(q,0,12)),"release mouse after modifier");
                Pump();Check(Win.Bounds(h).Width==initial.Width+270,"custom drag applied");history.Undo();
                prefs.Button=Prefs.Right;prefs.Chord=Keys.Control|Keys.F7;
                c.KeyDown=delegate(int v){return v==17;};
                Check(!c.Route(Win.RDown,Event(p,0,13)),"partial chord passes through");
                c.KeyDown=delegate(int v){return v==17||v==(int)Keys.F7;};
                Check(c.Route(Win.RDown,Event(p,0,14))&&c.Route(Win.Wheel,Event(p,-120,15))&&c.Route(Win.RUp,Event(p,0,16)),"custom wheel");
                Pump();Check(Win.Bounds(h).Width<initial.Width,"custom zoom applied");history.Undo();
                prefs.Button=1;prefs.Chord=Keys.None;
                c.KeyDown=delegate(int v){return false;};
                Check(!c.Route(Win.Down,Event(p,2,5)),"other button passes through");
                Check(c.Route(Win.Down,Event(p,1,50))&&c.Route(Win.Up,Event(p,1,110)),"intercept side tap");
                Pump();Check(clicks==1,"single back callback");
                c.Route(Win.Down,Event(p,1,150));c.Route(Win.Up,Event(p,1,850));Pump();
                Check(clicks==1,"no back on long hold");
                prefs.NoTap=true;
                c.Route(Win.Down,Event(p,1,900));c.Route(Win.Up,Event(p,1,990));Pump();
                Check(clicks==1,"tap disabled");prefs.NoTap=false;
                Rectangle before=Win.Bounds(h),other=Win.Bounds(k);
                Console.WriteLine("raw "+before+" visible "+Win.Visible(h)+" minimum "+Win.Minimum(h));
                Check(c.Route(Win.Down,Event(p,1,1100)),"drag start");
                c.Route(Win.Move,Event(q,0,1200));Pump(100);
                Console.WriteLine("dragged "+Win.Bounds(h));
                Check(Win.Bounds(h).Width==before.Width+270 && Win.Bounds(h).Height==before.Height+40,"live resize across other window");
                Check(hint.Visible,"non-activating readout");
                c.Route(Win.Up,Event(q,1,1400));Pump();
                Check(!hint.Visible && Win.Bounds(k)==other && Win.At(q)==k,"stack order and neighbor intact");
                Check(clicks==1,"drag never triggers back");
                Check(history.Undo()&&Win.Bounds(h)==before,"undo");
                c.Route(Win.Down,Event(p,1,1500));c.Route(Win.Wheel,Event(p,-120,1520));c.Route(Win.Up,Event(p,1,1580));Pump();
                Check(Win.Bounds(h).Width<before.Width && Win.Bounds(h).Height<before.Height && clicks==1,"wheel shrink");
                history.Undo();
                c.Route(Win.Down,Event(p,1,1600));c.Route(Win.Move,Event(q,0,1620));c.Route(Win.Up,Event(p,1,1700));Pump();
                Check(clicks==1&&Win.Bounds(h)==before,"return to origin without click");
                prefs.Paused=true;Check(!c.Route(Win.Down,Event(p,1,1800)),"pause");prefs.Paused=false;
                prefs.Button=2;Check(!c.Route(Win.Down,Event(p,1,1810))&&c.Route(Win.Down,Event(p,2,1810)),"switch to X2");
                c.Route(Win.Up,Event(p,2,1860));Pump();Check(clicks==3,"X2 tap");
                var limited=new History();
                for(int i=0;i<18;i++)limited.Add(new Snapshot(h));
                for(int i=0;i<16;i++)limited.Undo();
                Check(!limited.Available&&!limited.Undo(),"16-step undo limit");
                var fine=new Resize(h,p,false);
                fine.Update(new Point(p.X+50,p.Y+20),0,true);
                Check(Win.Bounds(h).Width==before.Width+10 && Win.Bounds(h).Height==before.Height+4,"fine drag");
                fine.Finish(history,true);Check(Win.Bounds(h)==before,"cancel");
                var reversible=new Resize(h,p,false);
                reversible.Update(p,-120,false);reversible.Update(p,120,false);
                reversible.Finish(limited,false);
                Check(!limited.Available,"no undo entry after reversing zoom");
                var mixed=new Resize(h,p,false);
                mixed.Update(new Point(p.X+80,p.Y+40),0,false);
                var dragged=mixed.Requested;
                mixed.Update(p,-120,false);
                Check(Math.Abs(mixed.Requested.Width-dragged.Width/1.05)<1,"wheel continues from drag");
                mixed.Finish(history,true);
                b.FormBorderStyle=FormBorderStyle.FixedDialog;
                var blocked=new Resize(b.Handle,q,false);Check(blocked.Note!=null,"fixed dialog");
                a.WindowState=FormWindowState.Maximized;Pump(100);
                Check(Win.IsZoomed(h),"maximized precondition");
                Check(!Win.Fullscreen(h),"standard maximized window allowed");
                var max=new Resize(h,p,false);
                max.Update(new Point(p.X-190,p.Y-160),0,false);Pump();
                Console.WriteLine("after restore "+Win.Bounds(h)+" "+Win.Visible(h)+" expected "+max.Requested);
                Check(!Win.IsZoomed(h)&&Math.Abs(Win.Visible(h).Width-max.Requested.Width)<35,"resize from maximized");
                max.Finish(history,false);history.Undo();Pump();Check(Win.IsZoomed(h),"undo restores maximized");
            }
        }
        OtherThread();Console.WriteLine(count+" passed");
    }
    static int Main(){
        IntPtr desk=CreateDesktop("PalmTests"+Guid.NewGuid().ToString("N"),IntPtr.Zero,IntPtr.Zero,0,0x1ff,IntPtr.Zero);
        if(desk==IntPtr.Zero){Console.WriteLine("desktop creation failed");return 2;}
        testDesktop=desk;int result=0;
        Thread t=new Thread((ThreadStart)delegate{
            try {if(!SetThreadDesktop(desk))throw new Exception("desktop "+Marshal.GetLastWin32Error());Run();}
            catch(Exception e){Console.WriteLine(e);result=1;}
        });
        t.Start();t.Join();CloseDesktop(desk);return result;
    }
}
}
