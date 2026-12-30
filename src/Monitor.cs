using System;
using System.Collections.Generic;
using System.Collections.Concurrent;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;

namespace WhaleBar {
    static class Paths {
        public static readonly string Home=Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        public static readonly string Local=Environment.GetEnvironmentVariable("WHALEBAR_TEST_HOME")??
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"WhaleBar");
        public static readonly string Inbox=Path.Combine(Local,"inbox");
        public static string Root(string env,string name)=>Environment.GetEnvironmentVariable(env)??Path.Combine(Home,name);
        public static string FileInApp(string file)=>Path.Combine(AppDomain.CurrentDomain.BaseDirectory,file);
    }
    sealed class Tail {
        public readonly string PathName;
        public readonly Kind Kind;
        public Decode Decoder;
        public long Offset,Length;
        // Count only dedicated transcript files. Mixed API inboxes and databases are excluded.
        public string Transcript {
            get {
                if(Decoder==null || Length<=0)return null;
                string stem=Path.GetFileNameWithoutExtension(PathName),id=Decoder.Session;
                switch(Kind) {
                    case Kind.Codex:return Guid.TryParseExact(id,"D",out _) && stem.EndsWith("-"+id,StringComparison.OrdinalIgnoreCase)?"Codex\n"+id:null;
                    case Kind.Claude:return stem==id || id.Contains("/") && stem=="agent-"+id.Split('/').Last()?"Claude\n"+id:null;
                    case Kind.Agy:return "Antigravity\n"+id;
                    case Kind.Qwen:return "Qwen Code\n"+id;
                    case Kind.Gemini:return "Gemini CLI\n"+id;
                    default:return null;
                }
            }
        }
        public DateTime Last;
        public int Owner;
        DateTime checkedAt;
        public void CheckHolder(DateTime now) {
            if(Kind==Kind.Inbox || Kind==Kind.Trace || Decoder==null || Last<now.AddHours(-6) ||
               (now-checkedAt).TotalSeconds<(Owner>0?10:30))return;
            Owner=0;checkedAt=now;
            if(!File.Exists(PathName))return;
            using(var fs=new FileStream(PathName,FileMode.Open,FileAccess.Read,FileShare.ReadWrite|FileShare.Delete)) {
                if(File.GetCreationTimeUtc(PathName).Ticks==created)Owner=ProcessReader.Writer(fs);
            }
        }
        long created;
        bool skip;
        public Tail(string path,Kind k) {PathName=path;Kind=k;}
        public void Read(Book b,DateTime now,byte[] buffer,ref long budget) {
            Length=0;
            var f=new FileInfo(PathName);
            if(!f.Exists || f.LastWriteTimeUtc<now.AddHours(-6)){Owner=0;return;}
            Length=f.Length;
            if(Decode.WholeFile(Kind)) {
                if(budget<=0 || f.Length==0 || f.LastWriteTimeUtc==Last && Offset==f.Length && created==f.CreationTimeUtc.Ticks)return;
                Decode.TaskFile(f,Kind,b,now,ref budget);
                Last=f.LastWriteTimeUtc;Offset=f.Length;created=f.CreationTimeUtc.Ticks;
                return;
            }
            if(f.Length<Offset || f.CreationTimeUtc.Ticks!=created || (Offset==f.Length && f.LastWriteTimeUtc!=Last)) {
                Offset=0; Decoder=null; skip=false;Owner=0;
            }
            if(Offset==f.Length || budget<=0) return;
            using(var fs=new FileStream(PathName,FileMode.Open,FileAccess.Read,FileShare.ReadWrite|FileShare.Delete,65536,FileOptions.SequentialScan)) {
                if(Decoder==null) {
                    created=f.CreationTimeUtc.Ticks;
                    Decoder=new Decode(b,Kind,PathName);
                    long cap=Kind==Kind.Codex?67108864:33554432;
                    if(fs.Length>cap) {
                        Offset=fs.Length-cap; skip=true; b.Partial=true;
                        if(Kind==Kind.Codex) {
                            using(var reader=new StreamReader(fs,Encoding.UTF8,true,4096,true)) {
                                string first=reader.ReadLine();
                                if(first!=null && first.Length<1048576 && first.Contains("\"session_meta\"")) Decoder.Line(first,now);
                            }
                        }
                    }
                }
                fs.Position=Offset;
                long end=Math.Min(fs.Length,Offset+Math.Max(budget,2097152));
                int prefix=0;
                while(Offset+prefix<end) {
                    int n=fs.Read(buffer,prefix,(int)Math.Min(65536,end-Offset-prefix));
                    if(n==0)break;
                    // A log may grow after Poll() starts. Compare events with the
                    // timestamp of the read that actually observed their bytes.
                    var observed=DateTime.UtcNow;
                    int size=prefix+n, pos=0;
                    while(pos<size) {
                        int lf=Array.IndexOf<byte>(buffer,10,pos,size-pos);
                        if(lf<0) break;
                        int length=lf-pos;
                        if(!skip && length>0) {
                            // Avoid decoding tool outputs and world state snapshots.
                            int start=pos;
                            if(length>=3 && buffer[pos]==239 && buffer[pos+1]==187 && buffer[pos+2]==191) {start+=3;length-=3;}
                            if(Kind!=Kind.Codex || Relevant(buffer,start,length,b.Intent.Enabled))
                                Decoder.Line(Encoding.UTF8.GetString(buffer,start,length),observed);
                        }
                        skip=false; pos=lf+1;
                    }
                    Offset+=pos;
                    prefix=size-pos;
                    if(prefix>=1048576 || skip) {
                        if(!skip) b.Partial=true;
                        Offset+=prefix;prefix=0;skip=true;
                    } else if(pos>0 && prefix>0) Buffer.BlockCopy(buffer,pos,buffer,0,prefix);
                    budget-=n;
                }
                Last=f.LastWriteTimeUtc;
                if(Kind!=Kind.Inbox && Kind!=Kind.Trace) {Owner=ProcessReader.Writer(fs);checkedAt=now;}
            }
        }
        static bool Relevant(byte[] buf,int pos,int len,bool analyze) {
            string h=Encoding.UTF8.GetString(buf,pos,Math.Min(145,len));
            if(analyze && (h.Contains("\"exec_command_end\"") || h.Contains("\"user_message\"") || h.Contains("\"response_item\"") && h.Contains("\"user\"") || h.Contains("\"item_completed\"") &&
                (Encoding.UTF8.GetString(buf,pos,Math.Min(900,len)).Contains("\"UserMessage\"") ||
                 Encoding.UTF8.GetString(buf,pos,Math.Min(900,len)).Contains("\"CommandExecution\""))))return true;
            return h.Contains("\"model/rerouted\"") || h.Contains("\"token_usage_record\"") || h.Contains("\"turn_context\"") ||
                   h.Contains("\"session_meta\"") || h.Contains("\"token_count\"") || h.Contains("\"thread_settings_applied\"") ||
                   h.Contains("\"model_reroute\"") || h.Contains("\"task_started\"") || h.Contains("\"task_complete\"");
        }
    }
    sealed class Client {
        public string Name;
        public int Id;
        public long Bytes;
        public long? PrivateResident;
        public double? Cpu;
        public DateTime Started;
        public TimeSpan Time;
        public double Sampled;
    }
    sealed class ProcessReader {
        readonly Dictionary<int,Client> prev=new Dictionary<int,Client>();
        readonly Stopwatch clock=Stopwatch.StartNew();
        static readonly HashSet<string> names=new HashSet<string>(new[]{
            "codex","codex-cli","claude","claude-code","chatgpt","gemini","agy","antigravity","cursor",
            "windsurf","copilot","github-copilot","opencode","ollama","ollama app","ollama_llama_server",
            "lm studio","llama-server","deepseek","cherry studio","kiro","trae","qwen","doubao","kimi",
            "t3 code","t3 code (beta)","aider","jan","chatbox","openclaw","grok","codex-code-mode-host",
            "pi","omp","cline","cc-switch","opencode-cli"
        },StringComparer.OrdinalIgnoreCase);
        // Read-only FileProcessIdsUsingFileInformation, best effort on local NTFS.
        [DllImport("ntdll.dll")] static extern int NtQueryInformationFile(IntPtr h,out IoStatus status,IntPtr data,int length,int type);
        [StructLayout(LayoutKind.Sequential)] struct IoStatus {public IntPtr Status, Information;}
        static readonly int self=Process.GetCurrentProcess().Id;
        public static int Writer(FileStream fs) {
            var p=Marshal.AllocHGlobal(1032);
            try {
                if(NtQueryInformationFile(fs.SafeFileHandle.DangerousGetHandle(),out _,p,1032,47)!=0)return 0;
                int found=0,count=Marshal.ReadInt32(p);
                if(count<1 || count>128)return 0;
                for(int i=0;i<count;i++){
                    int id=Marshal.ReadInt32(p,(i+1)*IntPtr.Size);
                    if(id<=4 || id==self)continue;
                    if(found!=0 && found!=id)return 0;
                    found=id;
                }
                return found;
            }catch(EntryPointNotFoundException){return 0;}
            finally { Marshal.FreeHGlobal(p); }
        }
        public Client[] Scan(Dictionary<int,DateTime> pids,string extra) {
            var list=new List<Client>();
            var enabled=new HashSet<string>(names,StringComparer.OrdinalIgnoreCase);
            foreach(var str in extra.Split(',')) enabled.Add(str.Trim());
            foreach(var proc in Process.GetProcesses()) using(proc) {
                try {
                    string name=proc.ProcessName;
                    if(proc.Id==self || !enabled.Contains(name) && !pids.ContainsKey(proc.Id))continue;
                    var c=new Client{Id=proc.Id,Name=name,Time=proc.TotalProcessorTime,Sampled=clock.Elapsed.TotalSeconds,
                        Bytes=proc.WorkingSet64,Started=proc.StartTime.ToUniversalTime()};
                    if(!enabled.Contains(name) && c.Started>pids[c.Id])continue;
                    if(prev.TryGetValue(c.Id,out var last) && last.Started==c.Started && c.Sampled>last.Sampled && c.Time>=last.Time)
                        c.Cpu=Math.Min(100,(c.Time-last.Time).TotalSeconds*100/((c.Sampled-last.Sampled)*Environment.ProcessorCount));
                    list.Add(c);
                } catch(Exception e) when(e is InvalidOperationException || e is System.ComponentModel.Win32Exception || e is NotSupportedException) {}
            }
            prev.Clear();
            foreach(var c in list)prev[c.Id]=c;
            return list.OrderByDescending(c=>c.Cpu??0).ThenByDescending(c=>c.Bytes).ToArray();
        }
    }
    sealed class Snapshot {
        public DateTime At;
        public Receipt[] Rows=Array.Empty<Receipt>();
        public Quota[] Quotas=Array.Empty<Quota>();
        public Client[] Clients=Array.Empty<Client>();
        public Dictionary<string,SessionTotal> Totals=new Dictionary<string,SessionTotal>();
        public Dictionary<string,TaskReading> Readings=new Dictionary<string,TaskReading>();
        public Dictionary<string,int> Holders=new Dictionary<string,int>();
        public Dictionary<string,LiveSession> Live=new Dictionary<string,LiveSession>();
        public Dictionary<string,List<Client>> Tools=new Dictionary<string,List<Client>>();
        public Dictionary<string,ToolPeak> ToolPeaks=new Dictionary<string,ToolPeak>();
        public Dictionary<string,long> TranscriptBytes=new Dictionary<string,long>();
        public HashSet<string> Ambiguous=new HashSet<string>();
        public Dictionary<string,string> Titles=new Dictionary<string,string>();
        public Dictionary<string,ModelChange> Changes=new Dictionary<string,ModelChange>();
        public Dictionary<string,Notice> Alerts=new Dictionary<string,Notice>();
        public Guide Guide=new Guide();
        public Dictionary<string,Checkup> Checks=new Dictionary<string,Checkup>();
        public Dictionary<string,Signal> Intents=new Dictionary<string,Signal>();
        public Signal Signals(Receipt r)=>r!=null && Intents.TryGetValue(r.Conversation,out var s)?s:Signal.None;
        public string Title(string key) {
            if(Titles.TryGetValue(key,out var title)) {
                if(key.StartsWith("Claude\n",StringComparison.Ordinal) && key.IndexOf('/')>=0) {
                    string id=key.Split('/')[1];
                    return title+L.T(" · 子任务 ")+id.Substring(0,Math.Min(id.Length,5));
                }
                return title;
            }
            string session=key.Substring(key.IndexOf('\n')+1);
            return L.T("未命名会话  #")+session.Substring(Math.Max(0,session.Length-7));
        }
        public int Invalid,Files,Errors,Conflicts;
        public bool Partial,Busy;
        public string Problem="";
        public string[] Detected=Array.Empty<string>();
        public int Suppressed;
        public int Pid(Receipt r) {
            if(r==null || r.Pid<0 || Ambiguous.Contains(r.Conversation))return 0;
            bool direct=r.Pid>0;
            int pid=direct?r.Pid:Holders.TryGetValue(r.Conversation,out var found)?found:0;
            var client=Clients.FirstOrDefault(c=>c.Id==pid && c.Started<=r.At);
            if(client==null)return 0;
            return direct || Matches(r.Source,client)?pid:0;
        }
        public static bool Matches(string source,Client client) {
            string n=client.Name.ToLowerInvariant();
            return source=="Codex" && (n=="codex" || n=="codex-cli") || source=="Claude" && (n=="claude" || n=="claude-code") ||
                source=="Qwen Code" && n=="qwen" || source=="Antigravity" && (n=="agy" || n=="antigravity") || source=="Gemini CLI" && n=="gemini" ||
                (source=="omp" || source=="Pi" || source=="OpenClaw") && n==source.ToLowerInvariant();
        }
    }
    sealed class Monitor : IDisposable {
        readonly Book book=new Book();
        readonly GuardReader guard=new GuardReader();
        string guardRoot;
        readonly ProcessReader procs=new ProcessReader();
        readonly ToolProcesses tools=new ToolProcesses();
        NativeSessions nativeSessions;
        readonly Dictionary<string,Tail> files=new Dictionary<string,Tail>(StringComparer.OrdinalIgnoreCase);
        readonly Dictionary<string,UsageDb> databases=new Dictionary<string,UsageDb>(StringComparer.OrdinalIgnoreCase);
        readonly HashSet<string> detected=new HashSet<string>();
        readonly string testRoot;
        public Monitor(string fixtureRoot=null) { testRoot=fixtureRoot; }
        readonly List<FileSystemWatcher> watches=new List<FileSystemWatcher>();
        readonly ConcurrentDictionary<string,Kind> updates=new ConcurrentDictionary<string,Kind>(StringComparer.OrdinalIgnoreCase);
        readonly byte[] buffer=new byte[1048576+65536];
        DateTime lastScan, lastTrim;
        bool primed, warmed;
        volatile bool rescan;
        int errors;
        public string Extra="";
        public HealthVote[] Reviews=Array.Empty<HealthVote>();
        public bool Native=true,TrackTools=true;
        public bool Analyze { get=>book.Intent.Enabled; set=>book.Intent.Enabled=value; }
        static bool Accepted(string path,Kind k) {
            string n=Path.GetFileName(path);
            if(k==Kind.Cline)return n.EndsWith(".messages.json",StringComparison.OrdinalIgnoreCase);
            if(Decode.WholeFile(k))return n.Equals("ui_messages.json",StringComparison.OrdinalIgnoreCase);
            if(!n.EndsWith(".jsonl",StringComparison.OrdinalIgnoreCase))return false;
            if(k==Kind.Trace)return n.StartsWith("traces",StringComparison.OrdinalIgnoreCase);
            if(k==Kind.Qwen)return string.Equals(Path.GetFileName(Path.GetDirectoryName(path)),"chats",StringComparison.OrdinalIgnoreCase);
            if(k==Kind.Agy) return path.EndsWith(@"\.system_generated\logs\transcript.jsonl",StringComparison.OrdinalIgnoreCase);
            if(k==Kind.Gemini)return path.IndexOf(@"\chats\",StringComparison.OrdinalIgnoreCase)>=0;
            if(k==Kind.Codex)return n.StartsWith("rollout-");
            return true;
        }
        static string Glob(Kind k)=>k==Kind.Cline?"*.messages.json":Decode.WholeFile(k)?"ui_messages.json":"*.jsonl";
        void Watch(string root,Kind k) {
            if(watches.Any(w=>w.Path.Equals(root,StringComparison.OrdinalIgnoreCase)))return;
            var w=new FileSystemWatcher(root,Glob(k)) {IncludeSubdirectories=k!=Kind.Inbox,
                NotifyFilter=NotifyFilters.LastWrite|NotifyFilters.FileName|NotifyFilters.Size};
            FileSystemEventHandler add=(s,e)=>{if(Accepted(e.FullPath,k))updates[e.FullPath]=k;};
            w.Created+=add; w.Changed+=add; w.Renamed+=(s,e)=>add(s,e); w.Error+=(s,e)=>rescan=true;
            watches.Add(w);w.EnableRaisingEvents=true;
        }
        void Register(string path,Kind k) {
            if(!files.ContainsKey(path) && Accepted(path,k))files[path]=new Tail(path,k);
        }
        void Find(string root,Kind k,DateTime cut) {
            if(!Directory.Exists(root))return;
            if(k!=Kind.Inbox)detected.Add(k==Kind.ClineLegacy?"Cline":k==Kind.Gemini?"Gemini CLI":
                k==Kind.Qwen?"Qwen Code":k==Kind.Trace?"OpenTelemetry":k==Kind.Roo?"Roo Code":k==Kind.Agy?"Antigravity":k==Kind.Omp?"omp":k.ToString());
            try {Watch(root,k);}catch(Exception){errors++;}
            var dirs=new Stack<string>();
            dirs.Push(root);
            while(dirs.Count>0) {
                var dir=dirs.Pop();
                try {
                    if(k==Kind.Agy && dir!=root) {
                        string path=Path.Combine(dir,@".system_generated\logs\transcript.jsonl");
                        if(File.GetLastWriteTimeUtc(path)>cut)Register(path,k);
                        continue;
                    }
                    var di=new DirectoryInfo(dir);
                    foreach(var f in di.EnumerateFiles(Glob(k))) if(f.LastWriteTimeUtc>cut)Register(f.FullName,k);
                    if(k!=Kind.Inbox && (!Decode.WholeFile(k) || root==dir)) foreach(var sub in di.EnumerateDirectories())
                        if((sub.Attributes&FileAttributes.ReparsePoint)==0) dirs.Push(sub.FullName);
                }catch(Exception e) when(e is IOException || e is UnauthorizedAccessException){errors++;}
            }
        }
        void Database(string path,string name) {
            if(!File.Exists(path))return;
            detected.Add(name);
            if(!databases.ContainsKey(path))databases[path]=new UsageDb(path,name);
        }
        void Discover(DateTime now) {
            lastScan=now;rescan=false;errors=0;
            detected.Clear();
            var cut=now.AddHours(-6);
            foreach(string p in files.Keys.Where(p=>File.GetLastWriteTimeUtc(p)<cut).ToList()) files.Remove(p);
            foreach(string p in databases.Keys.Where(p=>!File.Exists(p)).ToList())databases.Remove(p);
            string home=testRoot??Paths.Home;
            string Root(string env,string fallback)=>testRoot==null?(Environment.GetEnvironmentVariable(env)??"").Trim().Or(fallback):fallback;
            Find(testRoot==null?Paths.Inbox:Path.Combine(home,"inbox"),Kind.Inbox,cut);
            if(!Native)return;
            string codex=Root("CODEX_HOME",Path.Combine(home,".codex")),claude=Root("CLAUDE_CONFIG_DIR",Path.Combine(home,".claude"));
            nativeSessions=new NativeSessions(home,codex,claude);
            Find(Path.Combine(codex,"sessions"),Kind.Codex,cut);
            guardRoot=Root("MODEL_DEGRADATION_GUARD_STATE_DIR",Path.Combine(codex,"model-degradation-guard"));
            Find(Path.Combine(claude,"projects"),Kind.Claude,cut);
            string qwen=Root("QWEN_RUNTIME_DIR",Root("QWEN_HOME",Path.Combine(home,".qwen")));
            Find(Path.Combine(qwen,"projects"),Kind.Qwen,cut);
            Find(Path.Combine(home,".otel"),Kind.Trace,cut);
            Find(Path.Combine(home,".gemini","tmp"),Kind.Gemini,cut);
            foreach(var s in new[]{"antigravity","antigravity-cli"}) Find(Path.Combine(home,".gemini",s,"brain"),Kind.Agy,cut);
            var pi=Root("PI_CODING_AGENT_DIR",Path.Combine(home,@".pi\agent"));
            Find(Root("PI_CODING_AGENT_SESSION_DIR",Path.Combine(pi,"sessions")),Kind.Pi,cut);
            Find(Path.Combine(home,@".omp\agent\sessions"),Kind.Omp,cut);
            var cline=Root("CLINE_DATA_DIR",Path.Combine(Root("CLINE_DIR",Path.Combine(home,".cline")),"data"));
            Find(Root("CLINE_SESSION_DATA_DIR",Path.Combine(cline,"sessions")),Kind.Cline,cut);
            Find(Path.Combine(cline,"tasks"),Kind.ClineLegacy,cut);
            string roaming=testRoot==null?Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData):Path.Combine(home,@"AppData\Roaming");
            foreach(string editor in new[]{"Code","Code - Insiders","Cursor","Windsurf","VSCodium"}) {
                string storage=Path.Combine(roaming,editor,@"User\globalStorage");
                Find(Path.Combine(storage,@"saoudrizwan.claude-dev\tasks"),Kind.ClineLegacy,cut);
                Find(Path.Combine(storage,@"rooveterinaryinc.roo-cline\tasks"),Kind.Roo,cut);
            }
            Database(Path.Combine(home,@".cc-switch\cc-switch.db"),"CC Switch");
            string data=Root("XDG_DATA_HOME",Path.Combine(home,@".local\share"));
            string db=Root("OPENCODE_DB","opencode.db");
            if(db!=":memory:")Database(Path.Combine(data,"opencode",db),"OpenCode");
            string agents=Path.Combine(Root("OPENCLAW_STATE_DIR",Path.Combine(home,".openclaw")),"agents");
            try {
                if(Directory.Exists(agents))foreach(var agent in new DirectoryInfo(agents).EnumerateDirectories()) {
                    if((agent.Attributes&FileAttributes.ReparsePoint)!=0)continue;
                    var ledger=Path.Combine(agent.FullName,@"agent\openclaw-agent.sqlite");
                    if(File.Exists(ledger))Database(ledger,"OpenClaw");
                    else Find(Path.Combine(agent.FullName,"sessions"),Kind.OpenClaw,cut);
                }
            }catch(Exception e) when(e is IOException || e is UnauthorizedAccessException){errors++;}
        }
        public Snapshot Poll() {
            DateTime now=DateTime.UtcNow;
            if(!primed || rescan || (now-lastScan).TotalMinutes>=5) Discover(now);
            primed=true;
            foreach(var p in updates.Keys) if(updates.TryRemove(p,out var k))Register(p,k);
            long budget=96*1024*1024;
            int failed=0;
            foreach(var t in files.Values.OrderByDescending(x=>File.GetLastWriteTimeUtc(x.PathName))) {
                try { t.Read(book,now,buffer,ref budget);t.CheckHolder(now); }
                catch(Exception e) when(e is IOException || e is UnauthorizedAccessException || Decode.BadData(e)){t.Owner=0;failed++;}
            }
            foreach(var source in databases.Values) {
                try {if(!source.Poll(book,now))failed++;}
                catch(Exception e) when(e is DllNotFoundException || e is EntryPointNotFoundException || e is BadImageFormatException ||
                    e is IOException || e is UnauthorizedAccessException || Decode.BadData(e)){failed++;}
            }
            if((now-lastTrim).TotalSeconds>10){
                book.Trim(now);lastTrim=now;
                book.Names.Trim(new HashSet<string>(files.Values.Where(t=>t.Kind==Kind.Claude)
                    .Select(t=>Path.GetFileNameWithoutExtension(t.PathName))));
            }
            var rows=book.Records();
            var result=new Snapshot{At=DateTime.UtcNow,Rows=rows,Quotas=book.Pools(),Files=files.Count+databases.Count,
                Detected=detected.OrderBy(s=>s).ToArray(),Suppressed=book.Suppressed,
                Partial=book.Partial,Busy=budget<=0,Invalid=book.Invalid,Errors=errors+failed,Conflicts=book.Conflicts};
            result.Changes=ModelChange.Collect(rows,book.Routes.Values,result.At);
            foreach(var n in book.Notices.Values)if(n.At<=now && n.At>now.AddHours(-6))result.Alerts[n.Key]=n;
            if(!result.Busy) {
                if(Native)foreach(var n in guard.Read(guardRoot,rows,now))result.Alerts[n.Key]=n;
                result.Intents=book.Intent.Snapshot(result.At);
                result.Guide=new Guide(rows,book.Completed,result.At,book.Rerouted,book.FirstTokenMs,book.Intent,book);
                result.Guide.Inspect(result,book,Reviews);
                result.Guide.Detect(book.Intent,result.At,result.Alerts,result.Checks);
            }
            result.Totals=book.Totals(rows,result.At);
            if(Native)foreach(var file in files.Values) {
                string key=file.Transcript;
                if(key==null)continue;
                result.TranscriptBytes.TryGetValue(key,out var prior);
                result.TranscriptBytes[key]=prior+file.Length;
            }
            foreach(var f in files.Values) if(f.Owner>0 && f.Decoder!=null) {
                string source=f.Kind==Kind.Qwen?"Qwen Code":f.Kind==Kind.Agy?"Antigravity":f.Kind==Kind.Gemini?"Gemini CLI":f.Kind==Kind.Omp?"omp":f.Kind.ToString();
                string key=source+"\n"+f.Decoder.Session;
                result.Holders[key]=result.Holders.TryGetValue(key,out int prev) && prev!=f.Owner?0:f.Owner;
            }
            var candidates=rows.Where(r=>r.Pid>0 && r.At<=result.At).GroupBy(r=>r.Pid)
                .ToDictionary(g=>g.Key,g=>g.Max(r=>r.At));
            foreach(var pair in book.Readings)if(pair.Value.Fresh(result.At)) {
                result.Readings[pair.Key]=pair.Value;
                if(!candidates.TryGetValue(pair.Value.Pid,out var last) || last<pair.Value.At)
                    candidates[pair.Value.Pid]=pair.Value.At;
            }
            result.Clients=procs.Scan(candidates,Extra);
            if(Native) {
                nativeSessions.Scan(result);
                if(TrackTools && testRoot==null)tools.Scan(result);
            }
            if(!result.Busy) {
                result.Titles=book.Names.Resolve(rows,Native,result.At,book.Routes.Keys.Concat(result.Alerts.Keys).Concat(result.Live.Keys));
                foreach(var n in result.Alerts.Values)if(n.Title!="" && !result.Titles.ContainsKey(n.Key))result.Titles[n.Key]=n.Title;
                foreach(var pair in result.Live)if(pair.Value.Title!="" && !result.Titles.ContainsKey(pair.Key))result.Titles[pair.Key]=pair.Value.Title;
                foreach(var pair in result.Readings)if(pair.Value.Title!="" && !result.Titles.ContainsKey(pair.Key) &&
                    pair.Key.StartsWith(pair.Value.Provider+"\n",StringComparison.Ordinal))result.Titles[pair.Key]=pair.Value.Title;
            }
            // Reclaim one-off large JSON strings after the initial catch-up only.
            if(!warmed && !result.Busy) {
                warmed=true;
                System.Runtime.GCSettings.LargeObjectHeapCompactionMode=System.Runtime.GCLargeObjectHeapCompactionMode.CompactOnce;
                GC.Collect(2,GCCollectionMode.Forced,true,true);
            }
            return result;
        }
        public void Dispose(){tools.Dispose();foreach(var w in watches)w.Dispose();}
    }
}
