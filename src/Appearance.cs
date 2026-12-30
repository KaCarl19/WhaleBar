using System;
using System.Drawing;
using System.Windows.Forms;
using static WhaleBar.Ocean;

namespace WhaleBar {
    sealed partial class Float {
        static readonly int[][] themes={
            new[]{0x1b1c20,0x75e5c4,0x75e5c4,0xffb78c},
            new[]{0x171c31,0xb3a4ff,0x84d8ff,0xee9ee7},
            new[]{0xf6f9fd,0x1c609c,0x007e75,0xb24323},
            new[]{0xfff6e7,0xab4232,0x187454,0xbb5516},
            new[]{0x111820,0x77ceff,0x77ceff,0xfbc456}
        };
        void UseColors(bool save) {
            Palette(prefs.BaseColor,prefs.AccentColor,prefs.InputColor,prefs.OutputColor);
            BackColor=Ink;
            if(tray!=null) {
                var old=tray.Icon;tray.Icon=MakeIcon();old?.Dispose();
            }
            if(save){Save();Invalidate();}
        }
        void AppearanceMenu(ContextMenuStrip menu) {
            menu.Items.Add(L.T("浮窗配色"),null,(s,e)=>{Restore();OpenPane(Pane.Colors);});
            var edge=(ToolStripMenuItem)menu.Items.Add(L.T("贴边时收成抽屉"),null,(s,e)=>{
                prefs.Drawer=!(prefs.Drawer && prefs.Snap);
                if(prefs.Drawer)prefs.Snap=true;
                SetSide(prefs.Drawer?EdgeOf(Screen.FromRectangle(Bounds).WorkingArea,Bounds):0);
                Save();
            });
            menu.Opening+=(s,e)=>edge.Checked=prefs.Drawer && prefs.Snap;
            var place=new ToolStripMenuItem(L.T("停靠位置"));
            menu.Items.Add(place);
            place.DropDownItems.Add(L.T("靠左"),null,(s,e)=>Place(-1));
            place.DropDownItems.Add(L.T("靠右"),null,(s,e)=>Place(1));
            place.DropDownItems.Add(L.T("离开边缘"),null,(s,e)=>Place(0));
        }
    }
}
