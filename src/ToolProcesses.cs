using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Runtime.InteropServices;
using System.Security.Principal;
using Microsoft.Win32.SafeHandles;

namespace WhaleBar {
    // Only match the client's session markers against conversations already verified on this host.
    // No command line, environment dictionary or arbitrary variable lookup is exposed.
    static class ToolMarker {
        static readonly string[] codex={"CODEX_THREAD_ID=","CODEX_SESSION_ID="};
        static readonly string[] claude={"CLAUDE_CODE_SESSION_ID=","CLAUDE_SESSION_ID="};
        [StructLayout(LayoutKind.Sequential)]
        struct BasicInfo {public IntPtr ExitStatus,Peb,Affinity,Priority,Id,Parent;}
        [DllImport("ntdll.dll")] static extern int NtQueryInformationProcess(SafeProcessHandle handle,int kind,
            out BasicInfo value,int length,out int size);
        [DllImport("kernel32.dll",EntryPoint="ReadProcessMemory")] static extern bool ReadPointer(SafeProcessHandle handle,
            IntPtr location,out IntPtr value,IntPtr count,out IntPtr bytes);
        [DllImport("kernel32.dll",EntryPoint="ReadProcessMemory")] static extern bool ReadBlock(SafeProcessHandle handle,
            IntPtr location,[Out] byte[] value,IntPtr count,out IntPtr bytes);
        [DllImport("advapi32.dll")] static extern bool OpenProcessToken(SafeProcessHandle handle,int access,out SafeAccessTokenHandle token);
        static readonly SecurityIdentifier owner=Identity();
        static SecurityIdentifier Identity(){using(var id=WindowsIdentity.GetCurrent())return id.User;}
        static bool SameUser(SafeProcessHandle handle) {
            if(!OpenProcessToken(handle,8,out var token))return false;
            using(token)using(var id=new WindowsIdentity(token.DangerousGetHandle()))return owner!=null && owner==id.User;
        }
        static IntPtr Pointer(SafeProcessHandle handle,IntPtr from,int offset) {
            if(from.ToInt64()<65536 || !ReadPointer(handle,IntPtr.Add(from,offset),out var value,(IntPtr)8,out var n) || n!=(IntPtr)8)
                return IntPtr.Zero;
            return value;
        }
        static bool EqualsAt(byte[] bytes,int pos,string text,int start=0) {
            for(int j=start;j<text.Length;j++,pos+=2) {
                int ch=bytes[pos],target=text[j];
                if(bytes[pos+1]!=0 || ch!=target && ((ch|32)<97 || (ch|32)>122 || (ch|32)!=(target|32)))return false;
            }
            return true;
        }
        internal static string Match(byte[] bytes,bool isCodex,string[] keys) {
            if(bytes.Length<4 || bytes.Length%2!=0)return null;
            string found=null;
            for(int at=0;at<bytes.Length;) {
                int end=at;
                while(end<bytes.Length && (bytes[end]!=0 || bytes[end+1]!=0))end+=2;
                if(end==bytes.Length)return null;
                if(end==at)return found;
                foreach(var marker in isCodex?codex:claude) {
                    int value=at+2*marker.Length;
                    if(value>end || !EqualsAt(bytes,at,marker))continue;
                    if(end-value!=72)return null;
                    string prefix=isCodex?"Codex\n":"Claude\n";
                    string key=keys.FirstOrDefault(k=>k.Length==prefix.Length+36 && k.StartsWith(prefix,StringComparison.Ordinal) &&
                        EqualsAt(bytes,value,k,prefix.Length));
                    if(key==null || found!=null && found!=key)return null;
                    found=key;
                }
                at=end+2;
            }
            return null;
        }
        public static string Identify(SafeProcessHandle handle,int parent,bool isCodex,string[] keys,byte[] buffer) {
            if(IntPtr.Size!=8 || keys.Length==0 || NtQueryInformationProcess(handle,0,out var info,Marshal.SizeOf(typeof(BasicInfo)),out _)!=0 ||
                info.Parent.ToInt64()!=parent || !SameUser(handle))return null;
            // x64 Windows process parameters. Unsupported layouts, truncation or changes fail closed.
            IntPtr parameters=Pointer(handle,info.Peb,0x20);
            IntPtr address=Pointer(handle,parameters,0x80);
            long length=Pointer(handle,parameters,0x3f0).ToInt64();
            if(address.ToInt64()<65536 || length<4 || length>buffer.Length || length%2!=0)return null;
            try {
                if(!ReadBlock(handle,address,buffer,(IntPtr)length,out var n) || n.ToInt64()!=length ||
                    address!=Pointer(handle,parameters,0x80) || length!=Pointer(handle,parameters,0x3f0).ToInt64())return null;
                if(buffer[length-1]!=0 || buffer[length-2]!=0 || buffer[length-3]!=0 || buffer[length-4]!=0)return null;
                return Match(buffer,isCodex,keys);
            }finally{Array.Clear(buffer,0,(int)length);}
        }
    }

    sealed class ToolPeak {
        public DateTime At;
        public long Bytes;
        public long? PrivateResident;
        public double CpuSeconds;
    }
    sealed class ToolProcesses : IDisposable {
        [StructLayout(LayoutKind.Sequential,CharSet=CharSet.Unicode)]
        struct Entry {
            public int Size,Usage,Id;
            public IntPtr Heap;
            public int Module,Threads,Parent,Priority,Flags;
            [MarshalAs(UnmanagedType.ByValTStr,SizeConst=260)] public string File;
        }
        [StructLayout(LayoutKind.Sequential)]
        struct Memory {
            public int Size,Faults;
            public UIntPtr Peak,Resident,PeakPaged,Paged,PeakNonPaged,NonPaged,PageFile,PeakPageFile;
            public UIntPtr Commit,PrivateResident;
            public ulong SharedCommit;
        }
        [DllImport("kernel32.dll")] static extern SafeFileHandle CreateToolhelp32Snapshot(int flags,int pid);
        [DllImport("kernel32.dll",CharSet=CharSet.Unicode)] static extern bool Process32First(SafeFileHandle snapshot,ref Entry entry);
        [DllImport("kernel32.dll",CharSet=CharSet.Unicode)] static extern bool Process32Next(SafeFileHandle snapshot,ref Entry entry);
        [DllImport("kernel32.dll")] static extern SafeProcessHandle OpenProcess(int rights,bool inherit,int pid);
        [DllImport("kernel32.dll")] static extern bool GetProcessTimes(SafeProcessHandle handle,out long start,out long exit,out long kernel,out long user);
        [DllImport("psapi.dll")] static extern bool GetProcessMemoryInfo(SafeProcessHandle handle,out Memory memory,int size);
        static readonly HashSet<string> workers=new HashSet<string>(StringComparer.OrdinalIgnoreCase){
            "pwsh.exe","powershell.exe","cmd.exe","bash.exe","sh.exe","node_repl.exe","node.exe","bun.exe","deno.exe",
            "python.exe","python3.exe","py.exe","uv.exe","dotnet.exe","java.exe","cargo.exe","rustc.exe","go.exe",
            "git.exe","rg.exe","npm.exe","msbuild.exe","cmake.exe","ninja.exe","cl.exe","csc.exe","make.exe"
        };
        static readonly int self=Process.GetCurrentProcess().Id;
        readonly Stopwatch clock=Stopwatch.StartNew();
        readonly byte[] buffer=new byte[131072];
        sealed class Tracked {
            public string Key;
            public Client Last;
            public SafeProcessHandle Times;
        }
        readonly Dictionary<int,Tracked> previous=new Dictionary<int,Tracked>();
        readonly Dictionary<string,ToolPeak> peaks=new Dictionary<string,ToolPeak>();
        DateTime lastAt;
        double lastTime;
        public void Dispose() {
            foreach(var tracked in previous.Values)tracked.Times.Dispose();
            previous.Clear();peaks.Clear();
        }
        static bool Unavailable(Exception e)=>e is EntryPointNotFoundException || e is DllNotFoundException ||
            e is System.Security.SecurityException || e is UnauthorizedAccessException || e is ArgumentException ||
            e is System.ComponentModel.Win32Exception || e is InvalidOperationException;
        static ILookup<int,Entry> Children() {
            var list=new List<Entry>();
            using(var snapshot=CreateToolhelp32Snapshot(2,0)) {
                var entry=new Entry{Size=Marshal.SizeOf(typeof(Entry))};
                if(!snapshot.IsInvalid && Process32First(snapshot,ref entry))do {
                    if(entry.Id!=self && workers.Contains(entry.File))list.Add(entry);
                }while(Process32Next(snapshot,ref entry));
            }
            return list.ToLookup(c=>c.Parent);
        }
        void Find(Snapshot data) {
            var hosts=data.Live.Where(p=>p.Key.StartsWith("Codex\n",StringComparison.Ordinal) ||
                p.Key.StartsWith("Claude\n",StringComparison.Ordinal)).GroupBy(p=>p.Value.Host).ToArray();
            if(hosts.Length==0)return;
            long cutoff=DateTime.UtcNow.ToFileTimeUtc();
            var children=Children();
            // Merely adding "python" to process discovery must not suppress legitimate tools.
            var excluded=new HashSet<int>(data.Live.Values.Select(s=>s.Host.Id));
            excluded.UnionWith(data.Holders.Values);
            excluded.UnionWith(data.Readings.Values.Select(r=>r.Pid));
            excluded.UnionWith(data.Rows.Where(r=>r.Pid>0 && r.At<=data.At).Select(r=>r.Pid));
            int remaining=256;
            foreach(var group in hosts) {
                var host=group.Key;
                bool isCodex=Snapshot.Matches("Codex",host);
                var keys=group.Select(p=>p.Key).ToArray();
                void Visit(Client parent,string inherited,int depth) {
                    if(depth>8)return;
                    foreach(var entry in children[parent.Id]) {
                        if(--remaining<0)return;
                        if(!excluded.Add(entry.Id))continue;
                        using(var h=OpenProcess(0x1000|0x10,false,entry.Id)) {
                            if(h.IsInvalid || !GetProcessTimes(h,out long birth,out long end,out long kernel,out long user) ||
                                end!=0 || birth<parent.Started.ToFileTimeUtc() || birth>cutoff)continue;
                            string key;
                            try {key=ToolMarker.Identify(h,entry.Parent,isCodex,keys,buffer);}
                            catch(Exception e) when(Unavailable(e)){continue;}
                            if(key==null || inherited!=null && key!=inherited)continue;
                            // EX2 adds private resident pages, distinct from committed private bytes.
                            int size=Marshal.SizeOf(typeof(Memory));
                            if(!GetProcessMemoryInfo(h,out var mem,size) && !GetProcessMemoryInfo(h,out mem,72))continue;
                            var c=new Client{Id=entry.Id,Name=System.IO.Path.GetFileNameWithoutExtension(entry.File),
                                Started=DateTime.FromFileTimeUtc(birth),Time=TimeSpan.FromTicks(kernel+user),
                                Sampled=clock.Elapsed.TotalSeconds,Bytes=(long)mem.Resident.ToUInt64()};
                            if(mem.Size==size && mem.PrivateResident.ToUInt64()<=mem.Resident.ToUInt64())
                                c.PrivateResident=(long)mem.PrivateResident.ToUInt64();
                            if(!data.Tools.TryGetValue(key,out var tasks))data.Tools[key]=tasks=new List<Client>();
                            tasks.Add(c);
                            Visit(c,key,depth+1);
                        }
                    }
                }
                Visit(host,null,0);
            }
        }
        // Keep a query-only time handle until the next scan so commands that exit between
        // samples can still contribute their final CPU time. Never retain a memory-read handle.
        void Finish(Tracked tracked) {
            using(var h=tracked.Times) {
                if(h.IsInvalid || !peaks.TryGetValue(tracked.Key,out var peak) ||
                    !GetProcessTimes(h,out long birth,out long end,out long kernel,out long user) ||
                    end==0 || birth!=tracked.Last.Started.ToFileTimeUtc())return;
                peak.CpuSeconds+=Math.Max(0,kernel+user-tracked.Last.Time.Ticks)/1e7;
            }
        }
        internal static double? Delta(Client c,Client last,DateTime start,double sampleTime) {
            if(last!=null && last.Started==c.Started && c.Time>=last.Time && c.Sampled>last.Sampled)
                return (c.Time-last.Time).TotalSeconds;
            if(start!=default && c.Started>=start && c.Sampled>sampleTime)return c.Time.TotalSeconds;
            return null;
        }
        public void Scan(Snapshot data) {
            data.Tools.Clear();data.ToolPeaks.Clear();
            DateTime now=DateTime.UtcNow;
            double sampled=clock.Elapsed.TotalSeconds;
            try {Find(data);}
            catch(Exception e) when(Unavailable(e)){data.Tools.Clear();Dispose();return;}
            var seen=new HashSet<int>();
            foreach(var pair in data.Tools) {
                if(!peaks.TryGetValue(pair.Key,out var peak))peaks[pair.Key]=peak=new ToolPeak();
                peak.At=now;
                peak.Bytes=Math.Max(peak.Bytes,pair.Value.Sum(c=>c.Bytes));
                if(pair.Value.All(c=>c.PrivateResident.HasValue))
                    peak.PrivateResident=Math.Max(peak.PrivateResident??0,pair.Value.Sum(c=>c.PrivateResident.Value));
                foreach(var c in pair.Value) {
                    seen.Add(c.Id);
                    if(previous.TryGetValue(c.Id,out var tracked) && (tracked.Last.Started!=c.Started || tracked.Key!=pair.Key)) {
                        Finish(tracked);tracked=null;
                    }
                    if(tracked==null)previous[c.Id]=tracked=new Tracked{Key=pair.Key,Times=OpenProcess(0x1000,false,c.Id)};
                    var elapsed=Delta(c,tracked.Last,lastAt,lastTime);
                    if(elapsed.HasValue) {
                        c.Cpu=Math.Min(100,100*elapsed.Value/(c.Sampled-(tracked.Last?.Sampled??lastTime))/Environment.ProcessorCount);
                        peak.CpuSeconds+=elapsed.Value;
                    }
                    tracked.Last=c;
                }
            }
            foreach(int pid in previous.Keys.Where(id=>!seen.Contains(id)).ToArray()) {
                Finish(previous[pid]);previous.Remove(pid);
            }
            foreach(string key in peaks.Keys.Where(k=>peaks[k].At<=now.AddHours(-6)).ToArray())peaks.Remove(key);
            foreach(var pair in peaks) {
                var p=pair.Value;
                data.ToolPeaks[pair.Key]=new ToolPeak{At=p.At,Bytes=p.Bytes,PrivateResident=p.PrivateResident,CpuSeconds=p.CpuSeconds};
            }
            lastAt=now;lastTime=sampled;
        }
    }
}
