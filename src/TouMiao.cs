using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.Windows.Forms;
using System.Runtime.InteropServices;
using System.Reflection;
using System.Threading.Tasks;
using Windows.Media.Control;
using Windows.Media;
using Manager = Windows.Media.Control.GlobalSystemMediaTransportControlsSessionManager;
using Status = Windows.Media.Control.GlobalSystemMediaTransportControlsSessionPlaybackStatus;

// Keyboard hand split and idle timing adapted from KuroCat 1.4.6 InputEngine, KeyMap and CatPhysics.
partial class TouMiao : Form {
    [DllImport("kernel32.dll", CharSet=CharSet.Unicode)]
    static extern int GetPrivateProfileInt(string section,string key,int fallback,string path);
    static int Option(string name,int fallback,int min,int max){
        string path=System.IO.Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"TouMiao.ini");
        int value=GetPrivateProfileInt("TouMiao",name,fallback,path);
        return value>=min && value<=max?value:fallback;
    }
    readonly int sleepMs=Option("SleepSeconds",45,25,3600)*1000;
    readonly int huntMs=Option("HuntDelayMs",600,300,1400);
    readonly bool detectMusic=Option("Music",1,0,1)==1;
    [StructLayout(LayoutKind.Sequential)]
    struct Device { public ushort page, usage; public uint flags; public IntPtr target; }
    [StructLayout(LayoutKind.Sequential)]
    struct Blend { public byte op, flags, alpha, format; }
    [DllImport("user32.dll")] static extern bool RegisterRawInputDevices(Device[] devices, uint count, uint size);
    [DllImport("user32.dll")] static extern uint GetRawInputData(IntPtr h, uint cmd, IntPtr data, ref uint size, uint header);
    [DllImport("user32.dll")] static extern bool UpdateLayeredWindow(IntPtr h,IntPtr dst,ref Point pos,ref Size size,IntPtr src,ref Point zero,uint key,ref Blend blend,uint flags);
    [DllImport("gdi32.dll")] static extern IntPtr CreateCompatibleDC(IntPtr dc);
    [DllImport("gdi32.dll")] static extern IntPtr SelectObject(IntPtr dc,IntPtr obj);
    [DllImport("gdi32.dll")] static extern bool DeleteObject(IntPtr obj);
    [DllImport("gdi32.dll")] static extern bool DeleteDC(IntPtr dc);
    [DllImport("kernel32.dll")] static extern ulong GetTickCount64();
    const int W=192,H=208;
    readonly Bitmap sheet = new Bitmap(Assembly.GetExecutingAssembly().GetManifestResourceStream("actions.png"));
    readonly Timer timer = new Timer {Interval=40};
    readonly IntPtr buffer = Marshal.AllocHGlobal(128);
    long lastInput=Now, lastTap=-2000, burstStart=-2000, wave=-2000;
    int taps, paw, previous=-1;
    bool music, mediaAvailable, dragging;
    Point grip;
    Manager manager;
    static long Now {get{return (long)GetTickCount64();}}
    protected override CreateParams CreateParams {
        get {var p=base.CreateParams; p.ExStyle|=0x80000|0x80|0x08000000;return p;}
    }
    TouMiao(){
        Text="偷瞄 · KuroCat";
        FormBorderStyle=FormBorderStyle.None;
        ShowInTaskbar=false;
        TopMost=true;
        StartPosition=FormStartPosition.Manual;
        var area=Screen.PrimaryScreen.WorkingArea;
        Bounds=new Rectangle(area.Right-W-32,area.Bottom-H-12,W,H);
        var menu=new ContextMenuStrip();
        menu.Items.Add("挥爪",null,(s,e)=>wave=Now);
        menu.Items.Add("预览扑光标",null,(s,e)=>{Activity(Now,true);hunting=true;anchor=PointToClient(Cursor.Position);caught=Now;});
        menu.Items.Add("预览掀耳机",null,(s,e)=>{Activity(Now,true);listen=Now;});
        menu.Items.Add("预览伸懒腰",null,(s,e)=>{Activity(Now,true);stretch=Now;});
        menu.Items.Add("退出偷瞄",null,(s,e)=>Close());
        ContextMenuStrip=menu;
        MouseDown+=(s,e)=>{if(e.Button==MouseButtons.Left){grip=e.Location;moved=false;dragging=true;Capture=true;}};
        MouseMove+=(s,e)=>{if(dragging && (moved || Math.Abs(e.X-grip.X)+Math.Abs(e.Y-grip.Y)>4)){moved=true;Location=new Point(Left+e.X-grip.X,Top+e.Y-grip.Y);}};
        MouseUp+=(s,e)=>{if(dragging && !moved)wave=Now;dragging=false;Capture=false;};
        MouseCaptureChanged+=(s,e)=>dragging=false;
        timer.Tick+=(s,e)=>Render();
    }
    protected override void OnShown(EventArgs e){
        base.OnShown(e);
        var devices=new[]{new Device{page=1,usage=6,flags=256,target=Handle},new Device{page=1,usage=2,flags=256,target=Handle}};
        if(!RegisterRawInputDevices(devices,2,(uint)Marshal.SizeOf(typeof(Device)))){
            MessageBox.Show("键鼠联动启动失败。");Close();return;
        }
        Render();timer.Start();
        if(detectMusic)WatchMusic();
        else ContextMenuStrip.Items[0].Text="挥爪 · 听歌联动已关闭";
    }
    static T Finish<T>(Windows.Foundation.IAsyncOperation<T> op){
        try {
            for(int i=0;i<100 && op.Status==Windows.Foundation.AsyncStatus.Started;i++) System.Threading.Thread.Sleep(20);
            if(op.Status==Windows.Foundation.AsyncStatus.Started){op.Cancel();throw new TimeoutException();}
            return op.GetResults();
        }finally{op.Close();}
    }
    static bool Playing(Manager m){
        foreach(var session in m.GetSessions()){
            if(session.GetPlaybackInfo().PlaybackStatus!=Status.Playing)continue;
            var id=session.SourceAppUserModelId.ToLowerInvariant();
            if(id.Contains("qqmusic")||id.Contains("cloudmusic")||id.Contains("spotify")||id.Contains("kugou")||id.Contains("kuwo")||id.Contains("foobar"))return true;
            var info=Finish(session.TryGetMediaPropertiesAsync());
            if(info.PlaybackType==MediaPlaybackType.Music || (info.PlaybackType==null && !String.IsNullOrWhiteSpace(info.Artist)))return true;
        }
        return false;
    }
    async void WatchMusic(){
        while(!IsDisposed){
            try {
                bool playing=await Task.Run(()=>{
                    if(manager==null)manager=Finish(Manager.RequestAsync());
                    
                    return Playing(manager);
                });
                if(IsDisposed)return;
                MusicChanged(playing,Now);
                mediaAvailable=true;
            }catch(Exception){music=false;manager=null;mediaAvailable=false;}
            if(IsDisposed)return;
            ContextMenuStrip.Items[0].Text=music?"挥爪 · 听歌中":mediaAvailable?"挥爪":"挥爪 · 媒体状态不可用";
            await Task.Delay(900);
        }
    }
    // Only store the current in-window pose and the time of the last meaningful input.
    long peek=-5000, stretch=-5000, listen=-5000, stillSince=-5000, caught=-5000, groom=-5000;
    int looking=60;
    bool asleep, hunting, armed=true;
    Point anchor;
    void Activity(long t,bool deliberate){
        lastInput=t;
        if(asleep){asleep=false;peek=t;stillSince=-5000;}
        if(peek>=0 && (deliberate || t-peek>=280)){
            stretch=t;peek=-5000;
        }
        if(deliberate){
            stillSince=-5000;hunting=false;groom=listen=wave=-5000;
        }
    }
    void MusicChanged(bool playing,long t){
        if(music==playing)return;
        music=playing;
        hunting=false;
        if(playing){
            asleep=false;
            peek=stretch=listen=groom=-5000;
        }else{
            lastInput=t;
            listen=t;
        }
    }
    int Hunt(long t,Point loc){
        bool near=loc.X>=-36 && loc.X<W+36 && loc.Y>=-16 && loc.Y<H+16;
        if(!near)armed=true;
        if(hunting){
            if(t-caught>=850 || (t-caught>=140 && Math.Abs(loc.X-anchor.X)+Math.Abs(loc.Y-anchor.Y)>9)){
                hunting=false;groom=t;
            }else return t-caught<160?63:64;
        }
        if(t-groom<900)return t-groom<440?65:59;
        if(!near || !armed || t-mouseAt>1600 || mouseAt<lastTap){
            stillSince=-5000;
            return -1;
        }
        looking=loc.X<W/2?60:61;
        if(loc.Y<126 || loc.Y>207 || loc.X<10 || loc.X>183){
            stillSince=-5000;
            return looking;
        }
        if(stillSince<0 || Math.Abs(loc.X-anchor.X)+Math.Abs(loc.Y-anchor.Y)>7){
            anchor=loc;stillSince=t;
        }
        if(t-stillSince<huntMs/2)return looking;
        if(t-stillSince<huntMs)return 62;
        caught=t;armed=false;hunting=true;
        return 63;
    }
    int Reaction(long t,Point loc){
        if(t-stretch<1120){
            long elapsed=t-stretch;
            return elapsed<230?74:elapsed<780?75:elapsed<960?76:77;
        }
        if(peek>=0){
            if(t-peek<650)return 72;
            if(t-peek<1050)return 73;
            asleep=true;peek=-5000;
            return (int)(t/320%6);
        }
        if(t-listen<1580){
            long elapsed=t-listen;
            return elapsed<180?66:elapsed<350?67:elapsed<550?68:elapsed<760?69:elapsed<1370?70:71;
        }
        if(!dragging && !held && (hunting || t-groom<900))return Hunt(t,loc);
        if(!music && !dragging && !held && t-pressAt>240 && t-wheelAt>260 && t-lastTap>460)
            return Hunt(t,loc);
        stillSince=-5000;
        return -1;
    }
    void Tap(int scan,long t){
        if(t-lastTap>420){burstStart=t;taps=0;}
        taps++;
        paw=(scan>=2&&scan<=7)||(scan>=15&&scan<=20)||(scan>=29&&scan<=34)||(scan>=42&&scan<=48)||scan==57||scan==58?1:2;
        lastTap=t;
    }
    long mouseAt=-3000, pressAt=-3000, wheelAt=-3000, pounceAt=-3000, turnAt=-3000;
    int mousePose=1, lastTurn=-1, wheelPose, turns, distanceX, distanceY;
    bool held, moved;
    void MouseActivity(int dx,int dy,int buttons,int wheel,long t){
        if(dx==0 && dy==0 && buttons==0)return;
        Activity(t,buttons!=0);
        if(t-mouseAt>200){distanceX=distanceY=0;turns=0;lastTurn=-1;}
        mouseAt=t;
        if((buttons&1)!=0){held=true;pounceAt=-3000;}
        if((buttons&2)!=0)held=false;
        if((buttons&21)!=0){pressAt=t;wheelAt=-3000;mousePose=1;}
        if((buttons&0x400)!=0){
            wheelAt=t;wheelPose=wheel>0?4:5;
        }
        if(dx==0 && dy==0)return;
        if(Math.Sign(dx)!=Math.Sign(distanceX) && dx!=0)distanceX=0;
        if(Math.Sign(dy)!=Math.Sign(distanceY) && dy!=0)distanceY=0;
        distanceX=(int)Math.Max(-60,Math.Min(60,distanceX+(long)dx));
        distanceY=(int)Math.Max(-60,Math.Min(60,distanceY+(long)dy));
        if(Math.Max(Math.Abs(distanceX),Math.Abs(distanceY))<6)return;
        int next=Math.Abs(distanceX)>=Math.Abs(distanceY)?(distanceX<0?0:2):(distanceY<0?4:5);
        if(Math.Abs(distanceX)>=22 && (next==0||next==2) && next!=lastTurn){
            turns=t-turnAt<300?turns+1:1;
            turnAt=t;lastTurn=next;
            if(!held && turns>=4 && t-pounceAt>1500){pounceAt=t;turns=0;}
        }
        mousePose=next;
        if(Math.Abs(distanceX)>=22 || Math.Abs(distanceY)>=22)distanceX=distanceY=0;
    }
    protected override void WndProc(ref Message m){
        if(m.Msg==255){
            uint size=128;
            uint n=GetRawInputData(m.LParam,0x10000003,buffer,ref size,24);
            if(n>=40 && n<=128){
                int device=Marshal.ReadInt32(buffer);
                if(device==0 && n>=48){
                    var delta=(Marshal.ReadInt16(buffer,24)&1)==0;
                    MouseActivity(delta?Marshal.ReadInt32(buffer,36):0,delta?Marshal.ReadInt32(buffer,40):0,
                        (ushort)Marshal.ReadInt16(buffer,28),Marshal.ReadInt16(buffer,30),Now);
                }
                if(device==1){
                    bool down=(Marshal.ReadInt16(buffer,26)&1)==0;
                    Activity(Now,down);
                    if(down)Tap(Marshal.ReadInt16(buffer,24),lastInput);
                }
            }
        }
        base.WndProc(ref m);
    }
    int Frame(long t,Point loc){
        if(dragging && moved)return 56+(int)(t/200%2);
        if(t-wave>=0 && t-wave<720 && wave>=lastTap)return 30+(int)((t-wave)/180);
        int action=Reaction(t,loc);
        if(action>=0)return action;
        int mouseRow=music?48:42;
        if(t-mouseAt>=0 && mouseAt>=lastTap && !dragging){
            if(t-pressAt<170)return mouseRow+3;
            if(t-wheelAt<240)return mouseRow+wheelPose;
            if(t-pounceAt<540 && !music)return t-pounceAt<180?55:54;
            if(t-mouseAt<220)return mouseRow+mousePose;
            if(held && t-mouseAt<5000)return mouseRow+3;
            if(t-mouseAt<650)return mouseRow+1;
        }
        long since=t-lastTap;
        if(since>=0 && since<460){
            if(!music && taps>=5 && t-burstStart>=360 && (t-burstStart)%1750<760)
                return 12+(int)((t-burstStart-360)%1750/125)%6;
            if(music && taps>=5 && (t-burstStart)%1750>=850 && (t-burstStart)%1750<1150)return 28+(int)((t-burstStart)%1750-850)/150;
            return (music?24:6)+(since<110?paw:since<190?3:0);
        }
        if(music)return 18+(int)(t/160%6);
        if(t-lastInput>=sleepMs){asleep=true;return (int)(t/320%6);}
        if(t-lastInput>=18000 && t-lastInput<19800)return 58+(int)((t-lastInput-18000)/300)%2;
        if(t-lastInput>=sleepMs-3000)return 12+(int)((t-lastInput-(sleepMs-3000))/500);
        return t%5500<4330?34:34+(int)((t%5500-4330)/195);
    }
    void Render(){
        int i=Frame(Now,PointToClient(Cursor.Position));
        if(i==previous)return;
        var pt=Location;var size=new Size(W,H);var zero=Point.Empty;
        var blend=new Blend{alpha=255,format=1};
        using(var frame=sheet.Clone(new Rectangle(i%6*W,i/6*H,W,H),PixelFormat.Format32bppPArgb)){
            var dc=CreateCompatibleDC(IntPtr.Zero);
            var bmp=frame.GetHbitmap(Color.FromArgb(0));
            var old=SelectObject(dc,bmp);
            if(UpdateLayeredWindow(Handle,IntPtr.Zero,ref pt,ref size,dc,ref zero,0,ref blend,2))previous=i;
            SelectObject(dc,old);DeleteObject(bmp);DeleteDC(dc);
        }
    }
    protected override void OnFormClosed(FormClosedEventArgs e){
        timer.Dispose();sheet.Dispose();Marshal.FreeHGlobal(buffer);base.OnFormClosed(e);
    }
    #if !TESTS
    [STAThread] static void Main(){
        bool first; using(var mutex=new System.Threading.Mutex(true,"Local\\TouMiaoKuroCatV1",out first)){
            if(!first)return;
            Application.EnableVisualStyles();
            Application.Run(new TouMiao());
        }
    }

    #endif
}
