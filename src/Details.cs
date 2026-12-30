using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using static WhaleBar.Ocean;
namespace WhaleBar {
    sealed partial class Float {
        const int Body=116;
        void Details(Graphics g) {
            for(int i=0;i<tabs.Length;i++) {
                int index=i,x=10+i*56;
                float t=Over("tab"+i,x,69,56,42);
                float chosen=(float)Smooth("tab"+i,tab==i?1:0,null,.17);
                Label(g,L.T(tabs[i]),x-1,72-t,58,34,12.5f,Blend(Blend(Sub,Aqua,t),Ocean.Text,chosen),tab==i,1);
                Link(x,69,56,42,L.T(tabs[i]),()=>Go(index));
            }
            LineAt(g,108,W);
            float length=(float)Smooth("underline",tab==1?50:26,null,.19);
            Box(g,38+(float)Smooth("tabX",tab*56,null,.20)-length/2,107,length,2.5f,1.25f,Aqua);
            BodyTransition(g,DrawBody);
            if(sortOpen && IsList)SortChoices(g);
        }
        void DrawBody(Graphics g) {
            pageLimit=1;
            if(tab==0 && threadDetails){ThreadOverview(g);return;}
            if(tab==5){if(pane==Pane.Main)Settings(g);else DrawPane(g);return;}
            if(tab==2){ModePage(g);return;}
            if(tab==1 && comparisons.Length>0){ComparePage(g);return;}
            int pageSize=tab==3?1:ListRows;
            int count=tab==0?sessions.Length+noticeOnly.Length:tab==3?pools.Length:tab==4?resourceSessions.Length:0;
            pageLimit=Math.Max(1,(count+pageSize-1)/pageSize);
            page=Math.Min(Math.Max(page,0),pageLimit-1);
            int start=pageSize*page;
            if(count==0) {
                int middle=(Body+Footer)/2;
                Label(g,tab==3?L.T("这条会话没有关联额度"):selected!=""?L.T("本时段没有该会话的回执"):L.T("这段时间还没有回执"),15,middle-39,W-30,28,14,Ocean.Text,true,1);
                ButtonAt(g,selected!=""?L.T("切换会话"):L.T("查看接入"),123,middle+5,110,28,()=>{if(selected!="")ClearFocus();else OpenPane(Pane.Connect);});
            }
            for(int i=start;i<Math.Min(count,start+pageSize);i++) {
                int j=i-start;
                if(tab==0) {
                    if(prefs.SortIndex!=0) {
                        if(i<sessions.Length)SessionRow(g,sessions[i],j);
                        else NoticeRow(g,Alert(noticeOnly[i-sessions.Length]),j);
                    }else if(i<noticeOnly.Length)NoticeRow(g,Alert(noticeOnly[i]),j);
                    else SessionRow(g,sessions[i-noticeOnly.Length],j);
                }
                if(tab==3)QuotaRow(g,pools[i]);
                if(tab==4)ResourceRow(g,resourceSessions[i],j);
            }
            if(tab==4 && count==1 && selected!="")ResourceDetails(g);
            PageControls(g);
        }
        void Pager(Graphics g) {
            if(pageLimit<=1)return;
            Arrow(g,255,Footer+23,-1,0);Arrow(g,325,Footer+23,1,0);
            Label(g,(page+1)+" / "+pageLimit,268,Footer+6,45,32,11.5f,Sub,false,1);
            Link(242,Footer+4,30,34,L.T("上一页"),()=>ChangePage(page-1));
            Link(310,Footer+4,34,34,L.T("下一页"),()=>ChangePage(page+1));
        }
        void PageControls(Graphics g) {
            LineAt(g,Footer,W);
            if(tab<=1 || tab==4) {
                Label(g,L.T("近 ")+window,15,Footer+7,72,31,12,Sub);
                Arrow(g,91,Footer+23,0,-1);
                Link(8,Footer+2,96,36,L.T("切换 15 分钟、60 分钟、6 小时"),()=>{
                    minutes=minutes==60?360:minutes==360?15:60;page=0;RefreshView();OpenPage(1);Invalidate();});
                if(IsList)SortButton(g);
                else if(tab==4) {
                    Label(g,CurrentUsage?.Reading!=null?L.T("本条由客户端上报"):CurrentUsage?.Tools.Length>0?L.T("工具不含主进程"):L.T("进程按 PID 去重"),111,Footer+7,133,31,11.5f,Sub);
                    Link(106,Footer+3,138,36,UsageTip(selected));
                }else {
                    string title=selected!=""?L.T("时段 "):L.T("共 ");
                    Label(g,title+Count(focusTotal)+" Token",108,Footer+7,119,31,11.5f,Sub);
                    Link(106,Footer+3,116,36,L.T("所选时段合计 ")+focusTotal.ToString("N0")+L.T(" Token，包含缓存"));
                }
            }else {
                Label(g,L.T("账号共享额度 · 无法单独分摊"),15,Footer+7,205,31,12,Sub);
                Link(13,Footer+3,200,36,L.T("至少观察同一重置周期内的 5 分钟"));
            }
            Pager(g);
            if(data.Partial || data.Invalid+data.Errors+data.Conflicts>0 || savingFailed) {
                int x=pageLimit>1?231:329;
                Dot(g,Gold,x,Footer+23,3);
                Link(x-10,Footer+3,21,36,L.T("部分历史未覆盖或采集异常，点此查看"),()=>Go(5));
            }
        }
        void ModePage(Graphics g) {
            var r=focus.FirstOrDefault();
            if(!prefs.Analyze || r==null) {
                Label(g,!prefs.Analyze?L.T("本地对话分析已关闭"):L.T("等待会话用量回执"),10,193,W-20,26,14,Ocean.Text,true,1);
                ButtonAt(g,!prefs.Analyze?L.T("打开设置"):L.T("查看会话"),124,233,108,28,()=>Go(!prefs.Analyze?5:0));
                return;
            }
            var past=AdviceFor(r);
            var task=TaskFor(r);
            if(task==Signal.None){TaskPicker(g,r,past);return;}
            bool manual=data.Signals(r)==Signal.None && tasks.For(r)!=Signal.None;
            var a=ModeFor(r,task,past);
            ThreadTitle(g,r,L.T("切换会话"));
            void Row(int i,string name,string advice,string why,string extra) {
                int y=149+i*48;
                RowGlow(g,"advice"+i,10,y,W-20,47);
                Label(g,name,17,y,155,23,13,Ocean.Text,true);
                bool muted=advice=="待判断" || advice=="不开" || advice=="标准" || advice=="待核实";
                if(i!=0)advice=L.T(advice);
                Label(g,advice,177,y,162,23,13,muted?Sub:Aqua,true,2);
                Label(g,why,17,y+21,321,22,11.5f,Sub);
                Link(10,y,W-20,47,name+"  ·  "+advice+"\n"+why+"\n"+extra);
            }
            Row(0,L.T("思考强度 · ")+LevelName(r.Level),LevelName(a.Effort),L.T(a.Reason),EffortTip(r));
            Row(1,"Ultracode",a.Workflow,(r.Source=="Claude"?"":L.T("Claude 参考 · "))+L.T(a.WorkflowWhy),
                L.T("仅供支持工作流的 Claude Code 参考。并行子任务可能额外消耗额度。"));
            Row(2,L.T("持续模式"),a.Persist,(r.Source=="Codex"?"":L.T("Codex 参考 · "))+L.T(a.PersistWhy),
                L.T("仅供支持持续模式的 Codex 客户端参考。建议指定终点、时限和预算。"));
            Row(3,L.T("Fast 快速模式"),a.Speed,L.T(a.SpeedWhy),L.T(ModeAdvice.SpeedCost(r))+"\n"+past.SpeedStats+
                "\n"+(r.Source=="Codex"?L.T("请求速度档"):L.T("记录速度档"))+"  "+r.Tier.Or(L.T("未知")));
            LineAt(g,Footer,W);
            bool child=r.Source=="Claude" && r.Session.Contains("/");
            string basis=L.T(a.Profile)+"  ·  "+(manual?L.T("重选本轮任务"):child?L.T("子任务说明"):L.T("本地分析"));
            Label(g,basis,16,Footer+5,227,32,11.5f,manual?Aqua:Sub);
            Link(13,Footer+2,226,37,manual?L.T("任务选择仅用于本轮建议，不保存、不切换模型。"):
                L.T("本地分析  ·  仅建议，不自动切换")+"\n"+(data.Signals(r)==Signal.None?L.T("先复查失败或纠错的步骤"):child?L.T("仅根据这条子任务的初始说明，不继承主会话。"):L.T("基于最近 3 条可用的用户消息，忽略工具返回。点击进入设置。")),
                ()=>{if(manual)SetTask(r,Signal.None);else Go(5);});
            Label(g,L.T("查看用量  ›"),242,Footer+5,96,32,12,Aqua,false,2);
            Link(240,Footer+2,103,37,L.T("查看思考档历史对比"),()=>Go(1));
        }
        void NoticeRow(Graphics g,Notice n,int index) {
            int y=Body+index*55;
            RowGlow(g,"alert"+index,9,y,W-18,54);
            Platforms.Draw(g,new Receipt{Provider=n.Provider,Source=n.Key.Split('\n')[0]},20,y+16,22);
            Label(g,data.Title(n.Key),51,y+3,191,25,13.5f,Ocean.Text,true);
            Label(g,L.T(n.Label),239,y+3,100,25,12,Gold,true,2);
            Label(g,TimeBJ(n.At)+L.T(" 北京时间  ·  暂无用量回执"),51,y+26,280,21,11.5f,Sub);
            Link(9,y,W-18,53,data.Title(n.Key)+AlertHint(n.Key));
        }
        void SessionRow(Graphics g,IGrouping<string,Receipt> group,int index) {
            int y=Body+index*55;
            var r=group.First();bool locked=group.Key==selected;
            float over=RowGlow(g,"row"+index,9,y,W-18,54,locked);
            Platforms.Draw(g,r,20-over,y+16-over,22+2*over);
            bool changed=data.Changes.TryGetValue(group.Key,out var change) && change.At>data.At.AddMinutes(-minutes);
            var notice=Alert(group.Key);
            int badge=notice==null?0:58;
            if(notice!=null)Label(g,L.T(notice.Label),51,y+3,badge,25,11.5f,Gold,true);
            Label(g,data.Title(group.Key),51+badge,y+3,138-badge,25,13.5f,locked?Aqua:Ocean.Text,true);
            var t=data.Totals[group.Key];
            long shown=(long)Math.Round(Smooth("total"+index,t.Value,group.Key));
            Label(g,t.Label+" "+Count(shown)+" tk",216,y+3,123,25,12.5f,Blend(Ocean.Text,Aqua,Over("sum"+index,215,y+1,125,24)),true,2);
            if(changed)Label(g,"↗",32,y+33,18,17,13,Gold,true,1);
            Label(g,L.T(r.Evidence)+"  "+r.Model.Or(L.T("模型未知")),51,y+26,204,21,11.5f,Sub);
            var advice=AdviceFor(r);
            Label(g,r.Mode==""?L.T("思考未知"):L.T("思考 ")+LevelName(r.Level),254,y+26,85,21,11.5f,advice.Flag?Gold:r.Mode==""?Sub:Aqua,false,2);
            if(locked || Hover(10,y,39,53)) {
                Dot(g,Ink,41,y+36,6);
                Dot(g,locked?Aqua:Sub,41,y+36,4);
            }
            Link(9,y,40,53,(locked?L.T("\n点击取消锁定"):L.T("\n点击锁定此会话")).Trim(),()=>SelectThread(locked?"":group.Key));
            var receipt=ReceiptHint(r)+L.T("\n时段合计   ")+group.Sum(a=>a.Total).ToString("N0")+" Token  ·  "+group.Count()+L.T(" 次响应")+
                L.T("\n输入 ")+Count(group.Sum(a=>a.Input))+L.T("   输出 ")+Count(group.Sum(a=>a.Output))+
                (group.All(a=>a.Cached.HasValue)?L.T("   缓存读 ")+Count(group.Sum(a=>a.Cached??0)):"")+
                (group.All(a=>a.Thinking.HasValue)?L.T("   推理 ")+Count(group.Sum(a=>a.Thinking??0)):"");
            Link(49,y,W-58,53,receipt+L.T("\n点击查看这条会话的用量和建议"),()=>BrowseThread(group.Key,0));
            Link(255,y+25,86,25,EffortTip(r)+L.T("\n点此查看本会话思考对比"),()=>BrowseThread(group.Key,1));
            Link(50,y+25,204,25,receipt+L.T("\n点击查看本会话的模式建议"),()=>BrowseThread(group.Key,2));
            InfoButton(g,201,y+14,receipt,"chat:"+group.Key,r);
            Link(215,y+1,125,24,TotalHint(group.Key)+L.T("\n点击查看这条会话的用量和建议"),()=>BrowseThread(group.Key,0));
        }
        void ThreadOverview(Graphics g) {
            var r=focus.FirstOrDefault()??data.Rows.FirstOrDefault(item=>item.Conversation==selected && item.At<=data.At);
            if(r==null || !data.Totals.TryGetValue(selected,out var t)) {
                ButtonAt(g,L.T("返回会话"),118,206,120,32,()=>Go(0));return;
            }
            ThreadTitle(g,r,L.T("返回会话"));
            Box(g,12,149,W-24,78,12,Sea);
            Label(g,t.Reported?L.T("会话累计 Token"):L.T("已记录 Token"),23,154,146,23,12,Sub);
            Label(g,t.Reported?L.T("客户端累计"):L.T("可能缺少早期记录"),160,154,170,23,11,Sub,false,2);
            long shown=(long)Math.Round(Smooth("exact",t.Value,selected));
            Label(g,shown.ToString("N0"),22,173,308,36,shown>=1000000000000?21:25,Aqua,true,0,true);
            Label(g,L.T("近 ")+window+L.T("   输入 ")+Count(focusInput)+L.T("   ·   输出 ")+Count(focusTotal-focusInput),22,204,310,20,11.5f,Sub);
            Link(12,149,W-24,78,TotalHint(selected)+L.T("\n近 ")+window+L.T(" 输入 ")+focusInput.ToString("N0")+L.T("   输出 ")+
                (focusTotal-focusInput).ToString("N0")+L.T("\n包含缓存和推理，重复使用的上下文按每次请求计入。"));
            void Row(int y,string name,string value,string tip,Action action) {
                float over=RowGlow(g,"overview"+y,11,y,W-22,34);
                Label(g,name,19,y,93,34,12,Sub);
                Label(g,value,110,y,211,34,12.5f,Blend(Ocean.Text,Aqua,over),true,2);
                Arrow(g,333,y+17,1,0);Link(11,y,W-22,34,tip,action);
            }
            Row(231,L.Code=="en"?L.T(r.Evidence):L.T(r.Evidence)+L.T("模型"),CompactModel(r.Model).Or(L.T("未知"))+" · "+LevelName(r.Level),ReceiptHint(r),()=>Go(1));
            var u=CurrentUsage;
            Row(266,u?.Reading!=null?L.T("会话实测"):u?.Tools.Length>0?L.T("工具实测"):u?.Threads>1?L.T("共享进程"):L.T("电脑占用"),UsageNumbers(u,"overview"),UsageTip(selected),()=>Go(4));
            var task=TaskFor(r);
            var a=ModeFor(r,task,AdviceFor(r));
            Row(301,L.T("下次建议"),!prefs.Analyze?L.T("本地分析已关"):task==Signal.None?L.T("选择本轮任务"):
                L.T("思考 ")+LevelName(a.Effort)+"  ·  Fast "+L.T(a.Speed),task==Signal.None?MissingTask(r):L.T(a.Reason),()=>Go(2));
            PageControls(g);
        }
        void QuotaRow(Graphics g,Quota q) {
            bool expired=q.Expired(data.At);
            if(q.Name=="Codex")Platforms.Draw(g,new Receipt{Source="Codex",Provider="openai"},18,129,22);
            else Platforms.Draw(g,new Receipt{Provider=q.Name},18,129,22);
            Label(g,q.Name+"  "+q.Span,47,126,165,27,14,Ocean.Text,true);
            double shown=Smooth("pool",q.Used,q.Pool+"/"+q.Reset);
            Label(g,expired?L.T("快照已过期"):L.T("已用 ")+shown.ToString("0.##")+"%",213,126,126,27,14,Ocean.Text,true,2);
            Box(g,19,165,318,6,3,Line);
            Box(g,19,165,(float)Math.Min(318,shown*3.18),6,3,expired?Sub:Aqua);
            var rate=!expired && q.PerHour.HasValue?q.PerHour.Value.ToString("0.##")+L.T(" 个百分点 / 时"):L.T("采样不足或已重置");
            Label(g,rate,16,180,180,24,12,Aqua);
            Label(g,Age(q.At)+L.T("更新"),192,180,147,24,12,Sub,false,2);
            var h=q.History;
            var min=h.Min(a=>a.Used);
            var span=Math.Max(1,h.Max(a=>a.Used)-min);
            var points=h.GroupBy(a=>(int)((q.At-a.At).TotalMinutes*312/Math.Max(1,q.Minutes)))
                .Select(p=>new PointF(334-p.Key,264-(float)((p.First().Used-min)/span*45))).ToArray();
            if(points.Length>1) Stroke(g,Aqua,1.5f,points);
            Dot(g,Aqua,points[0].X,points[0].Y,3);
            Label(g,h.Last().Used.ToString("0.##")+"%   "+TimeBJ(h.Last().At),16,269,145,22,11.5f,Sub);
            Label(g,TimeBJ(q.At)+"   "+q.Used.ToString("0.##")+"%",168,269,171,22,11.5f,Sub,false,2);
            var reset=q.Reset>0?DateTimeOffset.FromUnixTimeSeconds(q.Reset).ToOffset(TimeSpan.FromHours(8)).ToString("MM-dd HH:mm"):L.T("未知");
            Label(g,L.T("重置（北京） ")+reset,16,294,324,24,12,Ocean.Text);
            Link(12,118,W-24,216,L.T("观察跨度 ")+q.Minutes.ToString("0.0")+L.T(" 分钟，计量有取整和更新延迟\n共享额度不能按会话或思考档分摊。"));
            Label(g,L.T("关联  ")+data.Title(selected),16,318,324,22,11.5f,Aqua);
            Link(12,316,W-24,25,data.Title(selected)+L.T("\n点击切换会话"),()=>Go(0));
        }
        void Settings(Graphics g) {
            string[] labels={L.T("保持置顶"),L.T("贴边吸附"),L.T("实时动画"),L.T("自动接入本机用量"),L.T("本地对话分析")};
            string active=string.Join(L.T("、"),data.Rows.Select(r=>r.Source).Distinct().Take(14));
            string sources=L.T("已发现本机记录位置\n")+string.Join(L.T("、"),data.Detected).Or(L.T("暂无"))+
                L.T("\n近 6 小时有用量\n")+active.Or(L.T("暂无"))+L.T("\n只读本机记录，不改网络或客户端设置。")+
                (prefs.TrackTools && prefs.Native?L.T("\n核对工具进程环境块中的会话编号，可在「进程」关闭。"):"")+
                (data.Suppressed>0?L.T("\n优先采用客户端记录，已略过 ")+data.Suppressed+L.T(" 条可能重复的备用回执。"):"");
            bool[] state={prefs.Pin,prefs.Snap,prefs.Motion,prefs.Native,prefs.Analyze};
            for(int i=0;i<labels.Length;i++) {
                int index=i,y=Body-2+24*i;
                RowGlow(g,"setting"+i,10,y,W-20,24);
                Label(g,labels[i],16,y,i>=3?250:276,25,12.5f,Ocean.Text);
                float t=(float)Smooth("switch"+i,state[i]?1:0,null,.18);
                Box(g,303,y+3,34,19,10,Blend(Line,Aqua,t));Dot(g,Blend(Sub,Ink,t),312.5f+15*t,y+12.5f,7);
                string tip=i==4?L.T("只在本机提取任务特征，不保存消息正文。关闭后清除分析结果。")+"\n"+L.T("反馈保存在本机，最多 128 条，保留 30 天。"):i==3?sources:labels[i];
                Link(12,y,W-24,24,tip,()=>{
                    switch(index) {
                        case 0:TopMost=prefs.Pin=!prefs.Pin;break;
                        case 1:prefs.Snap=!prefs.Snap;if(!prefs.Snap)SetSide(0);break;
                        case 2:prefs.Motion=!prefs.Motion;MotionChanged();break;
                        case 3:prefs.Native=!prefs.Native;ClearFocus();Tick();break;
                        case 4:prefs.Analyze=!prefs.Analyze;data.Intents.Clear();data.Checks.Clear();tasks.Clear();Tick();break;
                    }
                    Save();Invalidate();
                });
                if(i>=3)InfoButton(g,282,y+12,tip,"setting:"+i);
            }
            float hover=RowGlow(g,"language",10,235,W-20,28);
            Label(g,LanguageLabel,16,235,162,28,12.5f,Ocean.Text);
            Label(g,L.Name(prefs.Language),177,235-hover,141,28,12.5f,Aqua,true,2);
            Arrow(g,332,249,1,0);
            Link(10,235,W-20,28,L.T("切换界面语言")+"  ·  "+L.Name(L.Code),()=>OpenPane(Pane.Language));
            Label(g,L.T("刷新间隔"),16,265,148,27,12.5f,Ocean.Text);
            for(int i=0;i<3;i++) {
                int sec=new[]{2,5,10}[i];
                ButtonAt(g,sec+L.T(" 秒"),172+i*57,266,51,25,()=>{prefs.Interval=sec;Save();Tick();Invalidate();},L.T("设置刷新间隔"),prefs.Interval==sec);
            }
            string counts=L.T("日志 ")+data.Files+L.T("     回执 ")+data.Rows.Length+L.T("     忽略 ")+data.Invalid+L.T("     冲突 ")+data.Conflicts+L.T("     异常 ")+data.Errors;
            Label(g,counts,16,293,326,21,11.5f,Sub);
            var notice=savingFailed?L.T("设置保存失败，请检查目录权限"):data.Problem!=""?L.T("采集失败  ")+data.Problem:
                data.Partial?L.T("部分记录过大、压缩或缺字段，用量可能偏低"):data.Errors>0?L.T("有来源暂时无法读取，稍后自动重试"):
                prefs.Native?L.T("自动发现 ")+data.Detected.Length+L.T(" 个来源   ·   ")+active.Or(L.T("等待用量")):L.T("自动接入已关   ·   仅接收本机回执");
            Label(g,notice,16,314,325,21,11.5f,data.Partial||savingFailed||data.Problem!=""?Gold:Sub);
            Link(12,293,W-24,44,counts+"\n"+notice+"\n"+sources);
            LineAt(g,Footer,W);
            var links=new[]{L.T("图标"),L.T("配色"),L.T("接入"),L.T("回执"),L.T("进程"),L.T("价目"),L.T("软件更新")};
            string[] tips={L.T("各平台图标与全局预设"),L.T("浮窗配色"),L.T("API 接入说明"),L.T("回执目录"),L.T("更多进程"),L.T("价目说明"),L.T("GitHub 更新")};
            Pane[] panes={Pane.Icons,Pane.Colors,Pane.Connect,Pane.Receipts,Pane.ProcessNames,Pane.Rates,Pane.Updates};
            int[] edges={10,55,99,142,190,244,291,346};
            for(int i=0;i<links.Length;i++) {
                int x=edges[i],width=edges[i+1]-x;
                var target=panes[i];
                float over=RowGlow(g,"pane"+i,x,Footer+5,width,34);
                Label(g,links[i],x,Footer+5-over,width,34,11.5f,Blend(Aqua,Ocean.Text,over),false,1);
                if(target==Pane.Updates && release?.Newer==true)Dot(g,Gold,x+width-4,Footer+12,3);
                Link(x,Footer+4,width,35,tips[i],()=>OpenPane(target));
            }
        }
    }
}
