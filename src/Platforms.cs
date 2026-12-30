using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using static WhaleBar.Ocean;

namespace WhaleBar {
    // Provider identity is independent of the confidence of the recorded model.
    static partial class Platforms {
        public static string Id(Receipt r) {
            if(r==null)return "";
            var id=r.Provider.ToLowerInvariant();
            if(id=="openai" && r.Source=="Codex")return "codex";
            switch(id) {
                case "claude":return "anthropic";
                case "gemini":case "google-ai":case "google-vertex":return "google";
                case "chatgpt":return "openai";
                case "github-copilot":return "copilot";
                case "grok":return "xai";
                case "moonshot":case "moonshotai":return "kimi";
                case "alibaba":case "dashscope":return "qwen";
                default:return id;
            }
        }
        public static string Name(Receipt r) {
            switch(Id(r)) {
                case "codex":return "OpenAI Codex";
                case "openai":return "OpenAI";
                case "google":return "Google Gemini";
                case "anthropic":return "Claude";
                case "xai":return "xAI";
                case "openrouter":return "OpenRouter";
                case "deepseek":return "DeepSeek";
                case "ollama":return "Ollama";
                case "copilot":return "GitHub Copilot";
                case "qwen":return "Qwen";
                case "kimi":return "Kimi";
                case "mistral":return "Mistral";
                case "":return L.T("暂无回执");
                default:return r.Provider;
            }
        }
        static PointF P(double x,double y)=>new PointF((float)x,(float)y);
        public static void Draw(Graphics g,Receipt r,float x,float y,float size,bool light=false) {
            DrawAs(g,r,x,y,size,Style(Id(r)),light);
        }
        public static void DrawAs(Graphics g,Receipt r,float x,float y,float size,int style,bool light=false) {
            DrawId(g,Id(r),x,y,size,style,light);
        }
        public static void DrawHost(Graphics g,string source,float x,float y,float size) {
            string id=source=="Claude"?"anthropic":source=="Antigravity"?"google":source.ToLowerInvariant();
            DrawId(g,id,x,y,size,Style(id),false);
        }
        static void DrawId(Graphics g,string id,float x,float y,float size,int style,bool light) {
            if(style>0 && DrawArt(g,id,style,x,y,size))return;
            var state=g.Save();
            g.TranslateTransform(x+size*.5f,y+size*.5f);
            g.ScaleTransform(size/24,size/24);
            switch(id) {
                case "codex": Codex(g);break;
                case "openai": Blossom(g,light?C(0x1b1c20):Text);break;
                case "google": Gemini(g);break;
                case "anthropic": Claude(g);break;
                case "openrouter":
                    Stroke(g,Text,3,P(-10,0),P(-6,0),P(2,-6),P(8,-6));
                    Stroke(g,Text,3,P(-5,0),P(2,6),P(8,6));
                    for(int k=-1;k<=1;k+=2)g.FillPolygon(Brushes.White,new[]{P(5,6*k-4),P(12,6*k),P(5,6*k+4)});
                    break;
                case "ollama":
                    using(var path=new GraphicsPath())using(var pen=new Pen(Text,1.6f)) {
                        path.AddBezier(-7,9,-10,4,-5,1,-6,-3);
                        path.AddBezier(-6,-3,-10,-13,-5,-14,-3,-6);
                        path.AddBezier(-3,-6,-1,-7,1,-7,3,-6);
                        path.AddBezier(3,-6,5,-14,10,-13,6,-3);
                        path.AddBezier(6,-3,5,1,10,4,7,9);
                        path.AddBezier(7,9,4,13,-4,13,-7,9);
                        g.DrawPath(pen,path);g.DrawEllipse(pen,-4,2,8,6);
                    }
                    Dot(g,Text,-3,-.5f,1);Dot(g,Text,3,-.5f,1);Dot(g,Text,0,4.5f,1);break;
                case "xai":
                    Stroke(g,Text,3,P(-9,-6),P(6,9));Stroke(g,Text,3,P(7,-9),P(-9,8));
                    Stroke(g,Text,2.3f,P(10,-10),P(10,9));break;
                case "kimi":
                    Stroke(g,Text,3.6f,P(-7,-8),P(-7,8));
                    Stroke(g,Text,3.6f,P(4,-5),P(-4,0),P(7,8));
                    Dot(g,C(0x669dff),8,-9,2.7f);break;
                case "mistral":
                    for(int i=0;i<5;i++)for(int j=0;j<5;j++)
                        if(j==0||j==4||i==j&&i<=2||4-j==i&&i<=2)
                            Box(g,j*4.4f-11,i*4-10,4.45f,4.05f,.1f,C(0xffd855-0x002012*i));
                    break;
                case "qwen":
                    for(int i=0;i<3;i++) {
                        Stroke(g,C(0xa392ff),2.2f,P(-7,-5),P(-3,-5),P(0,-10),P(6,0),P(-1,0),P(2,-5));
                        g.RotateTransform(120);
                    }
                    break;
                case "copilot":
                    Box(g,-11,-7,22,16,6,Text);
                    foreach(int i in new[]{-1,1}) {Box(g,5*i-4,-5,8,7,2,Ink);Dot(g,Ink,3*i,5,1.5f);}
                    break;
                case "deepseek":
                    DeepSeek(g,light || Contrast(Ink,Color.White)<3,size);break;
                case "":
                    for(int i=-1;i<=1;i++)Dot(g,Sub,6*i,0,1.8f);
                    break;
                default:
                    Box(g,-11,-11,22,22,6,Line);
                    Label(g,id.Substring(0,Math.Min(2,id.Length)).ToUpperInvariant(),-12,-12,24,24,11,Text,true,1,true);
                    break;
            }
            g.Restore(state);
        }
        static void DeepSeek(Graphics g,bool light,float size) {
            // Filled silhouette with transparent belly and eye cutouts. Keep the eye open at tray scale.
            using(var body=new GraphicsPath(FillMode.Alternate))
            using(var blue=new SolidBrush(light?C(0x416cf5):C(0x6095ff))) {
                var state=g.Save();
                g.TranslateTransform(-12,-12);
                body.AddBezier(0,11,0,6.8f,3.1f,3,8.8f,3.9f);
                body.AddBezier(8.8f,3.9f,10.2f,3.5f,12.1f,2.5f,13,3.4f);
                body.AddBezier(13,3.4f,11.7f,4,11.7f,4.9f,12.3f,5.5f);
                body.AddBezier(12.3f,5.5f,14.5f,7,15.9f,9.1f,17.55f,9.5f);
                body.AddLine(17.55f,9.5f,18,8.25f);
                body.AddBezier(18,8.25f,16.1f,7,15.35f,4.7f,16.6f,2.5f);
                body.AddBezier(16.6f,2.5f,17.1f,4.8f,19.1f,3.8f,19.55f,6);
                body.AddBezier(19.55f,6,21.3f,4.6f,22.1f,5.9f,23.8f,4.1f);
                body.AddBezier(23.8f,4.1f,24.2f,6.8f,22.1f,8.45f,20.2f,8.65f);
                body.AddBezier(20.2f,8.65f,20,12,18.9f,14.5f,16.7f,16.8f);
                body.AddBezier(16.7f,16.8f,22.3f,18.5f,17.25f,19.4f,15,18.3f);
                body.AddBezier(15,18.3f,9.3f,23,0,18.8f,0,11);
                body.CloseFigure();
                body.AddBezier(1.6f,9.25f,3.4f,8.3f,7.8f,9.7f,10,12.7f);
                body.AddBezier(10,12.7f,11.6f,14.8f,12.5f,17,14.65f,18.15f);
                body.AddBezier(14.65f,18.15f,11.2f,18.6f,6.2f,12.1f,8.25f,17.25f);
                body.AddBezier(8.25f,17.25f,6.6f,18.8f,1.8f,14.6f,1.6f,9.25f);
                body.CloseFigure();
                body.AddBezier(12.25f,10.15f,13.2f,8.7f,15.6f,10.9f,16,12.4f);
                body.AddBezier(16,12.4f,14.8f,13.2f,13.45f,12.25f,13.7f,11.1f);
                body.AddBezier(13.7f,11.1f,13.8f,10.35f,12.6f,10.65f,12.25f,10.15f);
                body.CloseFigure();
                float d=size<26?1.15f:.8f;
                body.AddEllipse(12.75f-d/2,11.25f-d/2,d,d);
                g.FillPath(blue,body);g.Restore(state);
            }
        }
        static void Codex(Graphics g) {
            using(var path=new GraphicsPath()) {
                for(int i=0;i<6;i++) {
                    double a=(i*60-104)*Math.PI/180;
                    path.AddArc((float)Math.Cos(a)*5.4f-6,(float)Math.Sin(a)*5.4f-6,12,12,i*60-164,120);
                }
                path.CloseFigure();
                using(var fill=new PathGradientBrush(path){CenterColor=C(0x008de8),SurroundColors=new[]{C(0xb8f1ff)}})
                using(var edge=new Pen(C(0xabeaff),.9f)){g.FillPath(fill,path);g.DrawPath(edge,path);}
            }
            using(var p=new GraphicsPath())using(var fill=new LinearGradientBrush(P(0,-5),P(0,6),C(0x04557a),C(0x082051))) {
                p.AddBezier(-4,-1,-5,-3.7f,-3.4f,-5,0,-3.7f);
                p.AddLine(0,-3.7f,4,-2.3f);p.AddBezier(4,-2.3f,6,-1.5f,5,.8f,3,.9f);
                p.AddBezier(3,.9f,1,.9f,1,2,.6f,4);
                p.AddBezier(.6f,4,0,6,-2,6,-2.6f,3);
                g.FillPath(fill,p);
            }
        }
        static void Gemini(Graphics g) {
            using(var p=new GraphicsPath()) {
                p.AddBezier(0,-12,1,-5,5,-1,12,0);
                p.AddBezier(12,0,5,1,1,5,0,12);
                p.AddBezier(0,12,-1,5,-5,1,-12,0);
                p.AddBezier(-12,0,-5,-1,-1,-5,0,-12);
                using(var gradient=new LinearGradientBrush(P(-8,-8),P(7,7),Color.Red,Color.Blue)) {
                    gradient.InterpolationColors=new ColorBlend{
                        Colors=new[]{C(0xf64c3d),C(0xffb82f),C(0x3cca83),C(0x4296ff),C(0x766fff)},
                        Positions=new[]{0f,.25f,.42f,.67f,1f}};
                    g.FillPath(gradient,p);
                }
            }
        }
        static void Claude(Graphics g) {
            double[] a={-7,19,43,63,83,106,126,149,164,186,207,233,249,268,291,312,332};
            double[] radii={10.9,11,10.6,11.8,9,11.6,11.9,10.6,11.7,9.5,11.8,10.5,11,10.5,11.3,10.8,10.5};
            var c=C(0xf08b61);
            Dot(g,c,0,0,3.9f);
            for(int i=0;i<a.Length;i++) {
                double rad=a[i]*Math.PI/180;
                Stroke(g,c,i%3==0?2.25f:1.87f,P(0,0),P(Math.Cos(rad)*radii[i],Math.Sin(rad)*radii[i]));
            }
        }
        static void Blossom(Graphics g,Color color) {
            using(var pen=new Pen(color,1.8f){LineJoin=LineJoin.Round,StartCap=LineCap.Round}) {
                for(int i=0;i<6;i++) {
                    using(var path=new GraphicsPath()) {
                        path.AddArc(-5.34f,-11.06f,11.08f,11.08f,-28,-152);
                        path.AddLine(-5.34f,-5.52f,-5.34f,0);
                        path.AddLine(-5.34f,0,0,3.083f);
                        g.DrawPath(pen,path);
                    }
                    g.RotateTransform(60);
                }
            }
        }
    }
}
