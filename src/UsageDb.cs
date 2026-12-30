using System;
using System.Globalization;
using System.IO;
using System.Linq;

namespace WhaleBar {
    // Only local usage journals. Never open the provider configuration or credential tables.
    sealed class UsageDb {
        public readonly string FileName,Name;
        DateTime successful,dbStamp,walStamp,lastFull;
        long walSize;
        const int limit=4096;
        public UsageDb(string path,string name){FileName=path;Name=name;}
        static long Number(string s)=>long.Parse(s,NumberStyles.Integer,CultureInfo.InvariantCulture);
        static long? Optional(string s)=>s==""?null:(long?)Number(s);
        bool Read(Book b,string sql,Action<string[]> parse) {
            int count=0;
            return SessionNames.Query(FileName,sql+" LIMIT "+(limit+1),row=>{
                if(++count>limit){b.Partial=true;return;}
                try{parse(row);}
                catch(Exception e) when(Decode.BadData(e)){b.Invalid++;}
            });
        }
        public bool Poll(Book b,DateTime now) {
            var db=new FileInfo(FileName);
            if(!db.Exists)return true;
            var wal=new FileInfo(FileName+"-wal");
            var stamp=db.LastWriteTimeUtc;
            var other=wal.LastWriteTimeUtc;
            long size=wal.Exists?wal.Length:0;
            if(stamp==dbStamp && other==walStamp && size==walSize && now<successful.AddSeconds(30))return true;
            bool full=successful==default || stamp<dbStamp || now>=lastFull.AddMinutes(5);
            var from=full?now.AddHours(-6):successful.AddSeconds(-30);
            long start=new DateTimeOffset(from).ToUnixTimeMilliseconds();
            bool ok;
            if(Name=="CC Switch")ok=Gateway(b,now,start/1000);
            else if(Name=="OpenClaw")ok=Claw(b,now,start);
            else {
                bool current=false,legacy=false;
                if(!SessionNames.Query(FileName,"SELECT name FROM sqlite_master WHERE type='table' AND name IN ('session_message','message')",
                    r=>{current|=r[0]=="session_message";legacy|=r[0]=="message";}))return false;
                ok=current || legacy;
                if(current)ok&=OpenCode(b,now,start,true,false);
                if(legacy)ok&=OpenCode(b,now,start,false,current);
            }
            if(ok){successful=now;dbStamp=stamp;walStamp=other;walSize=size;if(full)lastFull=now;}
            return ok;
        }

        bool OpenCode(Book b,DateTime now,long start,bool modern,bool migrated) {
            string tables=modern?"session_v2 s CROSS JOIN session_message m":"session s CROSS JOIN message m";
            string filter=modern?"(m.type='assistant' OR (m.type='compaction' AND json_extract(m.data,'$.status')='completed'))":
                "json_extract(m.data,'$.role')='assistant'";
            if(migrated)filter+=" AND NOT EXISTS(SELECT 1 FROM session_message n WHERE n.id=m.id)";
            if(modern) {
                int columns=0;
                if(!SessionNames.Query(FileName,"PRAGMA table_info(session_v2)",x=>{
                    if(x[1]=="fork_session_id" || x[1]=="time_created")columns++;
                }))return false;
                if(columns==2)filter+=" AND (s.fork_session_id IS NULL OR m.time_created>=s.time_created)";
            }
            string at=modern?"CASE WHEN m.type='compaction' THEN m.time_updated ELSE json_extract(m.data,'$.time.completed') END":
                "json_extract(m.data,'$.time.completed')";
            string model=modern?"model.":"";
            string id=modern?"model.id":"modelID";
            string sql=$@"SELECT m.id,m.session_id,substr(s.title,1,192),{at},
                json_extract(m.data,'$.{model}providerID'),json_extract(m.data,'$.{id}'),json_extract(m.data,'$.{model}variant'),
                json_extract(m.data,'$.tokens.input'),json_extract(m.data,'$.tokens.output'),
                json_extract(m.data,'$.tokens.cache.read'),json_extract(m.data,'$.tokens.cache.write'),
                json_extract(m.data,'$.tokens.reasoning'),json_extract(m.data,'$.tokens.total')
                FROM {tables} WHERE s.time_updated>={start} AND m.session_id=s.id AND m.time_updated>={start}
                AND json_valid(m.data) AND {filter} AND json_type(m.data,'$.tokens')='object' ORDER BY m.time_updated DESC";
            return Read(b,sql,x=>{
                if(x[3]=="")return;
                var time=DateTimeOffset.FromUnixTimeMilliseconds(Number(x[3])).UtcDateTime;
                if(!Decode.Recent(time,now))return;
                var r=new Receipt{Source=Name,At=time,Session=x[1],Title=SessionNames.Clean(x[2]),Id="oc/"+x[0],
                    Provider=SessionNames.Clean(x[4]).Or("opencode").ToLowerInvariant(),Reported=SessionNames.Clean(x[5]),
                    Mode=SessionNames.Clean(x[6]),Cached=Optional(x[9]),Write=Optional(x[10])??0,Thinking=Optional(x[11])};
                r.Input=checked(Number(x[7])+(r.Cached??0)+r.Write);
                r.Output=Number(x[8]);
                long? total=Optional(x[12]);
                // Older builds differed on whether reasoning was already included in output.
                if(modern || total.HasValue && total!=r.Total)r.Output=checked(r.Output+(r.Thinking??0));
                else if(!total.HasValue && r.Thinking>0){b.Partial=true;return;}
                if(total.HasValue && total!=r.Total)throw new FormatException();
                if(r.Total>0)b.Add(r);
            });
        }

        bool Gateway(Book b,DateTime now,long start) {
            string sql=@"SELECT request_id,session_id,app_type,created_at,model,request_model,reasoning_effort,
                input_tokens,output_tokens,cache_read_tokens,cache_creation_tokens,input_token_semantics
                FROM proxy_request_logs WHERE data_source='proxy' AND status_code BETWEEN 200 AND 299 AND created_at>="
                +start+" ORDER BY created_at DESC";
            return Read(b,sql,x=>{
                var at=DateTimeOffset.FromUnixTimeSeconds(Number(x[3])).UtcDateTime;
                if(!Decode.Recent(at,now) || x[0]=="")return;
                string app=x[2].ToLowerInvariant();
                var r=new Receipt{At=at,Id="cc/"+x[0],Session=app+"/"+x[1].Or(x[0]),Provider="cc-switch",Source=Name,
                    Reported=SessionNames.Clean(x[4]),Requested=SessionNames.Clean(x[5]),Mode=SessionNames.Clean(x[6]),
                    Input=Number(x[7]),Output=Number(x[8]),Cached=Number(x[9]),Write=Number(x[10])};
                switch(app) {
                    case "claude":r.FallbackFor="Claude";break;
                    case "codex":r.FallbackFor="Codex";break;
                    case "gemini":r.FallbackFor="Gemini CLI";break;
                    case "agy":r.FallbackFor="Antigravity";break;
                    case "opencode":r.FallbackFor="OpenCode";break;
                    case "openclaw":r.FallbackFor="OpenClaw";break;
                    case "pi":r.FallbackFor="Pi";break;
                    case "cline":r.FallbackFor="Cline";break;
                }
                bool inclusive=app=="codex" || app=="gemini" || app=="agy" || app=="grokbuild";
                if(x[11]=="2" || x[11]=="0" && !inclusive)r.Input=checked(r.Input+r.Cached.Value+r.Write);
                else if(x[11]=="0")r.Input=checked(r.Input+r.Write);
                else if(x[11]!="1")throw new FormatException();
                if(r.Total>0)b.Add(r);
            });
        }

        bool Claw(Book b,DateTime now,long start) {
            // Project just the envelope and metrics. Do not transfer tools, prompts or model text.
            int fields=0;
            if(!SessionNames.Query(FileName,"PRAGMA table_info(transcript_events)",x=>{
                if(x[1]=="message_role" || x[1]=="navigation_type")fields++;
            }))return false;
            string condition=fields==2?" AND (navigation_type IS NULL OR navigation_type='message') AND (message_role IS NULL OR message_role='assistant')":"";
            string sql=$@"SELECT session_id,CASE WHEN event_json IS NULL OR event_json='' THEN NULL
                WHEN json_valid(event_json) THEN json_object('type',json_extract(event_json,'$.type'),
                'timestamp',json_extract(event_json,'$.timestamp'),'created_at',created_at,'id',json_extract(event_json,'$.id'),
                'supersedesEntryId',json_extract(event_json,'$.supersedesEntryId'),
                'message',json_object('role',json_extract(event_json,'$.message.role'),
                    'timestamp',json_extract(event_json,'$.message.timestamp'),
                    'provider',coalesce(json_extract(event_json,'$.message.provider'),json_extract(event_json,'$.provider')),
                    'model',coalesce(json_extract(event_json,'$.message.model'),json_extract(event_json,'$.model')),
                    'responseId',json_extract(event_json,'$.message.responseId'),
                    'stopReason',json_extract(event_json,'$.message.stopReason'),
                    'usage',json(coalesce(json_extract(event_json,'$.message.usage'),json_extract(event_json,'$.usage')))))
                END FROM transcript_events WHERE created_at>={start} {condition}
                AND CASE WHEN json_valid(event_json) THEN json_extract(event_json,'$.message.role')='assistant' ELSE 1 END
                ORDER BY created_at DESC";
            return Read(b,sql,x=>{
                if(x[1]==""){b.Partial=true;return;}
                new Decode(b,Kind.OpenClaw,x[0]+".jsonl").Line(x[1],now);
            });
        }
    }
}
