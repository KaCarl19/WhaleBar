using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using static WhaleBar.Ocean;

namespace WhaleBar {
    sealed partial class Float {
        sealed class ReviewCard {
            public Checkup Check;
            public string Summary,Raw,Conversation;
            public bool CanVote;
        }
        ReviewCard card;
        readonly Dictionary<string,ReviewCard> visibleCards=new Dictionary<string,ReviewCard>();
        int sheet;
        Checkup CheckFor(Receipt r)=>r!=null && data.Checks.TryGetValue(r.Conversation,out var c) && c.Run==r.RunKey?c:null;
        Color CheckTone(Checkup c) {
            if(c==null)return Sub;
            if(c.Conflict || c.Route!=null || c.Excluded)return Gold;
            if(!prefs.Analyze || c.BlockInference || c.Vote==2 || c.Vote==4)return Sub;
            return c.Concern || c.Lower || c.Slower?Gold:c.Comparable && c.Baseline>=5?Aqua:Sub;
        }
        ModeAdvice ModeFor(Receipt r,Signal task,Guide.Advice past) {
            var a=ModeAdvice.Get(r,task,past);
            var c=CheckFor(r);
            if(c==null || !prefs.Analyze || !c.Analysis || task==Signal.None || (task&Signal.Stop)!=0)return a;
            bool uncertain=c.Conflict || c.Route!=null || c.Excluded;
            if(uncertain || c.Concern) {
                string reason=uncertain?"先核对路由或回退记录":"先复查失败或纠错的步骤";
                a.Workflow=a.Persist="不开";
                a.WorkflowWhy=a.PersistWhy=reason;
                if(a.Speed!="待核实"){a.Speed="标准";a.SpeedWhy=reason;}
                if(uncertain){a.Effort="待判断";a.Reason=reason;}
                else if((task&Signal.Budget)==0){a.Effort="较高";a.Reason=reason;}
            }else if(c.Vote==4 && (task&(Signal.Correct|Signal.Complex|Signal.Long|Signal.Parallel))==0) {
                a.Effort="较低";a.Reason="任务变简单";
            }
            return a;
        }
        ReviewCard MakeCard(Receipt r,Checkup c,string raw) {
            if(visibleCards.TryGetValue(r.Conversation,out var saved) && saved.Check==c && saved.Raw==raw)return saved;
            var alert=Alert(r.Conversation);
            string state=L.T(c.State(alert));
            bool analyze=prefs.Analyze && c.Analysis;
            var lines=new List<string>{data.Title(r.Conversation),
                L.T(r.Evidence)+"  "+r.Model.Or(L.T("模型未知"))+"  ·  "+LevelName(r.Level)};
            if(analyze) {
                lines.Add(state);
                if(alert!=null && alert.At>=c.At)lines.Add(alert.Detail);
                if(!c.BlockInference) {
                    if(c.Results>0)lines.Add(L.T("近期检查失败")+"  "+c.Failures+" / "+c.Results+
                        (c.ValidationFails>0?"  ·  "+L.T("验证未通过")+" "+c.ValidationFails:""));
                    if(c.Corrections>0)lines.Add(L.T("纠错反馈")+"  "+c.Corrections);
                    if((c.Reported&Signal.Instruction)!=0)lines.Add(L.T("未遵循要求"));
                    if((c.Reported&Signal.Incomplete)!=0)lines.Add(L.T("任务未完成"));
                    if((c.Reported&Signal.Context)!=0)lines.Add(L.T("可能遗漏上下文"));
                    if(c.Comparable) {
                        lines.Add(L.T("本轮推理")+"  "+c.Reasoning.ToString("N0")+" tk  ·  "+L.T("可比样本")+" "+c.Baseline);
                        if(c.Baseline>=5)lines.Add(L.T("同档中位数")+"  "+c.Median.ToString("N0")+" tk"+
                            (c.Median==0?"":"  ("+((double)c.Reasoning/c.Median-1).ToString("+0%;-0%;0%")+")"));
                    }
                    if(c.FirstMs>0)lines.Add(L.T("首字延迟")+"  "+c.FirstMs+" ms"+
                        (c.MedianMs>0?"  ·  "+L.T("同档中位数")+" "+c.MedianMs.ToString("0.#")+" ms":""));
                    if(c.Throughput>0)lines.Add(L.T("生成速度")+"  "+c.Throughput.ToString("0.#")+" tk/s"+
                        (c.MedianRate>0?"  ·  "+L.T("同档中位数")+" "+c.MedianRate.ToString("0.#")+" tk/s":""));
                    if(c.Lower || c.Slower || c.Concern)lines.Add(L.T("任务难度、网络和环境也会影响结果。"));
                }
                var a=ModeFor(r,TaskFor(r),AdviceFor(r));
                if(TaskFor(r)!=Signal.None)lines.Add(L.T("下次建议")+"  ·  "+LevelName(a.Effort)+"\n"+L.T(a.Reason));
                else if(c.Concern)lines.Add(L.T("先复查失败或纠错的步骤"));
            }
            lines.Add(L.T("路由核对")+"  ·  "+L.T(c.RouteStatus(r)));
            if(c.Route!=null)lines.Add(TimeBJ(c.Route.At)+"  "+c.Route.Text);
            if(r.TurnIndex>0)lines.Add(L.T("轮次")+"  "+r.TurnIndex);
            if(r.Ultracode.HasValue)lines.Add("Ultracode  "+(r.Ultracode.Value?"ON":"OFF"));
            if(r.Persistent.HasValue)lines.Add(L.T("持续模式")+"  "+(r.Persistent.Value?"ON":"OFF"));
            void Add(string key,string value){if(value!="")lines.Add(L.T(key)+"  "+value);}
            Add("配置",r.Configured);
            if(r.Evidence!="仅请求")Add("请求",r.Requested);
            if(r.Evidence!="日志")Add("日志",r.Reported);
            Add("上游服务",c.Upstream);Add("上游型号",c.UpstreamModel);Add("上游 ID",c.UpstreamId);
            lines.Add(L.T("平台未公开的后端无法核实。"));
            return visibleCards[r.Conversation]=new ReviewCard{Check=c,Conversation=r.Conversation,Raw=raw,Summary=string.Join("\n",lines),
                CanVote=analyze && !c.BlockInference && (alert==null || alert.At<c.At || alert.Label=="疑似降智")};
        }
        void SetSheet(int index,string text) {
            sheet=index;infoLines=text.Trim().Replace("\r","").Split('\n');
            infoHeights=null;infoScroll=infoLimit=0;infoAt=prefs.Motion?Seconds:-1;
            Invalidate();
        }
        void DrawCardTabs(Graphics g,int x,int width) {
            int count=card.CanVote?3:2;
            int step=(width-49)/count;
            string[] names={L.T("状态"),L.T("详情"),L.T("反馈")};
            for(int i=0;i<count;i++) {
                int index=i;
                ButtonAt(g,names[i],x+7+step*i,7,step-2,26,()=>{
                    SetSheet(index,index==1?card.Raw:card.Summary);StartFrames();
                },on:sheet==index);
            }
        }
        internal static bool VoteStillApplies(Checkup displayed,Checkup latest,Notice alert) =>
            latest!=null && !latest.BlockInference && !latest.VoteFor.BlockInference &&
            displayed.Run==latest.Run && displayed.Group==latest.Group &&
            displayed.VoteFor.Id==latest.VoteFor.Id && displayed.VoteFor.Group==latest.VoteFor.Group &&
            (alert==null || alert.At<latest.At || alert.Label=="疑似降智");
        internal static bool CanUndoPrevious(Checkup displayed,Checkup latest,Checkup target,int choice,Notice alert) =>
            latest?.DismissedTarget!=null && !latest.BlockInference && !latest.DismissedTarget.BlockInference &&
            displayed.Run==latest.Run && displayed.Group==latest.Group &&
            target.Id==latest.DismissedTarget.Id && target.Group==latest.DismissedTarget.Group &&
            latest.DismissedTarget.Vote==choice && (alert==null || alert.At<latest.At);
        void DrawVotes(Graphics g,int x,int width) {
            var opened=card;
            var check=opened.Check.VoteFor;
            int current=prefs.Reviews.FirstOrDefault(v=>v.Id==check.Id)?.Choice??0;
            string[] options={L.T("判断正确"),L.T("误报"),L.T("确实变差"),L.T("任务变简单")};
            int step=Math.Min(44,(H-150)/4);
            void Submit(Checkup target,int choice,bool undoOnly=false) {
                if(card!=opened || !prefs.Analyze || !data.Checks.TryGetValue(opened.Conversation,out var fresh)) {
                    DismissInfo();return;
                }
                var alert=Alert(opened.Conversation);
                bool undo=CanUndoPrevious(opened.Check,fresh,target,choice,alert) &&
                    prefs.Reviews.Any(v=>v.Id==target.Id && v.Choice==choice);
                if(!undo && (undoOnly || !VoteStillApplies(opened.Check,fresh,alert))) {
                    DismissInfo();return;
                }
                prefs.Reviews=Calibration.Toggle(prefs.Reviews,undo?fresh.DismissedTarget:fresh.VoteFor,choice,DateTime.UtcNow);
                Save();Tick();Invalidate();
            }
            for(int i=0;i<options.Length;i++) {
                int choice=i+1;
                ButtonAt(g,options[i],x+14,InfoTop+i*step,width-28,step-6,()=>Submit(check,choice),on:current==choice);
            }
            int y=InfoTop+4*step;
            string prompt=opened.Check.FeedbackTarget==null?L.T("再次点击可撤销"):
                L.T("反馈对象为上一轮")+" · "+TimeBJ(check.At);
            Label(g,prompt,x+12,y,width-24,23,12,Sub,false,1);
            var previous=opened.Check.DismissedTarget;
            if(previous!=null && prefs.Reviews.Any(v=>v.Id==previous.Id && v.Choice==previous.Vote))
                ButtonAt(g,L.T("撤销上一轮反馈")+" · "+TimeBJ(previous.At),x+14,y+49,width-28,26,
                    ()=>Submit(previous,previous.Vote,true));
            Label(g,L.T("历史反馈")+" "+check.Reviews+"  ·  "+L.T("低推理阈值")+" "+check.Threshold.ToString("0%"),
                x+8,y+24,width-16,23,11.5f,Sub,false,1);
        }
    }
}
