using System;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using static WhaleBar.Ocean;

namespace WhaleBar {
    sealed partial class Float {
        const int Grip=46, DrawerHeight=98;
        int side,offsetX;
        double travel,startTravel,desired,slideAt;
        bool sliding,waitForExit;
        readonly Timer leaveDelay=new Timer{Interval=270};
        bool InDrawer=>side!=0 && !expanded;
        int ContentX=>side<0?Grip:W-Grip-CompactWidth;
        int GripX=>side<0?0:W-Grip;
        internal static int EdgeOf(Rectangle work,Rectangle window)=>
            window.Left==work.Left?-1:window.Right==work.Right?1:0;
        internal static Rectangle AtEdge(Rectangle area,int edge,int centerY,Size size) {
            var origin=new Point(edge<0?area.Left:area.Right-size.Width,centerY-size.Height/2);
            return new Rectangle(DockPoint(area,size,origin,0),size);
        }
        Rectangle HomeBounds=>new Rectangle(home,Pixels(CompactWidth,BarH));
        void MoveToEdge(Rectangle work,int centerY) {
            home=AtEdge(work,side,centerY,Pixels(CompactWidth,BarH)).Location;
        }
        void SetSide(int edge) {
            var work=Screen.FromRectangle(Bounds).WorkingArea;
            int center=expanded?home.Y+Pixels(0,BarH).Height/2:Top+Height/2;
            side=prefs.Snap && prefs.Drawer?edge:0;
            ResetSlide();
            if(side!=0)MoveToEdge(work,center);
            if(expanded)return;
            if(side==0) {
                var pos=ResizeOrigin(work,Bounds,Pixels(CompactWidth,BarH));
                ApplySize(pos);home=Location;
            }else LayoutDrawer();
            Invalidate();
        }
        void Place(int edge) {
            Restore();
            if(expanded)Expand(false);
            if(edge!=0)prefs.Drawer=prefs.Snap=true;
            SetSide(edge);
            if(edge==0){
                var area=Screen.FromRectangle(Bounds).WorkingArea;
                Location=new Point(Math.Min(area.Right-Width-48,Math.Max(area.Left+48,Left)),Top);
                Position(false);
            }
            Save();
        }
        void ResetSlide() {
            leaveDelay.Stop();sliding=waitForExit=false;desired=travel=startTravel=0;
            hotSlot=hotColumn=-1;fanFrom=0;hoverAt=-1;
        }
        void LayoutDrawer() {
            if(!InDrawer || drag.HasValue)return;
            var work=Screen.FromRectangle(HomeBounds).WorkingArea;
            var pos=AtEdge(work,side,home.Y+Pixels(0,BarH).Height/2,Pixels(W,H));
            if(Bounds!=pos)ApplySize(pos.Location);
            mouse=PointToClient(Cursor.Position);
            if(!sliding)TrackPreview(mouse);
            Invalidate();
        }
        void Slide(bool open) {
            if(!InDrawer || drag.HasValue || closing)return;
            if(open && waitForExit)return;
            if(!open)waitForExit=false;
            if(open)leaveDelay.Stop();
            double end=open?1:0;
            if(desired==end && (sliding || travel==end))return;
            startTravel=travel;desired=end;slideAt=clock.Elapsed.TotalSeconds;
            if(prefs.Motion && Visible){sliding=true;frames.Start();}
            else {sliding=false;travel=desired;LayoutDrawer();}
        }
        void AnimateDrawer(double now) {
            var t=Tween.Ease((now-slideAt)/.23);
            travel=startTravel+(desired-startTravel)*t;
            sliding=t<1;
            LayoutDrawer();
        }
        void FinishDrag() {
            dragging=false;
            var area=Screen.FromRectangle(Bounds).WorkingArea;
            Position(true);
            int edge=prefs.Snap && prefs.Drawer?EdgeOf(area,Bounds):0;
            if(expanded) {
                side=edge;
                RememberPanelOrigin(area);
            }else if(edge!=0 || InDrawer) {
                var center=Top+Height/2;
                SetSide(edge);
                if(edge==0) {
                    Top=center-Height/2;
                    Position(false);
                }
            }else ResizeBar();
            if(InDrawer && !Bounds.Contains(Cursor.Position))leaveDelay.Start();
            Save();
        }
        void DrawDrawer(Graphics g) {
            var last=focus.FirstOrDefault();
            float x=GripX+Grip*.5f;
            if(W>Grip) {
                var save=g.Save();
                int left=side<0?Grip:0;
                g.SetClip(new RectangleF(left,0,W-Grip,H),System.Drawing.Drawing2D.CombineMode.Intersect);
                offsetX=ContentX;g.TranslateTransform(offsetX,0);
                Summary(g);
                Link(0,0,CompactWidth,H,BarTip(),Toggle);PreviewLinks();
                var activityNow=Wave;
                float total=Math.Max(1,activityNow.Total);
                float span=(CompactWidth-40)*.5f;
                void Metric(int start,string name,long count,Color tone) {
                    Dot(g,tone,start+3,62,3);
                    Label(g,name,start+10,50,36,23,11.5f,Sub);
                    float lift=Over("drawer"+name,start,47,span,42,true);
                    long shown=(long)Math.Round(Smooth("count"+name,count,Peek?.Key??selected,.32,true));
                    Label(g,Rate(shown),start+37,49-lift,span-37,24,13,Blend(Ocean.Text,tone,lift),true,2,true);
                    Box(g,start,77,span,4,2,Line);
                    float fill=(float)Smooth("level"+name,count>0?Math.Max(4,span*count/total):0,null,.32,true);
                    Box(g,start,77-lift*.5f,fill,4+lift,2,tone);
                    Link(start,47,span,42,name+"  "+count.ToString("N0")+L.T(" Token / 分"),Toggle);
                }
                Metric(13,L.T("输入"),activityNow.Input,InputTone);
                Metric(CompactWidth/2+7,L.T("输出"),activityNow.Output,OutputTone);
                g.Restore(save);offsetX=0;
                Box(g,side<0?Grip:W-Grip-1,13,1,H-26,.5f,Line);
            }
            float grow=(float)travel;
            Platforms.Draw(g,last,x-11-grow,12-grow,22+2*grow);
            if(recentChange!=null || recentAlert!=null)Dot(g,Gold,x+11,13,3);
            void Rail(float dx,long count,Color tone) {
                Box(g,dx-3,44,6,40,3,Line);
                float h=(float)Smooth(dx<x?"railIn":"railOut",count>0?Math.Max(6,40f*count/Math.Max(1,activity.Total)):0,null,.38,true);
                if(h<=0)return;
                Box(g,dx-3,84-h,6,h,3,tone);
                if(h>6 && prefs.Motion && activity.Moving(clock.Elapsed.TotalSeconds))
                    Dot(g,Color.FromArgb(155,Ocean.Text),dx,81-(h-6)*activity.Sweep(clock.Elapsed.TotalSeconds),2.3f);
            }
            Rail(x-6,activity.Input,InputTone);Rail(x+6,activity.Output,OutputTone);
            Link(GripX,0,Grip,H,L.T("近一分钟   输入 ")+Count(activity.Input)+L.T("   输出 ")+Count(activity.Output)+
                (recentAlert==null?"":"\n"+data.Title(recentAlert.Key)+AlertHint(recentAlert.Key))+
                L.T("\n悬停拉开  ·  点击详情  ·  拖离边缘恢复横条"),Toggle);
        }
    }
}
