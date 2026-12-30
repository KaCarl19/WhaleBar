using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;

namespace WhaleBar {
    // Each column covers five seconds. The resting dot is a baseline, never simulated traffic.
    sealed class Activity {
        public const int N=12;
        public readonly long[] Values=new long[N];
        readonly float[] from=new float[N], target=new float[N];
        double changedAt=-1,sampleAt=-1,duration=.4;
        public long Total {get;private set;}
        public long Input {get;private set;}
        public long Output=>Total-Input;
        public bool Moving(double clock)=>clock-sampleAt<.46 || clock-changedAt<duration;
        public float Sweep(double clock)=>(float)Math.Max(0,Math.Min(1,(clock-sampleAt)/.46));
        internal float Ratio(int i,double clock)=>from[i]+(target[i]-from[i])*Tween.Ease((clock-changedAt)/duration);
        public void EnterFrom(Activity previous,double clock) {
            if(previous==this)return;
            for(int i=0;i<N;i++)from[i]=previous.Ratio(i,clock);
            changedAt=clock;duration=.17;
        }
        public void Update(DateTime at,IEnumerable<Receipt> rows,double clock) {
            Array.Clear(Values,0,N);
            Total=Input=0;
            foreach(var row in rows) {
                if(row.At>at)continue;
                var age=(at-row.At).TotalSeconds;
                if(age>=60)break;
                Values[N-1-(int)(age/5)]+=row.Total;
                Total+=row.Total;
                Input+=row.Input;
            }
            long peak=1;
            for(int i=0;i<N;i++) {
                peak=Math.Max(peak,Values[i]);
            }
            sampleAt=clock;
            for(int i=0;i<N;i++)if(target[i]!=(float)Values[i]/peak) {
                for(int j=0;j<N;j++)from[j]=Ratio(j,clock);
                for(int j=0;j<N;j++)target[j]=(float)Values[j]/peak;
                changedAt=clock;duration=.4;
                break;
            }
        }
        public static int Hit(float x,float y,float left,float mid,float width)=>
            Math.Abs(y-mid)<=17 && x>=left && x<left+width?(int)((x-left)*N/width):-1;
        public void Draw(Graphics g,float x,float mid,float width,double clock,bool motion,float[] hover) {
            float progress=motion?Sweep(clock):1;
            float pitch=width/N;
            var state=g.Save();
            g.SetClip(new RectangleF(x,mid-16,width,32),CombineMode.Intersect);
            for(int i=0;i<N;i++) {
                float ratio=motion?Ratio(i,clock):target[i];
                float dx=x+(i+.5f)*pitch;
                float h=2.8f+20.2f*ratio;
                int alpha=144+(int)(111*(i+1)/(float)N);
                var c=ratio>0?Color.FromArgb(alpha,Ocean.Aqua):Ocean.Quiet;
                float lift=hover[i],near=Math.Max(i>0?hover[i-1]:0,i<N-1?hover[i+1]:0);
                float w=2.96f+lift*.72f;
                h*=1+lift*.22f+(ratio>0?near*.09f:0);
                float sheen=Math.Max(0,1-Math.Abs((N+2)*progress-1.5f-i)/1.5f);
                if(lift>0 || sheen>0)c=Ocean.Blend(Ocean.Blend(Ocean.Ink,c,c.A/255f),Ocean.Text,Math.Max(lift,sheen*(ratio>0?.55f:.18f)));
                Ocean.Box(g,dx-w/2,mid-h/2,w,h,Math.Min(h,w)/2,c);
            }
            g.Restore(state);
        }
    }
}
