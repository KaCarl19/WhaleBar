using System;
using System.Diagnostics;
using System.Linq;
using System.Threading;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using WhaleBar;
class Inspect {
    [StructLayout(LayoutKind.Sequential)]
    struct MemoryInfo {
        public uint Size,Faults;
        public UIntPtr PeakWorkingSet,WorkingSet,PeakPaged,Paged,PeakNonPaged,NonPaged,PageFile,PeakPageFile;
    }
    [DllImport("kernel32.dll")] static extern bool GetProcessTimes(IntPtr p,out long created,out long end,out long kernel,out long user);
    [DllImport("psapi.dll")] static extern bool GetProcessMemoryInfo(IntPtr p,out MemoryInfo m,uint size);
    sealed class Counter {
        public long Cpu,Started,Bytes,At;
        public static Counter Read(Process process) {
            if(!GetProcessTimes(process.Handle,out long birth,out _,out long k,out long u))return null;
            long now=Stopwatch.GetTimestamp();
            if(!GetProcessMemoryInfo(process.Handle,out var m,(uint)Marshal.SizeOf(typeof(MemoryInfo))))return null;
            return new Counter{Started=birth,Cpu=k+u,At=now,Bytes=(long)m.WorkingSet.ToUInt64()};
        }
    }
    static void CrossCheck(IEnumerable<Client> linked) {
        var targets=linked.Distinct().Take(24).ToDictionary(c=>c.Id,c=>c.Started);
        if(targets.Count==0){Console.WriteLine("Win32 cross-check skipped, no associated processes");return;}
        var reader=new ProcessReader();
        var before=new Dictionary<int,Counter>();
        var picks=targets.Keys.ToDictionary(id=>id,id=>DateTime.UtcNow);
        double maxCpu=0,maxMem=0,maxGap=0;int comparisons=0;
        for(int round=0;round<4;round++) {
            var users=reader.Scan(picks,"").Where(c=>targets.TryGetValue(c.Id,out var s) && s==c.Started);
            foreach(var c in users)try {
                using(var p=Process.GetProcessById(c.Id)) {
                    var value=Counter.Read(p);
                    if(value==null || value.Started!=c.Started.ToFileTimeUtc())continue;
                    if(c.Cpu.HasValue && before.TryGetValue(c.Id,out var prev)) {
                        double seconds=(value.At-prev.At)/(double)Stopwatch.Frequency;
                        double cpu=(value.Cpu-prev.Cpu)*.00001/(seconds*Environment.ProcessorCount);
                        maxCpu=Math.Max(maxCpu,Math.Abs(cpu-c.Cpu.Value));
                        maxMem=Math.Max(maxMem,Math.Abs(value.Bytes-c.Bytes)/1048576d);
                        maxGap=Math.Max(maxGap,Math.Abs(value.Bytes-c.Bytes)*100d/Math.Max(1,value.Bytes));
                        comparisons++;
                    }
                    before[c.Id]=value;
                }
            }catch(Exception e) when(e is InvalidOperationException || e is System.ComponentModel.Win32Exception || e is ArgumentException){}
            if(round<3)Thread.Sleep(2000);
        }
        Console.WriteLine($"Win32 cross-check: {targets.Count} linked processes | {comparisons} pairs | max CPU gap {maxCpu:F4} pp | max working set gap {maxMem:F3} MiB ({maxGap:F3}%)");
    }
    static void CheckTools(Snapshot initial) {
        var before=new Dictionary<int,Counter>();
        int pairs=0,sums=0,privateSums=0;
        double maxMem=0,maxCpu=0,ms=0;
        using(var reader=new ToolProcesses())for(int i=0;i<4;i++) {
            var s=new Snapshot{At=DateTime.UtcNow,Live=initial.Live,Clients=initial.Clients};
            var timer=Stopwatch.StartNew();
            reader.Scan(s);
            ms+=timer.Elapsed.TotalMilliseconds;
            var usage=SessionUsage.Collect(s);
            foreach(var group in s.Tools) {
                var u=usage[group.Key];
                if(u.PrivateTools)privateSums++;
                if(u.SortBytes!=group.Value.Sum(c=>u.PrivateTools?c.PrivateResident.Value:c.Bytes) || u.Shown.Any(c=>initial.Clients.Any(h=>h.Id==c.Id)))
                    throw new InvalidOperationException("Host leaked into scoped worker readings");
                sums++;
                foreach(var c in group.Value)try {
                    using(var p=Process.GetProcessById(c.Id)) {
                        var n=new Counter{Started=p.StartTime.ToFileTimeUtc(),Cpu=p.TotalProcessorTime.Ticks,
                            At=Stopwatch.GetTimestamp(),Bytes=p.WorkingSet64};
                        if(n.Started!=c.Started.ToFileTimeUtc())continue;
                        if(c.Cpu.HasValue && before.TryGetValue(c.Id,out var last) && last.Started==n.Started) {
                            double cpu=(n.Cpu-last.Cpu)*.00001/((n.At-last.At)/(double)Stopwatch.Frequency*Environment.ProcessorCount);
                            maxCpu=Math.Max(maxCpu,Math.Abs(cpu-c.Cpu.Value));
                            maxMem=Math.Max(maxMem,Math.Abs(n.Bytes-c.Bytes)/1048576d);
                            pairs++;
                        }
                        before[c.Id]=n;
                    }
                }catch(Exception e) when(e is InvalidOperationException || e is System.ComponentModel.Win32Exception || e is ArgumentException){}
            }
            if(i<3)Thread.Sleep(1000);
        }
        Console.WriteLine($"Tool verification: {sums} session sums ({privateSums} private), {pairs} pairs, max CPU gap {maxCpu:F4} pp, working set gap {maxMem:F3} MiB, average scan {ms/4:F1}ms");
    }
    public static void Main() {
        using(var m=new WhaleBar.Monitor()) {
            for(int i=0;i<12;i++) {
                var timer=Stopwatch.StartNew();
                var s=m.Poll();
                var usage=SessionUsage.Collect(s);
                Console.WriteLine($"Tool coverage: {usage.Values.Count(u=>u.Tools.Length>0)} conversations with live workers, {usage.Keys.Count(s.TranscriptBytes.ContainsKey)} with dedicated transcripts, {usage.Values.Count(u=>u.GroupOnly)} shared only");
                Console.WriteLine("Verified tools: "+s.Tools.Count+" sessions, "+s.Tools.Values.Sum(v=>v.Count)+" processes | "+
                    string.Join(", ",s.Tools.SelectMany(pair=>pair.Value.Select(c=>pair.Key.Split('\n')[0]+" "+c.Name)).GroupBy(n=>n).Select(g=>g.Key+" "+g.Count())));
                Console.WriteLine("Live hosts: "+string.Join(", ",s.Live.GroupBy(p=>p.Value.Source).Select(g=>g.Key+" "+g.Count()+" / "+g.Select(p=>p.Value.Host.Id).Distinct().Count()+" PID"))+
                    $" | ambiguous {s.Ambiguous.Count} | before receipts {usage.Values.Count(u=>u.Last==null)} | scoped samples {usage.Values.Count(u=>u.Reading!=null)}");
                Console.WriteLine($"Thread totals {s.Totals.Count} | native totals {s.Totals.Values.Count(t=>t.Reported)} | mapped {usage.Values.Count(u=>u.Processes.Length>0)} | shared {usage.Values.Count(u=>u.Threads>1)}");
                Console.WriteLine($"Named sessions {s.Titles.Count} | model changes {s.Changes.Count} | explicit route notifications {s.Changes.Values.Count(c=>c.Routed)}");
                Console.WriteLine($"Discovered locations {s.Detected.Length} | suppressed duplicates {s.Suppressed} | session alerts {s.Alerts.Count}");
                foreach(var item in s.Alerts.Values.GroupBy(n=>n.Label))
                    Console.WriteLine($"Notice {item.Key}: {item.Count()} sessions");
                Console.WriteLine($"scan {timer.ElapsedMilliseconds}ms | files {s.Files} | records {s.Rows.Length} | invalid {s.Invalid} | conflicts {s.Conflicts} | errors {s.Errors} | limited {s.Partial} | busy {s.Busy} | holders {s.Holders.Count} | matched {s.Rows.Where(r=>s.Pid(r)>0).Select(r=>r.Session).Distinct().Count()} | quotas {s.Quotas.Length}");
                foreach(var g in s.Rows.GroupBy(r=>r.Source)) {
                    Console.WriteLine($"Named {g.Select(r=>r.Conversation).Distinct().Count(s.Titles.ContainsKey)} | task signals {g.Select(r=>r.Conversation).Distinct().Count(s.Intents.ContainsKey)} | eligible rounds {g.GroupBy(r=>r.RunKey).Count(rows=>s.Guide.For(rows.First(),new System.Collections.Generic.Dictionary<string,bool>()).Eligible)}");
                    Console.WriteLine($"{g.Key}: {g.Count()} records {g.Select(r=>r.Session).Distinct().Count()} sessions | response model {g.Count(r=>r.Returned!="")} | estimated {g.Count(r=>r.Estimate!=null)} | modes {string.Join(",",g.Select(r=>r.Mode).Distinct().Take(8))} | 60s {g.Count(r=>r.At>s.At.AddMinutes(-1))}");
                }
                if(i>=2 && !s.Busy) {
                    CheckTools(s);
                    CrossCheck(usage.Values.SelectMany(u=>u.Processes.Except(u.Tools)));break;
                }
                Thread.Sleep(1800);
            }
        }
    }
}
