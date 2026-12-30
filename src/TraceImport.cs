using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;
using Obj=System.Collections.Generic.Dictionary<string,object>;

namespace WhaleBar {
    sealed class ModelEvidence {
        public DateTime At;
        public string Model,Provider,UpstreamId;
        public bool Conflict;
        public static string Key(Receipt r)=>r.Key+"\n"+r.Session;
        public static bool Conflicting(Book book,Receipt r,DateTime now) {
            if(r.ModelConflict || r.Returned!="" && r.Reported!="" && r.Returned!=r.Reported)return true;
            if(!book.Evidence.TryGetValue(Key(r),out var proof) || proof.At>now)return false;
            return proof.Conflict || r.Upstream!="" && r.Upstream!=proof.Provider ||
                r.Returned.Or(r.Reported)!="" && proof.Model!=r.Returned.Or(r.Reported);
        }
        internal static string Identity(Book book,Receipt r,DateTime now) {
            if(book!=null && book.Evidence.TryGetValue(Key(r),out var proof) && proof.At<=now && !proof.Conflict)
                return proof.Provider+"\n"+proof.Model;
            return r.Upstream==""?"":r.Upstream+"\n";
        }
        public static void Record(Book book,Obj d,DateTime at) {
            string name=d.Str("provider"),sid=d.Str("session"),id=d.Str("id");
            string model=d.Str("model"),host=d.Str("upstream_provider");
            if(name!="openrouter" || sid=="" || id=="" || model=="" || host=="")throw new FormatException();
            string key=name+"\n"+id+"\n"+sid;
            if(book.Evidence.TryGetValue(key,out var prior)) {
                if(prior.Model!=model || prior.Provider!=host ||
                    prior.UpstreamId!="" && d.Str("upstream_id")!="" && prior.UpstreamId!=d.Str("upstream_id")) {
                    if(!prior.Conflict)book.Conflicts++;
                    prior.Conflict=true;
                } else if(!prior.Conflict && prior.UpstreamId=="" && d.Str("upstream_id")!="") {
                    // Metadata can arrive in stages. Never overwrite an existing ID.
                    prior.UpstreamId=d.Str("upstream_id");
                    if(at>prior.At)prior.At=at;
                }
                return;
            }
            if(book.Evidence.Count>=4096){book.Partial=true;return;}
            book.Evidence.Add(key,new ModelEvidence{Model=model,Provider=host,At=at,UpstreamId=d.Str("upstream_id")});
        }
    }

    sealed partial class Decode {
        // Qwen Code stores project-local JSONL. The configured session model is
        // not proof of a provider response. A fork may repeat an earlier UUID.
        void Qwen(Obj d,DateTime now) {
            if(d.Str("sessionId")!=fileSession)return;
            string key="Qwen Code\n"+fileSession;
            if(d.Str("type")=="system" && d.Str("subtype")=="custom_title") {
                book.Names.Rename(key,d.Map("systemPayload").Str("customTitle"));return;
            }
            var u=d.Map("usageMetadata");
            if(d.Str("type")!="user" && (d.Str("type")!="assistant" || u==null))return;
            if(!Regex.IsMatch(d.Str("timestamp"),@"(Z|[+-]\d\d:\d\d)$") ||
                !DateTimeOffset.TryParse(d.Str("timestamp"),CultureInfo.InvariantCulture,DateTimeStyles.AssumeUniversal,out var stamp)
                || stamp.UtcDateTime>now.AddMinutes(1))throw new FormatException();
            var at=stamp.UtcDateTime;
            if(d.Str("type")=="user") {
                if(book.Intent.Enabled && at<=now && at>now.AddHours(-6) && d.Map("message") is Obj msg &&
                    msg.Str("role")=="user") {
                    if(msg.TryGetValue("content",out var text))book.Intent.Message(key,at,text);
                    else {
                        var parts=Objects(msg,"parts").Where(p=>!p.ContainsKey("functionResponse") && !p.ContainsKey("thought"))
                            .Select(p=>p.TryGetValue("text",out var value)?value as string:null).Where(x=>x!=null).Take(32);
                        book.Intent.Message(key,at,string.Join(" ",parts));
                    }
                }
                return;
            }
            var input=u.Num("promptTokenCount");var output=u.Num("candidatesTokenCount");
            var thoughts=u.Num("thoughtsTokenCount");var total=u.Num("totalTokenCount");
            if(d.Str("uuid")=="" || !input.HasValue || !output.HasValue || !total.HasValue || input<0 ||
               input>10000000000 || output<0 || total<input || total-input!=output && total-input!=checked(output+thoughts)) {
                book.Partial=true;return;
            }
            var r=new Receipt{Id="qwen/"+d.Str("uuid"),Session=fileSession,At=at,Source="Qwen Code",Provider="qwen",
                Reported=d.Str("model"),Configured=d.Str("sessionModelId"),Input=input.Value,Output=total.Value-input.Value,
                Thinking=thoughts,Cached=u.Num("cachedContentTokenCount")};
            if(!r.Valid)throw new FormatException();
            if(r.Total==0)return;
            if(at<now.AddHours(-6))book.Archive(r);else book.Add(r);
        }

        static IEnumerable<Obj> Objects(Obj map,string key) {
            if(map!=null && map.TryGetValue(key,out var obj) && obj is object[] list)return list.OfType<Obj>();
            return Enumerable.Empty<Obj>();
        }
        static long? SpanNumber(Obj obj,string name) {
            var field=obj.Map(name);
            if(field==null)return null;
            if(long.TryParse(field.Str("intValue"),NumberStyles.None,CultureInfo.InvariantCulture,out var result))return result;
            return field.Num("intValue");
        }
        // File exporter or collector NDJSON. Consume completed client inference
        // spans only, never parent agent spans, prompt attributes or trace IDs as sessions.
        void Trace(Obj d,DateTime now) {
            foreach(var rs in Objects(d,"resourceSpans"))
            foreach(var scope in Objects(rs,"scopeSpans"))
            foreach(var span in Objects(scope,"spans")) {
                try {
                    if(!span.TryGetValue("kind",out var kindValue) || !(Equals(kindValue,3) || Equals(kindValue,"SPAN_KIND_CLIENT")))continue;
                    if(span.Map("status") is Obj status && status.TryGetValue("code",out var code) &&
                        (Equals(code,2) || Equals(code,"STATUS_CODE_ERROR")))continue;
                    var attrs=new Obj();
                    foreach(var field in Objects(span,"attributes")) {
                        string key=field.Str("key");
                        if(key.StartsWith("gen_ai.",StringComparison.Ordinal))attrs.Add(key.Substring(7),field.Map("value"));
                    }
                    string Str(string key)=>attrs.Map(key).Str("stringValue");
                    if(!new[]{"chat","text_completion","generate_content","generate_response"}.Contains(Str("operation.name")))continue;
                    string provider=Str("provider.name").Or(Str("system")).ToLowerInvariant();
                    string sessionId=Str("conversation.id"),id=Str("response.id");
                    if(sessionId=="" || id=="" || !Regex.IsMatch(provider,@"^[a-z0-9][a-z0-9_.-]{0,47}$"))continue;
                    if(!long.TryParse(span.Str("endTimeUnixNano"),NumberStyles.None,CultureInfo.InvariantCulture,out var nanos))continue;
                    var at=DateTimeOffset.FromUnixTimeMilliseconds(nanos/1000000).UtcDateTime;
                    // now can be the start of a long scan. Keep near-future receipts
                    // for the next snapshot instead of advancing past them forever.
                    if(at<=now.AddHours(-6) || at>now.AddMinutes(1))continue;
                    var r=new Receipt{Source="OTel · "+provider,Provider=provider,Session=sessionId,Id=id,At=at,
                        Input=SpanNumber(attrs,"usage.input_tokens")??-1,Output=SpanNumber(attrs,"usage.output_tokens")??-1,
                        Cached=SpanNumber(attrs,"usage.cache_read.input_tokens"),Thinking=SpanNumber(attrs,"usage.reasoning.output_tokens"),
                        Requested=Str("request.model"),Returned=Str("response.model"),Mode=Str("request.reasoning_effort")};
                    if(!r.Valid){book.Partial=true;continue;}
                    book.Add(r);
                }catch(Exception e) when(BadData(e)){book.Invalid++;}
            }
        }
    }
}
