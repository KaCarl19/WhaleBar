using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace WhaleBar {
    // A receipt is one completed inference. Cached/read and reasoning are subsets.
    sealed class Receipt {
        public DateTime At;
        public string Title="", Turn="", FallbackFor="", Configured="", Upstream="";
        public string RunKey=>Conversation+"\n"+(Turn==""?"response/"+Key:"turn/"+Turn);
        public string Provider="", Source="", Session="", Id="", Requested="", Returned="", Reported="", Mode="", Tier="", Billing="", Scope="";
        public long FirstMs,GenerationMs,TurnIndex;
        public bool? Ultracode,Persistent;
        public int Pid;
        public long? ThreadTotal;
        public bool Restricted,ModelConflict,CorrectiveInput;
        public long Input, Output, Write;
        public long? Cached, Thinking, HourWrite;
        public decimal? Charge;
        public long Total => Input + Output;
        public string Key => Provider + "\n" + Id;
        public string Conversation => (Source.StartsWith("OTel · ",StringComparison.Ordinal)?Provider:Source) + "\n" + Session;
        public string Model => Returned != "" ? Returned : Reported != "" ? Reported : Requested;
        public string Evidence => Returned != "" ? "响应" : Reported != "" ? "日志" : Requested != "" ? "仅请求" : "未知";
        public string Unit => Billing=="subscription" ? "点" : Billing=="api" || Provider=="anthropic" && Billing=="" ? "$" : "";
        public string Level => Mode=="" ? "未标档" : Mode;
        public bool Valid => Id!="" && Session!="" && Provider!="" && At!=default && Input>=0 && Output>=0 &&
            Input<=10000000000 && Output<=10000000000 && !(Cached<0 || Thinking<0 || Charge<0 || HourWrite<0) &&
            Write>=0 && Write<=Input && !(HourWrite>Write) && (Cached??0)<=Input-Write && !(Thinking>Output);
        public decimal? Estimate => Restricted || ModelConflict ||
            Returned!="" && Reported!="" && Returned!=Reported?null:Rates.Estimate(this);
        public bool Comparable => Returned!="" && (Tier=="standard" || Provider=="deepseek" && (Tier=="peak" || Tier=="offpeak")) && Charge.HasValue && Estimate>0 &&
            (Billing=="api" || Billing=="subscription");
        public Receipt Copy() => (Receipt)MemberwiseClone();
    }

    static class Rates {
        // Standard token prices per million. See docs/rates.md for scope and snapshot.
        static readonly Dictionary<string,decimal[]> prices=new Dictionary<string,decimal[]>();
        static void Set(string unit,string models,decimal input,decimal cached,decimal output,decimal threshold=0) {
            foreach(var m in models.Split(' ')) prices[unit+m]=new[]{input,cached,output,threshold};
        }
        static Rates() {
            Set("点","gpt-6.3-astra gpt-6.2-astra",200,10,1000);
            Set("点","gpt-6.2-sol gpt-6.1-sol",50,2.5m,250);
            Set("点","gpt-6.1-terra",25,1.25m,125);
            Set("点","gpt-6-astra",250,25,1250);
            Set("点","gpt-6-sol",50,5,250);
            Set("点","gpt-6-luna",2.5m,.25m,12.5m);
            Set("点","gpt-5.6-sol",125,12.5m,750);
            Set("点","gpt-5.6-terra",50,5,300);
            Set("点","gpt-5.6-luna",5,.5m,30);
            Set("点","gpt-5.3-codex gpt-5.2",43.75m,4.375m,350);
            Set("$","gpt-6.3-astra gpt-6.2-astra",8,.4m,40,272000);
            Set("$","gpt-6.2-sol gpt-6.1-sol",2,.1m,10,272000);
            Set("$","gpt-6.1-terra",1,.05m,5,272000);
            Set("$","gpt-6-astra",10,1,50,272000);
            Set("$","gpt-6-sol",2,.2m,10,272000);
            Set("$","gpt-6-luna",.1m,.01m,.5m,272000);
            Set("$","gpt-5.5 gpt-5.6-sol",5,.5m,30,272000);
            Set("$","gpt-5.4",2.5m,.25m,15,272000);
            Set("$","gpt-5.4-mini",.75m,.075m,4.5m);
            Set("$","gpt-5.4-nano",.20m,.02m,1.25m);
            Set("$","gpt-5.2",1.75m,.175m,14);
            Set("$","gpt-5.1",1.25m,.125m,10);
            Set("$","gpt-4.1",2,.5m,8);
            Set("$","gpt-4.1-mini",.4m,.1m,1.6m);
            Set("$","claude-opus-5-6 claude-opus-5-5",4,.2m,20);
            Set("$","claude-opus-5 claude-opus-4-8 claude-opus-4-7 claude-opus-4-6 claude-opus-4-5",5,.5m,25);
            Set("$","claude-sonnet-5-6 claude-sonnet-5-5",2,.1m,10);
            Set("$","claude-sonnet-5",2,.2m,10);
            Set("$","claude-sonnet-4-6 claude-sonnet-4-5",3,.3m,15);
            Set("$","claude-haiku-4-5",1,.1m,5);
            Set("$","claude-fable-5-2",8,.2m,40);
            Set("$","gemini-4-carbon",4,.2m,20);
            Set("$","deepseek-flash deepseek-v4.1-flash-1214",.15m,.003m,.6m);
            Set("$","deepseek-v4-pro deepseek-v4-pro-0813",.66m,.022m,1.98m);
        }
        internal static decimal? Estimate(Receipt r) {
            if(r.Cached==null || r.Unit=="" || r.Model=="" || !r.Valid) return null;
            var model=r.Model.ToLowerInvariant();
            bool deep=r.Provider=="deepseek" && model.StartsWith("deepseek-");
            if(deep && r.Tier!="peak" && r.Tier!="offpeak")return null;
            if(!deep && !(r.Provider=="anthropic" && model.StartsWith("claude-")) &&
                !(r.Provider=="openai" && model.StartsWith("gpt-")) &&
                !(r.Provider=="google" && model.StartsWith("gemini-"))) return null;
            if(!prices.TryGetValue(r.Unit+model,out var p)) return null;
            if(r.Write>0 && (r.Provider!="anthropic" || !r.HourWrite.HasValue)) return null;
            var longRate=p[3]>0 && r.Input>p[3];
            long hits=r.Cached.Value, hour=r.HourWrite??0;
            decimal normal=r.Input-hits-r.Write+(r.Write-hour)*1.25m+hour*2;
            return ((normal*p[0]+hits*p[1])*(longRate?2:1)+r.Output*p[2]*(longRate?1.5m:1))*(deep && r.Tier=="peak"?2:1)/1000000;
        }
    }

    sealed class Quota {
        public string Pool, Name, Scope;
        public Quota[] History=Array.Empty<Quota>();
        public int Window;
        public long Reset;
        public DateTime At;
        public double Used;
        public double? PerHour;
        public double Minutes;
        public string Span => Window==10080 ? L.T("周") : Window==0 ? L.T("限额") : Window%60==0 ? Window/60+"h" : Window+"m";
        public bool Expired(DateTime now) => Reset>0 && Reset<=new DateTimeOffset(now).ToUnixTimeSeconds();
        public static Quota Latest(IEnumerable<Quota> samples) {
            var list=samples.OrderByDescending(q=>q.At).ToList();
            var last=list.First();
            var result=(Quota)last.MemberwiseClone();
            Quota start=last;
            var history=new List<Quota>{last};
            foreach(var q in list.Skip(1)) {
                // Concurrent Codex clients occasionally repeat a stale reading or
                // report a reset one second apart. Never join distinct periods.
                if(Math.Abs(q.Reset-last.Reset)>2 || q.Window!=last.Window ||
                   (last.At-q.At).TotalHours>1 || (start.At-q.At).TotalMinutes>20) break;
                if(q.Used>start.Used+1)break;
                history.Add(q);
                start=q;
            }
            result.History=history.ToArray();
            result.Minutes=(last.At-start.At).TotalMinutes;
            if(result.Minutes>=5 && last.Reset>0 && !last.Expired(last.At) && last.Used>=start.Used)
                result.PerHour=(last.Used-start.Used)*60/result.Minutes;
            return result;
        }
    }

    sealed class Book {
        public readonly Dictionary<string,Outcome> Outcomes=new Dictionary<string,Outcome>();
        public readonly Dictionary<string,ModelEvidence> Evidence=new Dictionary<string,ModelEvidence>();
        public readonly Dictionary<string,ModelChange> TurnRoutes=new Dictionary<string,ModelChange>();
        public readonly Dictionary<string,TaskReading> Readings=new Dictionary<string,TaskReading>();
        public readonly IntentLog Intent=new IntentLog();
        public readonly Dictionary<string,long> FirstTokenMs=new Dictionary<string,long>();
        public readonly Dictionary<string,DateTime> Completed=new Dictionary<string,DateTime>();
        public readonly Dictionary<string,DateTime> Rerouted=new Dictionary<string,DateTime>();
        public readonly SessionNames Names=new SessionNames();
        public readonly Dictionary<string,ModelChange> Routes=new Dictionary<string,ModelChange>();
        public readonly Dictionary<string,Notice> Notices=new Dictionary<string,Notice>();
        public void Route(string session,string turn,string before,string after,DateTime at) {
            if(session=="" || before=="" || after=="" || before==after)return;
            string key="Codex\n"+session;
            string run=key+(turn==""?"":"\nturn/"+turn);
            if(Rerouted.TryGetValue(run,out var seen) && seen>=at)return;
            if(!Rerouted.ContainsKey(run) && Rerouted.Count>=30000){Partial=true;return;}
            Rerouted[run]=at;
            if(turn!="")TurnRoutes[run]=new ModelChange{Conversation=key,Before=before,After=after,Kind="路由",Turn=turn,At=at};
            if(Routes.TryGetValue(key,out var last) && last.At>=at)return;
            Routes[key]=new ModelChange{Conversation=key,Before=before,After=after,Kind="路由",Turn=turn,At=at};
        }
        readonly Dictionary<string,Receipt> log=new Dictionary<string,Receipt>();
        readonly Dictionary<string,Quota> quotas=new Dictionary<string,Quota>();
        public int Invalid, Conflicts;
        public bool Partial;
        public void ReplaceLegacy(string key,long input,long output,DateTime at,long? cumulative) {
            if(key=="" || !log.TryGetValue(key,out var old) || old.Input!=input || old.Output!=output)return;
            if(cumulative.HasValue ? key.EndsWith("/legacy/"+cumulative,StringComparison.Ordinal) :
               Math.Abs((old.At-at).TotalSeconds)<2) log.Remove(key);
        }
        // Older receipts contribute to the observed total, never to live graphs or advice.
        // Keep only their IDs and per-conversation sums, with a hard memory ceiling.
        readonly HashSet<string> archived=new HashSet<string>();
        readonly Dictionary<string,long> earlier=new Dictionary<string,long>();
        readonly Dictionary<string,Tuple<DateTime,long>> anchors=new Dictionary<string,Tuple<DateTime,long>>();
        static bool ValidCumulative(Receipt r)=>r.ThreadTotal>=r.Total && r.ThreadTotal<=9007199254740991L;
        public void Archive(Receipt r) {
            if(!r.Valid || r.FallbackFor!="" || log.ContainsKey(r.Key))return;
            if(archived.Count>=100000){Partial=true;return;}
            if(!archived.Add(r.Key))return;
            earlier.TryGetValue(r.Conversation,out var n);
            earlier[r.Conversation]=n+r.Total;
            anchors.TryGetValue(r.Conversation,out var anchor);
            if(anchor==null || anchor.Item1<r.At) {
                if(ValidCumulative(r))anchors[r.Conversation]=Tuple.Create(r.At,r.ThreadTotal.Value);
                else if(anchor!=null)anchors[r.Conversation]=Tuple.Create(r.At,anchor.Item2+r.Total);
            }
        }
        public Dictionary<string,SessionTotal> Totals(Receipt[] rows,DateTime now) {
            var result=new Dictionary<string,SessionTotal>();
            foreach(var g in rows.Where(r=>r.At<=now).GroupBy(r=>r.Conversation)) {
                earlier.TryGetValue(g.Key,out long prior);
                var sum=prior+g.Sum(r=>r.Total);
                var latest=g.FirstOrDefault(ValidCumulative);
                bool reported=latest==g.First() && latest.ThreadTotal>=sum;
                long total=sum;
                if(reported)total=latest.ThreadTotal.Value;
                else if(latest!=null)
                    total=Math.Max(sum,latest.ThreadTotal.Value+g.Where(r=>r.At>latest.At).Sum(r=>r.Total));
                else if(anchors.TryGetValue(g.Key,out var baseline))
                    total=Math.Max(sum,baseline.Item2+g.Where(r=>r.At>baseline.Item1).Sum(r=>r.Total));
                result[g.Key]=new SessionTotal{Value=total,Reported=reported};
            }
            return result;
        }
        public void Add(Receipt r) {
            if(!r.Valid) { Invalid++; return; }
            if(archived.Contains(r.Key))return;
            if(log.TryGetValue(r.Key,out var old)) {
                // Make the native conversation (and its turn) canonical regardless
                // of file enumeration order. Response IDs are provider-scoped.
                int Rank(Receipt x)=>x.Source.StartsWith("OTel · ",StringComparison.Ordinal)?0:
                    x.Source==x.Provider?1:2;
                if(Rank(r)>Rank(old)){var other=old;old=r;r=other;log[old.Key]=old;}
                bool newTrace=r.Source.StartsWith("OTel · ",StringComparison.Ordinal);
                bool oldTrace=old.Source.StartsWith("OTel · ",StringComparison.Ordinal);
                if(oldTrace!=newTrace) {
                    // Prefer the native ledger in either arrival order. Never sum overlapping spans.
                    var trace=newTrace?r:old;
                    var native=newTrace?old:r;
                    if(trace.Session!=native.Session){Conflicts++;return;}
                    var joined=native.Copy();
                    joined.ModelConflict|=trace.ModelConflict || trace.Returned!="" && native.Returned!="" && trace.Returned!=native.Returned;
                    if(trace.Input!=native.Input || trace.Output!=native.Output || joined.ModelConflict)Conflicts++;
                    else joined.Returned=native.Returned.Or(trace.Returned);
                    log[r.Key]=joined;return;
                }
                if(old.Source==r.Source && old.Conversation!=r.Conversation) {
                    // Native forks can carry identical earlier receipts. Never copy process or route data to a fork.
                    if(old.Input!=r.Input || old.Output!=r.Output || old.Model!=r.Model || old.Charge!=r.Charge ||
                       old.Thinking!=r.Thinking || old.Cached!=r.Cached || old.Write!=r.Write)Conflicts++;
                    return;
                }
                if(old.Input!=r.Input || old.Output!=r.Output) { Conflicts++; return; }
                bool differentModel=old.Returned!="" && r.Returned!="" && old.Returned!=r.Returned ||
                    old.Reported!="" && r.Reported!="" && old.Reported!=r.Reported ||
                    old.Upstream!="" && r.Upstream!="" && old.Upstream!=r.Upstream;
                if(old.Session!=r.Session) {
                    // An alias for the same request can fill a missing response name only
                    // if the caller and native trace agree about the account and request.
                    if(differentModel || r.ModelConflict || old.Charge.HasValue && r.Charge.HasValue &&
                       (old.Charge!=r.Charge || old.Unit!=r.Unit))Conflicts++;
                    else if(old.Returned=="" && r.Returned!="" && old.Requested!="" && old.Requested==r.Requested &&
                            old.Scope!="" && old.Scope==r.Scope && (old.Reported=="" || old.Reported==r.Returned)) {
                        var alias=old.Copy();alias.Returned=r.Returned;log[old.Key]=alias;
                    }
                    return;
                }
                // A higher-priority source can replace the display row. Keep observed
                // charges and previous conflicts independently of model selection.
                if(r.ModelConflict || differentModel || !old.Charge.HasValue && r.Charge.HasValue) {
                    var kept=old.Copy();
                    if(differentModel && !old.ModelConflict && !r.ModelConflict)Conflicts++;
                    kept.ModelConflict|=differentModel || r.ModelConflict;
                    if(!old.Charge.HasValue && r.Charge.HasValue) {
                        kept.Charge=r.Charge;kept.Billing=r.Billing;kept.Tier=r.Tier;
                    }
                    log[old.Key]=old=kept;
                    if(differentModel)return;
                }
                if(old.Charge.HasValue && r.Charge.HasValue && (old.Charge!=r.Charge || old.Unit!=r.Unit) ||
                   old.Cached.HasValue && r.Cached.HasValue && old.Cached!=r.Cached ||
                   old.Thinking.HasValue && r.Thinking.HasValue && old.Thinking!=r.Thinking ||
                   old.Write!=0 && r.Write!=0 && old.Write!=r.Write) {Conflicts++;return;}
                var copy=old.Copy();
                copy.Configured=old.Configured.Or(r.Configured);copy.Upstream=old.Upstream.Or(r.Upstream);
                copy.FirstMs=old.FirstMs==0?r.FirstMs:old.FirstMs;
                copy.GenerationMs=old.GenerationMs==0?r.GenerationMs:old.GenerationMs;
                copy.TurnIndex=old.TurnIndex==0?r.TurnIndex:old.TurnIndex;
                copy.Ultracode=old.Ultracode??r.Ultracode;copy.Persistent=old.Persistent??r.Persistent;
                copy.CorrectiveInput|=r.CorrectiveInput;
                copy.Restricted|=r.Restricted;
                if(r.Conversation==old.Conversation)copy.Title=r.Title.Or(old.Title);
                copy.Returned=old.Returned.Or(r.Returned);
                copy.Mode=old.Mode.Or(r.Mode);copy.Requested=old.Requested.Or(r.Requested);
                copy.Scope=old.Scope.Or(r.Scope);copy.Reported=old.Reported.Or(r.Reported);
                copy.Cached=old.Cached??r.Cached;copy.Thinking=old.Thinking??r.Thinking;
                copy.Write=Math.Max(old.Write,r.Write);copy.HourWrite=old.HourWrite??r.HourWrite;
                if(r.Conversation==old.Conversation) {
                    if(old.Pid>0 && r.Pid>0 && old.Pid!=r.Pid){copy.Pid=-1;Conflicts++;}
                    else if(old.Pid==0)copy.Pid=r.Pid;
                    copy.ThreadTotal=old.ThreadTotal??r.ThreadTotal;
                }
                copy.Billing=old.Billing.Or(r.Billing);copy.Tier=old.Tier.Or(r.Tier);
                if(!copy.Valid){Conflicts++;return;}
                log[r.Key]=copy;
                return;
            }
            log.Add(r.Key,r);
        }
        public void Add(Quota q) {
            if(q.Used<0 || double.IsNaN(q.Used) || double.IsInfinity(q.Used) || q.Window<0 || q.Reset<0 || q.Reset>253402300799L) {Invalid++;return;}
            quotas[q.Pool+"\n"+q.At.Ticks]=q;
        }
        // Only a confirmed same-session upstream response ID can link an
        // unbilled trace to a gateway receipt. Never infer a link from counts.
        HashSet<string> TraceMirrors(DateTime? retiringBefore=null) {
            var mirrors=new HashSet<string>();
            if(Evidence.Count==0)return mirrors;
            foreach(var gateway in log.Values) {
                if(gateway.Provider!="openrouter" || gateway.Source.StartsWith("OTel · ",StringComparison.Ordinal) ||
                   !Evidence.TryGetValue(ModelEvidence.Key(gateway),out var proof) ||
                   string.IsNullOrEmpty(proof.UpstreamId) || ModelEvidence.Conflicting(this,gateway,DateTime.MaxValue))continue;
                string host=proof.Provider.ToLowerInvariant();
                if(!log.TryGetValue(host+"\n"+proof.UpstreamId,out var trace) ||
                   trace.Source!="OTel · "+host || trace.Session!=gateway.Session || trace.ModelConflict || trace.Charge.HasValue ||
                   trace.Input!=gateway.Input || trace.Output!=gateway.Output ||
                   Math.Abs((trace.At-gateway.At).TotalMinutes)>5 ||
                   trace.Returned=="" || proof.Model!=trace.Returned && proof.Model!=host+"/"+trace.Returned)continue;
                if(!retiringBefore.HasValue || gateway.At<retiringBefore || trace.At<retiringBefore || proof.At<retiringBefore)
                    mirrors.Add(trace.Key);
            }
            return mirrors;
        }
        public void Trim(DateTime now) {
            var cut=now.AddHours(-6);
            // Do not add a suppressed trace to the cumulative total when its
            // gateway receipt or binding ages out first.
            foreach(var key in TraceMirrors(cut)) {
                log.Remove(key);
                if(archived.Count<100000)archived.Add(key);else Partial=true;
            }
            foreach(var k in Readings.Where(x=>!x.Value.Fresh(now)).Select(x=>x.Key).ToArray())Readings.Remove(k);
            foreach(var k in Notices.Where(x=>x.Value.At<cut).Select(x=>x.Key).ToArray())Notices.Remove(k);
            if(Notices.Count>4096)foreach(var k in Notices.Values.OrderByDescending(x=>x.At).Skip(4096).ToArray())Notices.Remove(k.Key);
            foreach(var k in Completed.Where(x=>x.Value<cut).Select(x=>x.Key).ToArray()){
                Completed.Remove(k);FirstTokenMs.Remove(k);
            }
            foreach(var k in Rerouted.Where(x=>x.Value<cut).Select(x=>x.Key).ToArray()){Rerouted.Remove(k);TurnRoutes.Remove(k);}
            foreach(var k in Outcomes.Where(p=>p.Value.At<cut).Select(p=>p.Key).ToArray())Outcomes.Remove(k);
            foreach(var k in Evidence.Where(p=>p.Value.At<cut).Select(p=>p.Key).ToArray())Evidence.Remove(k);
            foreach(var k in Routes.Where(x=>x.Value.At<cut).Select(x=>x.Key).ToArray())Routes.Remove(k);
            if(Routes.Count>30000) {
                Partial=true;
                foreach(var k in Routes.OrderByDescending(x=>x.Value.At).Skip(30000).Select(x=>x.Key).ToArray())Routes.Remove(k);
            }
            foreach(var r in log.Values.Where(x=>x.At<cut).OrderBy(x=>x.At).ToArray()){log.Remove(r.Key);Archive(r);}
            foreach(var k in quotas.Where(x=>x.Value.At<cut).Select(x=>x.Key).ToArray()) quotas.Remove(k);
            if(log.Count>30000 || quotas.Count>30000) {
                Partial=true;
                foreach(var r in log.Values.OrderByDescending(x=>x.At).Skip(30000).Reverse().ToList()){log.Remove(r.Key);Archive(r);}
                foreach(var k in quotas.OrderByDescending(x=>x.Value.At).Skip(30000).Select(x=>x.Key).ToList()) quotas.Remove(k);
            }
        }
        public int Suppressed {get;private set;}
        public Receipt[] Records() {
            var mirrors=TraceMirrors();
            Suppressed=mirrors.Count;
            var rows=log.Values.Where(r=>mirrors.Count==0 || !mirrors.Contains(r.Key)).OrderByDescending(r=>r.At);
            if(!log.Values.Any(r=>r.FallbackFor!=""))return rows.ToArray();
            var native=new HashSet<string>(log.Values.Where(r=>r.Source!="CC Switch").Select(r=>r.Source));
            var sdk=new HashSet<string>(log.Values.Where(r=>r.Source=="Cline" && r.FallbackFor=="").Select(r=>r.Session));
            // The gateway's own IDs cannot be joined safely to a client's IDs.
            // Prefer one source per client. Prefer SDK metrics per Cline session.
            var usable=rows.Where(r=>r.FallbackFor=="" || (r.Source=="Cline"?!sdk.Contains(r.Session):!native.Contains(r.FallbackFor))).ToArray();
            Suppressed=log.Count-usable.Length;
            return usable;
        }
        public Quota[] Pools()=>quotas.Values.GroupBy(q=>q.Pool).Select(Quota.Latest).OrderByDescending(q=>q.At).ToArray();
    }
    sealed class SessionTotal {
        public long Value;
        public bool Reported;
        public string Label=>Reported?L.T("累计"):L.T("已记录");
    }
    sealed class Comparison {
        public Receipt Sample;
        public int Count, Pairs, Rated, RecentPairs, RecentRated, KnownThinking;
        public long Total, Recent, Reasoning;
        public decimal Standard, Matched, Actual, Speed, MatchedSpeed, ActualSpeed;
        public decimal? Delta => Matched>0 ? (Actual/Matched-1)*100 : (decimal?)null;
        public static IEnumerable<Comparison> Group(IEnumerable<Receipt> records,DateTime now) {
            return records.GroupBy(r=>new{r.Conversation,r.Provider,r.Source,r.Unit,r.Model,r.Evidence,r.Level,r.Tier,r.Billing}).Select(g=>{
                var c=new Comparison{Sample=g.First()};
                foreach(var r in g) {
                    c.Count++; c.Total+=r.Total;
                    if(r.Thinking.HasValue){c.KnownThinking++;c.Reasoning+=r.Thinking.Value;}
                    bool recent=r.At>now.AddMinutes(-1) && r.At<=now;
                    if(recent) c.Recent+=r.Total;
                    if(r.Estimate is decimal v) {
                        c.Rated++; c.Standard+=v;
                        if(recent){c.Speed+=v;c.RecentRated++;}
                        if(r.Comparable) {
                            c.Pairs++; c.Matched+=v; c.Actual+=r.Charge.Value;
                            if(recent){c.RecentPairs++;c.MatchedSpeed+=v;c.ActualSpeed+=r.Charge.Value;}
                        }
                    }
                }
                return c;
            }).OrderByDescending(c=>c.Recent).ThenByDescending(c=>c.Total);
        }
    }
}
