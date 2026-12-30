using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;
using static WhaleBar.Ocean;

namespace WhaleBar {
    sealed partial class Float {
        // All hits use main-panel coordinates. The attached sheet can therefore
        // live to its left without moving any of the main panel's controls.
        const int InfoWidth=292;
        string infoKey,infoStamp;
        string[] infoLines;
        int[] infoHeights;
        int infoExtra,infoScroll,infoLimit,restoreLeft;
        bool infoLeft,infoFromCompact;
        double infoAt=-1;
        float? infoGrab;
        const int InfoTop=68;
        int InfoHeight=>H-InfoTop-44;
        int InfoWidthNow=>InfoOnly?W:infoExtra;
        int ThumbHeight=>Math.Max(18,InfoHeight*InfoHeight/(InfoHeight+infoLimit));
        float ThumbTop=>InfoTop+(InfoHeight-ThumbHeight)*(float)infoScroll/infoLimit;
        bool InfoOpen=>infoLines!=null;
        bool InfoOnly=>InfoOpen && infoExtra==0;
        int WindowW=>W+infoExtra;
        int MainX=>infoLeft?Pixels(infoExtra,0).Width:0;
        int InfoX=>InfoOnly?0:infoLeft?-infoExtra:W;
        Point MainPoint(Point p)=>new Point(p.X-MainX,p.Y);
        bool OverInfo(Point p)=>InfoOpen && (InfoOnly || (infoLeft?p.X<0:p.X>=Pixels(W,H).Width));

        void ActivateHit(Hit hit,bool inspect) {
            if(InfoOpen && (InfoOnly || hit.Area.X<0 || hit.Area.X>=W)){hit.Click?.Invoke();return;}
            if((hit.Click==null || inspect) && !string.IsNullOrWhiteSpace(hit.Tip)) {
                string key=hit.InfoKey??(tab+"/"+pane+"/"+page+"/"+hit.Area.Location);
                if(InfoOpen && infoKey==key)DismissInfo();
                else ShowInfo(key,hit.Tip,hit.Card);
                return;
            }
            if(hit.Click!=null){CloseInfo();hit.Click();}
        }
        internal static int ExtraWidth(int workWidth,float scale) {
            int space=(int)(workWidth/scale)-PanelW;
            return space<188?0:Math.Min(InfoWidth,space);
        }
        void ShowInfo(string key,string text,ReviewCard detail=null) {
            if(!InfoOpen)infoFromCompact=!expanded;
            if(!expanded)Expand(true);
            sortOpen=false;
            if(!InfoOpen) {
                restoreLeft=Left;
                var work=Screen.FromRectangle(Bounds).WorkingArea;
                infoExtra=ExtraWidth(work.Width,dpi);
                infoLeft=infoExtra>0 && (side>0 || side==0 && Left-work.Left>work.Right-Right);
                ApplySize(DockPoint(work,Pixels(WindowW,H),new Point(Left-MainX,Top),0));
            }
            // Freeze the exact item pressed, including the order and values at
            // that instant. The live list may reorder on the very next poll.
            infoKey=key;infoStamp=TimeBJ(DateTime.UtcNow);
            card=detail;SetSheet(0,card==null?text:card.Summary);
            if(extraInput!=null)extraInput.Visible=!InfoOnly;
            mouse=MainPoint(PointToClient(Cursor.Position));TrackPreview(mouse);
            infoAt=prefs.Motion?Seconds:-1;
            panelFrame=prefs.Motion;StartFrames();Invalidate();
        }
        void DismissInfo() {
            if(infoFromCompact)Expand(false);
            else CloseInfo();
        }
        void CloseInfo() {
            if(!InfoOpen)return;
            if(infoGrab.HasValue){infoGrab=null;Capture=false;}
            card=null;infoLines=null;infoHeights=null;infoKey=null;infoAt=-1;
            infoExtra=0;infoLeft=false;
            ApplySize(new Point(restoreLeft,Top));
            if(extraInput!=null)extraInput.Visible=true;
            mouse=MainPoint(PointToClient(Cursor.Position));TrackPreview(mouse);Invalidate();
        }
        bool OnInfoTrack(Point p)=>InfoOpen && infoLimit>0 &&
            Math.Abs(p.X/dpi-(InfoX+InfoWidthNow-8))<=7 &&
            p.Y/dpi>=InfoTop && p.Y/dpi<=InfoTop+InfoHeight;
        void BeginInfoScroll(Point p) {
            float dy=p.Y/dpi-ThumbTop;
            infoGrab=dy>=0 && dy<=ThumbHeight?dy:ThumbHeight/2f;
            Capture=true;DragInfoScroll(p);
        }
        void DragInfoScroll(Point p) {
            float progress=(p.Y/dpi-InfoTop-infoGrab.Value)/Math.Max(1,InfoHeight-ThumbHeight);
            ScrollInfo((int)Math.Round(infoLimit*Math.Max(0,Math.Min(1,progress)))-infoScroll);
        }
        void ScrollInfo(int delta) {
            int next=Math.Max(0,Math.Min(infoLimit,infoScroll+delta));
            if(next!=infoScroll){infoScroll=next;Invalidate();}
        }
        void InfoButton(Graphics g,int x,int y,string text,string key,Receipt receipt=null) {
            var check=CheckFor(receipt);
            bool active=infoKey==key;
            float over=Over("info"+x+"/"+y,x-12,y-12,24,24,y<69);
            Color tone=active?Aqua:Blend(CheckTone(check),Aqua,over);
            float cy=y-over;
            Dot(g,tone,x,cy,7+over);
            if(!active)Dot(g,Ink,x,cy,5.9f+over);
            Dot(g,active?Ink:tone,x,cy-2.9f,1);
            Box(g,x-.78f,cy-.6f,1.56f,4.4f,.78f,active?Ink:tone);
            Link(x-12,y-12,24,24,text,infoKey:key);
            if(check!=null)hits[hits.Count-1].Card=MakeCard(receipt,check,text);
        }
        void DrawInfo(Graphics g) {
            int x=InfoX,w=InfoWidthNow;
            var bg=Blend(Ink,Sea,.45f);
            using(var brush=new SolidBrush(bg))g.FillRectangle(brush,x,0,w,H);
            if(!InfoOnly) {
                int seam=infoLeft?0:W;
                Stroke(g,Line,1,new PointF(seam,1),new PointF(seam,H-1));
            }
            if(card!=null)DrawCardTabs(g,x,w);
            else Label(g,L.T("详细信息"),x+14,9,w-56,28,14,Ocean.Text,true);
            Label(g,L.T("点击时")+"  "+infoStamp+"  UTC+8",x+14,35,w-22,19,11.5f,Sub);
            int close=x+w-24;
            float hover=Over("closeInfo",close-17,7,34,34);
            Dot(g,Blend(bg,Line,hover),close,24,12);
            for(int i=-1;i<=1;i+=2)Stroke(g,Blend(Sub,Ocean.Text,hover),1.5f,
                new PointF(close-4,24-4*i),new PointF(close+4,24+4*i));
            Link(close-17,7,34,34,L.T("收起  Esc"),DismissInfo,"close");
            int top=InfoTop,height=InfoHeight,width=w-35;
            Stroke(g,Line,1,new PointF(x+16,60),new PointF(x+w-16,60));
            if(card!=null && sheet==2){DrawVotes(g,x,w);return;}
            if(infoHeights==null) {
                infoHeights=new int[infoLines.Length];
                for(int i=0;i<infoLines.Length;i++)
                    infoHeights[i]=(int)Math.Ceiling(g.MeasureString(infoLines[i],Face(i==0?14:12.5f,i==0),width).Height)+7;
            }
            int total=0;
            foreach(int value in infoHeights)total+=value;
            infoLimit=Math.Max(0,total-height);
            infoScroll=Math.Min(infoLimit,infoScroll);
            var state=g.Save();
            g.SetClip(new RectangleF(x+5,top,w-15,height),CombineMode.Intersect);
            float slide=prefs.Motion?10*(1-Tween.Ease((Seconds-infoAt)/.18)):0;
            int y=top-infoScroll;
            for(int i=0;i<infoLines.Length && y<top+height;i++) {
                int h=infoHeights[i];
                if(y+h>top)using(var brush=new SolidBrush(i==0?Aqua:Ocean.Text))
                    g.DrawString(infoLines[i],Face(i==0?14:12.5f,i==0),brush,
                        new RectangleF(x+14+(infoLeft?slide:-slide),y,width,h));
                y+=h;
            }
            g.Restore(state);
            Stroke(g,Line,1,new PointF(x+16,H-39),new PointF(x+w-16,H-39));
            if(infoLimit>0) {
                Box(g,x+w-9,top,3,height,1.5f,Line);
                Box(g,x+w-9,ThumbTop,3,ThumbHeight,1.5f,Sub);
                for(int i=0;i<2;i++) {
                    int cx=x+w-58+32*i,dy=i==0?1:-1;
                    Arrow(g,cx,H-21,0,dy);
                    Link(cx-15,H-37,30,32,"",()=>ScrollInfo(-dy*(height-22)),i==0?"up":"down");
                }
            }
            if(infoKey=="setting:4" && prefs.Reviews.Count>0)
                ButtonAt(g,L.T("清除反馈"),x+12,H-35,w-88,28,()=>{prefs.Reviews.Clear();Save();Tick();});
            else Label(g,L.T("Shift + 单击查看说明"),x+14,H-37,w-(infoLimit>0?90:24),31,11.5f,Sub);
        }
    }
}
