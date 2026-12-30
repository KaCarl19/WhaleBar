using System;
using System.Linq;
using System.Drawing;
using static WhaleBar.Ocean;

namespace WhaleBar {
    sealed partial class Float {
        static readonly string[] levels={"none","minimal","low","medium","high","xhigh","max","ultra"};
        static readonly string[] friendly={"关闭","极低","低","中","高","超高","最高","极致"};
        internal static string LevelName(string level) {
            if(level.StartsWith("沿用 ") || level.StartsWith("可试 "))return L.T(level.Substring(0,3))+LevelName(level.Substring(3));
            int i=Array.IndexOf(levels,level.TrimEnd('*'));
            if(level=="persistent")return L.T("持续");
            if(i>=0)return L.T(friendly[i])+(level.EndsWith("*")?"*":"");
            switch(level) {
                case "较高":case "较低":case "中等":case "待判断":case "暂不推荐":case "等待回执":case "未标档":
                    return L.T(level);
                default:return level;
            }
        }
        int metric;
        string compareKey="";
        IGrouping<string,Comparison>[] models=Array.Empty<IGrouping<string,Comparison>>();
        Comparison[] levelsShown=Array.Empty<Comparison>();
        static string ModelKey(Receipt r)=>string.Join("\n",r.Conversation,r.Provider,r.Unit,r.Model,r.Evidence,r.Tier,r.Billing);
        void PrepareComparison() {
            models=comparisons.GroupBy(c=>ModelKey(c.Sample)).OrderByDescending(x=>x.Max(c=>c.Sample.At)).ToArray();
            var set=models.FirstOrDefault(x=>x.Key==compareKey)??models.FirstOrDefault();
            levelsShown=set==null?Array.Empty<Comparison>():set.OrderBy(c=>{
                int index=Array.IndexOf(levels,c.Sample.Mode);
                return index<0?levels.Length:index;
            }).ToArray();
        }
        void ThreadTitle(Graphics g,Receipt r,string right) {
            float over=RowGlow(g,"threadHeader",10,114,W-20,30);
            Platforms.Draw(g,r,17,120-over,19);
            Label(g,data.Title(r.Conversation),44,114,167,30,13,Ocean.Text,true);
            Label(g,right+"  ›",232,114,107,30,11.5f,Aqua,false,2);
            var receipt=ReceiptHint(r);
            Link(10,114,W-20,30,receipt+L.T("\n点击切换会话"),()=>Go(0));
            InfoButton(g,220,129,receipt,"chat:"+r.Conversation);
        }
        void ComparePage(Graphics g) {
            var r=levelsShown.OrderByDescending(c=>c.Sample.At).First().Sample;
            int index=Array.FindIndex(models,m=>m.Key==ModelKey(r));
            bool latest=ModelKey(r)==ModelKey(focus[0]);
            ThreadTitle(g,r,L.T("切换会话"));
            pageLimit=(levelsShown.Length+CompareRows-1)/CompareRows;
            page=Math.Min(page,pageLimit-1);
            var past=AdviceFor(r);
            var mode=ModeAdvice.Get(r,TaskFor(r),past);
            string suggestion=mode.Effort;
            bool keep=suggestion.StartsWith("沿用 ") || suggestion=="较高" && r.Mode=="high" ||
                suggestion=="较低" && r.Mode=="low" || suggestion=="中等" && r.Mode=="medium";
            bool undecided=suggestion=="待判断" || suggestion=="暂不推荐";
            Box(g,12,146,W-24,51,10,Sea);
            string label=latest?L.T("当前"):L.T("历史");
            string next=!latest?L.T("历史记录"):undecided?L.T("暂无建议"):keep?L.T("保持当前档"):L.T("建议 ")+LevelName(suggestion);
            Label(g,label+" "+LevelName(r.Level)+"   →   "+next,21,147,199,26,13.5f,Ocean.Text,true);
            string model=CompactModel(r.Model).Or(L.T("型号未知"));
            string more=models.Length>1?"  "+(index+1)+"/"+models.Length+" ›":"";
            Label(g,L.T(r.Evidence)+"  "+model+(r.Tier=="fast"?" · Fast":"")+more,21,171,201,22,11.5f,models.Length>1?Aqua:Sub);
            Link(14,146,204,26,(latest?L.T(mode.Reason)+"\n":"")+EffortTip(r)+L.T("\n点击查看本会话建议"),()=>Go(2));
            Link(14,172,205,25,ReceiptHint(r)+(models.Length>1?L.T("\n点击切换型号或速度档"):""),models.Length>1?(Action)(()=>{
                compareKey=models[(index+1)%models.Length].Key;page=0;PrepareComparison();OpenPage(1);Invalidate();
            }):null);
            if(past.Eligible && latest) {
                for(int j=0;j<2;j++) {
                    bool good=j==0;
                    bool on=ratings.TryGetValue(past.Key,out var mark) && mark==good;
                    ButtonAt(g,good?L.T("够用"):L.T("返工"),225+j*55,158,49,27,()=>{
                        if(on)ratings.Remove(past.Key);else ratings[past.Key]=good;
                        data.Guide.Prune(ratings);Invalidate();
                    },L.T("评价这次结果，影响本会话的后续建议。再次点击撤销。\n")+EffortTip(r),on);
                }
            }else{
                Label(g,!latest?L.T("查看历史"):past.Pending?L.T("等待完成"):L.T("查看原因  ›"),221,157,111,28,12,Aqua,false,1);
                Link(220,148,121,47,EffortTip(r),()=>Go(2));
            }
            string[] choices={L.T("平均每次"),L.T("最近 1 分钟"),L.T("费用对照")};
            for(int i=0;i<3;i++){
                int choice=i;
                ButtonAt(g,choices[i],13+i*112,204,106,27,()=>{metric=choice;OpenPage(1);Invalidate();},
                    new[]{L.T("所选时段的输入与输出总量 ÷ 模型响应次数，一轮可有多次调用"),L.T("过去 60 秒的实际 Token 数"),L.T("过去 60 秒同笔实扣与标准价对照，点击各档查看时段合计")}[i],metric==i);
            }
            Label(g,L.T("思考档"),18,233,52,20,11,Sub);
            if(metric==2) {
                Label(g,L.T("实扣 / 分"),73,233,81,20,11,Sub,false,2);
                Label(g,L.T("标准 / 分"),160,233,91,20,11,Sub,false,2);
                Label(g,L.T("差距"),261,233,76,20,11,Sub,false,2);
            }else{
                Label(g,metric==0?L.T("模型响应次数"):L.T("过去 60 秒"),76,233,130,20,11,Sub);
                Label(g,metric==0?L.T("Token / 次"):L.T("Token / 分"),211,233,126,20,11,Sub,false,2);
            }
            double Value(Comparison c)=>metric==0?(double)c.Total/c.Count:c.Recent;
            double max=Math.Max(1,levelsShown.Max(Value));
            for(int i=page*CompareRows;i<Math.Min(levelsShown.Length,(page+1)*CompareRows);i++) {
                var c=levelsShown[i];var s=c.Sample;
                int row=i%CompareRows,y=252+row*29;
                float over=RowGlow(g,"compare"+row,11,y,W-22,28);
                Color color=s==r?Aqua:Ocean.Text;
                Label(g,LevelName(s.Level),18,y,56,27,12.5f,color,true);
                string tip=L.T("思考 ")+LevelName(s.Level)+"  ·  "+s.Model+"   "+s.Tier.Or(L.T("速度未知"))+"\n"+
                    c.Count+L.T(" 次响应   共 ")+c.Total.ToString("N0")+L.T(" Token   近 1 分钟 ")+c.Recent.ToString("N0")+
                    L.T("\n推理 ")+(c.KnownThinking>0?c.Reasoning.ToString("N0")+L.T("（有记录 ")+c.KnownThinking+L.T(" 次）"):L.T("未提供"))+
                    L.T("\n时段标准价 ")+(c.Rated>0?Price(c.Standard,s.Unit)+L.T("（有单价 ")+c.Rated+L.T(" 次）"):L.T("暂无"))+
                    (c.Pairs>0?L.T("\n可比 ")+c.Pairs+L.T(" 次，实扣 ")+Price(c.Actual,s.Unit)+L.T("，标准 ")+Price(c.Matched,s.Unit)+
                        L.T("\n差额 ")+(c.Actual<c.Matched?"−":"+")+Price(Math.Abs(c.Actual-c.Matched),s.Unit)+"  "+Percent(c.Delta.Value):L.T("\n没有同笔实扣可比"));
                if(metric==2) {
                    bool pair=c.RecentPairs>0;
                    Label(g,pair?Price(c.ActualSpeed,s.Unit):"—",65,y,89,27,11.5f,Ocean.Text,false,2);
                    Label(g,pair?Price(c.MatchedSpeed,s.Unit):c.RecentRated>0?Price(c.Speed,s.Unit):"—",158,y,93,27,11.5f,Sub,false,2);
                    decimal delta=pair?(c.ActualSpeed/c.MatchedSpeed-1)*100:0;
                    Label(g,pair?Percent(delta):c.Recent==0?L.T("暂无用量"):c.RecentRated>0?L.T("缺实扣"):L.T("不可比"),253,y,84,27,12,pair?delta>0?Gold:Aqua:Sub,true,2);
                    tip+=L.T("\n近 1 分钟可比 ")+c.RecentPairs+L.T(" 次，缺实扣或标准价时不计算差距");
                }else{
                    var id=ModelKey(s)+"/"+s.Level+"/"+metric;
                    double raw=Value(c);
                    double shown=Smooth("cmpNumber"+row,raw,id);
                    float width=(float)Smooth("cmpBar"+row,raw/max,id,.38,false,true);
                    int x=metric==0?133:77;
                    if(metric==0)Label(g,c.Count+(L.Code=="en"?"":L.T(" 次")),76,y,57,27,11.5f,Sub);
                    Box(g,x,y+11,248-x,6,3,Line);
                    if(width>0)Box(g,x,y+11-over,(248-x)*width,6+2*over,3,Blend(s==r?Aqua:Sub,Ocean.Text,over*.34f));
                    Label(g,shown<1000000?shown.ToString("N0"):Count((long)Math.Round(shown)),247,y,90,27,13,color,true,2,true);
                    if(metric==0)tip+=L.T("\n平均每次 ")+raw.ToString("N1")+L.T(" Token，含输入和输出");
                }
                Link(11,y,W-22,28,tip);
            }
            if(levelsShown.Length<CompareRows) {
                string hint=metric==2?L.T("仅对照同笔实扣和标准价，缺少数据时显示 —"):
                    levelsShown.Length==1?L.T("这条会话目前只记录到一个思考档"):past.Flag?L.T("这次推理用量偏高，建议结合结果判断"):L.T("同一会话和型号，条越短用量越少");
                Label(g,hint,13,Footer-30,W-26,28,11.5f,past.Flag?Gold:Sub,false,1);
                Link(12,Footer-30,W-24,27,EffortTip(r));
            }
            PageControls(g);
        }
        static string Percent(decimal n)=>n.ToString("+0.##;-0.##;0")+"%";
    }
}
