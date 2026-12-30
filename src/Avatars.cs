using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;
using static WhaleBar.Ocean;

namespace WhaleBar {
    static partial class Platforms {
        public static readonly string[] Keys={"codex","openai","anthropic","google","deepseek","qwen","kimi","xai","mistral","copilot","openrouter","ollama"};
        public static Prefs Styles;
        static readonly string[] sheets={"portraits.png","pixels.png","heads.png"};
        static readonly Bitmap[] art=new Bitmap[sheets.Length];
        public static bool KnownStyle(int style)=>style>=0 && style<=sheets.Length;
        public static int Style(string key) {
            if(Styles==null || Array.IndexOf(Keys,key)<0)return 0;
            return Styles.PlatformStyles.TryGetValue(key,out var style) && KnownStyle(style)?style:Styles.IconStyle;
        }
        public static void ReleaseArt() {
            for(int i=0;i<art.Length;i++){art[i]?.Dispose();art[i]=null;}
        }
        static bool DrawArt(Graphics g,string id,int style,float x,float y,float size) {
            int index=Array.IndexOf(Keys,id);
            if(index<0 || style<1 || style>art.Length)return false;
            if(art[style-1]==null) {
                using(var stream=typeof(Platforms).Assembly.GetManifestResourceStream(sheets[style-1])) {
                    if(stream==null)return false;
                    using(var source=new Bitmap(stream))art[style-1]=new Bitmap(source);
                }
            }
            var state=g.Save();
            g.InterpolationMode=InterpolationMode.HighQualityBicubic;
            g.PixelOffsetMode=PixelOffsetMode.HighQuality;
            int sx=index%4*128,sy=index/4*128;
            g.DrawImage(art[style-1],new RectangleF(x,y,size,size),new RectangleF(sx+1,sy+1,126,126),GraphicsUnit.Pixel);
            g.Restore(state);
            return true;
        }
    }

    sealed partial class Float {
        static readonly string[] styleNames={"标志","立绘","像素","大头"};
        static readonly string[] origins={
            "机械龙娘 · 伙伴改绘","白发龙娘 · 社区","橙发学者 · Clawd","异瞳猫娘 · 社区",
            "大肥鱼 · 社区","千问大小姐 · 官方","月夜少女 · 社区","Ani · 官方角色",
            "红帽法师 · 社区","飞行员 · 原创","双箭头 · 原创","羊驼 · 标志改绘"
        };
        void IconSettings(Graphics g) {
            Label(g,L.T("全局样式"),16,147,73,25,12,Sub);
            for(int i=0;i<styleNames.Length;i++) {
                int style=i;
                ButtonAt(g,L.T(styleNames[i]),91+i*64,146,57,26,()=>{prefs.IconStyle=style;Save();Invalidate();},
                    new[]{L.T("平台标志"),L.T("柔和立绘"),L.T("像素团子"),L.T("Doro 大头")}[i],prefs.IconStyle==i);
            }
            for(int row=0;row<IconRows;row++) {
                int i=page*IconRows+row;if(i>=Platforms.Keys.Length)break;
                int y=180+row*40;string key=Platforms.Keys[i];
                int chosen=prefs.PlatformStyles.TryGetValue(key,out int s) && Platforms.KnownStyle(s)?s:-1;
                var r=new Receipt{Provider=key};
                string name=Platforms.Name(r);
                Label(g,name,16,y,117,19,12,Ocean.Text,true);
                Label(g,L.T(origins[i]),16,y+17,117,17,10.5f,Sub);
                Link(12,y,113,35,name+"  ·  "+L.T(origins[i])+"\n"+(chosen<0?L.T("跟随全局"):L.T("独立样式"))+"  ·  "+L.T(styleNames[Platforms.Style(key)]));
                for(int j=-1;j<4;j++) {
                    int style=j,x=171+43*j;
                    string id="art"+row+"/"+j;
                    float over=Over(id,x,y,39,35);
                    float mark=(float)Smooth(id,chosen==style?1:0,key,.15);
                    Box(g,x,y,39,35,8,Blend(Blend(Sea,Line,over),Tint,mark));
                    if(mark>0)using(var pen=new Pen(Color.FromArgb((int)(255*mark),Aqua),1.25f))
                        using(var box=Round(x+.6f,y+.6f,38,34,8))g.DrawPath(pen,box);
                    if(j<0)Label(g,L.T("跟随"),x,y-1,39,35,11,Blend(Sub,Aqua,mark),chosen<0,1);
                    else {
                        float size=(j==0?21:29)+over*4;
                        Platforms.DrawAs(g,r,x+(39-size)*.5f,y+(35-size)*.5f-over,size,j);
                    }
                    Link(x,y,39,35,name+"  ·  "+(j<0?L.T("跟随全局"):L.T(styleNames[j])),()=>{
                        if(style<0)prefs.PlatformStyles.Remove(key);
                        else prefs.PlatformStyles[key]=style;
                        Save();Invalidate();
                    });
                }
            }
            PaneFooter(g,L.T("全部跟随"),()=>{prefs.PlatformStyles.Clear();Save();Invalidate();});
        }
    }
}
