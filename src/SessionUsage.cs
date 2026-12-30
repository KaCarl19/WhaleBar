using System;
using System.Collections.Generic;
using System.Linq;
using System.Drawing;
using static WhaleBar.Ocean;

namespace WhaleBar {
    // These samples come from an instrumented caller. They are independent of token receipts.
    sealed class TaskReading {
        public const int Lifetime=15;
        public int Pid;
        public string Provider;
        public string Title="";
        public bool Worker,Dedicated;
        public DateTime At,Start;
        public double? Cpu;
        public long? Bytes;
        public bool Fresh(DateTime now)=>At<=now && At>now.AddSeconds(-Lifetime);
        public static void Record(Book book,Dictionary<string,object> fields,DateTime at) {
            string provider=fields.Str("provider").ToLowerInvariant(),id=fields.Str("session");
            string key=fields.Str("source").Or(provider)+"\n"+id;
            long pid=fields.Num("pid")??0;
            var cpu=fields.Num("cpu_us");var elapsed=fields.Num("elapsed_us");var bytes=fields.Num("resident_bytes");
            bool worker=fields.Str("scope")=="worker_thread",dedicated=fields.Str("scope")=="worker_process";
            if(!System.Text.RegularExpressions.Regex.IsMatch(provider,@"^[a-z0-9][a-z0-9_.-]{0,47}$") ||
                id=="" || pid<=0 || pid>int.MaxValue || cpu==null && bytes==null ||
                fields.ContainsKey("scope") && !dedicated && (!worker || bytes.HasValue || cpu>elapsed) ||
                cpu.HasValue!=elapsed.HasValue || elapsed<=0 || elapsed>60000000 || cpu<0 ||
                cpu>elapsed*Environment.ProcessorCount || bytes<0 || bytes>9007199254740991L)throw new FormatException();
            if(book.Readings.TryGetValue(key,out var last)){if(at<=last.At)return;}
            else if(book.Readings.Count>=4096){book.Partial=true;return;}
            book.Readings[key]=new TaskReading{Provider=provider,Pid=(int)pid,At=at,Start=at.AddTicks(-10*(elapsed??0)),Bytes=bytes,
                Worker=worker,Dedicated=dedicated,Title=SessionNames.Clean(fields.Str("title")),
                Cpu=100d*cpu/elapsed/Environment.ProcessorCount};
        }
    }
    sealed class SessionUsage {
        public Client[] Processes=Array.Empty<Client>(),Shared=Array.Empty<Client>(),Separate=Array.Empty<Client>();
        public Client[] Tools=Array.Empty<Client>();
        public ToolPeak Peak;
        public Client[] Shown=>Tools.Length>0?Tools:Separate;
        public bool PrivateTools=>Tools.Length>0 && Tools.All(c=>c.PrivateResident.HasValue);
        public bool GroupOnly=>Reading==null && Shown.Length==0 && Shared.Length>0;
        public string Scope=>Reading!=null?L.T("本条"):Tools.Length>0?L.T("工具"):Shared.Length>0?L.T("单列"):L.T("进程");
        public int Threads;
        public string Owner,Source;
        public string SourceLabel {
            get {
                const string suffix=" 会话锁";
                    return Source!=null && Source.EndsWith(suffix,StringComparison.Ordinal)?
                    Source.Substring(0,Source.Length-suffix.Length)+L.T(suffix):L.T(Source);
            }
        }
        public bool Automatic,SharedClaim;
        public bool LiveResource=>Automatic || Reading!=null || SharedClaim;
        public Receipt Last;
        public TaskReading Reading;
        public static double? CpuTotal(Client[] clients)=>clients.Length==0 || clients.Any(c=>!c.Cpu.HasValue)?
            (double?)null:clients.Sum(c=>c.Cpu.Value);
        // Sorting keys never substitute a shared host for an individual measurement.
        public double? SortCpu=>Reading!=null?Reading.Cpu:CpuTotal(Shown);
        public long? SortBytes=>Reading!=null?Reading.Bytes:Shown.Length==0?(long?)null:
            PrivateTools?Tools.Sum(c=>c.PrivateResident.Value):Shown.Sum(c=>c.Bytes);
        public string Status=>Reading!=null?Reading.Dedicated?L.T("独立任务"):Reading.Worker?L.T("本条 · 线程"):L.T("本条 · 客户端"):Processes.Length==0?L.T("未关联"):
            Tools.Length>0?Tools.Length+L.T(" 个工具进程"):
            Threads>1?Separate.Length>0?L.T("另有共享进程"):L.T("共享 · ")+Threads+L.T(" 个会话"):Automatic?L.T("自动关联"):L.T("关联进程");
        public static Dictionary<string,SessionUsage> Collect(Snapshot data) {
            var result=new Dictionary<string,SessionUsage>();
            var owners=new Dictionary<int,HashSet<string>>();
            var live=data.Clients.ToDictionary(c=>c.Id);
            var rows=data.Rows.Where(r=>r.At<=data.At).ToLookup(r=>r.Conversation);
            foreach(string key in rows.Select(g=>g.Key).Union(data.Live.Keys).Union(data.Readings.Keys)) {
                var group=rows[key];
                var last=group.FirstOrDefault();
                var pids=new HashSet<int>();
                int primary=data.Pid(last);
                bool automatic=data.Live.TryGetValue(key,out var link);
                bool conflict=data.Ambiguous.Contains(key) || last?.Pid<0 ||
                    automatic && primary>0 && primary!=link.Host.Id;
                // A resumed conversation may have no token receipt from its current process yet.
                if(automatic)primary=link.Host.Id;
                if(conflict)primary=0;
                if(primary>0)pids.Add(primary);
                if(!automatic && !conflict && last!=null && (primary>0 || last.Pid==0))
                    foreach(var r in group.Skip(1).TakeWhile(r=>r.At>last.At.AddMinutes(-1))) {
                        int id=data.Pid(r);
                        if(id>0)pids.Add(id);
                    }
                if(primary==0 && pids.Count!=1)pids.Clear();
                TaskReading sample=null;
                if(!conflict && data.Readings.TryGetValue(key,out var reading) && reading.Fresh(data.At) &&
                    live.TryGetValue(reading.Pid,out var host) && host.Started<=reading.Start &&
                    (last==null?key.StartsWith(reading.Provider+"\n",StringComparison.Ordinal):
                    reading.Provider==last.Provider && (pids.Contains(reading.Pid) ||
                    last.Conversation==reading.Provider+"\n"+last.Session && last.Pid==0 && pids.Count==0))) {
                    sample=reading;pids.Add(reading.Pid);
                }
                if(last==null && pids.Count==0)continue;
                foreach(int id in pids) {
                    if(!owners.TryGetValue(id,out var keys))owners[id]=keys=new HashSet<string>();
                    keys.Add(key);
                }
                var tools=automatic && !conflict && data.Tools.TryGetValue(key,out var workers)?
                    workers.OrderByDescending(c=>c.Bytes).ToArray():Array.Empty<Client>();
                foreach(var c in tools)owners[c.Id]=new HashSet<string>{key};
                var clients=pids.OrderBy(pid=>pid).Select(pid=>live[pid]).Concat(tools).ToArray();
                data.ToolPeaks.TryGetValue(key,out var peak);
                result[key]=new SessionUsage{Processes=clients,Tools=tools,Peak=peak,Reading=sample,Last=last,Automatic=automatic && !conflict,
                    Source=sample!=null?sample.Dedicated?"独立任务":sample.Worker?"专用线程 CPU":"客户端按会话上报":conflict?"进程信息冲突":automatic?link.Source:
                    last.Pid>0?"回执 PID":primary>0?"日志持有进程":"同会话近期回执",Owner=key+"\n"+
                    string.Join(",",clients.Select(c=>c.Id+"@"+c.Started.Ticks))};
            }
            foreach(var item in result.Values) {
                if(item.Reading?.Dedicated==true && owners[item.Reading.Pid].Count>1) {
                    item.Reading=null;item.SharedClaim=true;item.Source="进程信息冲突";
                }
                item.Shared=item.Processes.Where(c=>owners[c.Id].Count>1).ToArray();
                item.Separate=item.Processes.Where(c=>owners[c.Id].Count==1).ToArray();
                item.Threads=item.Processes.SelectMany(c=>owners[c.Id]).Distinct().Count();
            }
            return result;
        }
    }

    sealed partial class Float {
        Dictionary<string,SessionUsage> usage=new Dictionary<string,SessionUsage>();
        SessionUsage CurrentUsage=>usage.TryGetValue(selected,out var u)?u:null;
        static string CpuValue(double? value)=>!value.HasValue?"—":value.Value>0 && value.Value<.05?"<0.1%":value.Value.ToString("0.0")+"%";
        static string ToolHistory(ToolPeak p)=>p==null?"":L.T("工具累计 CPU ")+p.CpuSeconds.ToString("0.##")+L.T(" 秒  ·  ")+
            (p.PrivateResident.HasValue?L.T("专用峰值 "):L.T("内存峰值 "))+Memory(p.PrivateResident??p.Bytes);
        string TranscriptSize(string key)=>data.TranscriptBytes.TryGetValue(key,out var n)?
            L.T("日志文件 ")+(n<1048576?Math.Ceiling(n/1024d)+" KB":Memory(n)):"";
        string UsageNumbers(SessionUsage u,string slot,bool header=false) {
            if(u==null || u.Processes.Length==0)return L.T("未关联");
            if(u.GroupOnly)return L.T("仅共享进程");
            double? cpu=u.SortCpu;long? mem=u.SortBytes;
            string prefix=u.Scope;
            string owner=u.Owner+prefix;
            string rate=cpu.HasValue?CpuValue(Smooth(slot+"cpu",cpu.Value,owner,.35,header)):"—";
            string bytes=mem.HasValue?Memory((long)Smooth(slot+"mem",mem.Value,owner,.35,header)):"—";
            return prefix+" "+rate+"   "+bytes;
        }
        void ResourceDetails(Graphics g) {
            var u=CurrentUsage;var clients=u.Processes;
            if(clients.Length==0) {
                Label(g,u.Source=="进程信息冲突"?u.SourceLabel:L.T("等待客户端登记、日志或 PID 回执"),16,198,324,27,12,Sub,false,1);
                Label(g,ToolHistory(u.Peak).Or(TranscriptSize(selected)).Or(L.T("无法确认时不估算 CPU 和内存")),16,222,324,24,12,Sub,false,1);
            }else{
                int count=Math.Max(1,(Footer-265)/26);
                string source=u.Reading!=null?u.SourceLabel+" · "+Age(u.Reading.At)+L.T("     下方为进程总量"):
                    ToolHistory(u.Peak).Or(u.SourceLabel+L.T("  ·  Windows 工作集"));
                Label(g,source,18,173,318,23,11,Sub);
                for(int i=0;i<Math.Min(count,clients.Length);i++) {
                    var c=clients[i];int y=196+26*i;
                    bool shared=u.Shared.Contains(c);
                    bool tool=u.Tools.Contains(c);
                    Label(g,shared?L.T("共享"):tool?L.T("工具"):L.T("关联"),18,y,38,25,11.5f,shared?Gold:tool?Aqua:Sub);
                    Label(g,c.Name+"  ·  "+c.Id,56,y,151,25,11.5f,Ocean.Text,true);
                    Label(g,CpuValue(c.Cpu)+"    "+Memory(tool && u.PrivateTools?c.PrivateResident.Value:c.Bytes),207,y,131,25,11.5f,Sub,false,2);
                }
                string note=u.Reading?.Worker==true?L.T("仅含此工作线程，其他线程和内存未计入"):u.Reading!=null?L.T("本条来自客户端，进程值仅供对照"):
                    u.Tools.Length>0?L.T("工具单独计量，不含客户端主进程"):u.Threads>1?L.T("共享部分无法拆分，未按 Token 分摊"):L.T("进程也可能处理其他任务");
                string disk=TranscriptSize(selected);
                if(disk!="" && u.Reading==null)note=disk+"  ·  "+(u.Tools.Length>0?L.T("本次监测期间统计"):u.Threads>1?L.T("共享部分不分摊"):L.T("进程可能有其他任务"));
                Label(g,clients.Length>count?L.T("另有 ")+(clients.Length-count)+L.T(" 个进程，点击查看"):note,12,Footer-69,332,26,11.5f,Sub,false,1);
                Link(12,172,W-24,Footer-213,UsageTip(selected));
            }
            ButtonAt(g,L.T("查看全部会话占用"),100,Footer-38,156,28,()=>SelectThread(""));
        }
        string UsageTip(string key) {
            string disk=TranscriptSize(key);
            if(disk!="")disk="\n"+disk+L.T("（文件长度，单独列出）");
            if(!usage.TryGetValue(key,out var u) || u.Processes.Length==0)
                return (u?.Source=="进程信息冲突"?L.T("进程信息冲突，暂不显示占用。"):L.T("等待客户端登记、会话锁、日志持有者或 PID 回执。"))+disk;
            var t=u.Reading;
            string source=t==null?u.SourceLabel:u.SourceLabel+"  ·  "+TimeBJ(t.At)+L.T(" 北京时间\n本条 CPU ")+
                CpuValue(t.Cpu)+L.T("   驻留内存 ")+(t.Bytes.HasValue?Memory(t.Bytes.Value):L.T("未提供"))+
                (t.Cpu.HasValue?L.T("   采样 ")+(t.At-t.Start).TotalSeconds.ToString("0.###")+L.T(" 秒"):"");
            return source+disk+(t?.Dedicated==true?"\n"+L.T("只统计此任务的独立进程，不含子进程。"):t?.Worker==true?L.T("\n仅计专用工作线程，不含其他线程或子进程。"):"")+
                (u.Tools.Length>0?L.T("\n工具按进程关系与会话编号核实，不含宿主。")+
                    (u.PrivateTools?L.T("\n工具显示专用工作集，已排除共享内存页。"):L.T("\n工具显示工作集，共享页可能重复。")):"")+
                (u.Peak!=null?"\n"+ToolHistory(u.Peak)+"  ·  "+Age(u.Peak.At)+L.T("采样\n本次监测以来的观测值，可能遗漏短任务。"):"")+
                (u.Threads>1?L.T("\n共享进程显示整组数据，不按会话分摊"):L.T("\n关联进程可能同时处理其他任务"))+
                "\n"+string.Join("\n",u.Processes.Take(12).Select(c=>(u.Shared.Contains(c)?L.T("共享 "):u.Tools.Contains(c)?L.T("工具 "):L.T("关联 "))+c.Name+"  PID "+c.Id+"   CPU "+CpuValue(c.Cpu)+
                    (c.PrivateResident.HasValue?L.T("   专用 ")+Memory(c.PrivateResident.Value):"")+L.T("   工作集 ")+Memory(c.Bytes)))+
                L.T("\nCPU 按整机计算，首次采样可能没有速率。");
        }
        void ResourceRow(Graphics g,string key,int i) {
            var u=usage[key];
            int y=Body+55*i;bool locked=selected==key;
            float over=RowGlow(g,"resources"+i,9,y,W-18,53,locked);
            if(u.Last!=null)Platforms.Draw(g,u.Last,20-over,y+16-over,22+over*2);
            else Platforms.DrawHost(g,key.Split('\n')[0],20-over,y+16-over,22+over*2);
            Label(g,data.Title(key),51,y+2,153,25,13,locked?Aqua:Ocean.Text,true);
            Label(g,u.Status,233,y+2,106,25,11.5f,u.Reading!=null || u.Tools.Length>0?Aqua:u.Threads>1?Gold:Sub,false,2);
            if(u.GroupOnly || u.Processes.Length==0) {
                string disk=TranscriptSize(key);
                string fallback=disk!=""?disk+"  ·  "+(u.GroupOnly?L.T("点开看共享进程"):L.T("暂无实时读数")):
                    u.GroupOnly?L.T("暂无单条读数  ·  点开看共享进程"):L.T("暂无可靠进程信息");
                Label(g,locked?u.GroupOnly?L.T("暂无单条读数，以下为共享用量"):L.T("暂时无法确认运行进程"):
                    ToolHistory(u.Peak).Or(fallback),51,y+26,288,22,11.5f,Sub);
            }else {
                bool measured=u.Reading!=null;
                string prefix=u.Scope;
                string owner=u.Owner+prefix;
                var cpu=measured?CpuValue(u.Reading.Cpu):MovingCpu(u.Shown,"threadCpu"+i,owner);
                long? bytes=u.SortBytes;
                string mem=bytes.HasValue?Memory((long)Smooth("threadMem"+i,bytes.Value,owner)):"—";
                Label(g,prefix,51,y+26,36,22,11.5f,Sub);
                Label(g,"CPU  "+cpu,89,y+26,113,22,12,Aqua,true);
                Label(g,(!measured && u.PrivateTools?L.T("专用内存  "):L.T("内存  "))+mem,197,y+26,142,22,12,Ocean.Text,false,2);
            }
            var details=data.Title(key)+"\n"+UsageTip(key)+"\n"+TotalHint(key);
            Link(9,y,W-18,53,details+
                (locked?L.T("\n点击解除锁定"):L.T("\n点击锁定此会话")),()=>SelectThread(locked?"":key));
            InfoButton(g,218,y+14,details,"resource:"+key,u.Last);
        }
    }
}
