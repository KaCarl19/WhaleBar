using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Web.Script.Serialization;

namespace WhaleBar {
    // A live registration identifies a host. It never supplies a per-task CPU or memory value.
    sealed class LiveSession {
        public Client Host;
        public string Source,Title;
    }

    sealed class NativeSessions {
        readonly string claude,codex,home;
        readonly Func<FileStream,int> owner;
        readonly JavaScriptSerializer json=new JavaScriptSerializer{MaxJsonLength=65536,RecursionLimit=16};
        public NativeSessions(string home,string codex,string claude,Func<FileStream,int> owner=null) {
            this.home=home;
            this.codex=Path.Combine(codex,"thread-writer-locks");
            this.claude=Path.Combine(claude,"sessions");
            this.owner=owner??ProcessReader.Writer;
        }
        static bool Valid(string id)=>id.Length==36 && Guid.TryParseExact(id,"D",out var value) && value!=Guid.Empty;
        static bool Unavailable(Exception e)=>e is IOException || e is UnauthorizedAccessException ||
            e is System.Security.SecurityException || Decode.BadData(e);
        static FileStream Open(string path)=>new FileStream(path,FileMode.Open,FileAccess.Read,FileShare.ReadWrite|FileShare.Delete);
        static void Bind(Snapshot data,string key,Client host,string source,string title="") {
            if(data.Ambiguous.Contains(key))return;
            if(data.Live.TryGetValue(key,out var other) && other.Host!=host ||
                data.Holders.TryGetValue(key,out var pid) && pid!=host.Id &&
                (pid==0 || data.Clients.Any(c=>c.Id==pid && Snapshot.Matches(key.Split('\n')[0],c)))) {
                data.Live.Remove(key);
                data.Ambiguous.Add(key);
                return;
            }
            data.Live[key]=new LiveSession{Host=host,Source=source,Title=title};
        }
        void Registration(Snapshot data,Client c) {
            string path=Path.Combine(claude,c.Id.ToString(CultureInfo.InvariantCulture)+".json");
            try {
                if(!File.Exists(path))return;
                using(var fs=Open(path)) {
                    long length=fs.Length;
                    if(length==0 || length>65536)return;
                    var bytes=new byte[(int)length];
                    for(int offset=0;offset<bytes.Length;) {
                        int count=fs.Read(bytes,offset,bytes.Length-offset);
                        if(count==0)return;
                        offset+=count;
                    }
                    if(fs.Length!=length)return;
                    var obj=json.Deserialize<Dictionary<string,object>>(Encoding.UTF8.GetString(bytes));
                    string id=obj.Str("sessionId");
                    // procStart is the Windows process creation FILETIME, not the log timestamp.
                    if(!Valid(id) || obj.Num("pid")!=c.Id ||
                       obj.Str("procStart")!=c.Started.ToFileTimeUtc().ToString(CultureInfo.InvariantCulture))return;
                    Bind(data,"Claude\n"+id,c,"Claude 会话登记",SessionNames.Clean(obj.Str("name")));
                }
            }catch(Exception e) when(Unavailable(e)){}
        }
        void Locks(Snapshot data,string source,string path,IEnumerable<string> recent,bool discover) {
            if(!Directory.Exists(path) || !data.Clients.Any(c=>Snapshot.Matches(source,c)))return;
            var ids=new HashSet<string>(recent.Where(Valid).Distinct().Take(128),StringComparer.OrdinalIgnoreCase);
            if(discover)try {
                foreach(string f in Directory.EnumerateFiles(path,"*.lock").Take(128)) {
                    string id=Path.GetFileNameWithoutExtension(f);
                    if(Valid(id))ids.Add(id);
                }
            }catch(Exception e) when(Unavailable(e)){}
            foreach(string id in ids)try {
                string file=Path.Combine(path,id+".lock");
                if(!File.Exists(file))continue;
                using(var fs=Open(file)) {
                    int pid=owner(fs);
                    var c=data.Clients.FirstOrDefault(p=>p.Id==pid && Snapshot.Matches(source,p));
                    if(c!=null)Bind(data,source+"\n"+id,c,source+" 会话锁");
                }
            }catch(Exception e) when(Unavailable(e)){}
        }
        public void Scan(Snapshot data) {
            data.Live.Clear();data.Ambiguous.Clear();
            foreach(var c in data.Clients)if(Snapshot.Matches("Claude",c))Registration(data,c);
            IEnumerable<string> Recent(string source)=>data.Rows.Where(r=>r.Source==source && r.At<=data.At).Select(r=>r.Session);
            Locks(data,"Codex",codex,Recent("Codex"),true);
            // Antigravity keeps old presence files. Only probe UUIDs observed in recent transcripts.
            foreach(string dir in new[]{"antigravity","antigravity-cli"})
                Locks(data,"Antigravity",Path.Combine(home,".gemini",dir,"presence"),Recent("Antigravity"),false);
        }
    }
}
