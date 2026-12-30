using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Web.Script.Serialization;
using Obj=System.Collections.Generic.Dictionary<string,object>;

namespace WhaleBar {
    // Notices are independent of token counts. A refusal can arrive with no usage.
    sealed class Notice {
        public DateTime At;
        public string Key,Label,Provider,Title;
        Func<string> description;
        public string Detail=>description();
        public static void Put(Dictionary<string,Notice> map,Receipt r,string label,Func<string> detail) {
            if(r.Session=="" || r.Provider=="" || map.TryGetValue(r.Conversation,out var prev) && prev.At>=r.At)return;
            map[r.Conversation]=new Notice{At=r.At,Key=r.Conversation,Provider=r.Provider,Title=r.Title,Label=label,description=detail};
        }
        public static void Claude(Book b,Receipt r,string kind,string from,string to) {
            string path=(from!=""?from+" → ":"")+to;
            switch(kind) {
                case "refusal":
                    Put(b.Notices,r,"防御拒答",()=>L.T("Claude 明确拒答，未获得正常结果。")+(to==""?"":"\n"+path));break;
                case "safety_fallback":
                    Put(b.Notices,r,"安全回退",()=>L.T("Claude 拒答后触发模型回退。")+(to==""?"":"\n"+path));break;
                case "fallback":
                    Put(b.Notices,r,"回退模型",()=>L.T("回执显示回退模型已运行，可能沿用此前路由。")+(to==""?"":"\n"+path));break;
                default:return;
            }
            r.Restricted=true;
        }
    }

    sealed partial class Decode {
        static bool Refused(Obj m)=>m.Str("stop_reason")=="refusal" || m.Map("stop_reason").Str("type")=="refusal" ||
            m.Map("stop_details").Str("type")=="refusal";
        // Only inspect service-generated errors, never match ordinary assistant prose or a quoted error.
        static bool PolicyError(Obj m) {
            if(m==null || !m.TryGetValue("content",out var raw))return false;
            string text=IntentLog.Text(raw).TrimStart();
            return text.StartsWith("API Error:",StringComparison.Ordinal) &&
                (text.Contains("safeguards flagged this message") ||
                 text.Contains("anthropic.com/legal/aup") && (text.Contains("can't help with this") || text.Contains("violate our Usage Policy")));
        }
        static IEnumerable<Obj> Parts(Obj obj,string key)=>obj!=null && obj.TryGetValue(key,out var v) && v is object[] a?
            a.OfType<Obj>():Enumerable.Empty<Obj>();
        void ClaudeStatus(Receipt r,Obj d,Obj m) {
            var hops=Parts(m,"content").Where(x=>x.Str("type")=="fallback").ToArray();
            var steps=Parts(m.Map("usage"),"iterations").ToArray();
            var target=steps.LastOrDefault(x=>x.Str("type")=="fallback_message");
            bool refused=Refused(m) || Refused(d) || Flag(d,"isApiErrorMessage") && PolicyError(m);
            bool handover=hops.Any(x=>x.Map("trigger").Str("type")=="refusal") ||
                target!=null && steps.Any(x=>x.Str("type")=="message");
            string prior=hops.FirstOrDefault().Map("from").Str("model").Or(steps.FirstOrDefault(x=>x.Str("type")=="message").Str("model"));
            string after=target.Str("model").Or(hops.LastOrDefault().Map("to").Str("model"));
            if(after!="")r.Returned=after;
            if(r.Returned=="<synthetic>")r.Returned="";
            if(refused || target!=null || hops.Length>0) {
                Notice.Claude(book,r,refused?"refusal":handover?"safety_fallback":"fallback",prior==r.Returned?"":prior,r.Returned);
                if(handover && r.Requested=="")r.Requested=prior;
            }
        }
        // Fallback attempts have their own counters. The top level describes the final message.
        bool ClaudeAttempts(Receipt r,Obj usage) {
            var steps=Parts(usage,"iterations").ToArray();
            if(steps.Length<2 || !steps.Any(x=>x.Str("type")=="fallback_message"))return false;
            long read=0,write=0,fresh=0,output=0;
            foreach(var item in steps) {
                if(item.Str("type")!="message" && item.Str("type")!="fallback_message" ||
                   !(item.Num("input_tokens") is long i) || !(item.Num("output_tokens") is long o)) {
                    book.Partial=true;return false;
                }
                var c=item.Num("cache_read_input_tokens")??0;var w=item.Num("cache_creation_input_tokens")??0;
                if(i<0 || o<0 || c<0 || w<0)throw new FormatException();
                checked{fresh+=i;output+=o;read+=c;write+=w;}
            }
            r.Input=checked(fresh+read+write);r.Output=output;r.Write=write;r.Cached=read;
            return true;
        }
    }

    // Optional, local Codex guard. Its latched approval/history is NOT a new verdict.
    sealed class GuardReader {
        readonly Dictionary<string,DateTime> stamps=new Dictionary<string,DateTime>();
        readonly Dictionary<string,Notice> active=new Dictionary<string,Notice>();
        public IEnumerable<Notice> Read(string root,Receipt[] rows,DateTime now) {
            if(!Directory.Exists(root))return Array.Empty<Notice>();
            var wanted=new HashSet<string>();
            foreach(var r in rows) {
                if(r.Source!="Codex" || !Guid.TryParseExact(r.Session,"D",out _) || !wanted.Add(r.Conversation))continue;
                string path=Path.Combine(root,r.Session+".json");
                try {
                    var file=new FileInfo(path);
                    if(!file.Exists || file.Length>262144 || file.LastWriteTimeUtc<=now.AddHours(-6)) {
                        active.Remove(r.Conversation);stamps.Remove(r.Conversation);continue;
                    }
                    if(stamps.TryGetValue(r.Conversation,out var time) && time==file.LastWriteTimeUtc)continue;
                    Obj d;
                    using(var fs=new FileStream(path,FileMode.Open,FileAccess.Read,FileShare.ReadWrite|FileShare.Delete))
                    using(var reader=new StreamReader(fs))d=new JavaScriptSerializer{MaxJsonLength=262144,RecursionLimit=20}
                        .DeserializeObject(reader.ReadToEnd()) as Obj;
                    var last=d.Map("last");
                    active.Remove(r.Conversation);
                    if(d.Num("version")==1 && d.Str("sessionId")==r.Session &&
                       (d.Str("status")=="degraded" || d.Str("status")=="degraded_approved") &&
                       last!=null && last.TryGetValue("pause",out var paused) && Equals(paused,true) && last.Num("at") is long ms) {
                        var copy=r.Copy();copy.At=DateTimeOffset.FromUnixTimeMilliseconds(ms).UtcDateTime;
                        bool ambiguous=last.Str("reason")=="tibo_repeated_unresolved";
                        if(copy.At<=now && copy.At>now.AddHours(-6))
                            Notice.Put(active,copy,ambiguous?"自检存疑":"自检告警",
                                ()=>(ambiguous?L.T("本机 Codex Guard 多次未能得出结论。"):L.T("本机 Codex Guard 最近一次检查未通过。"))+
                                L.T("\n自检只能提示风险，不能证明模型降级。"));
                    }
                    stamps[r.Conversation]=file.LastWriteTimeUtc;
                }catch(Exception e) when(e is IOException || e is UnauthorizedAccessException || Decode.BadData(e)){
                    active.Remove(r.Conversation);stamps.Remove(r.Conversation);
                }
            }
            foreach(var key in stamps.Keys.Where(k=>!wanted.Contains(k)).ToArray()){stamps.Remove(key);active.Remove(key);}
            return active.Values.Where(n=>n.At>now.AddHours(-6));
        }
    }
}
