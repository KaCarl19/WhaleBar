using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using static WhaleBar.Ocean;

namespace WhaleBar {
    // All time values use the window's monotonic clock, including interrupted transitions.
    sealed class Tween {
        double start, duration, from;
        public double Target {get;private set;}
        public double End=>start+duration;
        public Tween(double initial=0){from=Target=initial;}
        public static float Ease(double t) {
            t=Math.Max(0,Math.Min(1,t));
            return (float)(t*t*(3-2*t));
        }
        public double At(double now)=>duration<=0 || now>=End?Target:from+(Target-from)*Ease((now-start)/duration);
        public void To(double value,double now,double seconds) {
            if(value==Target && seconds>0)return;
            from=At(now);Target=value;start=now;duration=from==value?0:seconds;
        }
    }

    // Fixed visual slots only. When a row is rebound, never interpolate across unrelated sessions.
    sealed class MotionBank {
        sealed class Track {
            public string Owner;
            public Tween Curve;
        }
        readonly Dictionary<string,Track> tracks=new Dictionary<string,Track>();
        public double Until {get;private set;}
        public void Clear(){tracks.Clear();Until=0;}
        public double Value(string slot,double target,double now,double duration,string owner=null,bool enter=false) {
            if(!tracks.TryGetValue(slot,out var track) || track.Owner!=owner) {
                tracks[slot]=track=new Track{Owner=owner,Curve=new Tween(enter?0:target)};
            }
            track.Curve.To(target,now,duration);
            Until=Math.Max(Until,track.Curve.End);
            return track.Curve.At(now);
        }
    }

    // The compact counter rolls only the glyphs that actually changed. Render the
    // two measured readings, never a succession of made-up intermediate token rates.
    sealed class NumberRoll {
        public const double Duration=.34;
        public string Previous {get;private set;}="";
        public string Current {get;private set;}="";
        public int Direction {get;private set;}
        double at=-1;
        long value;
        public double End=>at+Duration;
        public void Update(long total,double now,bool animate) {
            string text=Float.Rate(total);
            if(!animate || Current=="") {
                Previous=Current=text;at=-1;
            }else if(Current!=text) {
                Previous=Current;Current=text;at=now;Direction=total>value?1:-1;
            }
            value=total;
        }
        public float Draw(Graphics g,float x,float center,float size,float available,Color color,double now,bool motion) {
            using(var fmt=StringFormat.GenericTypographic) {
                fmt.LineAlignment=StringAlignment.Center;
                bool rolling=motion && now<End && Previous!=Current;
                Font font=Face(size,true,true);
                float Width(string s)=>g.MeasureString(s,font,160,fmt).Width;
                float widest=rolling?Math.Max(Width(Previous),Width(Current)):Width(Current);
                if(widest>available)font=Face((float)Math.Floor(size*available/widest*2)/2f,true,true);
                void Paint(string s,float left,float y,Color tint,float opacity) {
                    if(opacity<=0 || s.Length==0)return;
                    using(var brush=new SolidBrush(Blend(Ink,tint,opacity)))
                        g.DrawString(s,font,brush,new PointF(left,y),fmt);
                }
                float width=Width(Current);
                if(!rolling) { Paint(Current,x,center,color,1);return width; }
                float t=(float)((now-at)/Duration),before=Width(Previous);
                bool sameGrid=Previous.Length==Current.Length && Math.Abs(width-before)<.25f;
                if(sameGrid)for(int i=0;i<Current.Length;i++)
                    if(char.IsDigit(Current[i])!=char.IsDigit(Previous[i]))sameGrid=false;
                var state=g.Save();
                g.SetClip(new RectangleF(x-1,center-size*.78f,available+3,size*1.56f),CombineMode.Intersect);
                int n=sameGrid?Current.Length:1;
                float left=x;
                for(int i=0;i<n;i++) {
                    string a=sameGrid?Previous[i].ToString():Previous;
                    string b=sameGrid?Current[i].ToString():Current;
                    if(a==b)Paint(b,left,center,color,1);
                    else {
                        float p=Tween.Ease((t-.18f*(n-1-i)/Math.Max(1,n-1))/.82f);
                        float shift=Direction*size*1.05f;
                        Paint(a,left,center-p*shift,color,1-p);
                        Paint(b,left,center+(1-p)*shift,Blend(color,Aqua,.68f*(1-p)),p);
                    }
                    if(sameGrid)left+=Width(b);
                }
                g.Restore(state);
                return before+(width-before)*Tween.Ease(t);
            }
        }
    }

    sealed partial class Float {
        readonly MotionBank panelMotion=new MotionBank(),barMotion=new MotionBank();
        readonly NumberRoll roll=new NumberRoll();
        double pageAt=-1,barAt=-1;
        int pageDirection;
        bool panelFrame,barFrame;
        float bodyOffset;
        double Seconds=>clock.Elapsed.TotalSeconds;
        void StartFrames() {
            if(!closing && Visible && prefs.Motion && !frames.Enabled)frames.Start();
        }
        void Frame() {
            if(!Visible || !prefs.Motion || closing){frames.Stop();return;}
            double now=Seconds;
            bool panel=expanded && (now<panelMotion.Until || now-pageAt<.22 || now-infoAt<.20);
            bool bar=now<barMotion.Until || now<roll.End || now-barAt<.20 || Progress(now)<1;
            if(InDrawer && sliding && !drag.HasValue)AnimateDrawer(now);
            else if(InDrawer || panel || panelFrame)Invalidate();
            else if(bar || barFrame)Invalidate(new Rectangle(MainX,0,Pixels(W,H).Width,(int)Math.Ceiling((expanded?69:BarH)*dpi)));
            else Invalidate(Rectangle.Ceiling(new RectangleF(MainX+GraphX*dpi,(Mid-16)*dpi,GraphWidth*dpi,32*dpi)));
            // The previous flags request one final settled paint even if Windows missed several ticks.
            panelFrame=panel;barFrame=bar;
            if(!sliding && !panel && !bar && !activity.Moving(now))frames.Stop();
        }
        double Smooth(string slot,double target,string owner=null,double duration=.36,bool bar=false,bool enter=false) {
            if(!prefs.Motion)return target;
            var bank=bar?barMotion:panelMotion;
            double now=Seconds;
            var value=bank.Value(slot,target,now,duration,owner,enter);
            if(bank.Until>now) {
                if(bar)barFrame=true;else panelFrame=true;
                StartFrames();
            }
            return value;
        }
        float Over(string key,float x,float y,float w,float h,bool bar=false) {
            bool hit=Hover(x,y,w,h) && !dragging && !sliding;
            return (float)Smooth("over/"+key,hit?1:0,null,hit?.14:.18,bar,true);
        }
        float RowGlow(Graphics g,string id,float x,float y,float w,float h,bool selectedRow=false) {
            float over=Over(id,x,y,w,h);
            float locked=(float)Smooth("select/"+id,selectedRow?1:0,null,.17);
            if(over>0 || locked>0)Box(g,x,y,w,h,Math.Min(9,h/3),Blend(Blend(Ink,Sea,over),Tint,locked));
            return over;
        }
        void OpenPage(int direction) {
            pageDirection=direction;pageAt=prefs.Motion?Seconds:-1;
            panelFrame=prefs.Motion;StartFrames();
        }
        void ChangePage(int value) {
            int next=Math.Max(0,Math.Min(pageLimit-1,value));
            if(page==next)return;
            CloseInfo();OpenPage(Math.Sign(next-page));page=next;Invalidate();
        }
        int pageLimit=1;
        void BodyTransition(Graphics g,Action<Graphics> draw) {
            float t=prefs.Motion?Tween.Ease((Seconds-pageAt)/.19):1;
            if(t>=1){draw(g);return;}
            var save=g.Save();
            bodyOffset=pageDirection*10*(1-t);
            g.SetClip(new RectangleF(1,111,W-2,H-112),CombineMode.Intersect);
            g.TranslateTransform(bodyOffset,0);
            try{draw(g);}finally{g.Restore(save);bodyOffset=0;}
            using(var veil=new SolidBrush(Color.FromArgb((int)(175*(1-t)),Ink)))
                g.FillRectangle(veil,1,111,W-2,H-112);
        }
        void MotionChanged() {
            if(!prefs.Motion) {
                panelMotion.Clear();barMotion.Clear();panelFrame=barFrame=false;
                pageAt=barAt=hoverAt=-1;
                roll.Update(activity.Total,Seconds,false);
                frames.Stop();
            }else StartFrames();
        }
    }
}
