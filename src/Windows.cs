using System;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Text;

namespace Palm {
internal static class Win {
    public const int Move=0x200, Wheel=0x20a, Down=0x20b, Up=0x20c;
    public const int LDown=0x201,LUp=0x202,RDown=0x204,RUp=0x205,MDown=0x207,MUp=0x208;
    public static bool Press(int msg){return msg==Down||msg==MDown||msg==LDown||msg==RDown;}
    public static bool Release(int msg){return msg==Up||msg==MUp||msg==LUp||msg==RUp;}
    public static int MouseButton(int msg,uint data) {
        switch(msg){
            case MDown:case MUp:return Prefs.Middle;
            case LDown:case LUp:return Prefs.Left;
            case RDown:case RUp:return Prefs.Right;
            case Down:case Up:return (data>>16)<=2?(int)(data>>16):0;
            default:return 0;
        }
    }
    public const int Left=1, Right=2, Top=4, Bottom=8;
    [StructLayout(LayoutKind.Sequential)]
    public struct Mouse { public Point pt; public uint data, flags, time; public UIntPtr extra; }
    [StructLayout(LayoutKind.Sequential)]
    struct Rect {
        public int left,top,right,bottom;
        public Rectangle Area { get { return Rectangle.FromLTRB(left,top,right,bottom); } }
    }
    [StructLayout(LayoutKind.Sequential)]
    struct MinMax { public Point reserved,maxSize,maxPos,minTrack,maxTrack; }
    [StructLayout(LayoutKind.Sequential)]
    struct Input {
        public uint type;
        public MouseInput mouse;
    }
    [StructLayout(LayoutKind.Sequential)]
    struct MouseInput { public int x,y; public uint data,flags,time; public UIntPtr extra; }
    public delegate IntPtr HookProc(int code,IntPtr w,IntPtr l);
    [DllImport("user32.dll",SetLastError=true)] public static extern IntPtr SetWindowsHookEx(int id,HookProc proc,IntPtr mod,uint tid);
    [DllImport("user32.dll")] public static extern bool UnhookWindowsHookEx(IntPtr hook);
    [DllImport("user32.dll")] public static extern IntPtr CallNextHookEx(IntPtr h,int code,IntPtr w,IntPtr l);
    [DllImport("kernel32.dll",CharSet=CharSet.Unicode)] public static extern IntPtr GetModuleHandle(string name);
    [DllImport("user32.dll")] public static extern short GetAsyncKeyState(int key);
    [DllImport("user32.dll")] static extern uint SendInput(uint count,Input[] events,int size);
    [DllImport("user32.dll")] public static extern IntPtr WindowFromPoint(Point p);
    [DllImport("user32.dll")] static extern IntPtr GetAncestor(IntPtr h,uint flags);
    [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern int GetClassName(IntPtr h,StringBuilder s,int cap);
    [DllImport("user32.dll",EntryPoint="GetWindowLongW")] static extern int Long(IntPtr h,int index);
    [DllImport("user32.dll")] public static extern bool IsZoomed(IntPtr h);
    [DllImport("user32.dll")] public static extern bool IsIconic(IntPtr h);
    [DllImport("user32.dll")] public static extern bool IsWindowVisible(IntPtr h);
    [DllImport("user32.dll")] public static extern uint GetWindowThreadProcessId(IntPtr h,out uint pid);
    [DllImport("user32.dll")] static extern bool GetWindowRect(IntPtr h,out Rect r);
    [DllImport("dwmapi.dll")] static extern int DwmGetWindowAttribute(IntPtr h,int attr,out Rect r,int size);
    [DllImport("user32.dll")] public static extern bool SetWindowPos(IntPtr h,IntPtr after,int x,int y,int w,int height,uint flags);
    [DllImport("user32.dll")] public static extern bool ShowWindow(IntPtr h,int cmd);
    [DllImport("user32.dll")] public static extern bool IsHungAppWindow(IntPtr h);
    [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern IntPtr SendMessageTimeout(IntPtr h,int msg,IntPtr w,ref MinMax data,uint flags,uint ms,out UIntPtr result);
    [DllImport("user32.dll")] public static extern uint GetDpiForSystem();
    [DllImport("user32.dll")] public static extern int GetSystemMetrics(int index);
    [DllImport("user32.dll")] public static extern bool SetProcessDpiAwarenessContext(IntPtr value);
    [DllImport("user32.dll")] public static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll")] public static extern bool PostMessage(IntPtr h,uint m,IntPtr w,IntPtr l);
    [DllImport("user32.dll",CharSet=CharSet.Unicode)] public static extern uint RegisterWindowMessage(string name);
    public static readonly UIntPtr Marker=new UIntPtr(0x50414c4d);
    public static float Scale {get {return GetDpiForSystem()/96f;}}
    public static bool Tap(int button) {
        if(button<Prefs.X1||button>Prefs.Middle)return false;
        Input[] a=new Input[2];
        for(int i=0;i<2;i++) {
            a[i].mouse.data=button==Prefs.Middle?0u:(uint)button;
            a[i].mouse.flags=(uint)(button==Prefs.Middle?(i==0?0x20:0x40):(i==0?0x80:0x100));
            a[i].mouse.extra=Marker;
        }
        return SendInput(2,a,Marshal.SizeOf(typeof(Input)))==2;
    }
    public static IntPtr At(Point p) { return GetAncestor(WindowFromPoint(p),2); }
    public static Rectangle Bounds(IntPtr h) {Rect r; return GetWindowRect(h,out r)?r.Area:Rectangle.Empty;}
    public static Rectangle Visible(IntPtr h) {
        Rect r;
        return DwmGetWindowAttribute(h,9,out r,16)==0 && r.Area.Width>0 ? r.Area : Bounds(h);
    }
    public static bool CanSize(IntPtr h) { return (Long(h,-16)&0x40000)!=0; }
    [DllImport("kernel32.dll")] static extern IntPtr OpenProcess(uint access,bool inherit,uint pid);
    [DllImport("kernel32.dll",CharSet=CharSet.Unicode)] static extern bool QueryFullProcessImageName(IntPtr process,uint flags,StringBuilder name,ref int size);
    [DllImport("kernel32.dll")] static extern bool CloseHandle(IntPtr handle);
    delegate bool WindowVisitor(IntPtr hwnd,IntPtr data);
    [DllImport("user32.dll")] static extern bool EnumWindows(WindowVisitor visit,IntPtr data);
    [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern int GetWindowTextLength(IntPtr hwnd);
    public static string[] OpenApps(){
        var names=new System.Collections.Generic.SortedSet<string>(StringComparer.OrdinalIgnoreCase);
        uint own;using(var self=System.Diagnostics.Process.GetCurrentProcess())own=(uint)self.Id;
        EnumWindows(delegate(IntPtr h,IntPtr unused){
            if(!IsWindowVisible(h)||GetWindowTextLength(h)==0||(Long(h,-20)&0x80)!=0)return true;
            uint id;GetWindowThreadProcessId(h,out id);
            if(id==own)return true;
            string name=ImageName(h);
            if(name!=null)names.Add(name);
            return true;
        },IntPtr.Zero);
        string[] result=new string[names.Count];names.CopyTo(result);return result;
    }
    public static string ImageName(IntPtr h) {
        uint pid;
        if(GetWindowThreadProcessId(h,out pid)==0)return null;
        IntPtr proc=OpenProcess(0x1000,false,pid);
        if(proc==IntPtr.Zero)return null;
        try {
            int size=1024;
            var name=new StringBuilder(size);
            return QueryFullProcessImageName(proc,0,name,ref size)?System.IO.Path.GetFileName(name.ToString()):null;
        } finally {CloseHandle(proc);}
    }
    public static bool Fullscreen(IntPtr h) {
        if(Ignore(h)||IsIconic(h))return false;
        Rectangle screen=System.Windows.Forms.Screen.FromHandle(h).Bounds;
        Rectangle rect=Visible(h);
        // A normal maximized window can extend beyond the screen with its invisible borders.
        bool caption=(Long(h,-16)&0x00c00000)==0x00c00000;
        return rect.Contains(screen) && !(caption && IsZoomed(h));
    }
    public static bool Ignore(IntPtr h) {
        if(h==IntPtr.Zero || !IsWindowVisible(h) || IsIconic(h)) return true;
        StringBuilder s=new StringBuilder(256);
        GetClassName(h,s,s.Capacity);
        switch(s.ToString()) {
            case "Progman": case "WorkerW": case "Shell_TrayWnd": case "Shell_SecondaryTrayWnd":
            case "#32768": case "tooltips_class32": case "Windows.UI.Core.CoreWindow":
            case "XamlExplorerHostIslandWindow": return true;
        }
        if((Long(h,-20)&0x08000000)!=0) return true;
        return false;
    }
    public static Size Minimum(IntPtr h) {
        MinMax mm=new MinMax();
        mm.minTrack=new Point(GetSystemMetrics(34),GetSystemMetrics(35));
        mm.maxTrack=new Point(GetSystemMetrics(59),GetSystemMetrics(60));
        UIntPtr result;
        SendMessageTimeout(h,0x24,IntPtr.Zero,ref mm,2,35,out result);
        return new Size(Math.Max(64,Math.Min(32000,mm.minTrack.X)),Math.Max(48,Math.Min(32000,mm.minTrack.Y)));
    }
    public static bool Place(IntPtr h,Rectangle r) {
        // Keep the target below any windows which were already above it.
        return SetWindowPos(h,IntPtr.Zero,r.X,r.Y,r.Width,r.Height,0x14|0x200|0x4000);
    }
}
}
