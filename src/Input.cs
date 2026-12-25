using System;
using System.ComponentModel;
using System.Drawing;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using System.IO;
using System.Collections.Generic;

namespace Palm {
internal static class Lang {
    public static bool Chinese=System.Globalization.CultureInfo.CurrentUICulture.TwoLetterISOLanguageName=="zh";
    public static string T(string zh,string en) {return Chinese?zh:en;}
    public static string Name {get{return T("随手调窗","GrabResize");}}
}
internal sealed class Prefs {
    public const int X1=1,X2=2,Middle=3,Left=4,Right=5;
    public int Button=X1;
    public Keys Chord=Keys.None;
    public bool Zones,NoTap,Paused,Editing,SkipFullscreen=true;
    public HashSet<string> Excluded=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
    public static string ButtonName(int b) {
        switch(b){
            case X1:return Lang.T("后退键","Back");
            case X2:return Lang.T("前进键","Forward");
            case Middle:return Lang.T("中键","Middle");
            case Left:return Lang.T("左键","Left");
            default:return Lang.T("右键","Right");
        }
    }
    public static bool ValidChord(Keys k) {
        if((k & ~(Keys.Control|Keys.Shift|Keys.Alt|Keys.KeyCode))!=0)return false;
        Keys v=k&Keys.KeyCode;
        return (v==Keys.None && k!=Keys.None) || (v>=Keys.A&&v<=Keys.Z) ||
            (v>=Keys.F1&&v<=Keys.F24) || (v>=Keys.D0&&v<=Keys.D9) ||
            (v>=Keys.NumPad0&&v<=Keys.NumPad9) || v==Keys.Space;
    }
    public static string FormatKeys(Keys k) {
        string s="";
        if((k&Keys.Control)!=0)s+="Ctrl+";
        if((k&Keys.Alt)!=0)s+="Alt+";
        if((k&Keys.Shift)!=0)s+="Shift+";
        Keys v=k&Keys.KeyCode;
        if(v!=Keys.None)s+=v>=Keys.D0&&v<=Keys.D9?((int)v-(int)Keys.D0).ToString():v.ToString();
        return s.TrimEnd('+');
    }
    public string KeyName {get{return ButtonName(Button);}}
    public string Trigger {get{
        string mouse=Button<=2?"X"+Button:KeyName;
        return Chord==Keys.None?(Lang.Chinese?KeyName:mouse):FormatKeys(Chord)+"+"+mouse;
    }}
    public static bool Held(Keys k,Func<int,bool> down) {
        int v=(int)(k&Keys.KeyCode);
        return ((k&Keys.Control)==0||down(17))&&((k&Keys.Alt)==0||down(18))&&
               ((k&Keys.Shift)==0||down(16))&&(v==0||down(v));
    }
    public static string Normalize(string name) {
        string v=name.Trim();
        if(v.Length==0||v.Length>255||v.IndexOfAny(Path.GetInvalidFileNameChars())>=0)return null;
        if(!v.EndsWith(".exe",StringComparison.OrdinalIgnoreCase))v+=".exe";
        return v.Length<=4||v.Length>255?null:v;
    }
    public bool Blocked(IntPtr h) {
        if(h==IntPtr.Zero)return false;
        if(SkipFullscreen && Win.Fullscreen(h))return true;
        return Excluded.Count!=0 && Excluded.Contains(Win.ImageName(h));
    }
    public bool Bypass(IntPtr target,IntPtr foreground) {
        return Blocked(target)||(target!=foreground&&Blocked(foreground));
    }
    static string PathName {get{return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"随手调窗","options.txt");}}
    readonly string path;
    public Prefs():this(PathName) {}
    internal Prefs(string file) {
        path=file;
        try {
            string[] lines=File.ReadAllLines(path);
            if(Array.IndexOf(lines,"language=en")>=0)Lang.Chinese=false;
            if(Array.IndexOf(lines,"language=zh")>=0)Lang.Chinese=true;
            int button=X1,key=0;
            foreach(string line in lines){
                if(line.StartsWith("button="))int.TryParse(line.Substring(7),out button);
                if(line.StartsWith("chord="))int.TryParse(line.Substring(6),out key);
                if(line.StartsWith("exclude=")){
                    string name=Normalize(line.Substring(8));
                    if(name!=null)Excluded.Add(name);
                }
            }
            // Never claim a primary button unless a valid keyboard chord was saved.
            if(button>=X1 && button<=Right && (ValidChord((Keys)key)||(button<=Middle&&key==0))){
                Button=button;Chord=(Keys)key;
            }
            SkipFullscreen=Array.IndexOf(lines,"fullscreen=False")<0;
            Zones=Array.IndexOf(lines,"zones=True")>=0;
            NoTap=Array.IndexOf(lines,"noTap=True")>=0;
        } catch(IOException){} catch(UnauthorizedAccessException){}
    }
    public bool Save() {
        try {
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            var options=new List<string>{"button="+Button,"chord="+(int)Chord,"zones="+Zones,
                "noTap="+NoTap,"language="+Lang.T("zh","en"),"fullscreen="+SkipFullscreen};
            foreach(string item in Excluded)options.Add("exclude="+item);
            File.WriteAllLines(path,options);
            return true;
        }catch(IOException){}catch(UnauthorizedAccessException){}
        return false;
    }
}
internal sealed class Gesture {
    public Point Start,Latest;
    public int Button,Scroll;
    public IntPtr Target,Foreground;
    public bool Drag,Done,Cancel,Zones,NoTap,Scrolled;
    public uint DownTime,UpTime;
    public long Started=Stopwatch.GetTimestamp();
    public Resize Job;
    public double Age {get{return (Stopwatch.GetTimestamp()-Started)*1000.0/Stopwatch.Frequency;}}
    public void Feed(Point p,int wheel,int threshold) {
        Latest=p;
        int x=p.X-Start.X,y=p.Y-Start.Y;
        if(wheel!=0){Scrolled=true;Scroll+=wheel;}
        if(Scrolled || x*x+y*y>=threshold*threshold)Drag=true;
    }
    public bool Click {get{return Done&&!Drag&&!Cancel&&!NoTap&&unchecked(UpTime-DownTime)<470;}}
}
internal sealed class Controller:IDisposable {
    readonly Win.HookProc callback;
    readonly Prefs prefs;
    readonly History history;
    readonly Control dispatch;
    readonly Action<Point,string> hint;
    readonly Action hide;
    readonly Action<int> tap;
    readonly int threshold;
    IntPtr hook;
    Gesture active;
    readonly Timer timer=new Timer();
    bool disposed;
    public event Action Resized;
    public Controller(Control control,Prefs settings,History undo,Action<Point,string> show,Action clear,Action<int> click) {
        dispatch=control;prefs=settings;history=undo;hint=show;hide=clear;tap=click;
        threshold=Math.Max(5,(int)Math.Round(5*Win.Scale));
        callback=Filter;
        timer.Interval=10;timer.Tick+=Tick;
    }
    public void Install() {
        hook=Win.SetWindowsHookEx(14,callback,Win.GetModuleHandle(null),0);
        if(hook==IntPtr.Zero)throw new Win32Exception();
    }
    IntPtr Filter(int code,IntPtr w,IntPtr l) {
        int msg=(int)w;
        if(code>=0 && !disposed && (active!=null || (Win.Press(msg)&&!prefs.Paused&&!prefs.Editing))) {
            try {
                Win.Mouse m=(Win.Mouse)Marshal.PtrToStructure(l,typeof(Win.Mouse));
                if(m.extra!=Win.Marker && Route(msg,m))return (IntPtr)1;
            }catch(Exception) {Abort();}
        }
        return Win.CallNextHookEx(hook,code,w,l);
    }
    internal Func<int,bool> KeyDown=delegate(int key){return Win.GetAsyncKeyState(key)<0;};
    internal bool Route(int msg,Win.Mouse m) {
        int button=Win.MouseButton(msg,m.data);
        Gesture g=active;
        if(g==null) {
            if(!Win.Press(msg)||prefs.Paused||prefs.Editing||button!=prefs.Button)return false;
            if(prefs.Chord==Keys.None ? button>=Prefs.Left : !Prefs.Held(prefs.Chord,KeyDown))return false;
            IntPtr h=Win.At(m.pt);
            IntPtr foreground=Win.GetForegroundWindow();
            if(Win.Ignore(h)||prefs.Bypass(h,foreground))return false;
            active=new Gesture{Start=m.pt,Latest=m.pt,Target=h,Foreground=foreground,Button=button,DownTime=m.time,Zones=prefs.Zones,NoTap=prefs.NoTap||button>=Prefs.Left};
            timer.Start();return true;
        }
        if(Win.Press(msg)&&button==g.Button)return true;
        if(Win.Release(msg)&&button==g.Button) {
            g.Feed(m.pt,0,threshold);g.Done=true;g.UpTime=m.time;
            active=null;timer.Stop();
            dispatch.BeginInvoke((Action)delegate {Finish(g);});
            return true;
        }
        if(msg==Win.Wheel && (g.Cancel || LostFocus(g)))return false;
        if(msg==Win.Move || msg==Win.Wheel) {
            if(!g.Cancel)g.Feed(m.pt,msg==Win.Wheel?unchecked((short)(m.data>>16)):0,threshold);
            return msg==Win.Wheel;
        }
        return false;
    }
    // Avoid repeated process lookups inside the mouse hook. Recheck when focus changes.
    bool LostFocus(Gesture g) {
        IntPtr current=Win.GetForegroundWindow();
        if(g.Foreground==current)return false;
        g.Foreground=current;
        if(!prefs.Blocked(current))return false;
        g.Cancel=true;
        if(g.Job!=null){g.Job.Finish(history,true);g.Job=null;}
        hide();return true;
    }
    void Tick(object sender,EventArgs e) {
        Gesture g=active;
        if(g==null)return;
        if(g.Age>90000) {Abort();return;}
        if(g.Cancel||LostFocus(g))return;
        if(Win.GetAsyncKeyState(27)<0||prefs.Paused){
            g.Cancel=true;
            if(g.Job!=null){g.Job.Finish(history,true);g.Job=null;}hide();return;
        }
        if(g.Drag) Apply(g,true);
        else if(g.Age>=470) hint(g.Latest,Lang.T("拖动调大小  ·  滚轮等比缩放","Drag to resize  ·  Scroll to zoom"));
    }
    void Apply(Gesture g,bool show) {
        if(g.Job==null)g.Job=new Resize(g.Target,g.Start,g.Zones);
        int delta=g.Scroll;g.Scroll=0;
        g.Job.Update(g.Latest,delta,(prefs.Chord&Keys.Shift)==0&&KeyDown(16));
        if(show)hint(g.Latest,g.Job.Label);
    }
    void Finish(Gesture g) {
        if(disposed)return;
        hide();
        if(g.Cancel||LostFocus(g))return;
        if(g.Drag){
            Apply(g,false);g.Job.Finish(history,false);
            if(Resized!=null)Resized();
        }else if(g.Click&&Win.At(g.Latest)==g.Target)tap(g.Button);
    }
    void Abort() {
        timer.Stop();Gesture g=active;active=null;hide();
        if(g!=null && g.Job!=null)g.Job.Finish(history,false);
    }
    public void Dispose() {
        disposed=true;
        if(hook!=IntPtr.Zero)Win.UnhookWindowsHookEx(hook);
        Abort();timer.Dispose();
    }
}
}
