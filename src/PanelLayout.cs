using System;
using System.Drawing;
using System.Windows.Forms;
using static WhaleBar.Ocean;

namespace WhaleBar {
    sealed partial class Float {
        const int ListMinimum=280;
        int panelHeight=PanelH,resizeEdge,resizeStart;
        Rectangle resizeBounds,resizeWork;
        bool IsList=>tab==0 && !threadDetails || tab==4 && selected=="";
        int MinimumPanel=>IsList?ListMinimum:PanelH;
        int PreferredHeight(Rectangle work)=>Math.Max(MinimumPanel,Math.Min(prefs.PanelHeight,(int)(work.Height/dpi)));
        int Footer=>H-47;
        int ListRows=>Math.Max(1,(Footer-Body)/55);
        int IconRows=>Math.Max(1,(Footer-180)/40);
        int CompareRows=>Math.Max(1,(Footer-252)/29);
        int ResizeEdge(Point at) {
            if(!expanded || InfoOnly || at.X<12*dpi || at.X>Pixels(W,H).Width-12*dpi || at.Y<0 || at.Y>=Height)return 0;
            return at.Y<6*dpi?-1:at.Y>=Height-8*dpi?1:0;
        }
        void DrawHandles(Graphics g) {
            for(int i=-1;i<=1;i+=2) {
                bool active=resizeEdge==i || ResizeEdge(mouse)==i;
                float w=active?47:32;
                Box(g,(W-w)/2,i<0?2:H-5,w,3,1.5f,active?Aqua:Line);
            }
        }
        // Convert the panel to the actual 98-high docked grip before storing the
        // compact bar's centre. Reusing the 46-high bar's top caused a 26px jump.
        internal static int GripCenter(Rectangle area,Rectangle panel,int gripHeight) {
            bool bottom=panel.Top+panel.Height/2>area.Top+area.Height/2;
            return (bottom?panel.Bottom-gripHeight:panel.Top)+gripHeight/2;
        }
        void RememberPanelOrigin(Rectangle area) {
            if(side!=0)MoveToEdge(area,GripCenter(area,Bounds,Pixels(Grip,DrawerHeight).Height));
            else home=ResizeOrigin(area,InfoOpen?new Rectangle(restoreLeft,Top,Pixels(W,H).Width,Height):Bounds,Pixels(CompactWidth,BarH));
        }
        void FitPanel() {
            if(!expanded || resizeEdge!=0)return;
            var work=Screen.FromRectangle(Bounds).WorkingArea;
            int desired=PreferredHeight(work);
            if(panelHeight==desired)return;
            panelHeight=desired;
            ApplySize(ResizeOrigin(work,Bounds,Pixels(WindowW,H)));
            mouse=MainPoint(PointToClient(Cursor.Position));TrackPreview(mouse);Invalidate();
        }
        void BeginPanelResize(Point at) {
            sortOpen=false;resizeEdge=ResizeEdge(at);
            resizeBounds=Bounds;resizeWork=Screen.FromRectangle(Bounds).WorkingArea;
            // Use the event position, since the cursor may already have moved on.
            resizeStart=PointToScreen(at).Y;Capture=true;Cursor=Cursors.SizeNS;
            Invalidate();
        }
        void ResizePanel(Point location) {
            int delta=PointToScreen(location).Y-resizeStart;
            int raw=resizeBounds.Height+resizeEdge*delta;
            int max=resizeEdge>0?resizeWork.Bottom-resizeBounds.Top:resizeBounds.Bottom-resizeWork.Top;
            int height=Math.Max(MinimumPanel,Math.Min((int)(max/dpi),(int)Math.Round(raw/dpi)));
            if(height==panelHeight)return;
            int oldRows=ListRows;int first=page*oldRows;
            panelHeight=height;
            if(IsList)page=first/ListRows;
            int top=resizeEdge>0?resizeBounds.Top:resizeBounds.Bottom-Pixels(0,H).Height;
            ApplySize(new Point(resizeBounds.Left,top));
            mouse=MainPoint(PointToClient(Cursor.Position));Invalidate();
        }
        void EndPanelResize() {
            resizeEdge=0;
            if(Height!=resizeBounds.Height) {
                prefs.PanelHeight=panelHeight;
                RememberPanelOrigin(resizeWork);
                Save();
            }
            Cursor=ResizeEdge(mouse)!=0?Cursors.SizeNS:Cursors.SizeAll;
            Invalidate();
        }
    }
}
