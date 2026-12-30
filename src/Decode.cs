using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Web.Script.Serialization;
using Obj=System.Collections.Generic.Dictionary<string,object>;

namespace WhaleBar {
    enum Kind { Codex, Claude, Agy, Gemini, Inbox, Pi, Omp, OpenClaw, Cline, ClineLegacy, Roo, Qwen, Trace }
    static class Json {
        public static Obj Map(this Obj d,string k)=> d!=null && d.TryGetValue(k,out var v) ? v as Obj : null;
        public static string Str(this Obj d,string k) {
            if(d==null || !d.TryGetValue(k,out var v) || !(v is string s) || s.Length>192 || s.Any(char.IsControl)) return "";
            return s.Trim();
        }
        public static long? Num(this Obj d,string k) {
            if(d==null || !d.TryGetValue(k,out var v) || v==null) return null;
            if(v is int i) return i;
            if(v is long l) return l;
            throw new FormatException();
        }
        public static decimal? Price(this Obj d,string k) {
            if(d==null || !d.TryGetValue(k,out var v) || v==null) return null;
            if(!(v is int || v is long || v is double || v is decimal)) throw new FormatException();
            decimal p=Convert.ToDecimal(v,CultureInfo.InvariantCulture);
            if(p<0 || p>1000000000) throw new FormatException();
            return p;
        }
        public static string Or(this string s,string other)=>string.IsNullOrEmpty(s)?other:s;
    }

    sealed partial class Decode {
        readonly JavaScriptSerializer json=new JavaScriptSerializer{MaxJsonLength=1024*1024,RecursionLimit=40};
        readonly Book book;
        readonly string fileSession;
        readonly string agentParent;
        readonly Kind kind;
        string requested="", effort="", tier="", account="", provider="openai", currentTurn="";
        string session="", lastUsage="", billing="", legacyKey="", started="";
        bool modern;
        DateTime startedAt;
        string promptTurn="",promptKind="";
        DateTime inputAt;
        public string Session=>session;
        public Decode(Book b,Kind k,string file) {
            kind=k; book=b;
            fileSession=k==Kind.Agy?Directory.GetParent(file).Parent.Parent.Name:Path.GetFileNameWithoutExtension(file);
            session=fileSession;
            if(k==Kind.Claude && fileSession.StartsWith("agent-",StringComparison.Ordinal)) {
                // Agent teams can have extra directories between subagents and the transcript.
                for(var dir=Directory.GetParent(file);dir!=null;dir=dir.Parent)
                    if(dir.Name=="subagents"){agentParent=dir.Parent?.Name;break;}
            }
        }
        public void Line(string line,DateTime now) {
            try {
                if(string.IsNullOrWhiteSpace(line)) return;
                if(kind==Kind.Codex) {
                    var head=line.Substring(0,Math.Min(150,line.Length));
                    if(!head.Contains("\"model/rerouted\"") && !head.Contains("\"token_usage_record\"") && !head.Contains("\"turn_context\"") &&
                       !head.Contains("\"session_meta\"") && !head.Contains("\"token_count\"") &&
                       !head.Contains("\"thread_settings_applied\"") && !head.Contains("\"model_reroute\"") &&
                       !head.Contains("\"task_started\"") && !head.Contains("\"task_complete\"") &&
                       !(book.Intent.Enabled && (head.Contains("\"exec_command_end\"") || head.Contains("\"user_message\"") || head.Contains("\"response_item\"") && head.Contains("\"user\"") ||
                           head.Contains("\"item_completed\"") && (line.Contains("\"UserMessage\"") || line.Contains("\"CommandExecution\""))))) return;
                } else if(kind==Kind.Claude && line.Substring(0,Math.Min(150,line.Length)).Contains("\"api-request-blob\""))return;
                else if(kind==Kind.Claude && (!line.Contains("\"usage\"") || !line.Contains("\"assistant\"")) &&
                          !line.Contains("\"isApiErrorMessage\"") && !line.Contains("\"refusal\"") && !line.Contains("\"fallback\"") &&
                          !line.Contains("\"customTitle\"") && !line.Contains("\"aiTitle\"") &&
                          !(book.Intent.Enabled && line.Contains("\"user\""))) return;
                else if(kind==Kind.Agy && !line.Contains("PLANNER_RESPONSE")) return;
                var d=json.DeserializeObject(line) as Obj;
                if(d==null) throw new FormatException();
                if(kind==Kind.Qwen){Qwen(d,now);return;}
                if(kind==Kind.Trace || kind==Kind.Inbox && d.ContainsKey("resourceSpans")){Trace(d,now);return;}
                if(kind==Kind.Pi || kind==Kind.Omp || kind==Kind.OpenClaw) {
                    Agent(d,now);return;
                }
                if(kind==Kind.Claude && (d.Str("type")=="custom-title" || d.Str("type")=="ai-title")) {
                    bool custom=d.Str("type")=="custom-title";
                    string id=d.Str("sessionId");
                    if(id==fileSession && d.TryGetValue(custom?"customTitle":"aiTitle",out var name))
                        book.Names.Claude(id,name as string,custom);
                    return;
                }
                if(kind==Kind.Claude && d.Str("type")!="assistant" && d.Str("type")!="user")return;
                if(kind==Kind.Gemini && d.Str("type")!="gemini" && !(book.Intent.Enabled && d.Str("type")=="user")) return;
                var raw=d.Str(kind==Kind.Inbox?"at":kind==Kind.Agy?"created_at":"timestamp");
                if(!Regex.IsMatch(raw,@"(Z|[+-]\d\d:\d\d)$") ||
                   !DateTimeOffset.TryParse(raw,CultureInfo.InvariantCulture,DateTimeStyles.None,out var stamp)) throw new FormatException();
                var at=stamp.UtcDateTime;
                if(at>now.AddMinutes(1)) throw new FormatException();
                if(kind==Kind.Codex) {
                    if(d.Str("method")=="model/rerouted") {
                        var args=d.Map("params");
                        if(at>=now.AddHours(-6) && at<=now && args.Str("threadId")==session && args.Str("turnId")!="")
                            book.Route(session,args.Str("turnId"),args.Str("fromModel"),args.Str("toModel"),at);
                    }else Codex(d,at,now);
                    return;
                }
                bool old=at<now.AddHours(-6);
                if(d.Str("type")=="user" && (kind==Kind.Claude || kind==Kind.Gemini)) {
                    if(old || !book.Intent.Enabled || at>now || Flag(d,"isMeta"))return;
                    var message=kind==Kind.Claude?d.Map("message"):d;
                    if(message==null || !message.TryGetValue("content",out var content))return;
                    if(kind==Kind.Claude && ClaudeResults(d,content,at))return;
                    if(d.Str("agentId")!="" || Flag(d,"isSidechain")) {
                        // Only the root assignment in a verified child transcript. Never inherit a
                        // parent's chat, interpret tool output or treat an assignment as feedback.
                        if(kind==Kind.Claude && agentParent!=null && agentParent==d.Str("sessionId") &&
                            d.Str("agentId")!="" && fileSession=="agent-"+d.Str("agentId") &&
                            Flag(d,"isSidechain") && message.Str("role")=="user" &&
                            d.TryGetValue("parentUuid",out var parent) && parent==null)
                            book.Intent.Message("Claude\n"+agentParent+"/"+d.Str("agentId"),at,content,assignment:true);
                        return;
                    }
                    if(kind!=Kind.Claude || message.Str("role")=="user" && d.Str("sessionId")==fileSession)
                        book.Intent.Message((kind==Kind.Claude?"Claude\n":"Gemini CLI\n")+fileSession,at,content);
                    return;
                }
                var r=new Receipt{At=at};
                switch(kind) {
                    case Kind.Claude:
                        var m=d.Map("message");
                        if(d.Str("type")!="assistant" || m==null)return;
                        var u=m.Map("usage");
                        r.Session=d.Str("sessionId").Or(fileSession);
                        if(d.Str("agentId")!="") r.Session+="/"+d.Str("agentId");
                        r.Provider="anthropic"; r.Source="Claude";
                        r.Id=m.Str("id").Or(d.Str("requestId"));
                        r.Returned=m.Str("model"); r.Requested=d.Str("requestedModel");
                        if(!old)ClaudeStatus(r,d,m);
                        if(Flag(d,"isApiErrorMessage") || m.Str("model")=="<synthetic>" || u==null)return;
                        if(!old && at<=now && book.Intent.Enabled)ClaudeCalls(r,m);
                        r.Mode=d.Str("perTurnEffort").Or(d.Str("effort"));
                        r.Tier=u.Str("speed").Or(u.Str("service_tier"));
                        if(ClaudeAttempts(r,u))break;
                        r.Cached=u.Num("cache_read_input_tokens");
                        r.Write=u.Num("cache_creation_input_tokens")??0;
                        r.HourWrite=u.Map("cache_creation").Num("ephemeral_1h_input_tokens");
                        r.Input=checked((u.Num("input_tokens")??throw new FormatException())+(r.Cached??0)+r.Write);
                        r.Output=u.Num("output_tokens")??-1;
                        r.Thinking=u.Map("output_tokens_details").Num("thinking_tokens");
                        break;
                    case Kind.Agy:
                        if(d.Str("source")!="MODEL" || d.Str("status")!="DONE" || d.Str("type")!="PLANNER_RESPONSE") return;
                        r.Session=fileSession; r.Source="Antigravity"; r.Provider="google";
                        r.Id=fileSession+"-"+(d.Num("step_index")??throw new FormatException());
                        r.Reported=d.Str("model");
                        var match=Regex.Match(r.Reported,@"-(low|medium|high|xhigh|ultra)$");
                        if(match.Success) r.Mode=match.Groups[1].Value+"*";
                        r.Cached=d.Num("cache_read_tokens");
                        r.Input=checked((d.Num("input_tokens")??throw new FormatException())+(r.Cached??0));
                        r.Output=d.Num("output_tokens")??-1;
                        break;
                    case Kind.Gemini:
                        var t=d.Map("tokens");
                        if(t==null)return;
                        r.Source="Gemini CLI"; r.Provider="google"; r.Session=fileSession; r.Id=d.Str("id"); r.Reported=d.Str("model");
                        r.Input=checked((t.Num("input")??throw new FormatException())+(t.Num("tool")??0));
                        r.Cached=t.Num("cached"); r.Thinking=t.Num("thoughts");
                        r.Output=checked((t.Num("output")??throw new FormatException())+(r.Thinking??0));
                        if(t.Num("total")!=r.Total)throw new FormatException();
                        break;
                    case Kind.Inbox:
                        if(d.Num("v")!=1) throw new FormatException();
                        if(d.Str("method")=="model/evidence") {
                            if(!old && at<=now)ModelEvidence.Record(book,d,at);
                            return;
                        }
                        if(d.Str("method")=="session/outcome") {
                            if(!old && at<=now && book.Intent.Enabled)ApiResult(d,at);
                            return;
                        }
                        if(d.Str("method")=="session/resources") {
                            if(at>now.AddSeconds(-TaskReading.Lifetime) && at<=now)TaskReading.Record(book,d,at);
                            return;
                        }
                        if(d.Str("method")=="model/rerouted") {
                            if(old)return;
                            var args=d.Map("params");
                            if(args.Str("threadId")=="" || args.Str("turnId")=="" || args.Str("fromModel")=="" || args.Str("toModel")=="")
                                throw new FormatException();
                            book.Route(args.Str("threadId"),args.Str("turnId"),args.Str("fromModel"),args.Str("toModel"),at);
                            return;
                        }
                        if(d.TryGetValue("title",out var title))r.Title=SessionNames.Clean(title as string);
                        r.Provider=d.Str("provider").ToLowerInvariant();
                        if(!Regex.IsMatch(r.Provider,@"^[a-z0-9][a-z0-9_.-]{0,47}$")) throw new FormatException();
                        r.Source=r.Provider; r.Id=d.Str("id"); r.Session=d.Str("session");
                        if(!old && r.Provider=="anthropic" && r.Session!="" && r.Id!="") {
                            Notice.Claude(book,r,d.Str("claude_event"),d.Str("fallback_from"),d.Str("response_model"));
                            if(r.Restricted && !d.ContainsKey("input") && !d.ContainsKey("output"))return;
                        }
                        r.Input=d.Num("input")??-1; r.Output=d.Num("output")??-1;
                        r.Cached=d.Num("cached"); r.Thinking=d.Num("reasoning");
                        r.Write=d.Num("cache_write")??0; r.HourWrite=d.Num("cache_write_1h");
                        r.Returned=d.Str("response_model"); r.Requested=d.Str("requested_model"); r.Mode=d.Str("effort");
                        r.Tier=d.Str("tier"); r.Billing=d.Str("billing");
                        r.Pid=checked((int)(d.Num("pid")??0));
                        r.ThreadTotal=d.Num("session_total");
                        if(r.Provider=="openrouter")r.Upstream=d.Str("upstream_provider");
                        r.Reported=d.Str("reported_model");
                        r.Configured=d.Str("configured_model");
                        long Metric(string key) {
                            if(!d.ContainsKey(key))return 0;
                            long value=d.Num(key)??0;
                            return value>0 && value<=86400000?value:throw new FormatException();
                        }
                        bool? Setting(string key) {
                            if(!d.TryGetValue(key,out var flag))return null;
                            return flag is bool value?value:throw new FormatException();
                        }
                        r.FirstMs=Metric("first_token_ms");r.GenerationMs=Metric("generation_ms");r.TurnIndex=Metric("turn_index");
                        r.Ultracode=Setting("ultracode");r.Persistent=Setting("persistent");
                        r.Charge=r.Billing=="api"?d.Price("cost_usd"):r.Billing=="subscription"?d.Price("credits"):null;
                        if(old)break;
                        if(r.Valid && at<=now && book.Intent.Enabled && d.Str("task_signals")!="") {
                            Signal signals=Signal.None;
                            foreach(var tag in d.Str("task_signals").Split(',')) {
                                string name=tag.Trim();
                                if(Regex.IsMatch(name,@"^[a-zA-Z]+$") && Enum.TryParse(name,true,out Signal value))signals|=value;
                            }
                            r.CorrectiveInput=(signals&Signal.Correct)!=0;
                            book.Intent.Add(r.Conversation,at,signals);
                        }
                        if(r.Valid && d.Map("quota") is Obj q && q.Str("id")!="") {
                            r.Scope=r.Provider+"/"+q.Str("id");
                            ReadQuota(q,at,r.Provider,q.Str("id"),r.Scope);
                        }
                        break;
                }
                session=r.Session;
                if(old)book.Archive(r);else book.Add(r);
            } catch(Exception e) when(e is FormatException || e is ArgumentException || e is InvalidOperationException ||
                        e is OverflowException) { book.Invalid++; }
        }
        void ReadQuota(Obj q,DateTime at,string name,string pool,string scope) {
            if(q?.Price("used_percent") is decimal used)
                book.Add(new Quota{At=at,Pool=name+"\n"+pool,Name=name,Scope=scope,Window=checked((int)(q.Num("window_minutes")??0)),
                    Reset=q.Num("resets_at")??0,Used=(double)used});
        }
        void Codex(Obj d,DateTime at,DateTime now) {
            var p=d.Map("payload");
            if(p==null) return;
            switch(d.Str("type")) {
                case "session_meta":
                    session=p.Str("id").Or(fileSession); account=p.Str("creator_account_id");
                    provider=p.Str("model_provider").Or("openai");
                    if(provider=="openai" && account!="") billing="subscription";
                    return;
                case "turn_context":
                    currentTurn=p.Str("turn_id"); requested=p.Str("model"); effort=p.Str("effort"); return;
                case "response_item":
                    // Some clients keep typed input but omit event_msg/user_message.
                    // Use it only with an identified turn. Never parse assistant or tool output.
                    if(!book.Intent.Enabled || at<now.AddHours(-6) || at>now || p.Str("type")!="message" ||
                        p.Str("role")!="user" || !p.TryGetValue("content",out var input))return;
                    string inputTurn=p.Str("turn_id").Or(currentTurn);
                    if(inputTurn=="" || inputTurn==promptTurn)return;
                    if(book.Intent.Message("Codex\n"+p.Str("thread_id").Or(session),at,input)) {
                        inputAt=at;promptTurn=inputTurn;promptKind="response_item";
                    }
                    return;
                case "event_msg":
                    if(book.Intent.Enabled && at>=now.AddHours(-6) && at<=now) {
                        var item=p.Map("item");
                        string eventType=p.Str("type");
                        if(eventType=="exec_command_end" || eventType=="item_completed" && item.Str("type")=="CommandExecution") {
                            CodexCommand(p,at);return;
                        }
                        object body=null;
                        if(eventType=="item_completed" && item.Str("type")=="UserMessage")item.TryGetValue("content",out body);
                        if(eventType=="user_message")p.TryGetValue("message",out body);
                        if(body!=null) {
                            string turn=p.Str("turn_id").Or(currentTurn);
                            bool replace=turn==promptTurn && promptKind=="response_item";
                            if((turn=="" || turn!=promptTurn || eventType==promptKind || replace) &&
                               book.Intent.Message("Codex\n"+p.Str("thread_id").Or(session),at,body,replace?inputAt:(DateTime?)null)) {
                                promptTurn=turn;promptKind=eventType;
                            }
                        }
                    }
                    if(p.Str("type")=="task_started") {
                        startedAt=at;
                        started=at>=now.AddHours(-6)?p.Str("turn_id"):"";
                        return;
                    }
                    if(p.Str("type")=="task_complete") {
                        if(started!="" && started==p.Str("turn_id")) {
                            string key="Codex\n"+session+"\nturn/"+started;
                            book.Completed[key]=startedAt;
                            if(p.TryGetValue("time_to_first_token_ms",out var ms) && (ms is int || ms is long) &&
                                Convert.ToInt64(ms)>0)book.FirstTokenMs[key]=Convert.ToInt64(ms);
                        }
                        started="";
                        return;
                    }
                    if(p.Str("type")=="model_reroute" && at>=now.AddHours(-6)) {
                        book.Route(session,p.Str("turn_id").Or(currentTurn),p.Str("from_model"),p.Str("to_model"),at);
                        return;
                    }
                    if(p.Str("type")=="thread_settings_applied") {
                        var s=p.Map("thread_settings");
                        tier=s.Str("service_tier"); requested=s.Str("model"); effort=s.Str("reasoning_effort");
                        return;
                    }
                    if(p.Str("type")!="token_count" || at<now.AddHours(-6)) return;
                    var limits=p.Map("rate_limits");
                    if(limits!=null) {
                        if(provider=="openai" && limits.Str("plan_type")!="") billing="subscription";
                        var pool=account.Or(session)+"/"+limits.Str("limit_id");
                        ReadQuota(limits.Map("primary"),at,"Codex",pool+"/a","Codex/"+account.Or(session));
                        ReadQuota(limits.Map("secondary"),at,"Codex",pool+"/b","Codex/"+account.Or(session));
                    }
                    if(modern) return;
                    // Legacy logs can repeat the same cumulative snapshot without new usage.
                    var info=p.Map("info");
                    var total=info.Map("total_token_usage").Num("total_tokens");
                    if(total==null || info.Map("last_token_usage")==null || lastUsage==total.ToString())return;
                    lastUsage=total.ToString();
                    legacyKey=provider+"\n"+session+"/legacy/"+lastUsage;
                    Usage(info.Map("last_token_usage"),at,session+"/legacy/"+lastUsage,session,requested,effort,currentTurn,total);
                    return;
                case "token_usage_record":
                    modern=true;
                    if(at<now.AddHours(-6))return;
                    var id=p.Str("response_id");
                    if(id==""){book.Invalid++;return;}
                    var sid=p.Str("session_id").Or(session);
                    if(session==fileSession)session=sid;
                    bool sameTurn=p.Str("turn_id")==currentTurn;
                    var u=p.Map("usage");
                    if(legacyKey!="" && u!=null) {
                        book.ReplaceLegacy(legacyKey,u.Num("input_tokens")??-1,u.Num("output_tokens")??-1,at,
                            p.Map("thread_token_usage").Num("total_tokens"));
                        legacyKey="";
                    }
                    Usage(p.Map("usage"),at,id,sid,p.Str("model").Or(sameTurn?requested:""),sameTurn?effort:"",p.Str("turn_id"),
                        p.Map("thread_token_usage").Num("total_tokens"),p.Str("response_model"),sameTurn?requested:"");
                    return;
            }
        }
        void Usage(Obj u,DateTime at,string id,string sid,string req,string mode,string turn,long? cumulative,string returned="",string configured="") {
            if(u==null) {book.Invalid++;return;}
            var r=new Receipt{At=at,Id=id,Provider=provider,Source="Codex",Session=sid,
                Requested=req,Returned=returned,Configured=configured,Mode=mode,Turn=turn,ThreadTotal=cumulative,Tier=tier=="default"?"standard":tier,Billing=billing,Scope="Codex/"+account.Or(sid),
                Input=u.Num("input_tokens")??-1,Output=u.Num("output_tokens")??-1,
                Cached=u.Num("cached_input_tokens"),Thinking=u.Num("reasoning_output_tokens"),
                Write=u.Num("cache_write_input_tokens")??0};
            if(u.Num("total_tokens") is long total && r.Valid && total!=r.Total){book.Invalid++;return;}
            book.Add(r);
        }
    }
}
