using System;
using System.Linq;
using System.Collections.Generic;

namespace WhaleBar {
    // An effort experiment, not a quality classifier. No prompt or answer text is used.
    sealed partial class Guide {
        sealed class Sample {
            public string Key, Cohort, Mode, Context;
            public Receipt Last;
            public string SpeedGroup, Tier;
            public long FirstMs;
            public double Throughput;
            public long Output, Reasoning;
            public bool Complete, Known, Comparable, Redirected, Conflict;
            public DateTime At;
        }
        internal sealed class Advice {
            public string Key="", Next="", History="", Detail="", Note="", Stats="";
            public string SpeedStats=L.T("缺少同条件的首字延迟样本");
            public bool FastSlower;
            public bool Flag, Eligible, Pending;
        }
        readonly Dictionary<string,Sample> runs=new Dictionary<string,Sample>();
        readonly Dictionary<string,Sample[]> groups=new Dictionary<string,Sample[]>();
        string cacheLanguage;
        readonly Dictionary<string,Advice> cache=new Dictionary<string,Advice>();
        readonly Dictionary<string,Sample[]> timings=new Dictionary<string,Sample[]>();
        static readonly string[] modes={"none","minimal","low","medium","high","xhigh","max","ultra"};
        static int Band(long n) {
            int band=0;
            while(n>2048){band++;n=(n+3)/4;}
            return band;
        }
        static string Conditions(Receipt r,int task) =>
            string.Join("/",task,r.Ultracode,r.Persistent,r.TurnIndex==0?0:r.TurnIndex<=5?1:r.TurnIndex<=20?2:3);
        static long Median(IEnumerable<Sample> samples) {
            var sorted=samples.Select(s=>s.Reasoning).OrderBy(x=>x).ToArray();
            return (sorted[sorted.Length/2]+sorted[(sorted.Length-1)/2])/2;
        }
        public Guide() {}
        public Guide(Receipt[] rows,Dictionary<string,DateTime> completed,DateTime now,Dictionary<string,DateTime> rerouted=null,
                     Dictionary<string,long> firstMs=null,IntentLog intent=null,Book evidence=null) {
            foreach(var g in rows.Where(r=>r.At<=now && r.At>now.AddHours(-6)).GroupBy(r=>r.RunKey)) {
                var last=g.First();
                int task=intent?.Category(last.Conversation,g.Last().At)??0;
                string identity=ModelEvidence.Identity(evidence,last,now);
                string conditions=Band(g.Last().Input)+"/"+Conditions(last,task);
                // Keep existing local vote groups when no extra upstream is known.
                if(identity!="")conditions+="\n"+identity;
                bool conflict=evidence!=null && g.Any(r=>ModelEvidence.Conflicting(evidence,r,now));
                bool codex=last.Source=="Codex";
                bool complete=!codex || last.Turn!="" && completed.TryGetValue(g.Key,out var start) &&
                    start>now.AddHours(-6) && start<=g.Last().At;
                bool redirected=codex && rerouted!=null && (rerouted.ContainsKey(g.Key) || rerouted.ContainsKey(last.Conversation));
                var sample=new Sample{Key=g.Key,Last=last,At=last.At,Output=g.Sum(r=>r.Output),Reasoning=g.Sum(r=>r.Thinking??0),
                    Complete=complete,Known=g.All(r=>r.Thinking.HasValue),Mode=last.Mode,
                    Context=conditions,Conflict=conflict,Redirected=redirected,Comparable=!conflict && !redirected && last.Model!="" && modes.Contains(last.Mode) && g.All(r=>!r.Restricted && r.Mode==last.Mode &&
                        r.Billing==last.Billing && ModelEvidence.Identity(evidence,r,now)==identity &&
                        r.Persistent==last.Persistent && r.Ultracode==last.Ultracode &&
                        last.Model==r.Model && last.Provider==r.Provider && last.Evidence==r.Evidence && last.Tier==r.Tier),
                    Cohort=string.Join("\n",last.Conversation,last.Provider,last.Model,last.Evidence,last.Tier,last.Billing,conditions)};
                long ms=last.FirstMs;
                if(codex && firstMs!=null && firstMs.TryGetValue(g.Key,out var delay))ms=delay;
                if(complete && g.Count()==1 && last.GenerationMs>0 && last.Output>0)
                    sample.Throughput=last.Output*1000.0/last.GenerationMs;
                if(complete && ms>0)sample.FirstMs=ms;
                if(sample.Comparable && sample.FirstMs>0 &&
                   (last.Tier=="standard" || last.Tier=="fast" || last.Tier=="priority")) {
                    sample.SpeedGroup=string.Join("\n",last.Conversation,last.Provider,last.Model,last.Evidence,last.Mode,last.Billing,conditions);
                    sample.Tier=last.Tier=="standard"?"标准":"Fast";
                }
                runs.Add(sample.Key,sample);
            }
            foreach(var group in runs.Values.Where(s=>s.Complete && s.Known && s.Comparable && s.Output>0).GroupBy(s=>s.Cohort))
                groups[group.Key]=group.ToArray();
            foreach(var group in runs.Values.Where(s=>s.SpeedGroup!=null).GroupBy(s=>s.SpeedGroup))timings[group.Key]=group.ToArray();
        }
        // Two distinct corrective follow-ups after consecutive completed runs AND
        // unusually low reasoning against the same conversation's own baseline.
        internal void Detect(IntentLog intent,DateTime now,Dictionary<string,Notice> result,Dictionary<string,Checkup> checks=null) {
            var corrections=intent.Corrections(now).ToDictionary(p=>p.Key,p=>p.Value);
            if(corrections.Count==0)return;
            foreach(var group in runs.Values.Where(s=>corrections.ContainsKey(s.Last.Conversation)).GroupBy(s=>s.Last.Conversation)) {
                var times=corrections[group.Key];
                var history=group.Where(s=>s.At<times.Last()).OrderByDescending(s=>s.At).ToArray();
                if(times.Length<2 || history.Length<7)continue;
                var a=history[0];var b=history[1];
                bool Same(Sample x)=>x.Complete && x.Comparable && x.Known && x.Output>0 &&
                    x.Cohort==a.Cohort && x.Mode==a.Mode;
                if(!Same(a) || !Same(b) || b.At<=now.AddMinutes(-30) ||
                   !times.Any(t=>t>b.At && (t<a.At || t==a.At && a.Last.CorrectiveInput) && t-b.At<=TimeSpan.FromMinutes(10)) || times.Last()-a.At>TimeSpan.FromMinutes(10))continue;
                var prior=history.Skip(2).Where(Same).Take(20).ToArray();
                if(prior.Length<5)continue;
                long mid=Median(prior);
                double thresholdA=.25,thresholdB=.25;
                Checkup tagged=null;
                if(checks!=null) {
                    if(!checks.TryGetValue(group.Key,out var current) || current.BlockInference)continue;
                    Checkup evaluated=current;
                    // "correct" is an input tag on the *next* API response.
                    // Evaluate the two responses it follows, not the answer just received.
                    if(current.Run!=a.Key) {
                        if(current.At!=times.Last() || current.Previous?.Run!=a.Key ||
                           !runs.TryGetValue(current.Run,out var newest) || !newest.Last.CorrectiveInput ||
                           newest.Cohort!=a.Cohort || newest.Mode!=a.Mode)continue;
                        evaluated=current.Previous;tagged=current;
                    }
                    var earlier=evaluated.Previous;
                    if(earlier==null || earlier.Run!=b.Key || earlier.BlockInference || evaluated.BlockInference)continue;
                    thresholdA=evaluated.Threshold;thresholdB=earlier.Threshold;
                    if(earlier.Vote==2 || earlier.Vote==4)continue;
                }
                if(mid<1024 || a.Reasoning>mid*thresholdA || b.Reasoning>mid*thresholdB)continue;
                if(result.TryGetValue(group.Key,out var existing) && existing.At>=times.Last())continue;
                if(checks!=null) {
                    var target=tagged?.Previous??checks[group.Key];
                    if(target.Vote==2 || target.Vote==4) {
                        // A reopened card rates the latest answer. Only the separate
                        // undo action is allowed to change the dismissed incident.
                        if(tagged!=null)tagged.DismissedTarget=target;
                        continue;
                    }
                    if(tagged!=null){target.Lower=true;tagged.FeedbackTarget=target;}
                }
                var r=a.Last.Copy();r.At=times.Last();
                Notice.Put(result,r,"疑似降智",()=>L.T(a.Last.Evidence)+L.T("模型 ")+a.Last.Model+" · "+a.Mode+
                    L.T("\n连续两次回复后均出现纠错信号。同会话同档前 ")+prior.Length+
                    L.T(" 次推理中位数 ")+mid.ToString("N0")+L.T("，这两次为 ")+b.Reasoning.ToString("N0")+L.T(" 和 ")+
                    a.Reasoning.ToString("N0")+L.T("。\n任务变化也可能造成差异，无法据此确认后端降级。"));
            }
        }
        public void Prune(Dictionary<string,bool> feedback) {
            foreach(string key in feedback.Keys.Where(k=>!runs.ContainsKey(k)).ToArray())feedback.Remove(key);
            cache.Clear();
        }
        public Advice For(Receipt r,Dictionary<string,bool> feedback) {
            if(r==null || !runs.TryGetValue(r.RunKey,out var s))return new Advice{Next="等待回执",History=L.T("暂无可比记录")};
            if(cacheLanguage!=L.Code){cache.Clear();cacheLanguage=L.Code;}
            if(cache.TryGetValue(s.Key,out var prior))return prior;
            string unit=r.Source=="Codex"?L.T("轮"):L.T("次");
            var a=new Advice{Key=s.Key,Pending=!s.Complete && !s.Redirected,Next="暂不推荐",History=L.T("暂无跨档对照")};
            cache[s.Key]=a;
            if(s.SpeedGroup!=null && timings.TryGetValue(s.SpeedGroup,out var peers)) {
                long[] Delays(string tier)=>peers.Where(t=>t.Tier==tier).Select(t=>t.FirstMs).OrderBy(x=>x).ToArray();
                double Middle(long[] d)=>(d[d.Length/2]/2.0+d[(d.Length-1)/2]/2.0)/1000;
                var normal=Delays("标准");var fast=Delays("Fast");
                a.SpeedStats=L.T("同请求条件首字延迟 · 标准 ")+normal.Length+L.T(" 轮，Fast ")+fast.Length+L.T(" 轮");
                if(normal.Length>=3 && fast.Length>=3) {
                    a.SpeedStats+=L.T("\n中位数分别为 ")+Middle(normal).ToString("0.00")+L.T(" 秒、")+Middle(fast).ToString("0.00")+L.T(" 秒");
                    a.FastSlower=Middle(fast)>=Middle(normal);
                }else a.SpeedStats+=L.T("，各需至少 3 轮");
            }
            a.Detail=s.Known && s.Output>0?L.T("本")+unit+L.T("推理 ")+s.Reasoning.ToString("N0")+L.T(" / 输出 ")+s.Output.ToString("N0")+
                "  ·  "+(100.0*s.Reasoning/s.Output).ToString("0.#")+"%":L.T("本")+unit+L.T("缺少完整推理用量");
            a.Note=s.Redirected?L.T("检测到路由变化，本轮不参与建议"):!s.Complete?L.T("本轮未结束或记录不全，暂不评价"):
                !s.Comparable?L.T("档位或型号缺失、混用或仅为推断"):
                !s.Known || s.Output==0?L.T("缺少推理用量，无法比较"):L.T("只比较用量，质量由你标记");
            a.Eligible=s.Complete && s.Comparable && s.Known && s.Output>0;
            if(!a.Eligible || !groups.TryGetValue(s.Cohort,out var cohort))return a;
            a.Next="沿用 "+s.Mode;

            var same=cohort.Where(x=>x.Mode==s.Mode && x.At<s.At).ToArray();
            if(same.Length>=4) {
                var mid=Median(same);
                a.Flag=s.Reasoning>=1024 && s.Reasoning>=mid*1.5 && s.Reasoning>=s.Output*.7;
                a.Note=(a.Flag?L.T("推理偏高"):L.T("未见明显偏高"))+L.T(" · 同档前 ")+same.Length+unit+L.T("中位数 ")+mid.ToString("N0");
            }
            var stats=cohort.GroupBy(x=>x.Mode).Select(g=>{
                var rated=g.Where(x=>feedback.ContainsKey(x.Key)).ToArray();
                var good=rated.Where(x=>feedback[x.Key]).ToArray();
                return new{Mode=g.Key,N=g.Count(),Mid=Median(g),Rated=rated.Length,Good=good.Length,
                    Rate=good.Length/(double)Math.Max(1,rated.Length),Cost=good.Length==0?long.MaxValue:Median(good)};
            }).ToArray();
            a.Stats=string.Join("\n",stats.OrderBy(t=>Array.IndexOf(modes,t.Mode)).Select(t=>t.Mode+"   "+t.N+unit+
                L.T(" · 推理中位 ")+t.Mid.ToString("N0")+L.T(" · 够用 ")+t.Good+"/"+t.Rated+L.T(" 次评价")));
            var baseline=stats.FirstOrDefault(t=>t.Mode==s.Mode);
            var alt=stats.Where(t=>t.Mode!=s.Mode && t.N>=3).OrderBy(t=>t.Mid).FirstOrDefault();
            if(baseline==null || baseline.N<3 || alt==null) {
                a.History=L.T("同档 ")+(baseline?.N??0)+unit+L.T(" · 还需跨档样本");
                return a;
            }
            a.History=alt.Mode+L.T(" 中位 ")+alt.Mid.ToString("N0")+L.T(" · 本档 ")+baseline.Mid.ToString("N0");
            // Prefer a marked gain in acceptance, otherwise at least 20% lower reasoning at equal or better acceptance.
            var best=stats.Where(t=>t.Mode!=s.Mode && t.Rated>=3 && baseline.Rated>=3 && t.Rate>=.8 &&
                (t.Rate>=baseline.Rate+.25 || t.Rate>=baseline.Rate && t.Cost<baseline.Cost && t.Cost<=baseline.Cost*.8))
                .OrderByDescending(t=>t.Rate).ThenBy(t=>t.Cost).FirstOrDefault();
            if(best!=null) {
                a.Next="可试 "+best.Mode;
                a.History=best.Mode+L.T(" 够用 ")+best.Good+"/"+best.Rated+" · "+s.Mode+L.T(" 够用 ")+baseline.Good+"/"+baseline.Rated;
            }else if(baseline.Rated<3 && !a.Flag)a.Note=L.T("标记「够用」或「需返工」后可比较效果");
            return a;
        }
    }
}
