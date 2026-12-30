using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using Obj=System.Collections.Generic.Dictionary<string,object>;

namespace WhaleBar {
    [Flags] enum Signal {
        None=0, Simple=1, Complex=2, Parallel=4, Verify=8, Long=16, Urgent=32, Budget=64, Stop=128,
        Correct=256, Background=512, Follow=1024, Chat=2048, NoParallel=4096, NoFast=8192,
        Instruction=16384, Context=32768, Incomplete=65536
    }

    // Discard text at ingestion. A timeline contains only timestamps and a small bit mask.
    sealed class IntentLog {
        // Only built-in patterns go in this cache. Message content is never retained here.
        static readonly System.Collections.Concurrent.ConcurrentDictionary<string,Regex> rules=
            new System.Collections.Concurrent.ConcurrentDictionary<string,Regex>();
        readonly Dictionary<string,SortedDictionary<DateTime,Signal>> history=new Dictionary<string,SortedDictionary<DateTime,Signal>>();
        // Separate coarse task categories from the three recent suggestion messages.
        readonly Dictionary<string,SortedList<DateTime,int>> categories=new Dictionary<string,SortedList<DateTime,int>>();
        public bool Enabled=true;
        internal int Category(string key,DateTime at) {
            if(!Enabled || !categories.TryGetValue(key,out var list))return 0;
            // Resolve follow-ups by event time, even when files were read newest first.
            for(int i=list.Count-1;i>=0;i--)if(list.Keys[i]<=at) {
                if(at-list.Keys[i]>TimeSpan.FromMinutes(30))return 0;
                if(list.Values[i]>=0)return list.Values[i];
                at=list.Keys[i];
            }
            return 0;
        }
        public static string Text(object content) {
            if(content is string simple)return simple;
            if(!(content is object[] parts))return "";
            var b=new StringBuilder();
            foreach(var part in parts.OfType<Obj>()) {
                if(part.Str("type")!="text" && part.Str("type")!="input_text" && part.Str("type")!="Text")continue;
                if(part.TryGetValue("text",out var raw) && raw is string t)b.AppendLine(t);
                if(b.Length>=8000)break;
            }
            return b.ToString();
        }
        public static Signal Classify(string text) {
            if(string.IsNullOrWhiteSpace(text))return Signal.None;
            if(text.Length>8000)text=text.Substring(0,4000)+"\n"+text.Substring(text.Length-4000);
            text=text.TrimStart();
            if(text.StartsWith("# AGENTS.md",StringComparison.OrdinalIgnoreCase) ||
               text.StartsWith("<environment_context>") || text.StartsWith("<permissions instructions>") ||
               text.StartsWith("<turn_aborted>") || text.StartsWith("<subagent_notification>") ||
               text.StartsWith("Delegated task finished."))return Signal.None;
            string s=Regex.Replace(text,@"(?s:\x60\x60\x60.*?(?:\x60\x60\x60|\z)|<system-reminder>.*?</system-reminder>)|(?m:^[ \t]*>[^\r\n]*)"," ").Trim().ToLowerInvariant();
            if(s=="")return Signal.None;
            bool Has(string pattern)=>rules.GetOrAdd(pattern,key=>new Regex(key,RegexOptions.CultureInvariant,TimeSpan.FromMilliseconds(60))).IsMatch(s);
            Signal f=Signal.Chat;
            if(Has(@"简单|翻译|润色|改个|改名|只改|看一下|解释|总结|什么意思|简短|一句话|只回答|\b(translate|rename|summarize|explain|typo)\b"))f|=Signal.Simple;
            if(Has(@"重构|架构|迁移|根因|疑难|并发|跨模块|排查|调试|回归|审计|设计方案|端到端|性能优化|兼容性|\b(debug|refactor|architecture|migration|regression|audit|root cause)\b"))f|=Signal.Complex;
            if(Has(@"多模块|多个模块|所有模块|所有平台|逐个|分别检查|批量|并行|并发审查|多代理|多智能体|每个文件|所有文件|全仓|全库|全项目|\b(parallel|independent tasks|batch|all files|each module|every endpoint)\b"))f|=Signal.Parallel;
            if(Has(@"验证|自检|校验|测试|验收|通过|跑通|成功为止|全部完成|达标|绿灯|修复完成|输出报告|\b(test[s]?|verify|validate|benchmark|until passing|acceptance)\b"))f|=Signal.Verify;
            if(Has(@"持续监[测控看]|一直|直到|为止|每隔|长时间|持续跟进|持续运行|跑完|完整实现|做完|全流程|先.{1,70}再.{1,70}(最后|然后)|\b(until|overnight|keep working|end to end|monitor continuously)\b"))f|=Signal.Long;
            if(Has(@"急用|赶时间|很急|马上给|立即回复|尽快|越快越好|加急|等着用|低延迟|现场调试|实时调试|\b(urgent|asap|low latency|live debugging|right now)\b"))f|=Signal.Urgent;
            if(Has(@"节省|省点|省钱|省额度|省.{0,4}token|预算有限|成本优先|免费|(不|别|禁止).{0,6}(花费|花钱|花点|收费|付费|额外|扣点)|\b(no extra|free only|save tokens|budget|low cost)\b"))f|=Signal.Budget;
            if(Has(@"先停|暂停|停下|停止执行|等我|先问我|先别|我确认|需要确认|不要继续|别继续|不[用要]持续|不允许自动|逐步确认|只给方案|只分析|先讨论|\b(stop now|wait for|ask me|pause|do not continue)\b"))f|=Signal.Stop;
            if(Has(@"还是不|又错|没解决|未解决|返工|重做|又失败|仍然|再检查|上次.{0,10}不对|不符合|还没修好|\b(still broken|try again|incorrect|regressed|didn't work)\b"))f|=Signal.Correct;
            if(Has(@"沒按要求|没按要求|没有按照|未按要求|忽略了我的|指示を無視|지시를 무시|\b(ignored my instructions|didn't follow my instructions)\b"))f|=Signal.Correct|Signal.Instruction;
            if(Has(@"又忘了|忘记了之前|忘了前面|忘了剛才|前の指示を忘|이전 지시를 잊|\b(you forgot|lost the context)\b"))f|=Signal.Correct|Signal.Context;
            if(Has(@"又漏了|还没做完|还有.+没做|漏掉了|漏れています|빠뜨렸|아직 끝나지|\b(you missed|you skipped|still incomplete)\b"))f|=Signal.Correct|Signal.Incomplete;
            if(Has(@"后台|无人值守|睡觉|不着急|不急|慢慢|明天再看|挂着|\b(background|overnight|no rush)\b"))f|=Signal.Background;
            if(Has(@"^(好[的吧]?|按你|按上|照着|就这样|接着|继续|可以[了，。 ]|那就|再来|然后|还有|go ahead|keep going|continue|yes\b)"))f|=Signal.Follow;
            if(Has(@"(不要|不用|别|禁止|不允许|关闭).{0,6}(持续模式|持久模式|persistent)|no persistent|disable persistent"))f|=Signal.Stop;
            if(Has(@"(不要|不用|别|禁止|不允许).{0,6}(并行|子代理|多代理|ultracode)|串行|single agent|no (subagents|parallel)"))f|=Signal.NoParallel;
            if(Has(@"(不要|不用|别|禁止|关闭|不允许).{0,6}(fast|快速|加速)|no fast|disable fast"))f|=Signal.NoFast;
            if(Has(@"[\u3040-\u30ff\uac00-\ud7a3\u3400-\u9fff]")) {
                if(Has(@"簡單|翻譯|潤色|解釋|總結|簡短|翻訳|要約|説明|誤字|簡単|번역|요약|설명|오타|간단"))f|=Signal.Simple;
                if(Has(@"重構|架構|遷移|除錯|審計|設計方案|相容性|リファクタ|デバッグ|移行|原因調査|設計|리팩터|리팩토|디버깅|마이그레이션|원인 분석|설계"))f|=Signal.Complex;
                if(Has(@"多個模組|所有模組|所有檔案|每個檔案|批次|並行|平行處理|並列|全ファイル|全モジュール|一括|병렬|모든 (파일|모듈)|일괄"))f|=Signal.Parallel;
                if(Has(@"驗證|檢查|測試|驗收|通過|テスト|検証|合格|테스트|검증|통과"))f|=Signal.Verify;
                if(Has(@"持續|為止|長時間|継続|まで続|するまで|常時監視|계속|할 때까지|지속적으로"))f|=Signal.Long;
                if(Has(@"盡快|趕時間|低延遲|至急|急いで|今すぐ|긴급|급해|지금 바로|최대한 빨리"))f|=Signal.Urgent;
                if(Has(@"節省|省額度|省錢|預算|免費|不要.{0,5}(額外|付費)|節約|予算|追加(料金|費用).{0,6}(不要|なし|禁止|避け)|예산|절약|추가 (비용|요금).{0,5}(없이|금지|안 돼)"))f|=Signal.Budget;
                if(Has(@"暫停|等我確認|先別|不要繼續|不[用要]持續|停止|一旦止|確認を待|中断|中止|멈춰|중지|중단|확인을 기다|계속하지 마"))f|=Signal.Stop;
                if(Has(@"還是不|又錯|沒解決|重做|再檢查|やり直|直っていない|再確認|다시 확인|아직도|다시 해"))f|=Signal.Correct;
                if(Has(@"背景執行|不著急|急がない|バックグラウンド|백그라운드|천천히"))f|=Signal.Background;
                if(Has(@"^(繼續|接著|還有|続けて|そのまま|はい|계속|이어서|좋아)"))f|=Signal.Follow;
                const string off=@"(.{0,9}(不要|禁止|しない|使わな|オフ|無効|금지|하지 마|끄기|꺼 줘|비활성))";
                if(Has(@"(不要|不用|禁止|關閉).{0,6}(並行|平行處理|子代理|ultracode)|(並列|병렬|ultracode)"+off))f|=Signal.NoParallel;
                if(Has(@"(不要|不用|禁止|關閉).{0,6}(快速|加速|fast)|(高速モード|빠른 모드|fast)"+off))f|=Signal.NoFast;
                if(Has(@"(継続モード|지속 모드|persistent)"+off))f|=Signal.Stop;
            }
            return f;
        }
        public void Add(string key,DateTime at,Signal flags) {
            if(!Enabled || flags==Signal.None)return;
            if(!history.TryGetValue(key,out var list))history[key]=list=new SortedDictionary<DateTime,Signal>();
            if(!categories.TryGetValue(key,out var kinds))categories[key]=kinds=new SortedList<DateTime,int>();
            const Signal task=Signal.Simple|Signal.Complex|Signal.Parallel|Signal.Verify|Signal.Long;
            int band=(int)(flags&task);
            if(band==0 && (flags&(Signal.Follow|Signal.Correct))!=0)band=-1;
            kinds[at]=band;
            while(kinds.Count>128)kinds.RemoveAt(0);
            list[at]=flags;
            while(list.Count>3)list.Remove(list.First().Key);
        }
        public bool Message(string key,DateTime at,object content,DateTime? replace=null,bool assignment=false) {
            if(!Enabled)return false;
            try{
                var flags=Classify(Text(content));
                if(assignment)flags&=~(Signal.Correct|Signal.Follow|Signal.Context|Signal.Incomplete|Signal.Instruction);
                if(flags==Signal.None)return false;
                if(replace.HasValue && history.TryGetValue(key,out var list)) {
                    list.Remove(replace.Value);
                    if(categories.TryGetValue(key,out var values))values.Remove(replace.Value);
                }
                Add(key,at,flags);
                return true;
            }catch(RegexMatchTimeoutException){return false;}
        }
        internal IEnumerable<KeyValuePair<string,DateTime[]>> Corrections(DateTime now) {
            if(!Enabled)yield break;
            foreach(var pair in history) {
                var times=pair.Value.Where(x=>x.Key<=now && x.Key>now.AddMinutes(-30) && (x.Value&Signal.Correct)!=0)
                    .Select(x=>x.Key).ToArray();
                if(times.Length>=1)yield return new KeyValuePair<string,DateTime[]>(pair.Key,times);
            }
        }
        public Dictionary<string,Signal> Snapshot(DateTime now) {
            var result=new Dictionary<string,Signal>();
            foreach(var pair in history.ToArray()) {
                var list=pair.Value;
                while(list.Count>0 && list.First().Key<=now.AddHours(-6))list.Remove(list.First().Key);
                if(list.Count==0){history.Remove(pair.Key);categories.Remove(pair.Key);continue;}
                var kinds=categories[pair.Key];
                while(kinds.Count>0 && kinds.Keys[0]<=now.AddHours(-6))kinds.RemoveAt(0);
                var latest=list.Last();
                var flags=latest.Value;
                foreach(var earlier in list.Take(list.Count-1)) {
                    if(latest.Key-earlier.Key>TimeSpan.FromMinutes(30))continue;
                    if((flags&(Signal.Follow|Signal.Correct))!=0 && (flags&Signal.Simple)==0)
                        flags|=earlier.Value&(Signal.Complex|Signal.Parallel|Signal.Verify|Signal.Long|Signal.Background|Signal.NoParallel);
                    flags|=earlier.Value&(Signal.Budget|Signal.NoFast);
                }
                result[pair.Key]=flags;
            }
            return result;
        }
    }

    sealed class ModeAdvice {
        public string Effort,Reason,Workflow,WorkflowWhy,Persist,PersistWhy,Speed,SpeedWhy,Profile;
        public static ModeAdvice Get(Receipt r,Signal f,Guide.Advice past) {
            bool Any(Signal bits)=>(f&bits)!=0;
            bool stop=Any(Signal.Stop),simple=Any(Signal.Simple) && !Any(Signal.Correct|Signal.Complex|Signal.Parallel|Signal.Long);
            bool parallel=Any(Signal.Parallel) && !Any(Signal.NoParallel) && !stop;
            bool loop=!stop && Any(Signal.Long) && Any(Signal.Verify);
            bool hard=Any(Signal.Complex|Signal.Correct) || parallel || loop;
            bool rush=Any(Signal.Urgent) && !Any(Signal.NoFast|Signal.Budget|Signal.Background) && !stop;
            bool claude=r.Source=="Claude";
            var result=new ModeAdvice {
                Profile=stop?"需要确认":Any(Signal.Correct)?"返工排查":parallel?"可拆分任务":loop?"长程验证":
                    hard?"复杂任务":simple?"轻量任务":Any(Signal.Urgent)?"交互优先":"常规对话",
                Effort=hard?"较高":simple?"较低":"中等",
                Reason=Any(Signal.Correct)?"出现纠错反馈，优先定位原因":hard?"涉及多步推理或交叉验证":
                    simple?"任务范围较小，可先用轻量档":"暂未识别出需要深度推理的步骤",
                Workflow=parallel?(Any(Signal.Budget)?"先核预算":"适合"):"不开",
                WorkflowWhy=Any(Signal.NoParallel)?"已要求限制并行":stop?"先等你确认":parallel?"多项工作可拆分，注意额外消耗":"未见可分开处理的大批任务",
                Persist=loop?(Any(Signal.Budget)?"先设上限":"适合"):"不开",
                PersistWhy=stop?"你要求暂停或逐步确认":loop?"有持续任务和完成条件，建议设上限":
                    Any(Signal.Long)?"先明确验收条件和停止点":"单轮处理即可，避免无效循环",
                Speed=rush?"可考虑":"标准",
                SpeedWhy=Any(Signal.NoFast|Signal.Budget)?"按你的用量约束优先节省额度":
                    Any(Signal.Background)?"后台工作对响应延迟不敏感":rush?"有明确时限，先确认加速费用":"未见紧迫时限，保留标准速度"
            };
            if(past.Eligible && past.Next.StartsWith("可试 ") && !Any(Signal.Correct) && !hard) {
                result.Effort=past.Next.Substring(3);
                result.Reason=past.History;
            }
            if(rush && past.FastSlower) {
                result.Speed="标准";result.SpeedWhy="同条件样本中 Fast 首字未更快";
            }
            if(claude && rush && !past.FastSlower) {
                result.Speed="先确认";
                result.SpeedWhy="Claude 订阅加速使用额外积分";
            }
            if(r.Source!="Codex" && !claude && r.Provider!="openai" && r.Provider!="anthropic"){
                result.Speed="待核实";result.SpeedWhy="未确认该平台支持相同加速档";
            }
            if(f==Signal.None) {
                result.Profile="缺少对话信号";
                result.Effort=past.Eligible?past.Next:"待判断";
                result.Workflow=result.Persist=result.Speed="待判断";
                result.Reason=result.WorkflowWhy=result.PersistWhy=result.SpeedWhy="暂无可用的用户任务记录";
            }
            return result;
        }
        public static string SpeedCost(Receipt r) {
            if(r.Source=="Codex" && r.Billing=="subscription" && (r.Model=="gpt-6.3-astra" || r.Model=="gpt-6.2-sol"))
                return "Fast 公开基准约 2 倍标准用量。Business 在 2026-12-31 前有例外，实际以账号为准。";
            if(r.Source=="Claude")return "Claude 订阅 Fast 会消耗额外积分，支持范围取决于模型和账户。";
            return "加速费用和可用性请以实际平台及套餐为准。";
        }
    }
}
