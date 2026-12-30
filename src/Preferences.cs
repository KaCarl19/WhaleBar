using System;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using static WhaleBar.Ocean;

namespace WhaleBar {
    sealed partial class Float {
        enum Pane {Main,Icons,Colors,Connect,Receipts,ProcessNames,Rates,Language,Updates}
        static string LanguageLabel=>L.Code=="en"?"Language":L.T("语言")+"  ·  Language";
        void ChooseLanguage(string value) {
            prefs.Language=L.Normalize(value);
            L.Apply(prefs.Language);
            hint.SetToolTip(this,null);currentTip="";
            hits.Clear();paneMessage="";
            BuildMenu();RefreshView();Save();Invalidate();
        }
        void LanguagePane(Graphics g) {
            for(int i=0;i<L.Codes.Length;i++) {
                string code=L.Codes[i];
                bool chosen=code==prefs.Language;
                int x=15+(i%2)*168,y=157+(i/2)*57;
                float over=Over("locale"+i,x,y,158,46);
                float glow=(float)Smooth("chosenLocale"+i,chosen?1:0,null,.16);
                Box(g,x,y-over,158,46,11,Blend(Sea,Aqua,.09f*over+.14f*glow));
                float cy=y+23-over;
                Dot(g,Blend(Border,Aqua,glow),x+139,cy,6);
                Dot(g,Sea,x+139,cy,4.5f);
                if(glow>0)Dot(g,Aqua,x+139,cy,glow*3);
                string name=L.Name(code);
                Label(g,name,x+13,y-over,115,46,13.5f,chosen?Aqua:Ocean.Text,chosen,0,false,L.Font(code==L.Auto?L.Code:code));
                Link(x,y,158,46,L.T("切换界面语言")+"  ·  "+name,()=>ChooseLanguage(code));
            }
            LineAt(g,Footer,W);
            Label(g,L.T("即时生效，自动保存"),16,Footer+6,322,32,12,Sub,false,1);
        }
        Pane pane;
        TextBox extraInput;
        string paneMessage="";
        int colorSlot,dragChannel=-1;
        void OpenPane(Pane next) {
            Go(5);pane=next;OpenPage(1);
            if(next==Pane.ProcessNames) {
                extraInput=new TextBox{BorderStyle=BorderStyle.None,BackColor=Sea,ForeColor=Ocean.Text,
                    Font=Face(13*dpi),Text=prefs.Extra,MaxLength=1000,
                    Left=(int)(26*dpi),Top=(int)(191*dpi),Width=(int)(303*dpi)};
                Controls.Add(extraInput);extraInput.Focus();extraInput.SelectAll();
            }
            Invalidate();
        }
        void LeavePane() {
            if(dragChannel>=0)EndColorDrag();
            if(extraInput!=null){Controls.Remove(extraInput);extraInput.Dispose();extraInput=null;}
            pane=Pane.Main;paneMessage="";
        }
        void ApplyNames() {
            if(extraInput==null)return;
            prefs.Extra=string.Join(",",extraInput.Text.Split(',', '，').Select(s=>s.Trim())
                .Select(s=>s.EndsWith(".exe",StringComparison.OrdinalIgnoreCase)?s.Substring(0,s.Length-4):s)
                .Where(s=>s.Length>0 && s.Length<=100 && s.IndexOfAny(new[]{'\\','/',':','*','?'})<0)
                .Distinct(StringComparer.OrdinalIgnoreCase));
            Save();Tick();Go(5);
        }
        void CopySetting(string text) {
            try{Clipboard.SetText(text);paneMessage=L.T("已复制");}
            catch(System.Runtime.InteropServices.ExternalException){paneMessage=L.T("复制失败，请重试");}
            Invalidate();
        }
        void PaneFooter(Graphics g,string label,Action action) {
            LineAt(g,Footer,W);
            int width=pageLimit>1?151:165;
            ButtonAt(g,label,15,Footer+8,width,29,action);
            if(paneMessage!="")Label(g,paneMessage,24+width,Footer+8,313-width,29,11.5f,Aqua);
            Pager(g);
        }
        void DrawPane(Graphics g) {
            string[] titles={"",L.T("平台图标"),L.T("浮窗配色"),L.T("接入方式"),L.T("用量回执"),L.T("更多进程"),L.T("计价说明"),L.T("选择界面语言"),L.T("GitHub 更新")};
            Arrow(g,23,128,-1,0);
            Label(g,L.T("设置"),31,114,63,28,12,Aqua);
            Link(10,112,84,31,L.T("返回设置  Esc"),()=>Go(5));
            Label(g,titles[(int)pane],90,113,176,30,13.5f,Ocean.Text,true,1);
            Label(g,savingFailed?L.T("保存失败"):pane==Pane.Icons || pane==Pane.Colors?L.T("自动保存"):"",244,114,94,28,11.5f,savingFailed?Gold:Sub,false,2);
            if(pane==Pane.Icons){pageLimit=(Platforms.Keys.Length+IconRows-1)/IconRows;page=Math.Min(page,pageLimit-1);IconSettings(g);return;}
            if(pane==Pane.Colors){ColorSettings(g);return;}
            if(pane==Pane.Language){LanguagePane(g);return;}
            if(pane==Pane.Updates){UpdatePane(g);return;}
            if(pane==Pane.ProcessNames) {
                Label(g,L.T("补充客户端进程名"),17,151,320,25,13,Ocean.Text,true);
                Box(g,16,182,323,37,8,Sea);
                Label(g,L.T("多个名称用逗号分隔，可以省略 .exe"),18,226,320,24,12,Sub);
                bool watch=prefs.Native && prefs.TrackTools;
                Label(g,L.T("按对话识别工具进程"),18,253,200,27,12.5f,Ocean.Text,true);
                ButtonAt(g,!prefs.Native?L.T("本机接入已关"):watch?L.T("已开启"):L.T("已关闭"),233,254,101,26,()=>{
                    if(!prefs.Native)return;
                    prefs.TrackTools=!prefs.TrackTools;Save();Tick();Invalidate();
                },L.T("只读核对本机同一用户的 Codex、Claude 工具进程环境块中的会话编号。\n不保存环境变量，不上传数据。关闭后清除工具统计。"),watch);
                var extra=prefs.Extra.Split(',');
                string found=string.Join(L.T("、"),data.Clients.Where(c=>extra.Contains(c.Name,StringComparer.OrdinalIgnoreCase)).Select(c=>c.Name).Distinct());
                Label(g,L.T("已识别  ")+found.Or(L.T("暂无补充进程")),18,288,320,27,12,Aqua);
                PaneFooter(g,L.T("保存并返回"),ApplyNames);return;
            }
            void Item(int row,string name,string value,string tip="") {
                int y=151+row*62;
                RowGlow(g,"note"+row,10,y,W-20,58);
                Label(g,name,17,y+1,320,25,13,Ocean.Text,true);
                Label(g,value,17,y+25,322,25,12,Sub);
                Link(10,y,W-20,58,name+"\n"+value+(tip==""?"":"\n"+tip));
            }
            if(pane==Pane.Connect) {
                Item(0,prefs.Native?L.T("本机自动发现 · ")+data.Detected.Length+L.T(" 个来源"):L.T("自动发现已关闭"),
                    string.Join(L.T("、"),data.Detected).Or(L.T("在设置中开启自动接入，使用客户端后刷新")));
                Item(1,L.T("API 与自定义工具"),L.T("已有响应可用 bridge/whalebar.py 写入本机回执"),
                    L.T("调用 record(response, provider=平台, session=会话编号)。相同对话请沿用同一编号。"));
                Item(2,L.T("自动关联进程 · ")+usage.Values.Count(u=>u.Automatic)+L.T(" 个会话"),
                    L.T("本条上报 ")+usage.Values.Count(u=>u.Reading!=null)+L.T("    工具实测 ")+usage.Values.Count(u=>u.Tools.Length>0)+L.T("    仅共享 ")+usage.Values.Count(u=>u.GroupOnly),
                    L.T("自动核对客户端登记、会话锁和工具进程携带的会话编号。\n可在「进程」关闭工具识别。共享部分不分摊。"));
                PaneFooter(g,L.T("复制接入文档路径"),()=>CopySetting(Paths.FileInApp("README.md")));
            }else if(pane==Pane.Receipts) {
                Item(0,L.T("近 6 小时 · ")+data.Rows.Length+L.T(" 条有效回执"),string.Join(L.T("、"),data.Rows.GroupBy(r=>r.Source)
                    .Select(s=>s.Key+" "+s.Count())).Or(L.T("暂未收到有效回执")));
                Item(1,L.T("本机回执目录"),Paths.Inbox,L.T("每行一条 JSON，文件名以 .jsonl 结尾。"));
                Item(2,L.T("已略过 ")+data.Suppressed+L.T(" 条备用回执"),L.T("无效 ")+data.Invalid+L.T("   ·   冲突 ")+data.Conflicts+L.T("   ·   读取异常 ")+data.Errors);
                PaneFooter(g,L.T("复制目录路径"),()=>CopySetting(Paths.Inbox));
            }else {
                Item(0,L.T("Token 怎么算"),L.T("输入加输出，缓存和推理已经包含在内"));
                Item(1,L.T("实扣与标准价"),L.T("同一笔回执有两种金额，才能算出百分比差距"),
                    L.T("差距 =（回执实扣 ÷ 标准价 − 1）× 100%。账号额度不按会话拆分。"));
                Item(2,L.T("离线价目 · 2026-12-30"),L.T("标准价仅供参考，套餐、促销和加速可能影响实扣"));
                PaneFooter(g,L.T("复制价目文档路径"),()=>CopySetting(Paths.FileInApp(@"docs\rates.md")));
            }
        }
        int[] ColorsNow()=>new[]{prefs.BaseColor,prefs.AccentColor,prefs.InputColor,prefs.OutputColor};
        void SetTheme(int[] theme) {
            prefs.BaseColor=theme[0];prefs.AccentColor=theme[1];
            prefs.InputColor=theme[2];prefs.OutputColor=theme[3];
        }
        bool StartColorDrag(Point point) {
            if(pane!=Pane.Colors || point.X/dpi<41 || point.X/dpi>292)return false;
            for(int i=0;i<3;i++)if(Math.Abs(point.Y/dpi-240-36*i)<15) {
                dragChannel=i;Capture=true;MoveColor(point.X/dpi);return true;
            }
            return false;
        }
        void MoveColor(float x) {
            int shift=16-8*dragChannel;
            int value=(int)Math.Round(Math.Max(0,Math.Min(255,(x-51)*255/232)));
            var colors=ColorsNow();
            colors[colorSlot]=(colors[colorSlot]&~(255<<shift))|(value<<shift);
            SetTheme(colors);Palette(colors[0],colors[1],colors[2],colors[3]);BackColor=Ink;Invalidate();
        }
        void EndColorDrag(){dragChannel=-1;UseColors(true);}
        void ColorSettings(Graphics g) {
            var current=ColorsNow();
            for(int i=0;i<themes.Length;i++) {
                var theme=themes[i];int x=16+66*i;
                float y=149-2*Over("theme"+i,x,146,58,36);
                Box(g,x,y,58,31,9,current.SequenceEqual(theme)?Aqua:Line);
                Box(g,x+1.5f,y+1.5f,55,28,8,C(theme[0]));
                for(int k=1;k<4;k++)Dot(g,C(theme[k]),x+15+(k-1)*14,y+15.5f,5);
                Link(x,146,58,36,new[]{L.T("薄荷"),L.T("星夜"),L.T("晴空"),L.T("杏仁"),L.T("深海")}[i],()=>{SetTheme(theme);UseColors(true);});
            }
            for(int i=0;i<4;i++) {
                int slot=i;
                ButtonAt(g,new[]{L.T("背景"),L.T("强调"),L.T("输入"),L.T("输出")}[i],16+i*83,190,75,26,()=>{colorSlot=slot;Invalidate();},"",colorSlot==slot);
            }
            for(int i=0;i<3;i++) {
                int y=240+36*i,v=(current[colorSlot]>>(16-i*8))&255;
                float over=Over("slider"+i,41,y-15,252,30);
                var tone=new[]{C(0xf08488),C(0x62cc9b),C(0x759ffd)}[i];
                float width=232*v/255f;
                Label(g,new[]{L.T("红"),L.T("绿"),L.T("蓝")}[i],18,y-13,29,26,12,Sub);
                Box(g,51,y-2,232,4,2,Line);Box(g,51,y-2,width,4,2,tone);
                Dot(g,Ocean.Text,51+width,y,6+over);Dot(g,tone,51+width,y,4+over);
                Label(g,v.ToString(),295,y-13,42,26,12.5f,Ocean.Text,true,2,true);
                Link(41,y-15,252,30,L.T("拖动调色，松开保存"),()=>{});
            }
            PaneFooter(g,L.T("恢复默认配色"),()=>{SetTheme(themes[0]);UseColors(true);});
            Label(g,"#"+current[colorSlot].ToString("X6"),215,Footer+7,122,29,13,Aqua,true,2,true);
        }
    }
}
