using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using static WhaleBar.Ocean;

namespace WhaleBar {
    // Keep the same targets under the pointer as receipts arrive from different providers.
    sealed class PlatformStack {
        public sealed class Slot {
            public string Key, Name, Breakdown, Badge;
            public Receipt Last;
            public readonly Activity Activity=new Activity();
        }
        public const int Pitch=21;
        public Slot[] Slots=Array.Empty<Slot>();
        public int Extra=>Math.Max(0,Slots.Length-1)*Pitch;
        public void Update(DateTime now,Receipt[] records,double clock,bool hold=false) {
            var groups=records.GroupBy(Platforms.Id).ToArray();
            int limit=groups.Length>4?3:4;
            var byKey=groups.ToDictionary(g=>g.Key);
            var keep=Slots.Where(s=>byKey.ContainsKey(s.Key)).Select(s=>byKey[s.Key]);
            var shown=(hold?keep.Concat(groups).Distinct():groups).Take(limit).ToArray();
            var first=shown.ToDictionary(g=>g.Key);
            var keys=Slots.Select(s=>s.Key).Where(first.ContainsKey).Concat(shown.Select(g=>g.Key)).Distinct();
            var next=new List<Slot>();
            foreach(var key in keys) {
                var slot=Slots.FirstOrDefault(s=>s.Key==key)??new Slot{Key=key};
                slot.Last=first[key].First();
                slot.Name=Platforms.Name(slot.Last);
                slot.Activity.Update(now,first[key],clock);
                next.Add(slot);
            }
            if(groups.Length>4) {
                var other=Slots.FirstOrDefault(s=>s.Key=="+")??new Slot{Key="+"};
                other.Name=L.T("其他 ")+(groups.Length-limit)+L.T(" 个平台");
                other.Badge="+"+(groups.Length-limit);
                var remaining=groups.Where(g=>!first.ContainsKey(g.Key));
                other.Last=remaining.First().First();
                other.Activity.Update(now,records.Where(r=>!first.ContainsKey(Platforms.Id(r))),clock);
                other.Breakdown=string.Join("\n",remaining.Take(8).Select(g=>Platforms.Name(g.First())+
                    "   "+g.TakeWhile(r=>r.At>now.AddMinutes(-1)).Sum(r=>r.Total).ToString("N0")+L.T(" Token / 分")));
                next.Add(other);
            }
            Slots=next.ToArray();
        }
        public float Center(int i,float spread)=>25+i*Pitch+(i-(Slots.Length-1)*.5f)*spread*3.2f;
        public float Boundary(int i,float spread)=>i==0?10:i==Slots.Length?40+Extra:(Center(i-1,spread)+Center(i,spread))*.5f;
        public int Hit(float x,float y,float mid,float spread=0) {
            if(Math.Abs(y-mid)>19 || x<10 || x>40+Extra || Slots.Length==0)return -1;
            for(int i=0;i<Slots.Length;i++)if(x<Boundary(i+1,spread))return i;
            return Slots.Length-1;
        }
        public void Draw(Graphics g,float mid,int hot,float spread,float[] lifts,string changed) {
            if(Slots.Length==0){Platforms.Draw(g,null,13,mid-11,23);return;}
            for(int i=Slots.Length-1;i>=0;i--)if(i!=hot)DrawOne(i);
            if(hot>=0 && hot<Slots.Length)DrawOne(hot);
            void DrawOne(int i) {
                var s=Slots[i];
                float amount=lifts[i];
                float x=Center(i,spread);
                float y=mid-3.3f*amount;
                float radius=(Slots.Length>1?12.5f:13.5f)+1.8f*amount;
                bool art=Platforms.Style(s.Key)>0;
                bool light=!art && (s.Key=="openai" || s.Key=="google" || s.Key=="anthropic" || s.Key=="deepseek");
                Dot(g,Ink,x,y,radius+1.25f);
                Dot(g,Blend(light?C(0xf4f5f6):C(0x4f5561),Aqua,amount),x,y,radius);
                Dot(g,light?C(0xf8f9fb):Sea,x,y,radius-1-.5f*amount);
                if(s.Key=="+")Label(g,s.Badge,x-radius,y-10,radius*2,20,11,Text,true,1,true);
                else {
                    float size=(art?25:s.Key=="codex" || s.Key=="deepseek"?21:18.5f)+amount*2.7f;
                    Platforms.Draw(g,s.Last,x-size/2,y-size/2,size,light);
                }
                float dx=x+radius*.6f,dy=y+radius*.72f;
                Dot(g,Ink,dx,dy,3.8f);
                Dot(g,s.Key==changed?Gold:s.Activity.Total>0?Aqua:C(0x777e8a),dx,dy,2.35f);
            }
        }
    }

    sealed partial class Float {
        readonly PlatformStack stack=new PlatformStack();
        int hotSlot=-1,hotColumn=-1;
        readonly float[] lifts=new float[4],columnHeat=new float[Activity.N];
        double hoverAt=-1;
        float fanFrom;
        int CompactWidth=>BarW+stack.Extra;
        int Mid=>expanded?25:23;
        PlatformStack.Slot Peek=>hotSlot>=0 && hotSlot<stack.Slots.Length?stack.Slots[hotSlot]:null;
        Activity Wave=>Peek?.Activity??activity;
        float Progress(double now)=>prefs.Motion?(float)Math.Min(1,Math.Max(0,(now-hoverAt)/.21)):1;
        float Spread(double now) {
            float remaining=1-Progress(now);
            return (hotSlot>=0?1:0)+(fanFrom-(hotSlot>=0?1:0))*remaining*remaining*remaining;
        }
        void ResizeBar() {
            if(expanded || InDrawer || drag.HasValue || Width==Pixels(CompactWidth,BarH).Width)return;
            var old=Bounds;
            var work=Screen.FromRectangle(old).WorkingArea;
            ApplySize();
            Location=ResizeOrigin(work,old,Size);
            home=Location;
            mouse=PointToClient(Cursor.Position);
        }
        void TrackPreview(Point at) {
            float x=at.X/dpi,y=at.Y/dpi;
            if(InDrawer)x-=ContentX;
            double now=Seconds;
            int slot=stack.Hit(x,y,Mid,Spread(now));
            int column=Activity.Hit(x,y,GraphX,Mid,GraphWidth);
            if(hotSlot==slot && hotColumn==column)return;
            var previous=Wave;
            fanFrom=Spread(now);hoverAt=now;
            hotSlot=slot;hotColumn=column;
            if(prefs.Motion)Wave.EnterFrom(previous,now);
            StartFrames();
            Invalidate();
        }
        void PreviewLinks() {
            for(int i=0;i<stack.Slots.Length;i++) {
                var s=stack.Slots[i];
                float spread=Spread(Seconds);
                float left=stack.Boundary(i,spread),right=stack.Boundary(i+1,spread);
                var r=s.Last;
                string detail=s.Key=="+"?s.Breakdown:data.Title(r.Conversation)+"\n"+L.T(r.Evidence)+" "+r.Model.Or(L.T("未知"))+
                    L.T("  ·  思考 ")+LevelName(r.Level)+ChangeHint(r.Conversation)+QuickAdvice(r);
                Link(left,Mid-19,right-left,38,s.Name+"   "+s.Activity.Total.ToString("N0")+L.T(" Token / 分\n")+detail,Toggle);
            }
            float pitch=GraphWidth/(float)Activity.N;
            for(int i=0;i<Activity.N;i++)
                Link(GraphX+i*pitch,Mid-17,pitch,34,Bucket(i)+"  ·  "+activity.Values[i].ToString("N0")+" Token\n"+
                    (selected==""?L.T("全部会话"):L.T("已锁定会话"))+L.T("  ·  每柱 5 秒"),Toggle);
        }
        static string Bucket(int i)=>i==Activity.N-1?L.T("最近 5 秒"):(Activity.N-i-1)*5+"–"+(Activity.N-i)*5+L.T(" 秒前");
    }
}
