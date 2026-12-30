using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;

namespace WhaleBar {
    static class Ocean {
        public static Color C(int rgb)=>Color.FromArgb(255,(rgb>>16)&255,(rgb>>8)&255,rgb&255);
        public static Color Ink=C(0x1b1c20), Sea=C(0x292b30), Text=C(0xf6f7f8),
            Sub=C(0xabb0b9), Aqua=C(0x75e5c4), Gold=C(0xf3c383), Line=C(0x34363c),
            InputTone=C(0x75e5c4),OutputTone=C(0xffb78c),Tint=C(0x203933), Border=C(0x404247),Quiet=C(0x50545d);
        public static Color Blend(Color a,Color b,float t)=>Color.FromArgb((int)(a.R+(b.R-a.R)*t),
            (int)(a.G+(b.G-a.G)*t),(int)(a.B+(b.B-a.B)*t));
        static double Luminance(Color c) {
            double Channel(double v)=>v<.04045?v/12.92:Math.Pow((v+.055)/1.055,2.4);
            return .2126*Channel(c.R/255d)+.7152*Channel(c.G/255d)+.0722*Channel(c.B/255d);
        }
        public static double Contrast(Color a,Color b) {
            double x=Luminance(a)+.05,y=Luminance(b)+.05;
            return Math.Max(x,y)/Math.Min(x,y);
        }
        static Color Readable(Color tone,double min) {
            for(int i=0;i<=20;i++) {
                Color next=Blend(tone,Text,i/20f);
                if(Contrast(next,Ink)>=min)return next;
            }
            return Text;
        }
        public static void Palette(int bg,int accent,int input,int output) {
            Ink=C(bg);
            bool light=Luminance(Ink)>.179;
            Text=light?C(0x141821):C(0xf6f7f8);
            if(Contrast(Text,Ink)<4.5)Text=light?Color.Black:Color.White;
            Sea=Blend(Ink,Text,.065f);Line=Blend(Ink,Text,.13f);
            Border=Blend(Ink,Text,.19f);Quiet=Blend(Ink,Text,.27f);
            Sub=Readable(Blend(Ink,Text,.68f),4.5);
            Aqua=Readable(C(accent),3.5);
            InputTone=Readable(C(input),3);OutputTone=Readable(C(output),3);
            Gold=Readable(light?C(0x9b4a08):C(0xf3c383),3.5);
            Tint=Blend(Ink,Aqua,.15f);
        }
        static readonly Dictionary<string,Font> fonts=new Dictionary<string,Font>();
        public static string InterfaceFont="Microsoft YaHei UI";
        public static Font Face(float size,bool bold=false,bool number=false,string family=null) {
            family=family??(number?"Segoe UI":InterfaceFont);
            var key=size+"/"+bold+"/"+family;
            if(!fonts.TryGetValue(key,out var font)) {
                font=new Font(family,size,bold?FontStyle.Bold:FontStyle.Regular,GraphicsUnit.Pixel);
                fonts[key]=font;
            }
            return font;
        }
        public static void Label(Graphics g,string text,float x,float y,float w,float h,float size,Color color,
                                 bool bold=false,int align=0,bool num=false,string family=null) {
            using(var format=new StringFormat{Alignment=(StringAlignment)align,LineAlignment=StringAlignment.Center,
                FormatFlags=StringFormatFlags.NoWrap,Trimming=StringTrimming.EllipsisCharacter})
            using(var brush=new SolidBrush(color))g.DrawString(text,Face(size,bold,num,family),brush,new RectangleF(x,y,w,h),format);
        }
        public static GraphicsPath Round(float x,float y,float w,float h,float r) {
            var p=new GraphicsPath();
            r=Math.Min(r,Math.Min(w,h)/2);
            p.AddArc(x,y,2*r,2*r,180,90);p.AddArc(x+w-2*r,y,2*r,2*r,270,90);
            p.AddArc(x+w-2*r,y+h-2*r,2*r,2*r,0,90);p.AddArc(x,y+h-2*r,2*r,2*r,90,90);p.CloseFigure();
            return p;
        }
        public static void Box(Graphics g,float x,float y,float w,float h,float r,Color c) {
            if(w<=0||h<=0)return;
            using(var p=Round(x,y,w,h,r))using(var b=new SolidBrush(c))g.FillPath(b,p);
        }
        public static void Stroke(Graphics g,Color c,float width,params PointF[] points) {
            using(var pen=new Pen(c,width){StartCap=LineCap.Round,EndCap=LineCap.Round,LineJoin=LineJoin.Round})
                g.DrawLines(pen,points);
        }
        public static void Dot(Graphics g,Color c,float x,float y,float r) {
            using(var brush=new SolidBrush(c))g.FillEllipse(brush,x-r,y-r,2*r,2*r);
        }
        public static void LineAt(Graphics g,int y,int w) {
            using(var brush=new SolidBrush(Line))g.FillRectangle(brush,18,y,w-36,1);
        }
        public static void Mark(Graphics g,float size) {
            float scale=size/100;
            Box(g,0,0,size,size,25*scale,Ink);
            float[] heights={21,44,62,34,22};
            for(int i=0;i<5;i++) Box(g,(18+14*i)*scale,(50-heights[i]/2)*scale,9*scale,heights[i]*scale,4.5f*scale,Aqua);
        }
    }
}
