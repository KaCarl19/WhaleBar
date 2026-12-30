using System;
using System.Collections.Generic;
using System.Linq;
using System.Security.Cryptography;
using System.Text;

namespace WhaleBar {
    // Only opaque incident/group identifiers, vote codes and UTC times are persisted.
    public sealed class HealthVote {
        public string Id,Group;
        public int Choice;
        public bool Calibrates=true;
        public long When;
    }
    static class Calibration {
        public static List<HealthVote> Clean(IEnumerable<HealthVote> saved,DateTime now) =>
            (saved??Enumerable.Empty<HealthVote>()).Where(x=>x!=null && x.Id?.Length==44 && x.Group?.Length==44 &&
                x.Choice>=1 && x.Choice<=4 && x.When<=now.Ticks && x.When>now.AddDays(-30).Ticks)
            .OrderByDescending(x=>x.When).GroupBy(x=>x.Id).Select(g=>g.First()).Take(128).ToList();
        internal static List<HealthVote> Toggle(IEnumerable<HealthVote> saved,Checkup c,int choice,DateTime now) {
            var list=Clean(saved,now);
            var old=list.FirstOrDefault(v=>v.Id==c.Id);
            if(old!=null)list.Remove(old);
            if(!c.BlockInference && old?.Choice!=choice)
                list.Insert(0,new HealthVote{Id=c.Id,Group=c.Group,When=now.Ticks,Choice=choice,
                    Calibrates=choice==3 || choice==4 || c.Lower || c.Repeated || c.Corrections>=2 || c.Reported!=Signal.None});
            return Clean(list,now);
        }
        internal static void Apply(Checkup check,IEnumerable<HealthVote> reviews) {
            int positive=0,negative=0;
            foreach(var v in reviews) {
                if(v.Id==check.Id){check.Vote=v.Choice;continue;}
                // Never fit the threshold on the incident being evaluated or on future votes.
                if(!v.Calibrates || v.Group!=check.Group || v.When>=check.At.Ticks)continue;
                if(v.Choice==1 || v.Choice==3)positive++;else negative++;
            }
            check.Reviews=positive+negative;
            check.Threshold=negative-positive>=3 ? .15 : positive-negative>=3 ? .30 : .25;
        }
    }

    sealed class Checkup {
        public string Run,Id,Group,Upstream="",UpstreamModel="",UpstreamId="";
        public DateTime At;
        public ModelChange Route;
        public bool Excluded,Conflict,Analysis,Complete,Comparable,Lower,Slower,Repeated;
        public int Baseline,Corrections,Failures,ValidationFails,Results,Vote,Reviews;
        public long Reasoning,Median,FirstMs;
        public double MedianMs;
        public Checkup Previous,FeedbackTarget,DismissedTarget;
        public Checkup VoteFor=>FeedbackTarget??this;
        public double Threshold=.25,Throughput,MedianRate;
        public Signal Reported;
        public bool BlockInference=>!Analysis || !Complete || Excluded || Route!=null || Conflict;
        public bool Concern=>!BlockInference && Vote!=2 && Vote!=4 &&
            (Vote==3 || Repeated || Corrections>=2 || Reported!=Signal.None || Lower && Corrections>0);
        public string State(Notice alert) {
            if(alert!=null && alert.At>=At && (alert.Label!="疑似降智" || Vote!=2 && Vote!=4))return alert.Label;
            if(Route!=null)return "路由变更";
            if(Conflict)return "型号待核对";
            if(!Analysis || !Complete || Excluded)return "数据不足";
            if(Vote==4)return "任务变简单";
            if(Vote==2)return "已标记误报";
            if(Concern)return "质量需复查";
            if(Lower)return "推理异常";
            if(Slower)return "响应变慢";
            return Comparable && Baseline>=5?"表现平稳":"数据不足";
        }
        public string RouteStatus(Receipt r) {
            if(Conflict)return "型号待核对";
            if(Route!=null)return "本轮路由通知";
            if(UpstreamModel!="")return "已匹配上游记录";
            if(r.Requested!="" && r.Returned!="" && r.Requested!=r.Returned)return "请求与响应不同";
            if(r.Configured!="" && r.Model!="" && r.Configured!=r.Model)return "配置与记录不同";
            return r.Evidence;
        }
    }

    sealed partial class Guide {
        internal void Inspect(Snapshot data,Book book,HealthVote[] votes) {
            var outcomes=book.Outcomes.Values.Where(o=>o.At<=data.At && o.At>data.At.AddHours(-6)).ToLookup(x=>x.Run);
            var corrections=book.Intent.Corrections(data.At).ToDictionary(p=>p.Key,p=>p.Value);
            var history=Calibration.Clean(votes,data.At).ToLookup(v=>v.Group);
            using(var sha=SHA256.Create()) {
                string Hash(string s)=>Convert.ToBase64String(sha.ComputeHash(Encoding.UTF8.GetBytes(s)));
                foreach(var group in runs.Values.GroupBy(x=>x.Last.Conversation)) {
                    var recent=group.OrderByDescending(x=>x.At).ToArray();
                    var s=recent[0];var r=s.Last;
                    var check=new Checkup{At=r.At,Run=s.Key,Complete=s.Complete,Excluded=s.Redirected || r.Restricted,Analysis=book.Intent.Enabled,
                        Comparable=s.Comparable && s.Known && s.Output>0,Reasoning=s.Reasoning,FirstMs=s.FirstMs,Throughput=s.Throughput,Upstream=r.Upstream};
                    data.Checks[group.Key]=check;
                    if(book.TurnRoutes.TryGetValue(s.Key,out var route) && route.At<=data.At)check.Route=route;
                    if(book.Evidence.TryGetValue(ModelEvidence.Key(r),out var proof) && proof.At<=data.At) {
                        check.UpstreamModel=proof.Model;check.UpstreamId=proof.UpstreamId;
                        check.Upstream=proof.Provider;
                    }
                    check.Conflict=s.Conflict ||
                        r.Returned!="" && check.Route!=null && check.Route.After!=r.Returned;
                    if(data.Alerts.TryGetValue(group.Key,out var notice) && notice.At>=s.At &&
                       (notice.Label=="防御拒答" || notice.Label=="安全回退" || notice.Label=="回退模型"))check.Excluded=true;
                    if(!check.Analysis)continue;
                    void Rate(Checkup target,Sample sample) {
                        var row=sample.Last;
                        target.Id=Hash(sample.Key);
                        target.Group=Hash(string.Join("\n",row.Source,row.Provider,row.Model,row.Evidence,row.Mode,row.Tier,row.Billing,sample.Context));
                        Calibration.Apply(target,history[target.Group]);
                    }
                    Rate(check,s);
                    if(corrections.TryGetValue(group.Key,out var followups) && followups.Length>=2) {
                        // Freeze each threshold at the time of its own response.
                        var cursor=check;
                        foreach(var prior in recent.Skip(1).Take(2)) {
                            cursor=cursor.Previous=new Checkup{At=prior.At,Run=prior.Key,Complete=prior.Complete,Analysis=true,
                                Conflict=prior.Conflict,Excluded=prior.Redirected || prior.Last.Restricted};
                            Rate(cursor,prior);
                        }
                    }
                    if(corrections.TryGetValue(group.Key,out var times))
                        check.Corrections=times.Count(t=>t>s.At && t-s.At<=TimeSpan.FromMinutes(10) ||
                            recent.Length>1 && s.Cohort==recent[1].Cohort && t>recent[1].At &&
                            t-recent[1].At<=TimeSpan.FromMinutes(10) && t<s.At);
                    var signals=data.Signals(r);
                    if(check.Corrections>0)check.Reported=signals&(Signal.Instruction|Signal.Incomplete|Signal.Context);
                    // Include the preceding response only within a short, comparable run.
                    var actions=recent.Take(2).TakeWhile(x=>x.Cohort==s.Cohort && x.Mode==s.Mode &&
                        !x.Redirected && !x.Last.Restricted && !ModelEvidence.Conflicting(book,x.Last,data.At) && s.At-x.At<=TimeSpan.FromMinutes(10))
                        .SelectMany(x=>outcomes[x.Key]).OrderByDescending(o=>o.At).ToArray();
                    check.Results=actions.Length;
                    check.Failures=actions.Count(o=>o.Error);
                    foreach(var set in actions.GroupBy(o=>o.Family)) {
                        var failures=set.TakeWhile(o=>o.Error).Count();
                        if(set.Key=="instruction" || set.Key=="context" || set.Key=="incomplete") {
                            if(failures>0)check.Reported|=set.Key=="context"?Signal.Context:set.Key=="instruction"?Signal.Instruction:Signal.Incomplete;
                        }else {
                            if(set.Key!="")check.ValidationFails+=failures;
                            if(failures>=2)check.Repeated=true;
                        }
                    }
                    if(check.BlockInference || !s.Comparable)continue;
                    if(s.FirstMs>0 || s.Throughput>0) {
                        var peersTimed=recent.Skip(1).Where(x=>x.At<s.At && x.Complete && x.Comparable &&
                            x.Cohort==s.Cohort && x.Mode==s.Mode).Take(20).ToArray();
                        var delays=peersTimed.Where(x=>x.FirstMs>0).Select(x=>x.FirstMs).OrderBy(x=>x).ToArray();
                        if(s.FirstMs>0 && delays.Length>=5) {
                            check.MedianMs=delays[(delays.Length-1)/2]/2.0+delays[delays.Length/2]/2.0;
                            check.Slower=s.FirstMs>=3000 && s.FirstMs>=3.0*check.MedianMs;
                        }
                        var rates=peersTimed.Where(x=>x.Throughput>0).Select(x=>x.Throughput).OrderBy(x=>x).ToArray();
                        if(s.Throughput>0 && rates.Length>=5) {
                            check.MedianRate=(rates[(rates.Length-1)/2]+rates[rates.Length/2])/2;
                            check.Slower|=s.Throughput*3<=check.MedianRate;
                        }
                    }
                    if(s.Known && s.Output>0 && groups.TryGetValue(s.Cohort,out var peers)) {
                        var prior=peers.Where(x=>x.At<s.At && x.Mode==s.Mode).OrderByDescending(x=>x.At).Take(20).ToArray();
                        check.Baseline=prior.Length;
                        if(prior.Length>=5) {
                            check.Median=Median(prior);
                            check.Lower=check.Median>=1024 && s.Reasoning<=check.Median*check.Threshold;
                        }
                    }
                }
            }
        }
    }
}
