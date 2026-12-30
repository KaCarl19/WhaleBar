using System;
using System.Globalization;
using System.IO;
using System.Text;
using System.Web.Script.Serialization;
using Obj=System.Collections.Generic.Dictionary<string,object>;

namespace WhaleBar {
    sealed partial class Decode {
        static bool Flag(Obj obj,string key)=>obj!=null && obj.TryGetValue(key,out var value) && Equals(value,true);
        internal static bool BadData(Exception e)=>e is ArgumentException || e is InvalidOperationException ||
            e is FormatException || e is OverflowException;
        static DateTime Unix(long? ms)=>DateTimeOffset.FromUnixTimeMilliseconds(ms??throw new FormatException()).UtcDateTime;
        internal static bool Recent(DateTime at,DateTime now) {
            if(at>now.AddMinutes(1))throw new FormatException();
            return at>now.AddHours(-6);
        }
        // Pi and its derivatives append one message at a time. A fork can contain
        // the same response again, so the session ID is deliberately not in its key.
        void Agent(Obj d,DateTime now) {
            string source=kind==Kind.Omp?"omp":kind.ToString();
            switch(d.Str("type")) {
                case "session":session=d.Str("id").Or(fileSession);return;
                case "session_info":book.Names.Rename(source+"\n"+session,d.Str("name"));return;
                case "message":break;
                default:return;
            }
            var m=d.Map("message");
            if(m==null || m.Str("role")!="assistant" && m.Str("role")!="user")return;
            var raw=d.Str("timestamp");
            DateTime at;
            if(kind==Kind.OpenClaw && m.TryGetValue("timestamp",out var ms) && (ms is long || ms is int))at=Unix(m.Num("timestamp"));
            else if(raw=="")at=Unix(m.Num("timestamp")??d.Num("created_at"));
            else if(DateTimeOffset.TryParse(raw,CultureInfo.InvariantCulture,DateTimeStyles.None,out var stamp) &&
                (raw.EndsWith("Z",StringComparison.Ordinal) || raw.LastIndexOfAny(new[]{'+','-'})>10))at=stamp.UtcDateTime;
            else throw new FormatException();
            bool recent=Recent(at,now);
            if(m.Str("role")=="user") {
                if(recent && book.Intent.Enabled && at<=now && m.TryGetValue("content",out var content))
                    book.Intent.Message(source+"\n"+session,at,content);
                return;
            }
            var u=m.Map("usage")??d.Map("usage");
            if(u==null || m.Str("stopReason")=="pending" || m.Str("stopReason")=="deferred")return;
            if(Flag(u,"tokensMissing") || Flag(u,"cacheReadMissing") || u.Map("usageReport").Str("state")=="unavailable") {
                book.Partial=true;return;
            }
            string entry=d.Str("supersedesEntryId").Or(d.Str("id"));
            string id=m.Str("responseId");
            if(id=="" && entry!="")id=source+"/"+entry+"/"+at.Ticks;
            var cost=u.Map("cost");
            var r=new Receipt{
                Source=source,Session=session,At=at,Id=id,
                Provider=m.Str("upstreamProvider").Or(m.Str("provider")).Or(d.Str("provider")).Or(source).ToLowerInvariant(),
                Requested=m.Str("model").Or(d.Str("model")),Returned=m.Str("responseModel").Or(m.Str("upstreamModel")),
                Mode=m.Str("providerThinkingLevel").Or(m.Str("thinkingLevel")),
                Cached=u.Num("cacheRead"),Write=u.Num("cacheWrite")??0,
                HourWrite=u.Num("cacheWrite1h")??u.Map("cttl").Num("ephemeral1h"),
                Output=u.Num("output")??-1,Thinking=u.Num("reasoning")??u.Num("reasoningTokens")
            };
            r.Input=checked((u.Num("input")??throw new FormatException())+(r.Cached??0)+r.Write);
            if(!r.Valid)throw new FormatException();
            if(r.Total==0)return;
            if((u.Num("totalTokens")??u.Num("total")) is long total && total!=r.Total) {
                // Some omp receipts include extra orchestration counters. Avoid
                // inferring their cache split or adding an unknown amount twice.
                book.Partial=true;return;
            }
            if((kind==Kind.Pi && Flag(cost,"totalFromProvider")) ||
                (kind==Kind.OpenClaw && cost.Str("totalOrigin")=="provider-billed")) {
                r.Charge=cost.Price("total");r.Billing="api";
            }
            if(recent)book.Add(r);else book.Archive(r);
        }

        public static bool WholeFile(Kind k)=>k==Kind.Cline || k==Kind.ClineLegacy || k==Kind.Roo;
        // Unlike JSONL, extension task snapshots are rewritten, including the
        // placeholder for a previously pending request. Parse only changed files.
        internal static void TaskFile(FileInfo file,Kind k,Book book,DateTime now,ref long budget) {
            const int cap=4*1024*1024;
            if(file.Length>cap){book.Partial=true;return;}
            var parser=new JavaScriptSerializer{MaxJsonLength=cap,RecursionLimit=48};
            object root;
            using(var stream=new FileStream(file.FullName,FileMode.Open,FileAccess.Read,FileShare.ReadWrite|FileShare.Delete)) {
                if(stream.Length>cap){book.Partial=true;return;}
                int length=(int)stream.Length;
                budget-=length;
                using(var input=new BinaryReader(stream))root=parser.DeserializeObject(Encoding.UTF8.GetString(input.ReadBytes(length)).TrimStart('\ufeff'));
            }
            var header=root as Obj;
            bool sdk=k==Kind.Cline;
            string sid=sdk?header.Str("sessionId"):file.Directory.Name;
            if(sdk && (sid=="" || header.Num("version")!=1 || !header.TryGetValue("messages",out root)))throw new FormatException();
            if(!(root is object[] list))throw new FormatException();
            Obj pending=null;
            foreach(var item in list)try {
                if(!(item is Obj d))continue;
                var r=new Receipt{Session=sid,Source=k==Kind.Roo?"Roo Code":"Cline"};
                if(sdk) {
                    var usage=d.Map("metrics");
                    if(d.Str("role")!="assistant" || usage==null || d.Str("id")=="")continue;
                    r.At=Unix(d.Num("ts"));
                    r.Id="cline/"+sid+"/"+d.Str("id");
                    r.Provider=d.Map("modelInfo").Str("provider").Or("cline").ToLowerInvariant();
                    r.Reported=d.Map("modelInfo").Str("id");
                    r.Input=usage.Num("inputTokens")??-1;r.Output=usage.Num("outputTokens")??-1;
                    r.Cached=usage.Num("cacheReadTokens");r.Write=usage.Num("cacheWriteTokens")??0;
                }else {
                    bool finish=k==Kind.ClineLegacy && d.Str("say")=="api_req_finished";
                    if(d.Str("type")!="say" || !finish && d.Str("say")!="api_req_started" || Flag(d,"partial") ||
                        !d.TryGetValue("text",out var text) || !(text is string encoded))continue;
                    var start=finish?pending:d;
                    pending=null;
                    if(start==null)continue;
                    r.At=Unix(start.Num("ts"));
                    var usage=parser.DeserializeObject(encoded) as Obj;
                    if(!(usage.Num("tokensIn") is long input) || !(usage.Num("tokensOut") is long output)) {
                        if(!finish)pending=start;
                        continue;
                    }
                    r.Provider=k==Kind.Roo?"roo":"cline";r.Id="legacy/"+sid+"/"+r.At.Ticks;
                    if(k==Kind.ClineLegacy) {
                        r.FallbackFor="Cline";
                        r.Provider=start.Map("modelInfo").Str("providerId").Or("cline").ToLowerInvariant();
                        r.Reported=start.Map("modelInfo").Str("modelId");
                    }
                    r.Cached=usage.Num("cacheReads");r.Write=usage.Num("cacheWrites")??0;
                    r.Input=k==Kind.Roo?input:checked(input+(r.Cached??0)+r.Write);r.Output=output;
                }
                if(r.Total!=0){if(Recent(r.At,now))book.Add(r);else book.Archive(r);}
            }catch(Exception e) when(BadData(e)){book.Invalid++;}
        }
    }
}
