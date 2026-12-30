using System;
using System.IO;
using System.Diagnostics;
using System.Linq;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Windows.Forms;
using System.Web.Script.Serialization;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using static WhaleBar.Ocean;

[assembly:System.Runtime.Versioning.TargetFramework(".NETFramework,Version=v4.8")]

namespace WhaleBar {
    public sealed class Prefs {
        public bool Pin=true, Motion=true, Snap=true, Native=true, Analyze=true, TrackTools=true;
        public bool Drawer=true;
        public int PanelHeight=390,SortIndex;
        public bool SortAscending;
        public int Side, BaseColor=0x1b1c20, AccentColor=0x75e5c4, InputColor=0x75e5c4, OutputColor=0xffb78c, IconStyle;
        public Dictionary<string,int> PlatformStyles=new Dictionary<string,int>();
        public int Interval=2, X=int.MinValue, Y=int.MinValue, SavedBarWidth;
        public List<HealthVote> Reviews=new List<HealthVote>();
        public string Extra="";
        public string Language=L.Auto;
        static string FileName=>Path.Combine(Paths.Local,"preferences.json");
        public static Prefs Load() {
            try {
                return Parse(File.ReadAllText(FileName));
            }catch(Exception){return new Prefs();}
        }
        internal static Prefs Parse(string text) {
            var json=new JavaScriptSerializer();
            var values=json.Deserialize<Dictionary<string,object>>(text);
            var p=json.ConvertToType<Prefs>(values);
            // Preserve the language of installations predating the language picker.
            p.Language=values.ContainsKey("Language")?L.Normalize(p.Language):L.Chinese;
            if(p.Interval!=2 && p.Interval!=5 && p.Interval!=10)p.Interval=2;
            p.Extra=p.Extra??"";
            p.Reviews=Calibration.Clean(p.Reviews,DateTime.UtcNow);
            if(p.PanelHeight<280 || p.PanelHeight>16384)p.PanelHeight=390;
            if(p.SortIndex<0 || p.SortIndex>=Float.SortLabels.Length)p.SortIndex=0;
            if(p.PlatformStyles==null)p.PlatformStyles=new Dictionary<string,int>();
            if(!Platforms.KnownStyle(p.IconStyle))p.IconStyle=0;
            return p;
        }
        public bool Save() {
            try {
                Reviews=Calibration.Clean(Reviews,DateTime.UtcNow);
                File.WriteAllText(FileName+".tmp",new JavaScriptSerializer().Serialize(this));
                if(File.Exists(FileName)) File.Replace(FileName+".tmp",FileName,null);
                else File.Move(FileName+".tmp",FileName);
                return true;
            }catch(Exception){return false;}
        }
    }
    static class App {
        [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern IntPtr FindWindow(IntPtr cls,string title);
        [DllImport("user32.dll")] static extern bool PostMessage(IntPtr h,int msg,IntPtr w,IntPtr l);
        [STAThread] static void Main() {
            Application.EnableVisualStyles();Application.SetCompatibleTextRenderingDefault(false);
            using(var mutex=new System.Threading.Mutex(true,@"Local\WhaleBar.v1",out var first)) {
                if(!first) {
                    var other=FindWindow(IntPtr.Zero,Float.Caption);
                    if(other!=IntPtr.Zero)PostMessage(other,0x8012,IntPtr.Zero,IntPtr.Zero);
                    return;
                }
                try {
                    var prefs=Prefs.Load();
                    L.Apply(prefs.Language);
                    Directory.CreateDirectory(Paths.Inbox);
                    using(var form=new Float(prefs))Application.Run(form);
                }catch(Exception e) {MessageBox.Show(L.T("启动失败  ")+e.GetType().Name+L.T("\n请检查本地数据目录权限。"),L.T(Float.Caption));}
            }
        }
    }
    sealed partial class Float : Form {
        readonly Prefs prefs;
        readonly Timer scan=new Timer(),frames=new Timer();
        readonly Stopwatch clock=Stopwatch.StartNew();
        readonly List<Hit> hits=new List<Hit>();
        Monitor monitor;
        Snapshot data=new Snapshot();
        NotifyIcon tray;
        bool polling,closing,savingFailed,expanded,dragging;
        int tab, page, minutes=60;
        float dpi=1;
        string selected="";
        Point? drag;
        Hit pressed;
        Point origin,mouse=new Point(-1,-1);
        internal const string Caption="AI 用量浮窗";
        internal const int BarW=214, BarH=46, PanelW=356, PanelH=390;
        int W=>expanded?PanelW:InDrawer?Grip+(int)Math.Round(CompactWidth*travel):CompactWidth;
        int H=>expanded?panelHeight:InDrawer?DrawerHeight:BarH;
        int Radius=>expanded?17:InDrawer?16:BarH/2;
        Point home;
        int GraphX=>expanded?W-112:CompactWidth-69;
        int GraphWidth=>expanded?52:54;
        sealed class Hit {
            public RectangleF Area;
            public Action Click;
            public string Tip;
            public string InfoKey;
            public ReviewCard Card;
        }
        public Float(Prefs p) {
            prefs=p;L.Apply(prefs.Language);Text=Caption;FormBorderStyle=FormBorderStyle.None;
            UseColors(false);Platforms.Styles=p;
            AutoScaleMode=AutoScaleMode.None;
            BackColor=Ink;StartPosition=FormStartPosition.Manual;ShowInTaskbar=false;
            DoubleBuffered=true;TopMost=p.Pin;KeyPreview=true;
            using(var g=CreateGraphics())dpi=g.DpiX/96f;
            ApplySize();
            var a=Screen.PrimaryScreen.WorkingArea;
            var saved=new Point(p.X,p.Y);
            if(p.X!=int.MinValue && p.SavedBarWidth>0 && p.SavedBarWidth<4096) {
                var old=new Rectangle(saved,new Size(p.SavedBarWidth,Height));
                saved=ResizeOrigin(Screen.FromRectangle(old).WorkingArea,old,Size);
            }
            Location=p.X==int.MinValue?new Point(a.Right-Width-18,a.Top+70):saved;
            Position(false);
            home=Location;
            if(p.Drawer && p.Snap && (p.Side==-1 || p.Side==1))SetSide(p.Side);
            scan.Tick+=(s,e)=>Tick();
            frames.Tick+=(s,e)=>Frame();
            Shown+=(s,e)=> {
                tray=new NotifyIcon{Visible=true,Icon=MakeIcon(),Text=Caption};
                BuildMenu();
                tray.DoubleClick+=(a1,b)=>Restore();
                frames.Interval=16;
                Tick();
            };
            FormClosed+=(s,e)=> {
                closing=true;updateCheck?.Cancel();scan.Stop();frames.Stop();Save();
                if(!polling)monitor?.Dispose();
                if(tray!=null){tray.Visible=false;tray.Icon.Dispose();tray.ContextMenuStrip.Dispose();tray.Dispose();}
                scan.Dispose();frames.Dispose();Platforms.ReleaseArt();
            };
        }
        void BuildMenu() {
            if(tray==null)return;
            var previous=tray.ContextMenuStrip;
            tray.Text=L.T(Caption);
            tray.ContextMenuStrip=new ContextMenuStrip();
            var menu=tray.ContextMenuStrip;
            var open=menu.Items.Add(L.T("展开详情"),null,(a1,b)=>{if(!Visible)Restore();else Toggle();});
            var pin=(ToolStripMenuItem)menu.Items.Add(L.T("置顶"),null,(a1,b)=>{TopMost=prefs.Pin=!prefs.Pin;Save();Invalidate();});
            AppearanceMenu(menu);
            menu.Items.Add(L.T("平台图标"),null,(a1,b)=>{Restore();OpenPane(Pane.Icons);});
            menu.Items.Add(L.T("设置"),null,(a1,b)=>{Restore();Go(5);});
            menu.Items.Add(LanguageLabel,null,(a1,b)=>{Restore();OpenPane(Pane.Language);});
            menu.Items.Add(L.T("检查 GitHub 更新"),null,(a1,b)=>{Restore();OpenPane(Pane.Updates);CheckForUpdates();});
            var hide=menu.Items.Add(L.T("隐藏到托盘"),null,(a1,b)=>MinimizeToTray());
            menu.Opening+=(a1,b)=>{
                open.Text=!Visible?L.T("显示浮窗"):expanded?L.T("收起"):L.T("展开详情");
                pin.Checked=prefs.Pin;
                hide.Visible=Visible;
            };
            menu.Items.Add(new ToolStripSeparator());
            tray.ContextMenuStrip.Items.Add(L.T("退出"),null,(a1,b)=>Close());
            previous?.Dispose();
        }
        [DllImport("user32.dll")] static extern bool DestroyIcon(IntPtr h);
        static Icon MakeIcon() {
            using(var image=new Bitmap(64,64))using(var g=Graphics.FromImage(image)) {
                g.SmoothingMode=SmoothingMode.AntiAlias;Mark(g,64);
                var h=image.GetHicon();using(var temp=Icon.FromHandle(h)){
                    var icon=(Icon)temp.Clone();DestroyIcon(h);return icon;
                }
            }
        }
        void MinimizeToTray(){CloseInfo();frames.Stop();Hide();if(InDrawer){ResetSlide();LayoutDrawer();}}
        void Restore(){Show();Position(false);Activate();Invalidate();}
        protected override void WndProc(ref Message m) {
            if(m.Msg==0x8012 && tray!=null){Restore();return;}
            base.WndProc(ref m);
        }
        void Save(){
            if(!expanded && !InDrawer)home=Location;
            prefs.Side=side;
            prefs.X=home.X;prefs.Y=home.Y;prefs.SavedBarWidth=Pixels(CompactWidth,BarH).Width;savingFailed=!prefs.Save();
        }
        Size Pixels(int width,int height)=>new Size((int)Math.Round(width*dpi),(int)Math.Round(height*dpi));
        void ApplySize(Point? position=null) {
            Bounds=new Rectangle(position??Location,Pixels(WindowW,H));
            float extend=InDrawer?Radius*dpi:0;
            using(var p=Round(side<0?-extend:0,0,Width+extend,Height,Radius*dpi)) {
                var old=Region;Region=new Region(p);old?.Dispose();
            }
            hits.Clear();
            if(extraInput!=null)extraInput.Left=MainX+(int)(26*dpi);
        }
        internal static Point ResizeOrigin(Rectangle area,Rectangle old,Size size) {
            int x=old.Left+old.Width/2>area.Left+area.Width/2?old.Right-size.Width:old.Left;
            int y=old.Top+old.Height/2>area.Top+area.Height/2?old.Bottom-size.Height:old.Top;
            return DockPoint(area,size,new Point(x,y),0);
        }
        void Expand(bool show) {
            if(!show)CloseInfo();
            sortOpen=false;
            if(expanded==show){FitPanel();Invalidate();return;}
            var old=Bounds;
            var work=Screen.FromRectangle(old).WorkingArea;
            if(show && !InDrawer)home=Location;
            ResetSlide();
            if(show)panelHeight=PreferredHeight(work);
            expanded=show;
            if(!show) {
                LeavePane();
                if(listLock!=null){tab=0;ReturnToList();RefreshView();}
                if(autoFocus){threadDetails=false;autoFocus=false;selected="";RefreshView();}
            }else if(tab>=1 && tab<=3 && selected=="")RefreshView();
            panelMotion.Clear();barMotion.Clear();
            if(show)OpenPage(old.Left>work.Left+work.Width/2?1:-1);
            barAt=prefs.Motion?Seconds:-1;
            StartFrames();
            if(InDrawer)LayoutDrawer();
            else if(show && side!=0) {
                var grip=AtEdge(work,side,home.Y+Pixels(0,BarH).Height/2,Pixels(Grip,DrawerHeight));
                ApplySize(ResizeOrigin(work,grip,Pixels(W,H)));
            }else ApplySize(show?ResizeOrigin(work,old,Pixels(W,H)):home);
            Position(false);
            mouse=MainPoint(PointToClient(Cursor.Position));
            TrackPreview(mouse);
            Invalidate();
        }
        internal static Point DockPoint(Rectangle area,Size size,Point point,int margin) {
            int maxX=Math.Max(area.Left,area.Right-size.Width),maxY=Math.Max(area.Top,area.Bottom-size.Height);
            int x=Math.Max(area.Left,Math.Min(maxX,point.X)),y=Math.Max(area.Top,Math.Min(maxY,point.Y));
            return new Point(x-area.Left<=margin?area.Left:maxX-x<=margin?maxX:x,
                             y-area.Top<=margin?area.Top:maxY-y<=margin?maxY:y);
        }
        void Position(bool snap) {
            Location=DockPoint(Screen.FromRectangle(Bounds).WorkingArea,Size,Location,snap && prefs.Snap?(int)(22*dpi):0);
        }
        async void Tick() {
            if(polling || closing)return;
            polling=true;scan.Stop();
            if(monitor==null || monitor.Native!=prefs.Native || monitor.Analyze!=prefs.Analyze || monitor.TrackTools!=prefs.TrackTools) {
                monitor?.Dispose();monitor=new Monitor{Native=prefs.Native,Analyze=prefs.Analyze,TrackTools=prefs.TrackTools};
            }
            monitor.Extra=prefs.Extra;
            monitor.Reviews=prefs.Reviews.ToArray();
            try {
                var s=await Task.Run(()=>monitor.Poll());
                if(closing)return;
                if(monitor.Native!=prefs.Native || monitor.Analyze!=prefs.Analyze || monitor.TrackTools!=prefs.TrackTools){data=new Snapshot{Busy=true};RefreshView();Invalidate();return;}
                data=s;
                if(!data.Busy)data.Guide.Prune(ratings);
                RefreshView();Invalidate();
            } catch(Exception e) {data.Problem=e.GetType().Name;Invalidate();}
            finally {
                polling=false;
                if(!closing) {scan.Interval=data.Busy?130:prefs.Interval*1000;scan.Start();}
                else monitor.Dispose();
            }
        }
        Hit HitAt(Point p)=>hits.LastOrDefault(h=>h.Area.Contains(p.X/dpi,p.Y/dpi));
        protected override void OnMouseDown(MouseEventArgs e) {
            base.OnMouseDown(e);
            var point=MainPoint(e.Location);
            if(e.Button==MouseButtons.Left && OnInfoTrack(point)){BeginInfoScroll(point);return;}
            if(e.Button==MouseButtons.Left && ResizeEdge(point)!=0){BeginPanelResize(point);return;}
            if(e.Button==MouseButtons.Left && !InfoOnly && (ModifierKeys&Keys.Shift)==0 && StartColorDrag(point))return;
            if(e.Button==MouseButtons.Left) {
                pressed=HitAt(point);
                drag=Cursor.Position;origin=Location;dragging=false;Capture=true;
            }
            if(e.Button==MouseButtons.Right && tray!=null)tray.ContextMenuStrip.Show(Cursor.Position);
        }
        protected override void OnMouseMove(MouseEventArgs e) {
            base.OnMouseMove(e);
            var previous=mouse;mouse=MainPoint(e.Location);
            if(infoGrab.HasValue && Capture){DragInfoScroll(mouse);return;}
            if(resizeEdge!=0){ResizePanel(e.Location);return;}
            if(dragChannel>=0 && Capture){MoveColor(mouse.X/dpi);return;}
            if(drag.HasValue && Capture) {
                int x=Cursor.Position.X-drag.Value.X,y=Cursor.Position.Y-drag.Value.Y;
                if(!dragging && Math.Abs(x)+Math.Abs(y)>4) {
                    dragging=true;
                    if(InfoOpen){CloseInfo();origin=Location;}
                }
                if(dragging)Location=new Point(origin.X+x,origin.Y+y);
                return;
            }
            TrackPreview(mouse);
            if(ResizeEdge(mouse)!=0){
                Cursor=Cursors.SizeNS;
                Invalidate();
                return;
            }
            var hit=HitAt(mouse);
            Cursor=hit!=null || OnInfoTrack(mouse)?Cursors.Hand:Cursors.SizeAll;
            if(hit==HitAt(previous) && ResizeEdge(previous)==0)return;
            Invalidate();
        }
        protected override void OnMouseLeave(EventArgs e){
            base.OnMouseLeave(e);mouse=new Point(-1,-1);TrackPreview(mouse);
            Invalidate();
        }
        protected override void OnMouseCaptureChanged(EventArgs e) {
            base.OnMouseCaptureChanged(e);
            if(!Capture)infoGrab=null;
            if(!Capture && resizeEdge!=0 && !closing)EndPanelResize();
            if(!Capture && dragChannel>=0 && !closing)EndColorDrag();
            if(Capture || !drag.HasValue || closing)return;
            drag=null;pressed=null;
            if(dragging)FinishDrag();
            else if(InDrawer){ResetSlide();LayoutDrawer();}
        }
        protected override void OnMouseUp(MouseEventArgs e) {
            base.OnMouseUp(e);
            if(e.Button==MouseButtons.Left && infoGrab.HasValue){infoGrab=null;Capture=false;return;}
            if(e.Button==MouseButtons.Left && resizeEdge!=0){ResizePanel(e.Location);EndPanelResize();Capture=false;return;}
            if(e.Button==MouseButtons.Left && dragChannel>=0){EndColorDrag();Capture=false;return;}
            if(e.Button!=MouseButtons.Left || !drag.HasValue)return;
            var target=pressed;pressed=null;drag=null;Capture=false;
            if(dragging){
                FinishDrag();return;
            }
            if(InDrawer && ClientRectangle.Contains(e.Location) && target==null){Expand(true);return;}
            // A CPU refresh can reorder rows between the press and release.
            var point=MainPoint(e.Location);
            if(target!=null && target.Area.Contains(point.X/dpi,point.Y/dpi))
                ActivateHit(target,(ModifierKeys&Keys.Shift)!=0);
        }
        protected override void OnMouseWheel(MouseEventArgs e) {
            base.OnMouseWheel(e);
            if(OverInfo(MainPoint(e.Location))){ScrollInfo(-Math.Sign(e.Delta)*58);return;}
            if(expanded && !sortOpen)ChangePage(page-Math.Sign(e.Delta));
        }
        protected override void OnKeyDown(KeyEventArgs e) {
            base.OnKeyDown(e);
            if(e.KeyCode==Keys.Escape) {
                e.SuppressKeyPress=true;
                if(InfoOpen)DismissInfo();
                else if(InDrawer && desired>0)Slide(false);
                else if(sortOpen){sortOpen=false;Invalidate();}
                else if(pane!=Pane.Main)Go(5);else if(threadDetails || listLock!=null)Go(0);else Expand(false);
                return;
            }
            if(extraInput?.Focused==true){
                if(e.KeyCode==Keys.Enter){e.SuppressKeyPress=true;ApplyNames();}
                return;
            }
            if(InfoOpen && (e.KeyCode==Keys.PageUp || e.KeyCode==Keys.PageDown)){
                ScrollInfo((H-118)*(e.KeyCode==Keys.PageUp?-1:1));e.SuppressKeyPress=true;return;
            }
            if(e.KeyCode==Keys.Space) Toggle();
            if(e.KeyCode==Keys.Left || e.KeyCode==Keys.Right) Go((tab+(e.KeyCode==Keys.Left?tabs.Length-1:1))%tabs.Length);
            if(e.KeyCode==Keys.PageDown || e.KeyCode==Keys.PageUp)ChangePage(page+(e.KeyCode==Keys.PageDown?1:-1));
        }
        void Link(float x,float y,float w,float h,string text,Action action=null,string infoKey=null) {
            hits.Add(new Hit{Area=new RectangleF(x+offsetX+bodyOffset,y,w,h),Tip=text,Click=action,InfoKey=infoKey});
        }
        bool Hover(float x,float y,float w,float h)=>new RectangleF(x+offsetX+bodyOffset,y,w,h).Contains(mouse.X/dpi,mouse.Y/dpi);
        void ButtonAt(Graphics g,string title,int x,int y,int w,int h,Action click,string tip="",bool on=false) {
            string slot=x+"/"+y;
            float over=Over("button"+slot,x,y,w,h);
            float chosen=(float)Smooth("on"+slot,on?1:0,null,.16);
            Box(g,x,y-over,w,h,8,Blend(Blend(Sea,Line,over),Tint,chosen));
            Label(g,title,x,y-1-over,w,h,12,Blend(Ocean.Text,Aqua,chosen),true,1);Link(x,y,w,h,tip.Or(title),click);
        }
        protected override void OnPaint(PaintEventArgs e) {
            base.OnPaint(e);
            var g=e.Graphics;g.ScaleTransform(dpi,dpi);
            g.SmoothingMode=SmoothingMode.AntiAlias;g.TextRenderingHint=TextRenderingHint.ClearTypeGridFit;
            var clip=e.ClipRectangle;
            if(!InfoOnly && !InDrawer && hits.Count!=0 && clip.Left>=MainX+GraphX*dpi-1 && clip.Right<=MainX+(GraphX+GraphWidth)*dpi+1 && clip.Bottom<=42*dpi+1) {
                g.TranslateTransform(MainX/dpi,0);
                Graph(g);
                return;
            }
            if(!InfoOpen && expanded && hits.Count!=0 && clip.Bottom<=Math.Ceiling(69*dpi)) {
                // Header-only frames retain the panel's existing hit targets.
                int count=hits.Count;
                Header(g);
                hits.RemoveRange(count,hits.Count-count);
                DrawHandles(g);
                BorderLine(g);
                return;
            }
            Render(g);
        }
        void Render(Graphics g) {
            hits.Clear();
            if(InfoOpen) {
                var state=g.Save();
                g.TranslateTransform(MainX/dpi,0);
                if(!InfoOnly){Header(g);Details(g);DrawHandles(g);}
                DrawInfo(g);
                g.Restore(state);
            }
            else if(expanded){Header(g);Details(g);DrawHandles(g);}else if(InDrawer)DrawDrawer(g);else Bar(g);
            BorderLine(g);
        }
        void BorderLine(Graphics g) {
            float extend=InDrawer?Radius:0;
            using(var p=Round(.6f+(side<0?-extend:0),.6f,WindowW-1.2f+extend,H-1.2f,Radius-.6f))
            using(var pen=new Pen(Border,1.1f))g.DrawPath(pen,p);
        }
    }
}
