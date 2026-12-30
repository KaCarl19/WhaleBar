using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using static WhaleBar.Ocean;

namespace WhaleBar {
    // Hints affect advice only. They never become observations, ratings, or saved preferences.
    sealed class TaskChoices {
        readonly Dictionary<string,Tuple<string,Signal>> choices=new Dictionary<string,Tuple<string,Signal>>();
        public void Set(Receipt r,Signal flags) {
            if(flags==Signal.None)choices.Remove(r.Conversation);
            else choices[r.Conversation]=Tuple.Create(r.RunKey,flags);
        }
        public Signal For(Receipt r)=>r!=null && choices.TryGetValue(r.Conversation,out var v) && v.Item1==r.RunKey?v.Item2:Signal.None;
        public void Clear()=>choices.Clear();
        public void Update(Snapshot snapshot) {
            if(choices.Count==0)return;
            foreach(string key in choices.Keys.ToArray()) {
                var latest=snapshot.Rows.FirstOrDefault(r=>r.Conversation==key && r.At<=snapshot.At);
                if(For(latest)==Signal.None || snapshot.Signals(latest)!=Signal.None)choices.Remove(key);
            }
        }
    }
    sealed partial class Float {
        readonly TaskChoices tasks=new TaskChoices();
        Signal TaskFor(Receipt r) {
            if(!prefs.Analyze || r==null)return Signal.None;
            Signal measured=data.Signals(r);
            if(measured!=Signal.None)return measured;
            var choice=tasks.For(r);
            if(choice!=Signal.None)return choice;
            var c=CheckFor(r);
            return c!=null && c.Concern && c.ValidationFails>=2?Signal.Verify|Signal.Correct:Signal.None;
        }
        string MissingTask(Receipt r) {
            if(data.Busy)return L.T("正在读取本地任务");
            if(r.Source==r.Provider)return L.T("这条回执没有任务标签");
            if(!prefs.Native)return L.T("本机自动接入已关闭");
            if(r.Source=="Claude" && r.Session.Contains("/"))return L.T("未找到独立的子任务说明");
            if(r.Source=="Codex" || r.Source=="Claude" || r.Source=="Gemini CLI" || r.Source=="Qwen Code" || r.Source=="Pi" || r.Source=="omp" || r.Source=="OpenClaw")
                return L.T("近 6 小时未读到用户消息");
            return L.T("此来源暂未提供任务信息");
        }
        void SetTask(Receipt r,Signal choice) {
            tasks.Set(r,choice);
            OpenPage(choice==Signal.None?-1:1);
            Invalidate();
        }
        void TaskPicker(Graphics g,Receipt r,Guide.Advice history) {
            ThreadTitle(g,r,L.T("切换会话"));
            Box(g,12,148,W-24,53,10,Sea);
            Label(g,MissingTask(r),23,151,310,24,13,Ocean.Text,true);
            string help=r.Source==r.Provider?L.T("可让 API 随回执发送 task_signals"):L.T("可先选任务类型，收到消息后自动更新");
            Label(g,help,23,174,310,21,11.5f,Sub);
            Link(12,148,W-24,53,help+"\n"+L.T("任务选择仅用于本轮建议，不保存、不切换模型。"));
            Label(g,L.T("这轮要做什么？"),16,205,185,25,12.5f,Ocean.Text,true);
            Label(g,L.T("仅本轮有效"),205,205,132,25,11.5f,Sub,false,2);
            ButtonAt(g,L.T("翻译或小改"),14,235,159,38,()=>SetTask(r,Signal.Simple));
            ButtonAt(g,L.T("排查或设计"),182,235,159,38,()=>SetTask(r,Signal.Complex));
            ButtonAt(g,L.T("多项并行"),14,281,159,38,()=>SetTask(r,Signal.Parallel|Signal.Verify));
            ButtonAt(g,L.T("持续验证"),182,281,159,38,()=>SetTask(r,Signal.Long|Signal.Verify));
            LineAt(g,Footer,W);
            bool setup=prefs.Native || r.Source==r.Provider;
            string action=setup?L.T("查看接入"):L.T("打开设置");
            Label(g,action+"  ›",16,Footer+6,133,31,12,Aqua);
            Link(10,Footer+3,140,37,action,()=>{if(setup)OpenPane(Pane.Connect);else Go(5);});
            string label=history.Eligible?L.T("历史参考 · ")+LevelName(history.Next):L.T("查看用量  ›");
            Label(g,label,146,Footer+6,192,31,12,Aqua,false,2);
            Link(151,Footer+3,193,37,EffortTip(r),()=>Go(1));
        }
    }
}
