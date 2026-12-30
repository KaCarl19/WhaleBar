using System;
using System.Linq;
using System.Drawing;
using System.IO;
using System.Text;
using System.Web.Script.Serialization;
using System.Diagnostics;
namespace WhaleBar {
    sealed partial class Float {
        internal bool CheckInfoPanel(Snapshot sample) {
            data=sample;RefreshView();
            var work=System.Windows.Forms.Screen.FromRectangle(Bounds).WorkingArea;
            bool wide=ExtraWidth(work.Width,dpi)>0;
            string conversation=sample.Rows[0].Conversation;
            Point Spot(int x,int y)=>new Point(MainX+(int)Math.Round(x*dpi),(int)Math.Round(y*dpi));
            Hit At(int x,int y)=>HitAt(MainPoint(Spot(x,y)));
            void Click(int x,int y,bool shift=false)=>ActivateHit(At(x,y),shift);
            void Escape()=>OnKeyDown(new System.Windows.Forms.KeyEventArgs(System.Windows.Forms.Keys.Escape));
            void PaintSample(string file=null) {
                using(var bmp=new Bitmap(Width,Height))using(var g=Graphics.FromImage(bmp)) {
                    g.SmoothingMode=System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
                    g.ScaleTransform(dpi,dpi);g.Clear(Ocean.Ink);Render(g);
                    if(file!=null)bmp.Save(Path.Combine("out",file+"-"+L.Code+".png"));
                }
            }
            PaintSample();
            var small=Bounds;
            TrackPreview(Spot(25,23));TrackPreview(Spot(GraphX+2,23));PaintSample();
            if(InfoOpen || Bounds!=small || expanded)return false;
            Click(25,23);PaintSample();
            if(!InfoOpen || !infoKey.StartsWith("platform:") || !expanded)return false;
            Escape();
            if(InfoOpen || expanded || Bounds!=small)return false;
            PaintSample();Click(GraphX+2,23);PaintSample();
            if(!InfoOpen || !infoKey.StartsWith("column:"))return false;
            Escape();
            foreach(int edge in new[]{-1,1}) {
                SetSide(edge);PaintSample();
                var grip=Bounds;
                Click(GripX+23,22);PaintSample();
                if(expanded || travel!=1 || Width<=grip.Width)return false;
                Escape();PaintSample();
                if(Bounds!=grip)return false;
                Click(GripX+23,60);PaintSample();
                var panel=Bounds;
                var hit=At(201,Body+14);
                if(hit.InfoKey!="chat:"+conversation)return false;
                string title=sample.Titles[conversation];
                try {
                    // A fresh receipt may arrive before mouse-up.
                    sample.Titles[conversation]="Different chat";
                    RefreshView();PaintSample();
                    ActivateHit(hit,false);PaintSample(edge<0?"side-right":"side-left");
                    if(!InfoOpen || infoLines[0]!=title || !infoLines.Any(t=>t.Contains("gpt-6.3-astra")))return false;
                    if(!work.Contains(Bounds) || wide && (infoLeft!=(edge>0) || Left+MainX!=panel.Left))return false;
                    int x=InfoX+(InfoOnly?W:infoExtra)-24;
                    if(At(x,24)?.InfoKey!="close" || !OverInfo(MainPoint(Spot(x,24))))return false;
                    RefreshView();PaintSample();
                    if(infoLines[0]!=title || selected!="" || threadDetails)return false;
                    int step=(InfoWidthNow-49)/3;
                    if(card==null || !card.CanVote)return false;
                    Click(InfoX+8+step*3/2,19);PaintSample();
                    if(sheet!=1 || !infoLines.Any(t=>t.Contains("gpt-6.3-astra")))return false;
                    Click(InfoX+8+step*5/2,19);PaintSample(edge<0?"votes":null);
                    if(sheet!=2 || infoLimit!=0 || At(InfoX+50,InfoTop+12)?.Click==null)return false;
                    Click(x,24);
                } finally {sample.Titles[conversation]=title;}
                if(InfoOpen || Bounds!=panel)return false;
                PaintSample();Click(201,Body+14);PaintSample();
                if(wide)Click(201,Body+14);else Escape();
                if(InfoOpen || Bounds!=panel)return false;
                ShowInfo("long",string.Join("\n",Enumerable.Repeat("Read this entry",60)));
                PaintSample();
                if(infoLimit<=0)return false;
                Click(InfoX+(InfoOnly?W:infoExtra)-26,H-21);
                if(infoScroll<=0 || page!=0)return false;
                var track=MainPoint(Spot(InfoX+InfoWidthNow-8,InfoTop+InfoHeight-2));
                if(!OnInfoTrack(track))return false;
                BeginInfoScroll(track);
                if(infoScroll!=infoLimit)return false;
                DragInfoScroll(MainPoint(Spot(InfoX+InfoWidthNow-8,InfoTop)));
                infoGrab=null;Capture=false;
                if(infoScroll!=0)return false;
                ScrollInfo(50000);
                if(infoScroll!=infoLimit)return false;
                ScrollInfo(-50000);
                if(infoScroll!=0)return false;
                Escape();PaintSample();
                Click(93,130,true);PaintSample();
                if(!InfoOpen || threadDetails || selected!="")return false;
                Escape();PaintSample();Click(93,130);PaintSample();
                if(!threadDetails || selected!=conversation || InfoOpen)return false;
                Click(52,185);PaintSample();
                if(!InfoOpen || !threadDetails)return false;
                Escape();Escape();Go(4);PaintSample();
                Click(218,Body+14);PaintSample();
                if(infoKey!="resource:"+conversation || selected!="")return false;
                Go(5);PaintSample();
                bool before=prefs.Analyze;
                Click(282,Body+106);PaintSample();
                if(!InfoOpen || prefs.Analyze!=before)return false;
                Go(0);Expand(false);
                if(InfoOpen || Bounds!=grip)return false;
            }
            return true;
        }
        internal bool RenderUpdates(Snapshot sample,GitHubRelease available,GitHubRelease current) {
            data=sample;expanded=true;Go(5);
            using(var bmp=new Bitmap(PanelW*5,PanelH))using(var g=Graphics.FromImage(bmp)) {
                g.SmoothingMode=System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
                g.Clear(Ocean.Ink);
                void Render(int column) {
                    hits.Clear();g.ResetTransform();g.TranslateTransform(column*PanelW,0);
                    Header(g);Details(g);
                }
                Render(0);
                hits.Last(h=>h.Area.Contains(316,361)).Click();
                if(pane!=Pane.Updates || updateCheck!=null || release!=null)return false;
                Render(1);
                if(!hits.Any(h=>h.Tip==L.T("检查 GitHub 更新") && h.Click!=null))return false;
                release=available;Render(2);
                if(!hits.Any(h=>h.Tip==available.MsiUrl) || !hits.Any(h=>h.Tip==available.ZipUrl))return false;
                release=current;Render(3);
                if(hits.Any(h=>h.Tip.Contains("/download/")))return false;
                release=null;checkFailed=true;Render(4);
                if(!hits.Any(h=>h.Tip==GitHubRelease.Releases+"latest"))return false;
                hits.Last(h=>h.Area.Contains(20,126)).Click();
                bmp.Save(Path.Combine("out","updates-"+L.Code+".png"));
                return tab==5 && pane==Pane.Main;
            }
        }
        internal bool RenderLanguageFixture(Snapshot sample) {
            data=sample;expanded=true;
            var r=data.Rows[0];
            bool valid=true;
            using(var bmp=new Bitmap(PanelW*3,PanelH*3))using(var g=Graphics.FromImage(bmp)) {
                g.SmoothingMode=System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
                g.Clear(Ocean.Ink);
                void Render(int cell,int section,Pane sub=Pane.Main) {
                    hits.Clear();tab=section;pane=sub;RefreshView();g.ResetTransform();
                    g.TranslateTransform(cell%3*PanelW,cell/3*PanelH);
                    Header(g);Details(g);
                }
                void Click(int x,int y)=>hits.Last(h=>h.Area.Contains(x,y)).Click();
                Render(0,5);Render(1,5,Pane.Language);Render(2,0);
                Click(93,130);valid&=threadDetails && selected==r.Conversation;
                Render(3,0);Click(196,318);valid&=tab==2;
                Render(4,2);Click(62,251);
                valid&=TaskFor(r)==Signal.Simple && sample.Intents.Count==0;
                Render(5,2);Click(62,358);valid&=TaskFor(r)==Signal.None;
                Render(6,1);Render(7,4);Render(8,5,Pane.Connect);
                Go(0);valid&=selected=="" && !threadDetails;
                BrowseThread(r.Conversation,2);valid&=CanLock;
                ToggleLock();Go(0);valid&=selected==r.Conversation && !CanLock;
                BrowseThread(r.Conversation,0);ToggleLock();Go(0);valid&=selected=="";
                bmp.Save(Path.Combine("out","ui-"+L.Code+".png"));
            }
            return valid;
        }
        // Render test data offscreen using the actual resource view. No private session titles.
        internal void RenderToolFixture(Snapshot sample,string key,string file) {
            data=sample;expanded=true;tab=4;selected=key;
            RefreshView();
            using(var bmp=new Bitmap(PanelW,PanelH))using(var g=Graphics.FromImage(bmp)) {
                g.SmoothingMode=System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
                g.Clear(Ocean.Ink);
                Header(g);Details(g);
                bmp.Save(Path.Combine("out",file+".png"));
            }
        }
    }
    static class Tests {
        static readonly DateTime Now=DateTime.UtcNow;
        static readonly JavaScriptSerializer Json=new JavaScriptSerializer();
        static int count;
        static void Check(bool ok,string name) {
            if(!ok)throw new Exception("FAILED: "+name);
            count++;
        }
        static string Line(string type,object p)=>Json.Serialize(new{timestamp=Now.ToString("o"),type,payload=p});
        static string Event(string id="r1",object value=null)=>Json.Serialize(new {
            v=1,at=Now.ToString("o"),id,session="abc",provider="openai",pid=12345,effort="ultra",
            input=value??1000,cached=500,output=100,reasoning=65,billing="api",tier="standard",
            requested_model="some-alias",response_model="gpt-6.3-astra",cost_usd=.00902m,
            quota=new{id="abc",used_percent=5,window_minutes=300,resets_at=2000000000}
        });
        static void Codex() {
            var usage=new{input_tokens=777,cached_input_tokens=666,output_tokens=41,reasoning_output_tokens=33,total_tokens=818};
            var official=Line("token_usage_record",new{usage,session_id="abc",turn_id="t",response_id="resp",thread_token_usage=usage,model="gpt-6.3-astra"});
            var legacy=Line("event_msg",new{type="token_count",info=new {total_token_usage=usage,last_token_usage=usage},
                rate_limits=new{limit_id="codex",plan_type="pro",primary=new{used_percent=60.0,window_minutes=10080,resets_at=2000000000}}});
            foreach(bool modernFirst in new[]{false,true}) {
                var b=new Book();var d=new Decode(b,Kind.Codex,"abc");
                d.Line(Line("session_meta",new{id="abc",creator_account_id="a",model_provider="openai"}),Now);
                d.Line(Line("turn_context",new{turn_id="t",model="gpt-6.3-astra",effort="max"}),Now);
                d.Line(modernFirst?official:legacy,Now);d.Line(legacy,Now);d.Line(official,Now);
                var r=b.Records().Single();
                Check(r.Id=="resp" && r.Mode=="max" && r.Evidence=="仅请求" && r.Returned=="","codex identity");
                Check(r.Total==818 && r.Thinking==33 && r.Cached==666,"subsets");
                Check(b.Totals(b.Records(),Now)[r.Conversation].Reported && r.ThreadTotal==818,"native thread total not added twice");
                Check(b.Pools().Single().Scope==r.Scope && b.Invalid==0,"quota associated");
                Check(r.Estimate==.06986m && !r.Comparable,"credit estimate, no actual");
                d.Line(Line("event_msg",new{type="token_count",info=new {total_token_usage=new{total_tokens=819},last_token_usage=usage}}),Now);
                Check(b.Records().Length==1,"ignore aggregate with new format");
            }
            var old=new Book();var reader=new Decode(old,Kind.Codex,"old");
            reader.Line(legacy,Now);reader.Line(legacy,Now);
            Check(old.Records().Single().Total==818,"legacy retry");
        }
        static void TitlesAndChanges() {
            var b=new Book();
            var d=new Decode(b,Kind.Claude,"abc.jsonl");
            d.Line(Json.Serialize(new{type="custom-title",sessionId="abc",customTitle="新建会话"}),Now);
            d.Line(Json.Serialize(new{type="ai-title",sessionId="abc",aiTitle="自动名称"}),Now);
            d.Line(Json.Serialize(new{type="custom-title",sessionId="abc",customTitle="发布\n校对"}),Now);
            var child=new Receipt{Source="Claude",Session="abc/agent789"};
            var names=b.Names.Resolve(new[]{child},true,Now,Array.Empty<string>());
            var snapshot=new Snapshot{Titles=names};
            Check(snapshot.Title(child.Conversation)=="发布 校对 · 子任务 agent" && b.Invalid==0,"explicit titles and child");
            Check(SessionNames.Clean(new string('a',191)+"🙂").Length==191,"title truncation");
            string path=Path.GetTempFileName();
            try {
                File.WriteAllLines(path,new[]{"{",Json.Serialize(new{id="i",thread_name="first"}),Json.Serialize(new{id="i",thread_name="last"})});
                SessionNames.ReadIndex(path,new System.Collections.Generic.HashSet<string>{"i"},names);
                Check(names["i"]=="last","last valid title wins");
            }finally{File.Delete(path);}
            var inbox=new Decode(b,Kind.Inbox,"example");
            inbox.Line(Event().Replace("\"session\":","\"title\":\"测试标题\",\"session\":"),Now);
            var r=b.Records().Single();
            Check(r.Title=="测试标题","explicit inbox title");
            var other=r.Copy();other.At=Now.AddMinutes(-1);
            other.Requested="different";
            Check(!ModelChange.Collect(new[]{r,other},b.Routes.Values,Now).Any(),"request only change ignored");
            other.Returned="old";
            Check(ModelChange.Collect(new[]{r,other},b.Routes.Values,Now).Single().Value.Before=="old","response drift");
            other.Session="unrelated";
            Check(!ModelChange.Collect(new[]{r,other},b.Routes.Values,Now).Any(),"no cross-session comparison");
            other.Session=r.Session;other.Returned="";
            Check(!ModelChange.Collect(new[]{r,other},b.Routes.Values,Now).Any(),"source change ignored");
            inbox.Line(Json.Serialize(new{v=1,at=Now.ToString("o"),method="model/rerouted",
                @params=new{threadId="s",turnId="turn",fromModel="original",toModel="routed"}}),Now);
            Check(b.Routes["Codex\ns"].After=="routed" && b.Records().Length==1,"route does not create usage");
            var codex=new Decode(b,Kind.Codex,"file");
            codex.Line(Line("session_meta",new{id="s2"}),Now);
            codex.Line(Line("event_msg",new{type="model_reroute",from_model="a",to_model="b"}),Now);
            Check(b.Routes["Codex\ns2"].Routed,"explicit reroute");
            b.Trim(Now.AddHours(7));
            Check(b.Routes.Count==0,"expiry");
        }
        static void Suggestions() {
            var history=Enumerable.Range(0,9).Select(i=>new Receipt{Id="r"+i,Source="api",Provider="openai",Session="s",
                Returned="model",Mode=i<5?"high":"medium",At=Now.AddMinutes(-i),Input=1000,Output=i==0?2600:1400,
                Thinking=i==0?2300:i<5?1100:400}).ToArray();
            var votes=new System.Collections.Generic.Dictionary<string,bool>();
            var ends=new System.Collections.Generic.Dictionary<string,DateTime>();
            var guide=new Guide(history,ends,Now);
            var r=history[0];var a=guide.For(r,votes);
            Check(a.Flag && a.Eligible && a.Next=="沿用 high","high overhead alone cannot recommend downgrade");
            foreach(var item in history)votes[item.RunKey]=true;
            guide.Prune(votes);
            Check(guide.For(r,votes).Next=="可试 medium","accepted lower effort");
            foreach(var item in history.Skip(5)){item.Session="unrelated";votes[item.RunKey]=true;}
            Check(new Guide(history,ends,Now).For(r,votes).Next=="沿用 high","exclude other conversations from recommendations");
            foreach(var item in history.Skip(5))item.Session="s";
            votes[history[6].RunKey]=false;
            guide.Prune(votes);
            Check(guide.For(r,votes).Next=="沿用 high","avoid recommending higher rework");
            votes[history[6].RunKey]=true;
            foreach(var item in history.Skip(5))item.Input=500000;
            Check(new Guide(history,ends,Now).For(r,votes).Next=="沿用 high","separate context sizes");
            foreach(var item in history.Skip(5)){item.Input=1000;item.Returned="other";}
            Check(new Guide(history,ends,Now).For(r,votes).Next=="沿用 high","separate models");
            r.Mode="low*";
            Check(!new Guide(history,ends,Now).For(r,votes).Eligible,"inferred effort excluded");
            r.Mode="high";r.Thinking=null;
            Check(!new Guide(history,ends,Now).For(r,votes).Eligible,"missing reasoning excluded");
            var book=new Book();var d=new Decode(book,Kind.Codex,"s");
            d.Line(Line("event_msg",new{type="task_started",turn_id="t"}),Now);
            d.Line(Line("turn_context",new{turn_id="t",model="m",effort="high"}),Now);
            for(int i=1;i<=2;i++)d.Line(Line("token_usage_record",new{response_id="i"+i,turn_id="t",session_id="s",
                usage=new{input_tokens=500,output_tokens=50,reasoning_output_tokens=20}}),Now);
            var rows=book.Records();
            Check(!new Guide(rows,book.Completed,Now).For(rows.First(),votes).Eligible,"unfinished turn");
            d.Line(Line("event_msg",new{type="task_complete",turn_id="t"}),Now);
            a=new Guide(rows,book.Completed,Now).For(rows.First(),votes);
            Check(a.Eligible && a.Detail.Contains("40 / 输出 100"),"group tool calls into one round");
            book.Route("s","t","m","x",Now);
            book.Route("s","later","x","y",Now.AddSeconds(1));
            a=new Guide(rows,book.Completed,Now,book.Rerouted).For(rows.First(),votes);
            Check(!a.Eligible && a.Next=="暂不推荐","exclude every redirected turn");
            book.Completed[rows.First().RunKey]=Now.AddHours(-7);
            Check(!new Guide(rows,book.Completed,Now).For(rows.First(),votes).Eligible,"partial past window excluded");
            r.Thinking=null;
            Check(new Guide(history,ends,Now).For(r,votes).Next=="暂不推荐","no advice without reasoning");
        }
        static void Providers() {
            var b=new Book();
            var d=new Decode(b,Kind.Claude,"file");
            var line=Json.Serialize(new{
                timestamp=Now.ToString("o"),type="assistant",sessionId="s1",requestedModel="alias",perTurnEffort="medium",effort="high",
                message=new{id="msg",model="claude-opus-5-6",usage=new {input_tokens=50,cache_creation_input_tokens=150,cache_read_input_tokens=200,
                    cache_creation=new{ephemeral_1h_input_tokens=100},output_tokens=30,output_tokens_details=new{thinking_tokens=10}}}
            });
            for(int i=0;i<10;i++)d.Line(line,Now);
            var r=b.Records().Single();
            Check(r.Mode=="medium" && r.Returned=="claude-opus-5-6" && r.Requested=="alias" && r.Thinking==10,"claude response");
            Check(r.Total==430 && r.Estimate==.00189m,"claude cache split");
            d.Line(line.Replace("claude-opus-5-6","<synthetic>"),Now);
            Check(b.Conflicts==0,"synthetic skip");
            var agy=new Decode(b,Kind.Agy,Path.GetFullPath(@"out\agent\.system_generated\logs\transcript.jsonl"));
            var a=Json.Serialize(new{step_index=1,source="MODEL",type="PLANNER_RESPONSE",status="DONE",created_at=Now.ToString("o"),
                model="gemini-4-hydrogen-low",input_tokens=100,cache_read_tokens=800,output_tokens=40});
            agy.Line(a,Now);agy.Line(a,Now);
            r=b.Records().Single(x=>x.Source=="Antigravity");
            Check(r.Total==940 && r.Evidence=="日志" && r.Mode=="low*" && r.Estimate==null,"agy report");
            var gem=new Decode(b,Kind.Gemini,"f");
            gem.Line(Json.Serialize(new {id="m",type="gemini",timestamp=Now.ToString("o"),model="g",tokens=new{input=10,cached=2,thoughts=3,output=5,total=18}}),Now);
            Check(b.Records().Single(x=>x.Source=="Gemini CLI").Total==18,"gemini");
        }
        static void Api() {
            var b=new Book();var d=new Decode(b,Kind.Inbox,"custom");
            d.Line(Event(),Now);d.Line(Event(),Now);
            var r=b.Records().Single();
            Check(r.Input==1000 && r.Total==1100 && r.Pid==12345 && r.Scope==b.Pools().Single().Scope,"v1");
            Check(r.Estimate==.0082m && r.Charge==.00902m && r.Comparable,"API receipt");
            var group=Comparison.Group(new[]{r},Now).Single();
            Check(group.Pairs==1 && group.Delta==10m && group.Recent==1100 && group.Speed==.0082m,"delta");
            Check(group.RecentPairs==1 && group.ActualSpeed-group.MatchedSpeed==.00082m && group.Reasoning==65,"speed diff");
            var gem=r.Copy();gem.Provider="google";gem.Returned="gemini-4-carbon";
            Check(gem.Estimate==.0041m,"gemini standard");
            var deep=r.Copy();deep.Provider="deepseek";deep.Returned="deepseek-flash";
            Check(deep.Estimate==null,"peak status unknown");
            deep.Tier="offpeak";Check(deep.Estimate==.0001365m,"offpeak");
            deep.Tier="peak";Check(deep.Estimate==.000273m,"peak");
            var old=r.Copy();old.Id="old";old.At=Now.AddMinutes(-1);old.Charge=null;
            var alt=r.Copy();alt.Mode="high";alt.Tier="fast";
            var groups=Comparison.Group(new[]{r,old,alt},Now).ToArray();
            Check(groups.Length==2 && groups.Sum(x=>x.Pairs)==1 && groups.Sum(x=>x.Recent)==2200,"per-mode rate");
            var miss=r.Copy();miss.Cached=null;Check(miss.Estimate==null,"unknown cache");
            miss=r.Copy();miss.Returned="unlisted";Check(miss.Estimate==null,"unknown model");
            miss=r.Copy();miss.Returned="";miss.Requested="gpt-6.3-astra";Check(!miss.Comparable,"requested only");
            miss=r.Copy();miss.Provider="openrouter";Check(!miss.Comparable,"third-party pricing");
            miss=r.Copy();miss.Input=272001;Check(miss.Estimate==(271501*16m+500*.8m+100*60m)/1000000,"long context");
            d.Line("bad",Now);d.Line(Event("a",-1),Now);d.Line(Event("b",1.5m),Now);d.Line(Event("c",200),Now);
            d.Line(Event("e").Replace("ultra","max").Replace("1000","900"),Now);
            Check(b.Invalid>=4 && b.Records().Length<=2,"invalid receipt");
            var clean=new Book();var original=r.Copy();original.Returned="";original.Session="original";original.Source="Codex";
            clean.Add(original);var more=r.Copy();more.Charge=null;more.Pid=0;clean.Add(more);
            var merged=clean.Records().Single();
            Check(merged.Session=="original" && merged.Charge==r.Charge && merged.Returned==r.Returned,"merge metadata");
            var conflict=r.Copy();conflict.Charge=1;clean.Add(conflict);
            Check(clean.Conflicts==1 && clean.Records().Single().Charge==r.Charge,"conflicting charge");
            clean.Trim(Now.AddHours(7));Check(clean.Records().Length==0,"retention");
        }
        static Quota Q(int minutes,double used,long reset=2000000000)=>new Quota{At=Now.AddMinutes(-minutes),Used=used,Reset=reset,Window=300,Name="X",Pool="p",Scope="acc"};
        static void Limits() {
            Check(Quota.Latest(new[]{Q(10,10),Q(0,12)}).PerHour==12,"quota speed");
            Check(Quota.Latest(new[]{Q(10,10),Q(0,12,2000000001)}).PerHour==12,"one second jitter");
            Check(Quota.Latest(new[]{Q(10,10),Q(0,12,2000000900)}).PerHour==null,"new window");
            Check(Quota.Latest(new[]{Q(10,10),Q(0,3)}).PerHour==null,"drop");
            Check(Quota.Latest(new[]{Q(1,10),Q(0,11)}).PerHour==null,"insufficient");
            Check(Quota.Latest(new[]{Q(50,10),Q(0,11)}).PerHour==null,"gap");
            Check(Quota.Latest(new[]{Q(10,10,0),Q(0,11,0)}).PerHour==null,"missing reset");
        }
        static void Disk() {
            string f=Path.GetFullPath(Path.Combine("out","tail-"+Guid.NewGuid().ToString("N")+".jsonl"));
            var book=new Book();var tail=new Tail(f,Kind.Inbox);
            long budget=50000000;var buf=new byte[1048576+65536];
            try {
                var utf8=new UTF8Encoding(false);
                File.WriteAllText(f,Event()+"\n"+Event("r2").Substring(0,35),utf8);
                tail.Read(book,Now,buf,ref budget);
                Check(book.Records().Length==1 && book.Invalid==0,"partial write");
                Check(tail.Length==new FileInfo(f).Length && tail.Transcript==null,"a shared inbox is never counted as session storage");
                File.AppendAllText(f,Event("r2").Substring(35)+"\n",utf8);
                tail.Read(book,Now,buf,ref budget);tail.Read(book,Now,buf,ref budget);
                Check(book.Records().Length==2 && book.Invalid==0,"append and poll");
                File.WriteAllText(f,Event("r3")+"\r\n",utf8);tail.Read(book,Now,buf,ref budget);
                Check(book.Records().Length==3,"rotate");
                File.AppendAllText(f,new string('a',1200000)+"\n"+Event("r4")+"\n",utf8);tail.Read(book,Now,buf,ref budget);
                Check(book.Records().Length==4 && book.Partial,"oversized skip");
                var gemini=new Tail(f,Kind.Gemini){Length=tail.Length,Decoder=new Decode(new Book(),Kind.Gemini,f)};
                Check(gemini.Transcript=="Gemini CLI\n"+Path.GetFileNameWithoutExtension(f),"dedicated session file has its own size");
            }finally{File.Delete(f);}
        }
        static void Desktop() {
            ThreadMetrics();
            var work=new Rectangle(-1920,-40,1920,1040);var size=new Size(Float.BarW,Float.BarH);
            Check(Float.DockPoint(work,size,new Point(-1910,-28),22)==work.Location,"negative screen");
            Check(Float.DockPoint(work,size,new Point(-size.Width-7,work.Bottom-size.Height-8),22)==new Point(-size.Width,work.Bottom-size.Height),"right bottom");
            Check(Float.DockPoint(work,size,new Point(-344,809),0)==new Point(-344,809),"no snap");
            var s=new Snapshot{Clients=new[]{new Client{Id=42,Started=Now.AddSeconds(-5),Name="client"}}};
            var r=new Receipt{At=Now,Pid=42};
            Check(s.Pid(r)==42,"PID");
            r.At=Now.AddHours(-1);Check(s.Pid(r)==0,"PID reuse");
            var larger=new Size(Float.PanelW,Float.PanelH);
            var corner=new Rectangle(-size.Width,work.Bottom-size.Height,size.Width,size.Height);
            Check(Float.ResizeOrigin(work,corner,larger)==new Point(-larger.Width,work.Bottom-larger.Height),"expand inward");
            var wide=new Rectangle(-277,work.Bottom-size.Height,277,size.Height);
            var startup=new Rectangle(Float.ResizeOrigin(work,wide,size),size);
            Check(Float.ResizeOrigin(work,startup,wide.Size)==wide.Location,"restore right edge across restarts");
            foreach(int side in new[]{-1,1}) {
                var grip=Float.AtEdge(work,side,400,new Size(46,98));
                var open=Float.AtEdge(work,side,400,new Size(323,98));
                Check(Float.EdgeOf(work,grip)==side && Float.EdgeOf(work,open)==side && open.Contains(grip),"open drawer inward");
                foreach(int height in new[]{280,390,557,900})foreach(int y in new[]{work.Top+20,work.Bottom-height-20}) {
                    var panel=new Rectangle(side<0?work.Left:work.Right-356,y,356,height);
                    var saved=Float.AtEdge(work,side,Float.GripCenter(work,panel,98),new Size(46,98));
                    Check(Float.ResizeOrigin(work,saved,panel.Size)==panel.Location,"edge grip reopens without displacement");
                }
            }
            var area=new Rectangle(-1920,-40,size.Width,size.Height);
            Check(Float.ResizeOrigin(work,area,larger)==area.Location,"top-left alignment");
        }
        static void ThreadMetrics() {
            var b=new Book();var d=new Decode(b,Kind.Inbox,"x");
            var old=Event("old").Replace(Now.ToString("o"),Now.AddHours(-8).ToString("o"));
            d.Line(old,Now);d.Line(old,Now);d.Line(Event("one"),Now);d.Line(Event("one"),Now);
            string key="openai\nabc";
            var counts=b.Totals(b.Records(),Now);
            Check(b.Records().Length==1 && counts[key].Value==2200 && !counts[key].Reported,"archived usage only in conversation totals");
            var next=Now.AddHours(7);
            b.Trim(next);
            d.Line(Event("two").Replace(Now.ToString("o"),next.ToString("o")),next);
            counts=b.Totals(b.Records(),next);
            Check(counts[key].Value==3300 && b.Records().Length==1,"totals survive window expiry");
            var a=b.Records().Single();a.ThreadTotal=19000;
            Check(b.Totals(b.Records(),next)[key].Value==19000,"trusted source cumulative total");
            var following=a.Copy();following.At=next.AddSeconds(1);following.ThreadTotal=null;following.Id="following";
            var sum=b.Totals(new[]{following,a},following.At)[key];
            Check(sum.Value==20100 && !sum.Reported,"use previous source total plus newer receipts when next snapshot omits it");
            a.ThreadTotal=120;
            Check(!b.Totals(b.Records(),next)[key].Reported,"stale cumulative total cannot replace observed");
            var other=a.Copy();other.Session="xyz";other.Id="other";
            Check(Comparison.Group(new[]{a,other},next).Count()==2,"same settings but different conversations");
            var more=a.Copy();more.Pid=42;more.At=next.AddSeconds(-2);more.Id="other-worker";
            var s=new Snapshot{At=next,Rows=new[]{a,a,other,more},Clients=new[]{
                new Client{Id=12345,Started=Now,Name="client",Bytes=100,Cpu=4},
                new Client{Id=42,Started=Now,Name="worker",Bytes=50,Cpu=1}}};
            var u=SessionUsage.Collect(s);
            Check(u.Count==2 && u[key].Processes.Sum(c=>c.Bytes)==150 && u[key].Threads==2 && u[other.Conversation].Threads==2,"shared process and deduplicated multi-worker usage");
            Check(u[key].Separate.Single().Id==42 && u[key].Shared.Single().Id==12345 && u[key].SortCpu==1 &&
                !u[other.Conversation].SortCpu.HasValue && u[key].SortBytes==50,"split shared host and single worker");
            s.Clients[1].Cpu=null;
            Check(!SessionUsage.CpuTotal(s.Clients).HasValue,"do not display partial CPU sum during first sample");
            s.Clients[1].Cpu=1;
            var obsolete=other.Copy();obsolete.Pid=42;obsolete.At=next.AddMinutes(-50);
            s.Rows=new[]{a,other,more,obsolete};
            Check(SessionUsage.Collect(s)[key].Separate.Single().Id==42,"obsolete worker cannot mark another session shared");
            var groups=s.Rows.GroupBy(r=>r.Conversation).Reverse().ToArray();
            s.Totals[key]=new SessionTotal{Value=7700};s.Totals[other.Conversation]=new SessionTotal{Value=101};
            s.Titles[key]="A";s.Titles[other.Conversation]="B";
            Check(Float.OrderThreads(groups,s,u,1,false)[0].Key==key && Float.OrderThreads(groups,s,u,5,true)[0].Key==key,"sort by total and title");
            Check(Float.OrderThreads(groups,s,u,2,false)[0].Key==key && Float.OrderThreads(groups,s,u,0,false)[0].Key==other.Conversation,"different activity and rate order");
            foreach(var asc in new[]{true,false})foreach(int field in new[]{3,4})
                Check(Float.OrderThreads(groups,s,u,field,asc).Last().Key==other.Conversation,"unassigned shared usage always last");
            string Sample(int pid,int elapsed,int cpu,long? bytes=null)=>Json.Serialize(new{v=1,at=next.ToString("o"),
                method="session/resources",provider="openai",session="xyz",pid,elapsed_us=elapsed,cpu_us=cpu,resident_bytes=bytes});
            var samples=new Book();var reader=new Decode(samples,Kind.Inbox,"sample");
            reader.Line(Sample(12345,1000000,500000,60),next);
            s.Readings=samples.Readings;
            var reported=SessionUsage.Collect(s)[other.Conversation];
            Check(samples.Records().Length==0 && samples.Invalid==0 && reported.SortCpu==50d/Environment.ProcessorCount &&
                reported.SortBytes==60 && reported.Threads==2,"scoped counters independent of shared host and tokens");
            var native=other.Copy();native.Source="Codex";native.Pid=0;
            var nativeData=new Snapshot{At=next,Rows=new[]{native},Clients=new[]{new Client{Id=12345,Name="codex",Started=Now}}};
            reader.Line(Json.Serialize(new{v=1,method="session/resources",source="Codex",provider="openai",session="xyz",
                at=next.ToString("o"),pid=12345,resident_bytes=101}),next);
            nativeData.Readings=samples.Readings;
            Check(SessionUsage.Collect(nativeData)[native.Conversation].Reading==null,"native reading requires independent PID match");
            nativeData.Holders[native.Conversation]=12345;
            Check(SessionUsage.Collect(nativeData)[native.Conversation].SortBytes==101 &&
                !SessionUsage.Collect(nativeData)[native.Conversation].SortCpu.HasValue,"native sample only supplies the measured field");
            native.Provider="other";
            Check(SessionUsage.Collect(nativeData)[native.Conversation].Reading==null,"no cross-provider resource attribution");
            reader.Line(Sample(12345,0,200),next);
            Check(samples.Invalid==1 && samples.Readings.Count==2,"invalid measurement is ignored");
            s.At=next.AddSeconds(16);
            Check(SessionUsage.Collect(s)[other.Conversation].Reading==null,"stale readings revert to group only");
            s.At=next;
            s.Readings[other.Conversation].Pid=42;
            Check(SessionUsage.Collect(s)[other.Conversation].Reading==null,"measurement with wrong host cannot be attributed");
            s.Readings[other.Conversation].Pid=12345;
            s.Clients[0].Started=next.AddMilliseconds(-200);
            Check(SessionUsage.Collect(s)[other.Conversation].Reading==null,"reject sample spanning PID reuse");
            samples.Trim(next.AddSeconds(17));
            Check(s.Readings.Count==0,"expire session measurements");
            s.Clients[0].Started=next.AddSeconds(5);
            Check(SessionUsage.Collect(s)[other.Conversation].Processes.Length==0,"stale PID never attributed");
            other.Pid=0;other.Source="Antigravity";s.Holders[other.Conversation]=42;
            Check(s.Pid(other)==0,"wrong process name cannot bind");
            s.Clients[1].Name="agy";
            Check(s.Pid(other)==42,"valid native holder");
            a.Pid=12345;var conflict=a.Copy();conflict.Pid=42;b.Add(conflict);
            Check(b.Conflicts==1 && s.Pid(b.Records().Single())==0,"conflicting PIDs rejected");
            var bank=new MotionBank();
            bank.Value("counter",10,0,.4,"a");bank.Value("counter",20,1,.4,"a");
            Check(Math.Abs(bank.Value("counter",30,1.2,.4,"a")-15)<.001,"interrupt uses current displayed value");
            Check(bank.Value("counter",100,1.3,.4,"b")==100,"do not animate from another session");
            var roll=new NumberRoll();roll.Update(100,0,true);roll.Update(200,1,true);
            Check(roll.Direction==1 && roll.Previous=="100" && roll.Current=="200","ascending counter");
            roll.Update(150,2,true);Check(roll.Direction==-1 && roll.Previous=="200","descending counter");
            roll.Update(123,3,false);Check(roll.Current==roll.Previous && roll.End<3,"disable motion immediately");
        }
        static void MeterUI() {
            StackPreview();
            ConversationAdvice();
            var a=new Activity();
            a.Update(Now,new[]{0,4,5,59,60}.Select(n=>new Receipt{At=Now.AddSeconds(-n),Input=1,Output=2}),0);
            Check(a.Values[11]==6 && a.Values[10]==3 && a.Values[0]==3 && a.Total==12,"minute buckets");
            Check(a.Input==4 && a.Output==8,"input/output tracks use only current minute");
            Check(a.Moving(.1) && !a.Moving(.6),"animation stops");
            a.Update(Now,Array.Empty<Receipt>(),1);
            Check(a.Total==0 && a.Values.All(v=>v==0),"no artificial activity");
            Check(Float.Rate(1450000)=="1.45M" && Float.Rate(999990)=="1M","compact values");
            Check(Float.CompactModel("claude-sonnet-5-6")=="Sonnet 5.6" && Float.CompactModel("gateway-x")=="gateway-x","only shorten recognized model names");
            Check(Platforms.Id(new Receipt{Source="Codex",Provider="openai"})=="codex","Codex icon");
            Check(Platforms.Id(new Receipt{Source="Codex",Provider="other",Requested="gpt-6.3-astra"})=="other","provider precedes alias");
            Check(Platforms.Id(new Receipt{Source="Claude",Provider="anthropic"})=="anthropic","Claude icon");
            Check(Platforms.Id(new Receipt{Source="Antigravity",Provider="google"})=="google","Gemini icon");
            Check(Platforms.Id(null)=="","idle icon");
            using(var bmp=new Bitmap(702,90))using(var g=Graphics.FromImage(bmp)) {
                g.SmoothingMode=System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
                g.Clear(Ocean.Ink);
                string[] providers={"codex","openai","claude","google","openrouter","ollama","xai","qwen","deepseek","kimi","mistral","copilot","other"};
                for(int i=0;i<providers.Length;i++) {
                    var r=new Receipt{Provider=providers[i]};
                    Platforms.Draw(g,r,54*i+5,5,44);Platforms.Draw(g,r,54*i+16,59,22);
                }
                bmp.Save(@"out\providers.png");
            }
        }
        static void StackPreview() {
            var p=new PlatformStack();
            var items=new[]{"openai","google","anthropic","openai","ollama","zebra","google","other"}.Select((name,i)=>
                new Receipt{Provider=name,Source=name,Session="s"+i,At=Now.AddSeconds(-i*10),Input=100+i}).ToArray();
            p.Update(Now,items,1);
            Check(p.Extra==63 && p.Slots.Length==4 && p.Slots[3].Badge=="+3","compact overflow");
            Check(p.Slots.Sum(t=>t.Activity.Total)==615 && p.Slots[3].Activity.Total==209,"overflow does not drop tokens");
            Check(p.Slots[0].Activity.Total==203 && p.Slots[1].Activity.Total==101,"per-platform preview and minute boundary");
            var added=new Receipt{At=Now,Provider="new-provider",Source="new",Input=70};
            p.Update(Now,new[]{added}.Concat(items).ToArray(),1.5,true);
            Check(p.Slots[2].Key=="anthropic" && p.Slots.Length==4 && p.Slots[3].Activity.Total==279,"hold visible badges during ingress");
            p.Update(Now,items.Take(3).Reverse().ToArray(),2);
            Check(p.Slots[0].Key=="openai" && p.Slots[2].Key=="anthropic","stable target order");
            Check(p.Hit(24,20,23)==0 && p.Hit(67,24,23)==2 && p.Hit(90,24,23)==-1 && p.Hit(45,60,23)==-1,"badge targets");
            Check(Activity.Hit(145,23,145,23,54)==0 && Activity.Hit(198,23,145,23,54)==11 && Activity.Hit(199,23,145,23,54)==-1,"column targets");
            p.Update(Now,items.Skip(7).ToArray(),3);
            Check(p.Slots.Length==1 && p.Slots[0].Activity.Total==0 && p.Extra==0,"locked single idle platform");
            p.Update(Now,Array.Empty<Receipt>(),4);
            Check(p.Hit(25,23,23)==-1 && p.Extra==0,"empty stack");
        }
        static void ConversationAdvice() {
            var b=new Book();var d=new Decode(b,Kind.Codex,"file");
            d.Line(Line("session_meta",new{id="example"}),Now);
            d.Line(Line("event_msg",new{type="item_completed",item=new{type="UserMessage",
                content=new[]{new{type="text",text="请并行排查所有模块，持续跟进直到测试通过"}}}}),Now);
            d.Line(Line("event_msg",new{type="item_completed",item=new{type="AgentMessage",content="只改一个字"}}),Now);
            var r=new Receipt{Source="Codex",Provider="openai",Session="example"};
            var a=ModeAdvice.Get(r,b.Intent.Snapshot(Now)[r.Conversation],new Guide.Advice());
            Check(a.Persist=="适合" && a.Workflow=="适合" && a.Speed=="标准","codex modern prompt; exclude assistant");
            ModeAdvice Advice(string message)=>ModeAdvice.Get(r,IntentLog.Classify(message),new Guide.Advice());
            Check(Advice("只改一个变量名").Effort=="较低","simple request");
            Check(Advice("还是不行，又失败了").Effort=="较高","correction");
            Check(Advice("尽快，急用，不要花额外点数").Speed=="标准","budget overrides speed");
            Check(Advice("并行检查所有模块，直到通过，不要花额外点数").Workflow=="先核预算","budget before workflows");
            Check(Advice("尽快，别扣点").Speed=="标准" && Advice("尽快，禁止花点数").Speed=="标准","explicit cost veto");
            Check(Advice("不要开持续模式，直到验收").Persist=="不开" && Advice("no parallel, audit all files").Workflow=="不开","mode veto");
            Check(Advice("> 现场调试\n只改一个字").Effort=="较低","quoted line does not swallow next request");
            Check(Advice("马上给结果，现场调试").Speed=="可考虑","latency sensitive");
            Check(Advice("先等我确认，不要并行，直到验收").Persist=="不开" && Advice("不要并行").Workflow=="不开","explicit stop");
            Check(Advice("解释以下代码 \x60\x60\x60 urgent urgent \x60\x60\x60").Speed=="标准","quoted code ignored");
            Check(Advice("").Speed=="待判断","no signal");
            b.Intent.Message(r.Conversation,Now.AddSeconds(1),"继续");
            Check((b.Intent.Snapshot(Now.AddSeconds(1))[r.Conversation]&Signal.Parallel)!=0,"short follow-up uses earlier request");
            Check(b.Intent.Snapshot(Now.AddHours(7)).Count==0,"forget old task");
            var claude=new Decode(b,Kind.Claude,"abc.jsonl");
            claude.Line(Json.Serialize(new{type="api-request-blob",role="user"}),Now);
            Check(b.Invalid==0,"Claude request archives are not events");
            claude.Line(Json.Serialize(new{timestamp=Now.ToString("o"),type="user",sessionId="abc",message=new{role="user",content="现场调试，尽快"}}),Now);
            claude.Line(Json.Serialize(new{timestamp=Now.AddSeconds(1).ToString("o"),type="user",sessionId="abc",message=new{role="user",
                content=new[]{new{type="tool_result",text="停止执行"}}}}),Now.AddSeconds(2));
            a=ModeAdvice.Get(new Receipt{Source="Claude",Provider="anthropic"},b.Intent.Snapshot(Now)["Claude\nabc"],new Guide.Advice());
            Check(a.Speed=="先确认","Claude credits and ignore tool_result");
            b.Intent.Enabled=false;
            d.Line(Line("event_msg",new{type="user_message",message="持续监控直到成功为止"}),Now);
            Check(!b.Intent.Snapshot(Now).ContainsKey(r.Conversation),"disable extraction");
            var samples=Enumerable.Range(0,6).Select(i=>new Receipt{At=Now.AddMinutes(-i),Source="Codex",Provider="openai",
                Session="s",Mode="high",Requested="gpt-6.3-astra",Tier=i<3?"standard":"fast",Turn=i.ToString(),Input=500,Output=200,Thinking=40}).ToArray();
            var guide=new Guide(samples,samples.ToDictionary(x=>x.RunKey,x=>x.At.AddSeconds(-1)),Now,null,
                samples.ToDictionary(x=>x.RunKey,x=>x.Tier=="fast"?5000L:3000L));
            var past=guide.For(samples[0],new System.Collections.Generic.Dictionary<string,bool>());
            Check(past.FastSlower && ModeAdvice.Get(r,Signal.Urgent,past).Speed=="标准","observed latency check");
            foreach(var item in samples.Skip(3))item.Session="other";
            var isolated=new Guide(samples,samples.ToDictionary(x=>x.RunKey,x=>x.At.AddSeconds(-1)),Now,null,
                samples.ToDictionary(x=>x.RunKey,x=>x.Tier=="fast"?5000L:3000L));
            Check(!isolated.For(samples[0],new System.Collections.Generic.Dictionary<string,bool>()).FastSlower,"do not use fast timing from other sessions");
        }
        static void Appearance() {
            var p=new Prefs();
            Check(p.Drawer && p.Analyze && p.Native && p.IconStyle==0 && p.PlatformStyles.Count==0,"fresh install defaults");
            Platforms.Styles=p;
            p.IconStyle=2;p.PlatformStyles["anthropic"]=1;p.PlatformStyles["deepseek"]=0;
            Check(Platforms.Style("codex")==2 && Platforms.Style("anthropic")==1 && Platforms.Style("deepseek")==0 &&
                Platforms.Style("other")==0,"per-platform override including style zero");
            p.IconStyle=1;
            Check(Platforms.Style("deepseek")==0 && Platforms.Style("codex")==1,"global changes preserve overrides");
            p.IconStyle=3;p.PlatformStyles["kimi"]=3;
            Check(Platforms.Style("codex")==3 && Platforms.Style("anthropic")==1,"fourth global style");
            p.IconStyle=0;
            Check(Platforms.Style("kimi")==3 && !Platforms.KnownStyle(4),"fourth per-platform style");
            p.IconStyle=0;p.PlatformStyles.Clear();
            foreach(var bg in new[]{0x000000,0xf6f9fd,0x777777,0xffffff,0xaab2cc}){
                Ocean.Palette(bg,bg,bg,bg);
                Check(Ocean.Contrast(Ocean.Ink,Ocean.Text)>=4.5 && Ocean.Contrast(Ocean.Ink,Ocean.Aqua)>=3.5 &&
                    Ocean.Contrast(Ocean.Ink,Ocean.InputTone)>=3 && Ocean.Contrast(Ocean.Ink,Ocean.OutputTone)>=3,"adaptive theme contrast");
            }
            Ocean.Palette(p.BaseColor,p.AccentColor,p.InputColor,p.OutputColor);
            foreach(string file in new[]{"portraits.png","pixels.png","heads.png"})
                using(var stream=typeof(Platforms).Assembly.GetManifestResourceStream(file)) {
                    Check(stream!=null,"embedded "+file);
                    using(var bitmap=new Bitmap(stream))Check(bitmap.Width==512 && bitmap.Height==384,"compact atlas");
                }
            Platforms.ReleaseArt();Platforms.Styles=null;
        }
        static void Alerts(string root) {
            var book=new Book();var d=new Decode(book,Kind.Claude,"c");
            void Message(string key,object m,bool error=false)=>d.Line(Json.Serialize(new{type="assistant",sessionId=key,
                timestamp=Now.ToString("o"),isApiErrorMessage=error,message=m}),Now);
            var text=new[]{new{type="text",text="API Error: Opus 4.8's safeguards flagged this message."}};
            Message("quote",new{content=text});
            Message("rate",new{content=new[]{new{type="text",text="API Error: rate limited"}}},true);
            Message("limit",new{stop_reason="max_tokens"});
            Check(book.Notices.Count==0,"ordinary text and technical failure not refusal");
            Message("blocked",new{content=text,model="<synthetic>"},true);
            Message("noUsage",new{stop_reason="refusal"});
            Check(book.Notices.Count==2 && book.Records().Length==0,"refusals without invented token receipts");
            var usage=new{input_tokens=7,output_tokens=5};
            Message("refused",new{id="1",model="m",stop_details=new{type="refusal"},usage});
            Check(book.Notices["Claude\nrefused"].Label=="防御拒答" && book.Records().Single().Restricted,"structured defense");
            object a=new{type="message",model="before",input_tokens=80,output_tokens=1};
            object z=new{type="fallback_message",model="after",input_tokens=40,output_tokens=20,cache_read_input_tokens=4};
            Message("switched",new{id="2",model="before",usage=new{input_tokens=40,output_tokens=20,iterations=new[]{a,z}}});
            var switched=book.Records().Single(r=>r.Session=="switched");
            Check(switched.Total==145 && switched.Returned=="after" && switched.Requested=="before" &&
                switched.Estimate==null && book.Notices["Claude\nswitched"].Label=="安全回退","all attempts counted once");
            Message("sticky",new{id="3",model="after",usage=new{input_tokens=40,output_tokens=20,iterations=new[]{z}}});
            Check(book.Notices["Claude\nsticky"].Label=="回退模型","sticky routing not fresh refusal");
            var bridge=new Decode(book,Kind.Inbox,"in");
            bridge.Line(Json.Serialize(new{v=1,at=Now.ToString("o"),id="api",provider="anthropic",session="s",
                input=20,output=2,response_model="b",fallback_from="a",claude_event="safety_fallback"}),Now);
            Check(book.Notices["anthropic\ns"].Detail.Contains("a → b") && book.Records().Length==4,"API handover");
            book.Trim(Now.AddHours(7));Check(book.Notices.Count==0,"expire notices");
            var rows=Enumerable.Range(0,7).Select(i=>new Receipt{At=Now.AddMinutes(-2*i-2),Source="Codex",
                Provider="openai",Session=Guid.Empty.ToString(),Turn="t"+i,Mode="high",Requested="gpt",Input=400,
                Output=3000,Thinking=i<2?100:2000}).ToArray();
            var ends=rows.ToDictionary(r=>r.RunKey,r=>r.At.AddSeconds(-2));
            var hints=new IntentLog();
            string key=rows[0].Conversation;
            hints.Add(key,Now.AddMinutes(-3),Signal.Correct);
            var notes=new System.Collections.Generic.Dictionary<string,Notice>();
            void Detect()=>new Guide(rows,ends,Now).Detect(hints,Now,notes);
            Detect();Check(notes.Count==0,"low usage alone or one complaint not sufficient");
            hints.Add(key,Now.AddMinutes(-1),Signal.Correct);
            Detect();Check(notes[key].Label=="疑似降智" && notes[key].At==Now.AddMinutes(-1),"paired corrections and severe drop");
            notes.Clear();rows[1].Mode="medium";Detect();Check(notes.Count==0,"effort mismatch");
            rows[1].Mode="high";rows[2].Thinking=null;Detect();Check(notes.Count==0,"insufficient baseline");
            rows[2].Thinking=2000;rows[0].Restricted=true;Detect();Check(notes.Count==0,"fallback excluded");
            rows[0].Restricted=false;hints.Enabled=false;Detect();Check(notes.Count==0,"disable text signals");
            if(root==null)return;
            string guard=Path.Combine(root,"states");Directory.CreateDirectory(guard);
            var reader=new GuardReader();
            long at=new DateTimeOffset(Now.AddSeconds(-15)).ToUnixTimeMilliseconds();
            string path=Path.Combine(guard,rows[0].Session+".json");
            void WriteGuard(string id,bool pause,int offset,string reason="") {
                File.WriteAllText(path,Json.Serialize(new{version=1,sessionId=id,status="degraded_approved",usedDegraded=true,last=new{pause,at,reason}}));
                File.SetLastWriteTimeUtc(path,Now.AddSeconds(offset));
            }
            WriteGuard("other",true,-3);Check(!reader.Read(guard,rows,Now).Any(),"guard session mismatch");
            WriteGuard(rows[0].Session,true,-2);Check(reader.Read(guard,rows,Now).Single().Key==key,"guard fresh verdict");
            WriteGuard(rows[0].Session,false,-1);Check(!reader.Read(guard,rows,Now).Any(),"approval latch alone not new degradation");
            WriteGuard(rows[0].Session,true,0,"tibo_repeated_unresolved");
            Check(reader.Read(guard,rows,Now).Single().Label=="自检存疑","ambiguous checks are not a confirmed failure");
        }
        static void ToolAttribution() {
            string a=Guid.NewGuid().ToString(),b=Guid.NewGuid().ToString(),spare=Guid.NewGuid().ToString();
            string ka="Codex\n"+a,kb="Codex\n"+b,other="Codex\n"+spare;
            string[] keys={ka,kb};
            string Match(string text)=>ToolMarker.Match(Encoding.Unicode.GetBytes(text+"\0\0"),true,keys);
            Check(Match("X=CODEX_THREAD_ID="+a+"\0UNRELATED="+a)==null,"never use substrings or unrelated variables");
            Check(Match("codex_thread_id="+a.ToUpperInvariant()+"\0CODEX_SESSION_ID="+a)==ka,"both client markers agree");
            Check(Match("CODEX_THREAD_ID="+a+"\0CODEX_SESSION_ID="+b)==null,"conflicting markers");
            Check(Match("CODEX_THREAD_ID="+spare)==null && Match("CODEX_SESSION_ID="+a+"2")==null,"unknown or malformed marker");
            Check(ToolMarker.Match(Encoding.Unicode.GetBytes("CODEX_THREAD_ID="+a+"\0"),true,keys)==null,"truncated marker data");
            Check(ToolMarker.Match(Encoding.Unicode.GetBytes("CLAUDE_CODE_SESSION_ID="+a+"\0\0"),false,
                new[]{"Claude\n"+a})=="Claude\n"+a && Match("CLAUDE_CODE_SESSION_ID="+a)==null,"separate client namespaces");
            var host=new Client{Id=Process.GetCurrentProcess().Id,Started=Process.GetCurrentProcess().StartTime.ToUniversalTime(),
                Name="codex",Cpu=5,Bytes=900000000};
            Snapshot SnapshotForHost() {
                var s=new Snapshot{At=DateTime.UtcNow,Clients=new[]{host}};
                foreach(var name in new[]{ka,kb,other})s.Live[name]=new LiveSession{Host=host,Source="Codex 会话锁"};
                return s;
            }
            var restarted=new Client{Time=TimeSpan.FromSeconds(.3),Sampled=4,Started=Now.AddSeconds(-5)};
            Check(ToolProcesses.Delta(restarted,new Client{Sampled=1,Started=Now.AddMinutes(-2)},Now.AddSeconds(-1),1)==null,
                "do not borrow a prior PID's CPU");
            Check(ToolProcesses.Delta(restarted,null,Now.AddSeconds(-6),1)==.3,"newly launched process within interval");
            var fake=SnapshotForHost();
            fake.Tools[ka]=new System.Collections.Generic.List<Client>{
                new Client{Id=11,Name="pwsh",Cpu=1,Bytes=200},new Client{Id=12,Name="python",Cpu=2,Bytes=300}};
            fake.Tools[kb]=new System.Collections.Generic.List<Client>{new Client{Id=13,Name="node",Cpu=4,Bytes=400}};
            var u=SessionUsage.Collect(fake);
            Check(u[ka].SortBytes==500 && u[ka].SortCpu==3 && u[kb].SortCpu==4 && u[kb].SortBytes==400,
                "only add verified tool readings within the conversation");
            Check(u[other].GroupOnly && !u[other].SortBytes.HasValue && u[ka].Shared.Single()==host &&
                u.Values.SelectMany(v=>v.Processes).Distinct().Sum(p=>p.Bytes)==host.Bytes+900,"host deduplication");
            var empty=Array.Empty<IGrouping<string,Receipt>>();
            Check(Float.ResourceKeys(empty,fake,u,3,false).First()==kb && Float.ResourceKeys(empty,fake,u,4,false).First()==ka,
                "sort by worker usage without token receipts");
            fake.Tools[ka][0].PrivateResident=50;
            Check(!u[ka].PrivateTools && u[ka].SortBytes==500,"never mix memory types in a worker sum");
            fake.Tools[ka][1].PrivateResident=80;
            Check(u[ka].PrivateTools && u[ka].SortBytes==130 && Float.ResourceKeys(empty,fake,u,4,false).First()==kb,
                "exclude shared pages when every worker provides private working set");
            fake.Readings[ka]=new TaskReading{At=fake.At,Start=Now,Provider="openai",Pid=host.Id,Bytes=12};
            fake.Rows=new[]{new Receipt{At=fake.At,Source="Codex",Session=a,Provider="openai"}};
            Check(SessionUsage.Collect(fake)[ka].SortBytes==12 && !SessionUsage.Collect(fake)[ka].SortCpu.HasValue,
                "direct counters take precedence and never mix scopes");
            fake.Rows=Array.Empty<Receipt>();fake.Readings.Clear();
            fake.Titles[ka]="重构登录页";fake.Titles[kb]="修复配置保存";fake.Titles[other]="检查设计稿";
            foreach(string key in fake.Live.Keys)fake.TranscriptBytes[key]=13762048;
            foreach(var c in fake.Tools.Values.SelectMany(v=>v)){c.Bytes*=1048576;c.PrivateResident*=1048576;}
            fake.ToolPeaks[ka]=new ToolPeak{Bytes=650L<<20,PrivateResident=235L<<20,CpuSeconds=35.461,At=fake.At};
            using(var form=new Float(new Prefs{Motion=false,Language=L.Chinese})) {
                form.RenderToolFixture(fake,"","toolList");
                form.RenderToolFixture(fake,ka,"toolDetail");
                form.RenderToolFixture(fake,other,"toolShared");
            }

            // Two real Windows children of one test host. The third has conflicting tags.
            Process Start(string id,string confirm,int mb) {
                var info=new ProcessStartInfo("python",@"-B tests\worker_fixture.py "+mb){
                    UseShellExecute=false,CreateNoWindow=true,RedirectStandardInput=true,RedirectStandardOutput=true};
                info.EnvironmentVariables["CODEX_THREAD_ID"]=id;
                info.EnvironmentVariables["CODEX_SESSION_ID"]=confirm;
                return Process.Start(info);
            }
            using(var left=Start(a,a,26))using(var right=Start(b,b,2))using(var wrong=Start(a,b,1))using(var reader=new ToolProcesses()) {
                var children=new[]{left,right,wrong};
                try {
                    foreach(var p in children)Check(p.StandardOutput.ReadLine()=="ready","test worker ready");
                    var initial=SnapshotForHost();reader.Scan(initial);
                    Check(initial.Tools.Count==2 && initial.Tools[ka].Single().Id==left.Id && initial.Tools[kb].Single().Id==right.Id,
                        "same-parent workers identified by marker, reject conflicting live worker");
                    Check(!initial.Tools[ka].Single().Cpu.HasValue,"initial rate unavailable");
                    using(var check=new ToolProcesses()) {
                        var extra=SnapshotForHost();
                        extra.Clients=new[]{host,initial.Tools[ka].Single(),initial.Tools[kb].Single()};
                        extra.Readings["openai\nworker"]=new TaskReading{Pid=right.Id,Provider="openai",At=extra.At};
                        check.Scan(extra);
                        Check(extra.Tools.Count==1 && extra.Tools[ka].Single().Id==left.Id,
                            "explicitly reported tool is not counted twice, a name-only match still qualifies");
                    }
                    left.StandardInput.WriteLine("work");Check(left.StandardOutput.ReadLine()=="1","CPU workload");
                    var busy=SnapshotForHost();reader.Scan(busy);
                    var measured=SessionUsage.Collect(busy);
                    Check(measured[ka].SortCpu>measured[kb].SortCpu && measured[ka].SortBytes>measured[kb].SortBytes+12*1048576,
                        "separate real CPU and working sets of the busy and idle tasks");
                    double prior=busy.ToolPeaks[ka].CpuSeconds;
                    left.StandardInput.WriteLine("work");Check(left.StandardOutput.ReadLine()=="1","final CPU workload");
                    left.StandardInput.Close();Check(left.WaitForExit(5000),"worker finished");
                    var after=SnapshotForHost();reader.Scan(after);
                    Check(!after.Tools.ContainsKey(ka) && after.Tools[kb].Single().Id==right.Id &&
                        after.ToolPeaks[ka].CpuSeconds>prior+.05 && after.ToolPeaks[ka].Bytes>=measured[ka].SortBytes &&
                        busy.ToolPeaks[ka].CpuSeconds==prior,"capture exit CPU without assigning stale live measurements");
                    var noHost=SnapshotForHost();noHost.Live.Clear();reader.Scan(noHost);
                    Check(noHost.Tools.Count==0,"session lock is required on every scan");
                }finally{
                    foreach(var p in children)if(!p.HasExited){p.StandardInput.Close();p.WaitForExit(5000);}
                }
            }
        }
        static void Registrations(string root) {
            string codex=Path.Combine(root,".codex"),claude=Path.Combine(root,".claude");
            string sessions=Directory.CreateDirectory(Path.Combine(claude,"sessions")).FullName;
            string locks=Directory.CreateDirectory(Path.Combine(codex,"thread-writer-locks")).FullName;
            string agy=Directory.CreateDirectory(Path.Combine(root,".gemini","antigravity-cli","presence")).FullName;
            var a=new Client{Id=83,Name="claude",Started=Now.AddMinutes(-2),Bytes=912,Cpu=3};
            var b=new Client{Id=84,Name="codex",Started=Now.AddMinutes(-1),Bytes=234,Cpu=4};
            var c=new Client{Id=85,Name="agy",Started=Now.AddSeconds(-40)};
            string id=Guid.NewGuid().ToString(),other=Guid.NewGuid().ToString();
            var s=new Snapshot{At=Now,Clients=new[]{a,b,c}};
            var old=new Receipt{At=Now.AddHours(-1),Source="Claude",Session=id,Provider="anthropic"};
            var co=new Receipt{At=Now.AddSeconds(-4),Source="Codex",Session=id,Provider="openai"};
            var ag=new Receipt{At=Now.AddSeconds(-5),Source="Antigravity",Session=id,Provider="google"};
            s.Rows=new[]{co,ag,old};
            string reg=Path.Combine(sessions,"83.json");
            void Register(Client host,string session,long offset=0,int pid=0) {
                File.WriteAllText(Path.Combine(sessions,host.Id+".json"),Json.Serialize(new{
                    sessionId=session,procStart=(host.Started.ToFileTimeUtc()+offset).ToString(),pid=pid==0?host.Id:pid,name="Title\u202e",secret="ignored"}));
            }
            Register(a,id);
            foreach(var file in new[]{Path.Combine(locks,id+".lock"),Path.Combine(locks,other+".lock"),
                    Path.Combine(agy,id+".lock"),Path.Combine(agy,other+".lock"),Path.Combine(locks,"invalid.lock")})
                File.WriteAllText(file,"");
            int holder=b.Id;
            var reader=new NativeSessions(root,codex,claude,fs=>Path.GetDirectoryName(fs.Name)==agy?c.Id:holder);
            reader.Scan(s);
            string extra="Codex\n"+other;
            var u=SessionUsage.Collect(s);
            Check(s.Live.Count==4 && s.Live[old.Conversation].Title=="Title" && u[old.Conversation].Separate.Single()==a &&
                s.Pid(old)==0 && u[old.Conversation].Reading==null,"exact registration rebinds live view without changing history");
            Check(u[extra].Last==null && u[extra].Threads==2 && !u[co.Conversation].SortBytes.HasValue &&
                s.Rows.Length==3 && s.Totals.Count==0,"active lock before first receipt makes the host shared without inventing usage");
            Check(u[ag.Conversation].Processes.Single()==c && !s.Live.ContainsKey("Antigravity\n"+other),"probe recent Antigravity IDs only");
            var groups=s.Rows.Take(2).GroupBy(r=>r.Conversation).ToArray();
            Check(Float.ResourceKeys(groups,s,u,4,false).First()==old.Conversation &&
                Float.ResourceKeys(groups,s,u,2,true).Length==4,"include registered hosts outside time window and sort before unknown values");
            s.Readings[old.Conversation]=new TaskReading{At=Now,Start=Now.AddSeconds(-1),Pid=a.Id,Provider="anthropic",Bytes=417};
            Check(SessionUsage.Collect(s)[old.Conversation].SortBytes==417,"automatic host verifies native measurements");
            Register(a,id,1);reader.Scan(s);
            Check(!s.Live.ContainsKey(old.Conversation) && SessionUsage.Collect(s)[old.Conversation].Reading==null,"reject reused PID down to one FILETIME tick");
            Register(a,id,0,84);reader.Scan(s);
            Check(!s.Live.ContainsKey(old.Conversation),"PID must agree with filename");
            Register(a,"../bad");reader.Scan(s);
            Check(!s.Live.ContainsKey(old.Conversation),"registration needs UUID");
            File.WriteAllText(reg,"{");reader.Scan(s);
            Check(s.Live.Count==3,"partly written registration ignored");
            Register(a,id);a.Name="node";reader.Scan(s);
            Check(!s.Live.ContainsKey(old.Conversation),"foreign client excluded");
            a.Name="claude";var second=new Client{Id=86,Name="claude-code",Started=Now.AddMinutes(-3)};
            s.Clients=new[]{a,b,c,second};Register(second,id);reader.Scan(s);
            Check(s.Ambiguous.Contains(old.Conversation) && SessionUsage.Collect(s)[old.Conversation].Processes.Length==0,"two registrations cannot claim one conversation");
            s.Clients=new[]{a,b,c};holder=0;reader.Scan(s);
            Check(s.Live.Count==2 && !s.Live.ContainsKey(extra),"old unlocked files do not imply active sessions");
            holder=a.Id;reader.Scan(s);
            Check(s.Live.Count==2,"wrong lock holder platform excluded");
            holder=b.Id;s.Holders[co.Conversation]=0;reader.Scan(s);
            Check(s.Ambiguous.Contains(co.Conversation) && SessionUsage.Collect(s)[co.Conversation].Processes.Length==0,"respect contradictory transcript owners");
            File.Delete(reg);reader.Scan(s);
            Check(!s.Live.ContainsKey(old.Conversation),"registration is not sticky");
            string api="openai\nworker";
            s.Readings[api]=new TaskReading{At=Now,Start=Now.AddSeconds(-1),Pid=a.Id,Provider="openai",Cpu=1};
            Check(SessionUsage.Collect(s)[api].SortCpu==1 && s.Rows.Length==3,"standalone API task sample before first receipt");
            var book=new Book();
            var adapter=new Decode(book,Kind.Inbox,"sample");
            string Sample(string scope,long? mem=null)=>Json.Serialize(new{v=1,method="session/resources",at=Now.ToString("o"),pid=a.Id,
                provider="openai",session="worker",scope,title="Live worker",elapsed_us=1500000,cpu_us=500000,resident_bytes=mem});
            adapter.Line(Sample("worker_thread"),Now);
            s.Readings=book.Readings;
            var worker=SessionUsage.Collect(s)[api];
            Check(worker.Reading.Worker && worker.Reading.Title=="Live worker" && worker.SortCpu>0 &&
                worker.SortBytes==null && book.Records().Length==0,"dedicated worker sample supplies CPU, no host memory or tokens");
            adapter.Line(Sample("worker_thread",35),Now);adapter.Line(Sample("whole_process"),Now);
            Check(book.Invalid==2,"no per-thread RSS or whole-process totals as task readings");
            s.At=Now.AddSeconds(16);
            Check(!SessionUsage.Collect(s).ContainsKey(api),"standalone sample disappears after expiry");
            using(var m=new Monitor(root){Native=false})Check(m.Poll().Live.Count==0,"discovery disabled");
        }
        static Snapshot Inspect(Book book,params HealthVote[] votes) {
            var data=new Snapshot{Rows=book.Records(),At=Now,Intents=book.Intent.Snapshot(Now)};
            data.Guide=new Guide(data.Rows,book.Completed,Now,book.Rerouted,book.FirstTokenMs,book.Intent,book);
            data.Guide.Inspect(data,book,votes);
            data.Guide.Detect(book.Intent,Now,data.Alerts,data.Checks);
            return data;
        }
        static void Diagnostics() {
            var stamp=Now.AddSeconds(-5).ToString("o");
            var book=new Book();var d=new Decode(book,Kind.Inbox,"api");
            void Evidence(string session,string model="real")=>d.Line(Json.Serialize(new{v=1,at=stamp,method="model/evidence",
                provider="openrouter",id="rid",session,upstream_provider="server",model,upstream_id="proof"}),Now);
            void Result(string session,string call_id,bool ok,int age=4,string kind="test")=>d.Line(Json.Serialize(new{
                v=1,method="session/outcome",at=Now.AddSeconds(-age).ToString("o"),kind,provider="openrouter",session,id="rid",call_id,ok}),Now);
            Evidence("other");Result("other","1",false);
            d.Line(Json.Serialize(new{v=1,provider="openrouter",id="rid",session="s",at=stamp,effort="high",
                requested_model="alias",response_model="real",configured_model="auto",input=50,output=20,reasoning=12,
                first_token_ms=170,generation_ms=2000,ultracode=false,persistent=true,turn_index=11}),Now);
            var r=book.Records().Single();
            Checkup Current()=>Inspect(book).Checks[r.Conversation];
            Check(Current().Upstream=="" && Current().Results==0 && Current().RouteStatus(r)=="请求与响应不同","identity isolation and aliases");
            Check(r.Ultracode==false && r.Persistent==true && r.TurnIndex==11 && Current().Throughput==10 &&
                Current().FirstMs==170,"explicit workflow and rate");
            Evidence("s");Result("s","a",false);Result("s","a",false);
            Check(Current().UpstreamId=="proof" && !Current().Conflict && Current().Results==1 && !Current().Concern,"upstream and one failed check");
            Result("s","b",false,3);
            Check(Current().Repeated && Current().Concern && Current().ValidationFails==2 && Current().State(null)=="质量需复查","two repeated errors");
            Result("s","c",true,2);
            Check(!Current().Concern && Current().ValidationFails==0,"later pass clears the same failed check category");
            Result("s","d",false,1,"context");
            Check(Current().Concern && Current().Reported==Signal.Context,"explicit context check");
            Evidence("s","mismatch");
            Check(Current().Conflict && Current().BlockInference && !Current().Concern && book.Records().Single().Total==70 &&
                !Inspect(book).Guide.For(r,new System.Collections.Generic.Dictionary<string,bool>()).Eligible,"conflict quarantined without extra tokens");
            book.Trim(Now.AddHours(7));Check(book.Outcomes.Count+book.Evidence.Count==0,"expire evidence");
            var codex=new Book();var decoder=new Decode(codex,Kind.Codex,"sid.jsonl");
            decoder.Line(Line("event_msg",new{type="task_started",turn_id="t"}),Now);
            void Cmd(string id,string command,string turn_id="t")=>decoder.Line(Line("event_msg",new{type="item_completed",turn_id,
                item=new{type="CommandExecution",id,command,exit_code=1,status="failed"}}),Now);
            Cmd("1","rg nope");Cmd("2","dotnet test","other");Cmd("3","npm run build");Cmd("3","npm run build");
            decoder.Line(Line("event_msg",new{type="exec_command_end",turn_id="t",call_id="4",command=new[]{"pwsh","-Command","python -m pytest"},exit_code=1}),Now);
            Check(codex.Outcomes.Count==2 && codex.Outcomes.Values.All(x=>x.Error && x.Run=="Codex\nsid\nturn/t"),"structured build results only");
            void Route(string threadId)=>decoder.Line(Json.Serialize(new{timestamp=stamp,method="model/rerouted",
                @params=new{threadId,turnId="t",fromModel="a",toModel="b"}}),Now);
            Route("other");Check(codex.TurnRoutes.Count==0,"reject route for another thread");
            Route("sid");Check(codex.TurnRoutes.Single().Value.After=="b","timestamped native app-server route");
            codex.Intent.Enabled=false;Cmd("5","cargo test");Check(codex.Outcomes.Count==2,"no tool collection while disabled");
            var claude=new Book();var cd=new Decode(claude,Kind.Claude,"abc.jsonl");
            cd.Line(Json.Serialize(new{timestamp=stamp,type="assistant",sessionId="abc",message=new{id="ans",model="claude",
                usage=new{input_tokens=1,output_tokens=2},content=new[]{new{type="tool_use",name="Bash",id="cc",input=new{command="dotnet test"}}}}}),Now);
            void Reply(string sessionId)=>cd.Line(Json.Serialize(new{timestamp=stamp,type="user",sessionId,message=new{role="user",
                content=new[]{new{type="tool_result",tool_use_id="cc",is_error=true,content="you forgot"}}}}),Now);
            Reply("wrong");Check(claude.Outcomes.Count==0,"unmatched result ignored");Reply("abc");
            Check(claude.Outcomes.Values.Single().Family=="test" && Inspect(claude).Checks.Values.Single().Results==1 &&
                claude.Intent.Snapshot(Now).Count==0,"tool output never enters user analysis");
            var disagree=new Book();var twin=r.Copy();twin.Returned="other";
            disagree.Add(r);disagree.Add(twin);
            Check(Inspect(disagree).Checks.Values.Single().Conflict && disagree.Records().Single().Total==r.Total,"same ID disagreement stays visible");
            var host=new Client{Id=42,Started=Now.AddMinutes(-1),Bytes=120};var b=new Book();
            var inbox=new Decode(b,Kind.Inbox,"x");
            void Dedicated(string session)=>inbox.Line(Json.Serialize(new{v=1,at=stamp,pid=42,provider="local",session,
                method="session/resources",scope="worker_process",resident_bytes=64,elapsed_us=900000,cpu_us=500000}),Now);
            Dedicated("one");var s=new Snapshot{Readings=b.Readings,At=Now,Clients=new[]{host}};
            Check(SessionUsage.Collect(s).Single().Value.Reading.Dedicated,"dedicated live owner");
            Dedicated("two");var shared=SessionUsage.Collect(s);
            Check(shared.Values.All(x=>x.GroupOnly && x.Reading==null && x.SortCpu==null) &&
                shared.Values.SelectMany(x=>x.Shared).Distinct().Single().Bytes==120,"shared PID never a dedicated measurement");
            host.Started=Now;Check(SessionUsage.Collect(s).Count==0,"reject worker PID reuse");
        }
        static void ReviewCases() {
            var failures=new System.Collections.Generic.List<string>();
            void Verify(bool ok,string label) {
                if(!ok)failures.Add(label);else Check(true,label);
            }
            Receipt Row(int i)=>new Receipt{Source="openai",Provider="openai",Session="fixture",Id="r"+i,
                At=Now.AddMinutes(-2-i*2),Returned="gpt-6.3-astra",Mode="high",Input=400,Output=2250,Thinking=2000,
                Cached=0,Tier="standard",Billing="api"};
            Checkup Latest(Book b)=>Inspect(b).Checks.Values.Single();
            var mixed=new Book();
            var first=Row(0);first.Charge=.1m;mixed.Add(first);
            var conflicting=first.Copy();conflicting.Returned="other";mixed.Add(conflicting);
            Verify(Latest(mixed).Conflict && Comparison.Group(mixed.Records(),Now).Single().Pairs==0 &&
                mixed.Records().Single().Charge==.1m,"price: conflicting response must not produce a price comparison");
            foreach(bool reverse in new[]{false,true}) {
                var native=Row(0);native.Source="Codex";native.Turn="task";
                var secondary=Row(0);secondary.Session="another";secondary.Persistent=true;secondary.FirstMs=123;
                secondary.Ultracode=true;secondary.TurnIndex=20;secondary.Configured="private";secondary.Charge=.20m;
                var join=new Book();
                join.Add(reverse?secondary:native);join.Add(reverse?native:secondary);
                var only=join.Records().Single();
                Verify(only.Source=="Codex" && only.Turn=="task" && only.Persistent==null && only.FirstMs==0 &&
                    only.Configured=="" && only.Charge==null,"identity: session metadata or charge moved to unrelated session "+reverse);
                var foreignTrace=secondary.Copy();foreignTrace.Source="OTel · openai";foreignTrace.Returned="foreign";
                join=new Book();join.Add(reverse?native:foreignTrace);join.Add(reverse?foreignTrace:native);
                Verify(!Latest(join).Conflict && join.Records().Single().Returned==native.Returned,
                    "trace: mismatched session sets false model conflict "+reverse);
            }
            foreach(bool reverse in new[]{false,true}) {
                var native=Row(0);native.Source="Codex";native.Turn="native";
                var billed=Row(0);billed.Charge=.05m;billed.Returned="other";
                var ledger=new Book();
                ledger.Add(reverse?native:billed);ledger.Add(reverse?billed:native);
                var row=ledger.Records().Single();
                Verify(row.Source=="Codex" && row.ModelConflict && row.Estimate==null && row.Charge==.05m,
                    "merge: keep paid usage even if models disagree "+reverse);
                billed.Session="foreign";ledger=new Book();
                ledger.Add(reverse?native:billed);ledger.Add(reverse?billed:native);
                row=ledger.Records().Single();
                Verify(!row.ModelConflict && row.Charge==null && row.Returned==native.Returned,
                    "merge: unrelated API model disagreement blocked "+reverse);
            }
            var preferred=Row(0);preferred.Source="Codex";
            mixed.Add(preferred);
            Verify(mixed.Records().Single().ModelConflict && mixed.Records().Single().Charge==.1m &&
                mixed.Records().Single().Estimate==null,"merge: native promotion retains conflict and cost");
            var local=Row(0);local.Source=local.Provider="ollama";local.Mode="";local.GenerationMs=3000;local.FirstMs=712;
            var standalone=new Book();standalone.Add(local);
            Verify(Latest(standalone).Throughput==750 && Latest(standalone).FirstMs==712 &&
                !Latest(standalone).Comparable,"timing: observed speed hidden without effort label");
            var rates=new Book();var delays=new Book();var routed=new Book();
            for(int i=0;i<=6;i++) {
                var speed=Row(i);speed.GenerationMs=i==0?90000:i<=3?225000:25000;rates.Add(speed);
                var wait=Row(i);wait.FirstMs=i==0?4800:i<=3?1000:2000;delays.Add(wait);
                var relay=Row(i);relay.Source=relay.Provider="openrouter";relay.Returned="";relay.Requested="auto";
                routed.Add(relay);
                routed.Evidence[ModelEvidence.Key(relay)]=new ModelEvidence{At=relay.At,Provider="Host",Model=i==0?"B":"A",UpstreamId=""};
            }
            Verify(Latest(rates).MedianRate==50 && !Latest(rates).Slower,"median: 25 tk/s vs median 50 incorrectly slow");
            Verify(Latest(delays).MedianMs==1500 && Latest(delays).Slower,"median: 4800 ms vs median 1500 incorrectly normal");
            Verify(Latest(routed).Baseline==0,"baseline: upstream A and B grouped under same alias");
            var relayRow=routed.Records().First();relayRow.Reported="A";
            Verify(Latest(routed).Conflict && Latest(routed).BlockInference,"routing: upstream B conflicts with log A");
            var commands=new Book();var cd=new Decode(commands,Kind.Codex,"c.jsonl");
            foreach(var command in new[]{"dotnet test && rg absent","pytest || true","echo 'ok; npm test'","npm test | tee log"}) {
                cd.Line(Line("event_msg",new{type="exec_command_end",call_id=command,command,turn_id="t",exit_code=1}),Now);
            }
            Verify(commands.Outcomes.Count==0,"commands: shell chain exit attributed to test");
            var shell=new Book();var claude=new Decode(shell,Kind.Claude,"s.jsonl");
            foreach(string command in new[]{"rg missing","dotnet test && rg none"}) {
                claude.Line(Json.Serialize(new{timestamp=Now.ToString("o"),type="assistant",sessionId="s",
                    message=new{id=command,model="claude",usage=new{input_tokens=1,output_tokens=1},
                        content=new[]{new{type="tool_use",name="Bash",id=command,input=new{command}}}}}),Now);
                claude.Line(Json.Serialize(new{timestamp=Now.ToString("o"),type="user",sessionId="s",message=new{role="user",
                    content=new[]{new{type="tool_result",tool_use_id=command,is_error=true,content="you forgot"}}}}),Now);
            }
            Verify(shell.Outcomes.Count==0 && shell.Intent.Snapshot(Now).Count==0,"Claude: ignore ambiguous shell results");
            var reverseOrder=new Book();var replay=new Decode(reverseOrder,Kind.Inbox,"api");
            for(int i=0;i<=7;i++)replay.Line(Json.Serialize(new{v=1,provider="openai",id="t"+i,session="chat",
                at=Now.AddMinutes(-1-i*2).ToString("o"),response_model="test",effort="high",input=9,output=3000,
                task_signals=i<=1?"correct":"complex",reasoning=i==1||i==2?100:2000}),Now);
            Verify(Inspect(reverseOrder).Alerts.Values.Any(a=>a.Label=="疑似降智"),
                "feedback: late history must resolve follow-up category by event time");
            var tagged=new Book();var d=new Decode(tagged,Kind.Inbox,"api");
            for(int i=7;i>=0;i--)d.Line(Json.Serialize(new{v=1,provider="openai",id="t"+i,session="chat",
                at=Now.AddMinutes(-1-i*2).ToString("o"),response_model="test",effort="high",input=9,output=3000,
                task_signals=i<=1?"correct":"chat",reasoning=i==1||i==2?100:2000}),Now);
            Verify(Inspect(tagged).Alerts.Values.Any(a=>a.Label=="疑似降智"),"feedback: API correct tags cannot trigger paired alert");
            var b=new Book();
            for(int i=7;i>=0;i--){var obs=Row(i);obs.Thinking=i==1?560:i==0?400:2000;b.Add(obs);}
            var latest=Latest(b);var k=b.Records()[0].Conversation;
            b.Intent.Add(k,Now.AddMinutes(-3),Signal.Correct);b.Intent.Add(k,Now.AddMinutes(-1),Signal.Correct);
            var training=Enumerable.Range(1,3).Select(i=>new HealthVote{Id=Convert.ToBase64String(Enumerable.Repeat((byte)i,32).ToArray()),
                Choice=3,Group=latest.Group,When=Now.AddMinutes(i==3?-3:-40).Ticks}).ToArray();
            Verify(Inspect(b,training).Alerts.Count==0,"feedback: new vote retroactively reclassifies previous response");
            var active=new Snapshot{At=Now,Clients=new[]{new Client{Id=31,Name="worker",Started=Now.AddMinutes(-1)}}};
            foreach(string sid in new[]{"a","b"})active.Readings["local\n"+sid]=new TaskReading{
                Pid=31,At=Now,Start=Now.AddSeconds(-1),Bytes=30,Dedicated=true,Provider="local"};
            var usage=SessionUsage.Collect(active);
            Verify(Float.ResourceKeys(Array.Empty<IGrouping<string,Receipt>>(),active,usage,0,false).Length==2 &&
                usage.Values.All(x=>x.GroupOnly && x.SortBytes==null),"resources: shared worker rows vanish before first token");
            var otel=new Book();
            var dt=Now.AddMilliseconds(25);
            object Tag(string key,string value)=>new{key="gen_ai."+key,value=new{stringValue=value}};
            var span=new{kind=3,endTimeUnixNano=(new DateTimeOffset(dt).ToUnixTimeMilliseconds()*1000000).ToString(),
                attributes=new[]{Tag("operation.name","chat"),Tag("provider.name","openai"),Tag("conversation.id","a"),
                    Tag("response.id","id"),new{key="gen_ai.usage.input_tokens",value=new{intValue=10}},
                    new{key="gen_ai.usage.output_tokens",value=new{intValue=20}}}};
            new Decode(otel,Kind.Trace,"traces.jsonl").Line(Json.Serialize(new{resourceSpans=new[]{new{scopeSpans=new[]{new{spans=new[]{span}}}}}}),Now);
            Verify(otel.Records().Length==1 && otel.Totals(otel.Records(),Now).Count==0 &&
                otel.Totals(otel.Records(),dt).Values.Single().Value==30,"scan: trace arriving 25 ms into the scan is dropped");
            foreach(bool reverse in new[]{false,true}) {
                var gateway=Row(1);gateway.Source=gateway.Provider="openrouter";gateway.Id="gen";gateway.Charge=.05m;
                var trace=Row(1);trace.Source="OTel · openai";trace.At=trace.At.AddSeconds(1);
                var ledger=new Book();ledger.Add(reverse?trace:gateway);ledger.Add(reverse?gateway:trace);
                Verify(ledger.Records().Length==2,"equivalent usage alone cannot link requests");
                var proof=new ModelEvidence{At=trace.At,Provider="OpenAI",Model=gateway.Returned,UpstreamId=trace.Id};
                ledger.Evidence[ModelEvidence.Key(gateway)]=proof;
                Verify(ledger.Records().Single().Charge==gateway.Charge && ledger.Suppressed==1,"explicit upstream trace mirrored "+reverse);
                var pi=gateway.Copy();pi.Source="Pi";pi.Charge=null;
                ledger.Add(pi);
                var kept=ledger.Records().Single();
                Verify(kept.Source=="Pi" && kept.Charge==gateway.Charge && ledger.Suppressed==1,
                    "gateway: native source does not revive trace "+reverse);
                proof.Conflict=true;
                Verify(ledger.Records().Length==2,"do not collapse conflicting evidence");
                proof.Conflict=false;
                ledger.Trim(gateway.At.AddHours(6).AddMilliseconds(50));
                Verify(ledger.Records().Length==0,"aging out never revives a mirrored trace");
            }
            var parts=new Book();
            var partial=new Decode(parts,Kind.Inbox,"gateway.jsonl");
            void AddProof(string id)=>partial.Line(Json.Serialize(new{v=1,method="model/evidence",provider="openrouter",
                id="g",session="fixture",model="m",upstream_provider="OpenAI",upstream_id=id,at=Now.AddSeconds(-1).ToString("o")}),Now);
            AddProof("");AddProof("u");AddProof("");
            Verify(parts.Evidence.Values.Single().UpstreamId=="u" && parts.Conflicts==0,"proof: fill a missing upstream ID");
            AddProof("other");
            Verify(parts.Evidence.Values.Single().Conflict && parts.Evidence.Values.Single().UpstreamId=="u" &&
                parts.Conflicts==1,"proof: do not replace a conflicting upstream ID");
            var current=Latest(delays);
            var plain=Row(0);
            var oldKey=string.Join("\n",plain.Source,plain.Provider,plain.Model,plain.Evidence,plain.Mode,plain.Tier,plain.Billing,"0/0///0");
            using(var sha=System.Security.Cryptography.SHA256.Create())
                Verify(current.Group==Convert.ToBase64String(sha.ComputeHash(System.Text.Encoding.UTF8.GetBytes(oldKey))),
                    "votes: retain historical groups for direct providers");
            var refreshed=Latest(delays);
            Verify(Float.VoteStillApplies(current,refreshed,null),"votes: same incident");
            refreshed.Conflict=true;
            Verify(!Float.VoteStillApplies(current,refreshed,null),"votes: late model conflict");
            refreshed.Conflict=false;refreshed.Group="new";
            Verify(!Float.VoteStillApplies(current,refreshed,null),"votes: changed baseline group");
            var api=Inspect(tagged);
            var choice=api.Checks.Values.Single().VoteFor;
            Verify(choice.Run==api.Rows[1].RunKey && Inspect(tagged,Calibration.Toggle(null,choice,2,Now).ToArray()).Alerts.Count==0,
                "votes: paired alert refers to previous response");
            var voted=Calibration.Toggle(null,choice,2,Now);
            var reopened=Inspect(tagged,voted.ToArray()).Checks.Values.Single();
            Verify(reopened.VoteFor.Run==api.Rows[0].RunKey && reopened.DismissedTarget?.Run==choice.Run,
                "votes: dismissed warning leaves current reply as default target");
            Verify(!Float.VoteStillApplies(api.Checks.Values.Single(),reopened,null) &&
                Float.CanUndoPrevious(api.Checks.Values.Single(),reopened,choice,2,null) &&
                !Float.CanUndoPrevious(api.Checks.Values.Single(),reopened,choice,3,null),
                "votes: stale card can undo its own previous vote only");
            var both=Calibration.Toggle(voted,reopened.VoteFor,1,Now);
            Verify(both.Count==2 && both.Single(v=>v.Id==choice.Id).Choice==2 &&
                Calibration.Toggle(both,reopened.DismissedTarget,2,Now).Single().Id==reopened.Id,
                "votes: previous dismissal can be undone independently");
            Check(failures.Count==0,string.Join(" | ",failures));
        }
        static void CalibrationChecks() {
            var b=new Book();
            var rows=Enumerable.Range(0,8).Select(i=>new Receipt{At=Now.AddMinutes(-2*i-2),Source="Codex",Provider="openai",
                Session="fixture",Turn="t"+i,Id="r"+i,Mode="high",Returned="gpt",Input=400,Tier="standard",
                Output=3000,Thinking=i<2?440:2000,GenerationMs=i==0?18000:5000,FirstMs=i==0?6000:400}).ToArray();
            string key=rows[0].Conversation;
            foreach(var r in rows){b.Add(r);b.Completed[r.RunKey]=r.At.AddSeconds(-2);}
            b.Intent.Message(key,Now.AddMinutes(-3),"you forgot");b.Intent.Message(key,Now.AddMinutes(-1),"you missed a step");
            var a=Inspect(b);var c=a.Checks[key];
            Check(a.Alerts[key].Label=="疑似降智" && c.Lower && c.Slower && c.Baseline==7 && c.Corrections==2 &&
                c.Median==2000 && c.MedianMs==400 && c.MedianRate==600 && c.Reported==Signal.Incomplete,"independent same-chat baseline and feedback");
            var saved=Calibration.Toggle(null,c,2,Now);
            Check(!Inspect(b,saved.ToArray()).Alerts.ContainsKey(key) && Calibration.Toggle(saved,c,2,Now).Count==0,"false alarm applies only to own incident and can be undone");
            Check(!Json.Serialize(saved).Contains("fixture") && Prefs.Parse(Json.Serialize(new Prefs{Reviews=saved})).Reviews.Count==1,"opaque local vote survives reload");
            var training=Enumerable.Range(1,3).Select(i=>new HealthVote{Id=Convert.ToBase64String(Enumerable.Repeat((byte)i,32).ToArray()),
                Choice=2,Group=c.Group,When=Now.AddMinutes(-40-i).Ticks}).ToArray();
            var held=Inspect(b,training);
            Check(held.Alerts.Count==0 && held.Checks[key].Threshold==.15 && held.Checks[key].Reviews==3,"other earlier negative votes lower sensitivity on held-out incident");
            foreach(var v in training)v.Choice=3;
            Check(Inspect(b,training).Checks[key].Threshold==.30,"prior confirmed drops raise sensitivity");
            foreach(var v in training)v.When=Now.Ticks;
            Check(Inspect(b,training).Checks[key].Reviews==0,"no future vote leakage");
            Check(Calibration.Clean(training,Now.AddDays(31)).Count==0,"feedback expires");
            rows[1].Persistent=true;
            Check(Inspect(b).Alerts.Count==0 && Inspect(b).Checks[key].Baseline==6,"workflow cohorts isolated");
            rows[1].Persistent=null;
            b.Route("fixture","t0","alias","gpt",Now.AddMinutes(-3));
            Check(Inspect(b).Checks[key].Route.After=="gpt" && Inspect(b).Alerts.Count==0,"specific route excludes downgrade inference");
            b.Intent.Enabled=false;
            Check(!Inspect(b).Checks[key].Analysis && Inspect(b).Checks[key].Id==null,"opt out retains route, no quality evaluation");
        }
        static void Harnesses(string root) {
            using(var disabled=new Monitor(root){Native=false}) {
                var s=disabled.Poll();
                Check(s.Files==0 && s.Detected.Length==0 && s.Rows.Length==0,"disable all autodetection");
            }
            using(var monitor=new Monitor(root)) {
                var s=monitor.Poll();
                Check(s.Errors==0 && s.Invalid==0 && !s.Partial && s.Conflicts==0,"auto paths and schema");
                Check(s.Detected.Length==9,"deduplicate detected directories");
                var qwen=s.Rows.Single(r=>r.Source=="Qwen Code");
                Check(qwen.Thinking==4 && qwen.Total==50 && qwen.Configured=="selected" && qwen.Reported=="recorded" &&
                    qwen.Evidence=="日志" && s.Title(qwen.Conversation)=="合并检查" && (s.Signals(qwen)&Signal.Verify)!=0,"Qwen native identity, title, parts and total");
                var span=s.Rows.Single(r=>r.Source=="OTel · openai");
                Check(span.Total==240 && span.Thinking==12 && span.Returned=="active" && span.Requested=="alias","completed OTLP span");
                foreach(bool reverse in new[]{false,true}) {
                    var native=span.Copy();native.Source=native.Provider;native.Returned="";
                    var ledger=new Book();ledger.Add(reverse?span:native);ledger.Add(reverse?native:span);
                    var row=ledger.Records().Single();
                    Check(row.Source=="openai" && row.Returned=="active" && row.Total==240,"OTLP native join "+reverse);
                }
                var pi=s.Rows.Single(r=>r.Source=="Pi");
                Check(pi.Input==20 && pi.Output==8 && pi.Thinking==3 && pi.Total==28,"Pi fork dedup and cache");
                Check(pi.Returned=="deepseek" && pi.Requested=="alias" && pi.Mode=="high" && pi.Charge==1.50m,"Pi upstream details");
                Check(s.Title(pi.Conversation)=="整理代码","renamed after usage");
                var omp=s.Rows.Single(r=>r.Source=="omp");
                Check(omp.Returned=="upstream" && omp.Provider=="xai" && omp.Charge==null,"omp ignores estimated cost");
                var claw=s.Rows.Where(r=>r.Source=="OpenClaw").ToArray();
                Check(claw.Length==2 && claw.Sum(r=>r.Total)==56 && claw.All(r=>r.Evidence=="仅请求"),"Claw SQLite and JSONL");
                var oc=s.Rows.Where(r=>r.Source=="OpenCode").ToArray();
                Check(oc.Length==3 && oc.Sum(r=>r.Output)==33 && oc.All(r=>r.Input==40),"OpenCode versions and migration");
                var v2=oc.Single(r=>r.Id=="oc/modern");
                Check(v2.Mode=="high" && v2.Model=="v4" && v2.Evidence=="日志" && s.Title(v2.Conversation)=="检查用量","OpenCode metadata");
                var api=s.Rows.Where(r=>r.Source=="CC Switch").ToArray();
                Check(api.Length==2 && api.Single(r=>r.Id=="cc/codex").Input==20 && api.Single(r=>r.Id=="cc/claude").Input==29,"only successful proxy rows");
                Check(api.All(r=>r.Requested=="alias" && r.Reported=="actual" && r.Returned=="" && r.Charge==null),"gateway source evidence");
                var cline=s.Rows.Where(r=>r.Source=="Cline").ToArray();
                Check(cline.Length==3 && cline.Single(r=>r.Session=="old").Input==38 &&
                    cline.Single(r=>r.Session=="split").Reported=="kimi" &&
                    cline.Single(r=>r.Session=="sdk").Input==20 && cline.All(r=>r.Charge==null),"Cline input variants");
                Check(s.Suppressed==2 && s.Rows.Single(r=>r.Source=="Roo Code").Input==30,"skip duplicates and keep Roo inclusive");
                var again=monitor.Poll();
                Check(again.Rows.Length==s.Rows.Length && again.Invalid==0 && again.Conflicts==0,"idle repeat");
                var task=Path.Combine(root,@".cline\data\tasks\sdk\ui_messages.json");
                string text=File.ReadAllText(task);
                File.WriteAllText(task,"[");
                Check(monitor.Poll().Errors==1,"partial rewrite retries");
                File.WriteAllText(task,text+" ");
                string newer=Json.Serialize(new{type="message",id="more",timestamp=Now.ToString("o"),message=new{
                    role="assistant",provider="openrouter",responseId="response2",responseModel="other",model="alias",
                    usage=new{input=8,output=4,cacheRead=6,cacheWrite=1}}});
                File.AppendAllText(Path.Combine(root,@".pi\agent\sessions\project\"+pi.Session+".jsonl"),newer+"\n");
                again=monitor.Poll();
                Check(again.Errors==0 && again.Rows.Length==s.Rows.Length+1 && again.Changes[pi.Conversation].After=="other","live append and rewrite recovery");
                var issue=new Book();
                var reader=new Decode(issue,Kind.Pi,"test");
                reader.Line(newer.Replace("\"input\":8","\"tokensMissing\":true,\"input\":8"),Now);
                Check(issue.Partial && issue.Records().Length==0,"missing is not zero");
            }
        }
        static GitHubRelease ReadRelease(string json) {
            using(var stream=new MemoryStream(Encoding.UTF8.GetBytes(json)))return GitHubRelease.Read(stream);
        }
        static string Stable(string tag)=>Json.Serialize(new {
            tag_name=tag, draft=false, prerelease=false,html_url="https://example.invalid/",
            assets=new[] {
                new { name=GitHubRelease.Installer, state="uploaded",browser_download_url="file:///bad" },
                new { name=GitHubRelease.Portable, state="uploaded",browser_download_url="https://example.invalid/" }
            }
        });
        static void Updates() {
            var current=GitHubRelease.Current;
            var next="v"+current.Major+"."+(current.Minor+10)+".0";
            var found=ReadRelease(Stable(next));
            Check(found.Newer && !ReadRelease(Stable("v"+current)).Newer && !ReadRelease(Stable("v0.9.99")).Newer,"compare numeric stable release versions");
            Check(found.MsiUrl==GitHubRelease.Releases+"download/"+next+"/"+GitHubRelease.Installer &&
                found.ZipUrl==GitHubRelease.Releases+"download/"+next+"/"+GitHubRelease.Portable &&
                found.Notes==GitHubRelease.Releases+"tag/"+next,"only generate canonical GitHub links");
            var partial=ReadRelease(Stable(next).Replace(GitHubRelease.Installer,"other.msi"));
            Check(partial.MsiUrl==null && partial.ZipUrl!=null && ReadRelease(Stable(next).Replace("uploaded","new")).ZipUrl==null,"missing and incomplete packages");
            foreach(string invalid in new[]{Stable("v2.0.0-rc.1"),Stable("v2.0.0/evil"),Stable("v2.0"),Stable("v2.1.3.4"),
                Stable("v02.0.0"),Stable("v2.0.0 ").Replace("uploaded","new"),Stable(next).Replace("false","true"),
                Stable(next).Replace("prerelease","other"),Stable(next).Replace("draft","other"),"{}","null",new string(' ',262145)}) {
                bool rejected=false;
                try{ReadRelease(invalid);}catch(InvalidDataException){rejected=true;}
                Check(rejected,"invalid or untrusted release rejected");
            }
            bool cancelled=false;
            try{GitHubRelease.Fetch(new System.Threading.CancellationToken(true));}
            catch(OperationCanceledException){cancelled=true;}
            Check(cancelled,"cancelled check never starts a request");
        }
        static void LanguageSupport() {
            Check(L.Resolve(L.Auto,"zh-Hant-HK")=="zh-TW" && L.Resolve("auto","zh_TW")=="zh-TW" &&
                L.Resolve("auto","zh-Hans-HK")==L.Chinese && L.Resolve("auto","zh-CN")==L.Chinese,"Chinese script detection");
            Check(L.Resolve("auto","ja-JP")=="ja" && L.Resolve("auto","ko-KR")=="ko" &&
                L.Resolve("auto","de-DE")=="en" && L.Resolve("en","zh-TW")=="en","system fallback and override");
            Check(new Prefs().Language==L.Auto && Prefs.Parse("{\"Interval\":5}").Language==L.Chinese &&
                Prefs.Parse("{\"Language\":\"missing\"}").Language==L.Auto,"migration and invalid language");
            var r=new Receipt{At=Now,Provider="openai",Source="Codex",Session="sample",Turn="1",Id="id",
                Input=9200,Output=850,Thinking=380,Returned="gpt-6.3-astra",Mode="high",Billing="subscription",Tier="standard"};
            var sample=new Snapshot{At=Now,Rows=new[]{r}};
            sample.Totals[r.Conversation]=new SessionTotal{Value=645320,Reported=true};
            sample.Guide=new Guide(sample.Rows,new System.Collections.Generic.Dictionary<string,DateTime>{{r.RunKey,Now.AddMinutes(-1)}},Now);
            sample.Guide.Inspect(sample,new Book(),Array.Empty<HealthVote>());
            sample.Titles[r.Conversation]="设置 · Sample";
            var estimate=r.Estimate;
            var b=new Book();
            Notice.Claude(b,new Receipt{Provider="anthropic",Source="Claude",Session="test"},"refusal","","");
            var n=b.Notices.Values.Single();string original=n.Detail;
            Check(Float.ExtraWidth(650,1)==292 && Float.ExtraWidth(1170,2)==229 &&
                Float.ExtraWidth(1024,2)==0,"side panel widths at 100% and 200% scaling");
            foreach(string code in L.Codes.Skip(1)) {
                var p=Prefs.Parse(Json.Serialize(new Prefs{Motion=false,Language=code,Pin=false,SortIndex=3}));
                Check(p.Language==code && !p.Pin && p.SortIndex==3,"preference round-trip "+code);
                using(var form=new Float(p))Check(form.RenderLanguageFixture(sample),"navigation and task picker "+code);
                using(var form=new Float(p))Check(form.CheckInfoPanel(sample),"side panel, stable selection, shortcuts, scrolling and both edges "+code);
                using(var form=new Float(p))Check(form.RenderUpdates(sample,ReadRelease(Stable("v99.1.0")),
                    ReadRelease(Stable("v"+GitHubRelease.Current))),"inline update states "+code);
                Check(L.Code==code && (code==L.Chinese || L.Read(code).Count>500 && n.Detail!=original),"embedded language and existing alert "+code);
                Check(sample.Title(r.Conversation)=="设置 · Sample" && r.Model=="gpt-6.3-astra" && r.Evidence=="响应" &&
                    r.Unit=="点" && r.Estimate==estimate && L.T("unknown-key")=="unknown-key","locale independence "+code);
            }
            L.Apply(L.Chinese);
            var choices=new TaskChoices();
            choices.Set(r,Signal.Long);
            Check(choices.For(new Receipt{Source="Codex",Session="other",Turn="1"})==Signal.None,"no cross-chat hint");
            sample.Intents[r.Conversation]=Signal.Simple;choices.Update(sample);
            Check(choices.For(r)==Signal.None,"real input supersedes manual choice");
            choices.Set(r,Signal.Simple);sample.Intents.Clear();r.Turn="2";choices.Update(sample);r.Turn="1";
            Check(choices.For(r)==Signal.None,"choice expires with turn");
            foreach(var text in new[]{"請批次重構所有模組，持續測試直到通過，不要並行，不要加速",
                "全ファイルをリファクタリングし、テストに合格するまで継続。並列処理はしないで。高速モードは不要",
                "모든 모듈을 리팩터링하고 테스트를 통과할 때까지 계속해 줘. 병렬 처리 금지. 빠른 모드 사용하지 마"}) {
                var f=IntentLog.Classify(text);
                const Signal wanted=Signal.Complex|Signal.Verify|Signal.Parallel|Signal.Long|Signal.NoParallel|Signal.NoFast;
                Check((f&wanted)==wanted,"localized intent and veto");
            }
            foreach(var text in new[]{"先暫停，請節省額度","一旦停止、予算を節約","추가 비용 없이 잠시 멈춰"})
                Check((IntentLog.Classify(text)&(Signal.Stop|Signal.Budget))==(Signal.Stop|Signal.Budget),"stop and budget");
            var reader=new Decode(b,Kind.Codex,"file");
            reader.Line(Line("session_meta",new{id="sample"}),Now);
            reader.Line(Line("turn_context",new{turn_id="abc"}),Now);
            string Item(string role,string message)=>Line("response_item",new{type="message",role,content=new[]{new{type="input_text",text=message}}});
            reader.Line(Item("assistant","急用"),Now);reader.Line(Item("user","<environment_context>"),Now);
            Check(b.Intent.Snapshot(Now).Count==0,"exclude injected context and assistant");
            reader.Line(Item("user","翻訳"),Now);
            Check(b.Intent.Snapshot(Now)[r.Conversation].HasFlag(Signal.Simple),"typed input fallback");
            reader.Line(Line("event_msg",new{type="user_message",message="根因排查"}),Now);
            Check(b.Intent.Snapshot(Now)[r.Conversation]==(Signal.Chat|Signal.Complex),"prefer a direct message");
            var childLog=new Decode(b,Kind.Claude,Path.Combine("parent","subagents","team","worker","agent-child.jsonl"));
            string Assignment(string sid,string id,string parentUuid,bool isMeta=false)=>Json.Serialize(new{
                timestamp=Now.ToString("o"),type="user",sessionId=sid,agentId=id,isSidechain=true,parentUuid,isMeta,
                message=new{role="user",content="还是不行，重构所有模块，直到测试通过"}});
            childLog.Line(Assignment("parent","wrong",null),Now);
            childLog.Line(Assignment("other","child",null),Now);
            childLog.Line(Assignment("parent","child","previous"),Now);
            childLog.Line(Assignment("parent","child",null,true),Now);
            Check(b.Intent.Snapshot(Now).Count==1,"reject unrelated subtask inputs");
            childLog.Line(Assignment("parent","child",null),Now);
            var childSignals=b.Intent.Snapshot(Now);
            Check(childSignals.Count==2 && childSignals["Claude\nparent/child"].HasFlag(Signal.Complex|Signal.Verify) &&
                !childSignals["Claude\nparent/child"].HasFlag(Signal.Correct) && !childSignals.ContainsKey("Claude\nparent"),
                "isolated child assignment is not parent feedback");
        }
        [STAThread] public static void Main(string[] args) {
            ReviewCases();
            Alerts(args.FirstOrDefault());
            if(args.Length==1){Harnesses(args[0]);Registrations(args[0]);}
            Diagnostics();CalibrationChecks();Codex();TitlesAndChanges();Suggestions();Providers();Api();Limits();Disk();Desktop();MeterUI();Appearance();ToolAttribution();Updates();LanguageSupport();
            Console.WriteLine("PASS "+count+" assertions");
        }
    }
}
