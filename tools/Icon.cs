using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
namespace WhaleBar {
    static class IconBuilder {
        public static void Main() {
            // Bake compact textures at build time. The portable app never decodes the original sheets.
            string[] styles={"portraits","pixels","heads"};
            using(var qwen=new Bitmap(@"assets\qwen.png"))
            using(var fish=new Bitmap(@"assets\deepseek.png"))
            using(var companions=new Bitmap(@"assets\companions.png"))
            foreach(var name in styles)using(var src=new Bitmap(@"assets\"+name+".png"))
            using(var atlas=new Bitmap(512,384))using(var g=Graphics.FromImage(atlas)) {
                g.InterpolationMode=InterpolationMode.HighQualityBicubic;
                g.PixelOffsetMode=PixelOffsetMode.HighQuality;
                // Each texture is a 4 x 3 grid. Leave a transparent gutter for filtering.
                int[] edges=name=="pixels"?new[]{0,360,709,1060,src.Width}:new[]{0,src.Width/4,src.Width/2,src.Width*3/4,src.Width};
                for(int n=0;n<12;n++) {
                    int i=n%4,j=n/4;
                    int style=System.Array.IndexOf(styles,name);
                    Bitmap sheet=src;
                    int x=edges[i],w=edges[i+1]-x,h=src.Height/3,y=h*j;
                    if(style==0 && j>0 && i<2) {
                        x=i==0?0:374;w=i==0?374:350;
                    }else if(style>0 && (n==4 || n==5)) {
                        sheet=n==4?fish:qwen;
                        w=sheet.Width/3;h=sheet.Height;x=w*style;y=0;
                        if(n==4){w=style==1?676:752;x=style==1?744:1420;}
                    }else if(style>0 && (n==2 || n==3 || n==8)) {
                        sheet=companions;w=sheet.Width/3;h=sheet.Height/2;x=(n==8?2:n-2)*w;y=(style-1)*h;
                    }
                    g.DrawImage(sheet,new Rectangle(128*i+2,128*j+2,124,124),new Rectangle(x,y,w,h),GraphicsUnit.Pixel);
                }
                atlas.Save(@"out\"+name+".png",ImageFormat.Png);
            }
            int[] sizes={16,24,32,48,64,128,256};
            using(var output=new BinaryWriter(File.Create(@"out\WhaleBar.ico"))) {
                output.Write((ushort)0);output.Write((ushort)1);output.Write((ushort)sizes.Length);
                int offset=6+sizes.Length*16;
                using(var data=new MemoryStream()){
                    foreach(int size in sizes) {
                        int start=(int)data.Position;
                        using(var image=new Bitmap(size,size))using(var g=Graphics.FromImage(image)) {
                            g.SmoothingMode=SmoothingMode.AntiAlias;
                            Ocean.Mark(g,size);
                            using(var png=new MemoryStream()) {image.Save(png,ImageFormat.Png);png.WriteTo(data);}
                        }
                        output.Write((byte)size);output.Write((byte)size);output.Write((ushort)0);
                        output.Write((ushort)1);output.Write((ushort)32);
                        output.Write((int)data.Position-start);output.Write(offset+start);
                    }
                    output.Write(data.ToArray());
                }
            }
        }
    }
}
