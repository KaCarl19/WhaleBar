using System;
using System.Drawing;
using System.Windows.Forms;
using System.Linq;
using System.Collections.Generic;
using static WhaleBar.Ocean;
namespace WhaleBar {
    sealed partial class Float {
        static readonly string[] tabs={"会话","思考对比","建议","额度","占用","设置"};
        Receipt[] rows=Array.Empty<Receipt>(),focus=Array.Empty<Receipt>();
        Comparison[] comparisons=Array.Empty<Comparison>();
        bool autoFocus;
        long focusTotal,focusInput;
        bool threadDetails;
        string listLock;
        int listPage;
        Snapshot usageSource;
        IGrouping<string,Receipt>[] sessions=Array.Empty<IGrouping<string,Receipt>>();
        string[] resourceSessions=Array.Empty<string>();
        readonly Activity activity=new Activity();
        Quota[] pools=Array.Empty<Quota>();
        Client[] matched=Array.Empty<Client>(),shared=Array.Empty<Client>();
        ModelChange recentChange;
        Notice recentAlert;
        string[] noticeOnly=Array.Empty<string>();
        Notice Alert(string key)=>data.Alerts.TryGetValue(key,out var n) && n.At>data.At.AddMinutes(-minutes) && n.At<=data.At?n:null;
        string AlertHint(string key) {
            var n=Alert(key);
            return n==null?"":"\n"+TimeBJ(n.At)+L.T(" 北京时间  ")+L.T(n.Label)+"\n"+n.Detail;
        }
        readonly Dictionary<string,bool> ratings=new Dictionary<string,bool>();
        Guide.Advice AdviceFor(Receipt r)=>data.Guide.For(r,ratings);
        string QuickAdvice(Receipt r) {
            if(TaskFor(r)==Signal.None)return "";
            var a=ModeFor(r,TaskFor(r),AdviceFor(r));
            string mode=r.Source=="Claude"?"   Ultracode "+L.T(a.Workflow):r.Source=="Codex"?L.T("   持续 ")+L.T(a.Persist):"";
            return L.T("\n建议   思考 ")+LevelName(a.Effort)+mode+L.T("   速度 ")+L.T(a.Speed);
        }
        string EffortTip(Receipt r) {
            var a=AdviceFor(r);
            return L.T("下次")+LevelName(a.Next)+"   ·   "+a.History+"\n"+a.Detail+"\n"+a.Note+
                (a.Stats==""?"":L.T("\n本会话近 6 小时 · 同型号、速度档及相近输入量\n")+a.Stats)+
                L.T("\n两档各需至少 3 次评价。推理量不能证明质量，建议只供试用。")+
                (r.Evidence=="仅请求"?L.T("\n按请求名分组，真实路由未确认。"):"");
        }
        int active;
        string window=>minutes==360?L.T("6 小时"):minutes+L.T(" 分钟");
        static string Count(long n)=>n>=1000000000?(n/1e9).ToString("0.##")+"B":n>=1000000?(n/1e6).ToString("0.##")+"M":n>=1000?(n/1e3).ToString("0.#")+"k":n.ToString();
        static string Memory(long b)=>b>=1073741824?(b/1073741824d).ToString("0.0")+" GB":Math.Round(b/1048576d)+" MB";
        static string Price(decimal n,string unit)=> (unit=="$"?"$":"")+(n>0 && n<.000001m?"<0.000001":n.ToString(n>=10?"0.##":"0.######"))+(unit=="点"?L.T(" 点"):"");
        static string TimeBJ(DateTime time)=>time.AddHours(8).ToString("HH:mm:ss");
        static string Short(Receipt r)=>r.Session.Length<=7?r.Session:r.Session.Substring(r.Session.Length-7);
        internal static string CompactModel(string model) {
            var match=System.Text.RegularExpressions.Regex.Match(model,@"^claude-(opus|sonnet|haiku|fable)-(\d+)-(\d+)$");
            if(match.Success)return char.ToUpperInvariant(match.Groups[1].Value[0])+match.Groups[1].Value.Substring(1)
                +" "+match.Groups[2].Value+"."+match.Groups[3].Value;
            return model;
        }
        static string Cpu(Client[] items)=>CpuValue(SessionUsage.CpuTotal(items));
        string MovingCpu(Client[] items,string slot,string owner,bool header=false) {
            var value=SessionUsage.CpuTotal(items);
            return value.HasValue?CpuValue(Smooth(slot,value.Value,owner,.35,header)):"—";
        }
        string Age(DateTime at) {
            var gap=data.At-at;
            return gap.TotalSeconds<5?L.T("刚刚"):gap.TotalSeconds<60?(int)gap.TotalSeconds+L.T(" 秒前"):gap.TotalMinutes<60?(int)gap.TotalMinutes+L.T(" 分前"):gap.Hours+L.T(" 小时前");
        }
        void RefreshView() {
            visibleCards.Clear();tasks.Update(data);
            rows=data.Rows.Where(r=>r.At>data.At.AddMinutes(-minutes) && r.At<=data.At).ToArray();
            sessions=rows.GroupBy(r=>r.Conversation).OrderByDescending(g=>Math.Max(g.First().At.Ticks,Alert(g.Key)?.At.Ticks??0)).ToArray();
            noticeOnly=data.Alerts.Keys.Where(k=>Alert(k)!=null).Except(sessions.Select(g=>g.Key))
                .OrderByDescending(k=>Alert(k).At).ToArray();
            if(expanded && tab>=1 && tab<=3 && selected=="" && sessions.Length>0) {
                selected=sessions[0].Key;autoFocus=true;
            }
            focus=selected==""?rows:rows.Where(r=>r.Conversation==selected).ToArray();
            if(usageSource!=data) {
                usage=SessionUsage.Collect(data);usageSource=data;
                shared=usage.Values.SelectMany(u=>u.Shared).GroupBy(c=>c.Id).Select(g=>g.First()).ToArray();
            }
            sessions=OrderThreads(sessions,data,usage,prefs.SortIndex,prefs.SortAscending);
            resourceSessions=selected==""?ResourceKeys(sessions,data,usage,prefs.SortIndex,prefs.SortAscending):
                CurrentUsage!=null && (focus.Length>0 || CurrentUsage.Automatic || CurrentUsage.Reading!=null)?new[]{selected}:Array.Empty<string>();
            focusTotal=focus.Sum(r=>r.Total);
            focusInput=focus.Sum(r=>r.Input);
            recentAlert=data.Alerts.Values.Where(n=>n.Label!="自检存疑" && n.At>data.At.AddSeconds(-18) && n.At<=data.At &&
                (selected=="" || n.Key==selected)).OrderByDescending(n=>n.At).FirstOrDefault();
            recentChange=data.Changes.Values.Where(c=>c.At>data.At.AddSeconds(-16) &&
                (selected=="" || c.Conversation==selected)).OrderByDescending(c=>c.At).FirstOrDefault();
            comparisons=selected==""?Array.Empty<Comparison>():Comparison.Group(focus,data.At).ToArray();
            PrepareComparison();
            var last=focus.FirstOrDefault();
            matched=selected==""?resourceSessions.SelectMany(k=>usage[k].Processes).Distinct().ToArray():CurrentUsage?.Processes??Array.Empty<Client>();
            pools=selected==""?data.Quotas:data.Quotas.Where(q=>last!=null && last.Scope!="" && q.Scope==last.Scope).ToArray();
            active=sessions.Count(s=>s.First().At>data.At.AddMinutes(-1));
            double now=Seconds;
            activity.Update(data.At,focus,now);
            roll.Update(activity.Total,now,prefs.Motion && !data.Busy && Visible);
            int before=CompactWidth;
            stack.Update(data.At,focus,now,hotSlot>=0);
            if((expanded || InDrawer) && before!=CompactWidth)
                home=ResizeOrigin(Screen.FromRectangle(Bounds).WorkingArea,new Rectangle(home,Pixels(before,BarH)),Pixels(CompactWidth,BarH));
            if(InDrawer && before!=CompactWidth)LayoutDrawer();
            ResizeBar();
            TrackPreview(mouse);
            StartFrames();
        }
        void SelectThread(string key) {
            CloseInfo();
            listLock=null;
            threadDetails=sortOpen=false;
            autoFocus=false;selected=key;compareKey="";
            if(tab>=1 && tab<=4)page=0;
            FitPanel();RefreshView();Invalidate();
        }
        void BrowseThread(string key,int destination) {
            string locked=selected;
            listPage=page;
            SelectThread(key);
            listLock=locked;
            if(destination!=0){Go(destination);return;}
            threadDetails=true;FitPanel();page=0;OpenPage(1);Invalidate();
        }
        void ReturnToList() {
            if(listLock==null)return;
            selected=listLock;listLock=null;threadDetails=false;autoFocus=false;
            page=listPage;compareKey="";
        }
        bool CanLock=>selected!="" && (autoFocus || listLock!=null && listLock!=selected);
        void ToggleLock() {
            if(selected==""){Go(0);return;}
            if(listLock!=null) {
                // Viewing a chat should not replace a previous lock unless the user asks.
                listLock=CanLock?selected:"";
                Invalidate();return;
            }
            if(autoFocus){autoFocus=false;Invalidate();return;}
            ClearFocus();
        }
        void ClearFocus(){if(tab>=1 && tab<=3)Go(0);page=0;SelectThread("");}
        void Go(int index) {
            CloseInfo();
            if(index!=tab || pane!=Pane.Main || page!=0 || threadDetails)OpenPage(index>tab?1:-1);
            threadDetails=false;
            LeavePane();tab=index;page=0;
            if(index==0)ReturnToList();
            if(autoFocus && (index<1 || index>3)){selected="";autoFocus=false;}
            Expand(true);RefreshView();
        }
        void Toggle(){Expand(!expanded);}
        string ChangeHint(string key) {
            if(!data.Changes.TryGetValue(key,out var change) || change.At<=data.At.AddMinutes(-minutes))return AlertHint(key);
            return AlertHint(key)+"\n"+TimeBJ(change.At)+L.T(" 北京时间  ")+change.Text+
                (change.Routed?L.T("（该轮通知）"):L.T("（原因未知）"));
        }
        string TotalHint(string key) {
            if(!data.Totals.TryGetValue(key,out var t))return L.T("暂无累计用量");
            return L.T("会话")+" "+t.Label+" "+t.Value.ToString("N0")+" Token  ·  "+
                (t.Reported?L.T("客户端回报的累计值"):L.T("可读取回执去重合计，可能缺少早期记录"));
        }
        string ReceiptHint(Receipt r) {
            return data.Title(r.Conversation)+"\n"+r.Source+"   #"+Short(r)+"\n"+TimeBJ(r.At)+L.T(" 北京时间 · ")+Age(r.At)+
                ChangeHint(r.Conversation)+L.T("\n响应模型   ")+r.Returned.Or(L.T("未提供"))+
                L.T("\n请求模型   ")+r.Requested.Or(L.T("未提供"))+(r.Reported==""?"":L.T("\n客户端记录   ")+r.Reported)+
                L.T("\n思考档   ")+LevelName(r.Level)+L.T("     速度档   ")+r.Tier.Or(L.T("未知"))+
                QuickAdvice(r)+L.T("\n用量对比   ")+AdviceFor(r).Note+
                L.T("\n最近一次输入   ")+r.Input.ToString("N0")+"\n"+L.T("   其中缓存读 ").TrimStart()+(r.Cached?.ToString("N0")??L.T("未知"))+L.T(" / 写 ")+r.Write.ToString("N0")+
                L.T("\n最近一次输出   ")+r.Output.ToString("N0")+"\n"+L.T("   其中推理 ").TrimStart()+(r.Thinking?.ToString("N0")??L.T("未知"))+
                "\n"+TotalHint(r.Conversation)+"\n"+UsageTip(r.Conversation)+
                (r.Estimate.HasValue?L.T("\n标准价参考   ")+Price(r.Estimate.Value,r.Unit):"")+
                (r.Charge.HasValue?L.T("\n回执实扣   ")+Price(r.Charge.Value,r.Unit):"");
        }

        void Graph(Graphics g) {
            double now=clock.Elapsed.TotalSeconds;
            if(data.Problem!="")return;
            for(int i=0;i<columnHeat.Length;i++)
                columnHeat[i]=(float)Smooth("bar"+i,i==hotColumn?1:0,null,.135,true,true);
            activity.Draw(g,GraphX,Mid,GraphWidth,now,prefs.Motion,columnHeat);
        }
        internal static string Rate(long n) {
            string[] suffix={"","k","M","B","T"};
            double scaled=n;int i=0;
            while(scaled>=999.5 && i<suffix.Length-1){scaled/=1000;i++;}
            return scaled.ToString(scaled>=100?"0":scaled>=10?"0.#":"0.##")+suffix[i];
        }
        string BarTip() {
            var last=focus.FirstOrDefault();
            string head=selected!=""?L.T("已锁定会话"):L.T("全部会话合计");
            string context=last==null?(selected==""?"":data.Title(selected)+" · ")+L.T("本时段暂无回执"):data.Title(last.Conversation)+"\n"+Platforms.Name(last)+"   "+L.T(last.Evidence)+
                "  "+last.Model.Or(L.T("未知"))+L.T("   思考 ")+LevelName(last.Level);
            if(recentChange!=null && last?.Conversation!=recentChange.Conversation)
                context+="\n"+data.Title(recentChange.Conversation)+ChangeHint(recentChange.Conversation);
            else if(last!=null)context+=ChangeHint(last.Conversation);
            if(recentAlert!=null && last?.Conversation!=recentAlert.Key && recentChange?.Conversation!=recentAlert.Key)
                context+="\n"+data.Title(recentAlert.Key)+AlertHint(recentAlert.Key);
            var q=pools.FirstOrDefault(t=>!t.Expired(data.At));
            var u=CurrentUsage;
            var stats=(selected==""?L.T("关联进程   CPU ")+Cpu(matched)+"   "+(matched.Length>0?Memory(matched.Sum(p=>p.Bytes)):"—"):
                u==null || u.Processes.Length==0?L.T("未关联"):u.GroupOnly?L.T("仅共享进程，点开占用查看"):
                u.Scope+"   CPU "+CpuValue(u.SortCpu)+"   "+(u.SortBytes.HasValue?Memory(u.SortBytes.Value):"—"))+
                (q==null?"":"   "+q.Name+" "+q.Span+L.T("已用 ")+q.Used.ToString("0.#")+"%");
            if(data.Problem!="")return L.T("采集异常，请在设置中查看");
            return head+"   "+activity.Total.ToString("N0")+L.T(" Token / 分\n最近  ")+context+
                (selected==""?"":"\n"+TotalHint(selected))+"\n"+stats+
                QuickAdvice(last)+
                (data.Partial?L.T("\n部分记录无法完整计量，详见设置。"):"")+
                L.T("\n每柱代表 5 秒，最新在右侧。点击声柱查看用量。");
        }
        void Summary(Graphics g) {
            bool unavailable=data.At==default || data.Problem!="";
            bool warning=savingFailed || data.Errors>0 || data.Problem!="";
            float size=expanded?23:18;
            float start=50+stack.Extra;
            float center=Mid;
            var now=clock.Elapsed.TotalSeconds;
            string changed=recentChange==null?"":Platforms.Id(focus.FirstOrDefault(r=>r.Conversation==recentChange.Conversation) ??
                new Receipt{Source="Codex",Provider="openai"});
            if(recentAlert!=null)changed=Platforms.Id(new Receipt{Source=recentAlert.Key.Split('\n')[0],Provider=recentAlert.Provider});
            for(int i=0;i<stack.Slots.Length;i++)lifts[i]=(float)Smooth("icon"+i,i==hotSlot?1:0,stack.Slots[i].Key,.17,true,true);
            stack.Draw(g,center,hotSlot,Spread(now),lifts,changed);
            if(selected!="")Dot(g,Aqua,start-8,center-11,2.3f);
            float width=GraphX-start-3;
            if(!expanded && recentAlert!=null && !unavailable) {
                Label(g,L.T(recentAlert.Label),start,4,width,17,11,Gold,true);
                Label(g,data.Title(recentAlert.Key),start,20,width,21,11.5f,Ocean.Text,true);
                Graph(g);return;
            }
            if(!expanded && recentChange!=null && !unavailable) {
                Label(g,L.T(recentChange.Kind)+L.T("变更"),start,4,width,17,11,Gold,true);
                Label(g,CompactModel(recentChange.After),start,20,width,21,11.5f,Ocean.Text,true);
                Graph(g);
                return;
            }
            string unit=data.Problem!=""?L.T("异常"):data.Busy || data.At==default?L.T("同步中"):expanded?L.T("Token / 分"):L.T("Token/分");
            using(var format=StringFormat.GenericTypographic)
            using(var gray=new SolidBrush(Sub)) {
                format.LineAlignment=StringAlignment.Center;
                var small=Face(expanded?12.5f:11.5f,false,!expanded);
                float unitWidth=g.MeasureString(unit,small,160,format).Width;
                float available=GraphX-start-unitWidth-10;
                float over=Over("counter",start-3,4,width,39,true);
                float y=center-over+3*(1-Tween.Ease((now-barAt)/.2));
                float w;
                if(unavailable) {
                    Label(g,"—",start,y-size,26,2*size,size,Sub,true);w=size;
                }else w=roll.Draw(g,start,y,size,available,warning?Gold:Blend(Ocean.Text,Aqua,over*.75f),now,prefs.Motion);
                g.DrawString(unit,small,gray,new PointF(start+w+5,y+1.5f),format);
            }
            Graph(g);
        }
        void Bar(Graphics g) {
            Summary(g);
            Link(0,0,W,H,BarTip(),Toggle);
            PreviewLinks();
        }
        void Header(Graphics g) {
            Summary(g);
            var tip=BarTip();
            Link(5,4,W-65,39,tip,infoKey:"summary");
            PreviewLinks();
            InfoButton(g,W-47,24,tip,"summary");
            Arrow(g,W-19,24,0,1);
            Link(W-34,3,31,41,L.T("收起  Esc"),Toggle);
            var q=pools.FirstOrDefault(z=>!z.Expired(data.At));
            string right=q==null?L.T("额度未知"):q.Name+" "+q.Span+L.T("已用 ")+Smooth("quota",q.Used,q.Pool,.36,true).ToString("0.#")+"%";
            string left=selected!=""?CanLock?L.T("锁定会话"):L.T("取消锁定"):active>0?active+L.T(" 个活跃"):data.At==default?L.T("同步中"):
                data.Live.Count>0?data.Live.Count+L.T(" 个在线"):L.T("空闲");
            Label(g,left,16,44,73,23,12,selected!=""?Aqua:Sub);
            Link(12,42,78,28,selected!=""?left+"  ·  "+data.Title(selected):L.T("查看活跃会话"),ToggleLock);
            string owner=CurrentUsage?.Owner??selected;
            var mem=matched.Length>0?Memory((long)Smooth("memory",matched.Sum(c=>c.Bytes),owner,.35,true)):"—";
            if(tab==4 && selected=="" && shared.Length>0) {
                string total=L.T("共享 ")+Cpu(shared)+"  "+Memory(shared.Sum(c=>c.Bytes));
                Label(g,total,88,44,139,23,11.5f,Gold);
                Link(88,42,140,28,total+"\n"+L.T("共享进程按 PID 去重，不分摊到会话。")+"\n"+
                    string.Join("\n",shared.Select(c=>c.Name+"  PID "+c.Id+"  "+CpuValue(c.Cpu)+"  "+Memory(c.Bytes))),infoKey:"shared");
            }else {
                Label(g,selected!=""?UsageNumbers(CurrentUsage,"head",true):"CPU "+MovingCpu(matched,"cpu",owner,true)+"   "+mem,88,44,139,23,11.5f,Sub);
                Link(88,42,140,28,selected==""?L.T("按 PID 去重，包含主进程和工具进程。\n合计使用普通工作集，进程间的共享页可能重复。"):UsageTip(selected),()=>{
                    if(autoFocus){autoFocus=false;listLock="";listPage=0;}
                    Go(4);
                });
            }
            Label(g,right,222,44,W-238,23,12,Sub,false,2);
            Link(228,42,W-238,28,q==null?L.T("尚无关联额度"):q.Name+L.T(" 共享额度，")+Age(q.At)+L.T("更新"),()=>Go(3));
        }
        void Arrow(Graphics g,int x,int y,int dx,int dy) {
            float hit=Over("arrow"+x+"-"+y,x-14,y-14,28,28,y<69);
            var c=Blend(Sub,Aqua,hit);x+=(int)Math.Round(dx*hit*2);y+=(int)Math.Round(dy*hit*2);
            Stroke(g,c,1.6f,new PointF(x-dx*2-dy*4,y+dy*2-dx*4),new PointF(x+dx*2,y-dy*2),
                new PointF(x-dx*2+dy*4,y+dy*2+dx*4));
        }
    }
}
