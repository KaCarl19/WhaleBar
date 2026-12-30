using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Web.Script.Serialization;

namespace WhaleBar {
    // A route notification has its own clock. It is never a usage or billing record.
    sealed class ModelChange {
        public DateTime At;
        public string Conversation, Before, After, Kind, Turn="";
        public bool Routed=>Kind=="路由";
        public string Text=>L.T(Kind)+L.T("变更  ")+Before+" → "+After;
        public static Dictionary<string,ModelChange> Collect(Receipt[] rows,IEnumerable<ModelChange> notices,DateTime now) {
            var result=new Dictionary<string,ModelChange>();
            foreach(var change in notices)
                if(change.At<=now && change.At>now.AddHours(-6) &&
                   (!result.TryGetValue(change.Conversation,out var last) || change.At>last.At))
                    result[change.Conversation]=change;
            // Records are newest first. Compare consecutive observations from the same source only.
            var next=new Dictionary<string,Receipt>();
            foreach(var r in rows) {
                if(r.At>now || r.At<=now.AddHours(-6) || r.Returned=="" && r.Reported=="")continue;
                string key=r.Conversation;
                if(next.TryGetValue(key,out var n) && n.At>r.At && n.Evidence==r.Evidence && n.Model!=r.Model &&
                   n.Provider==r.Provider && (!result.TryGetValue(key,out var other) || n.At>other.At))
                    result[key]=new ModelChange{At=n.At,Conversation=key,Before=r.Model,After=n.Model,Kind=n.Evidence};
                next[key]=r;
            }
            return result;
        }
    }

    sealed class SessionNames {
        readonly Dictionary<string,string> claude=new Dictionary<string,string>(), auto=new Dictionary<string,string>();
        readonly Dictionary<string,string> codex=new Dictionary<string,string>();
        readonly Dictionary<string,string> harness=new Dictionary<string,string>();
        public void Rename(string key,string title) {
            title=Clean(title);
            if(title.Length>0)harness[key]=title;
        }
        DateTime refreshAt;
        public static string Clean(string s) {
            if(string.IsNullOrWhiteSpace(s))return "";
            var b=new StringBuilder();
            foreach(char ch in s) {
                if(b.Length>=192)break;
                if(ch>='\u202a' && ch<='\u202e' || ch>='\u2066' && ch<='\u2069')continue;
                b.Append(char.IsControl(ch) || ch=='\u2028' || ch=='\u2029'?' ':ch);
            }
            if(b.Length>0 && char.IsHighSurrogate(b[b.Length-1]))b.Length--;
            return b.ToString().Trim();
        }
        public void Claude(string id,string value,bool custom) {
            string title=Clean(value);
            if(id=="" || title=="")return;
            (custom?claude:auto)[id]=title;
        }
        public void Trim(HashSet<string> active) {
            foreach(var index in new[]{claude,auto})
                foreach(string key in index.Keys.Where(k=>!active.Contains(k)).ToArray())index.Remove(key);
        }
        public Dictionary<string,string> Resolve(Receipt[] rows,bool native,DateTime now,IEnumerable<string> routes) {
            var names=new Dictionary<string,string>();
            var wanted=new HashSet<string>();
            foreach(var r in rows) {
                if(r.Source=="Codex" && native)wanted.Add(r.Session);
                else if(r.Source=="Claude" && native) {
                    string[] ids=r.Session.Split('/');
                    if(claude.TryGetValue(ids[0],out var title) || auto.TryGetValue(ids[0],out title))
                        names[r.Conversation]=title;
                }else if(harness.TryGetValue(r.Conversation,out var name))names[r.Conversation]=name;
                else if(r.Title!="" && !names.ContainsKey(r.Conversation))names[r.Conversation]=r.Title;
            }
            if(harness.Count>0)foreach(var key in harness.Keys.Where(k=>!names.ContainsKey(k)).ToArray())harness.Remove(key);
            if(native)foreach(string key in routes) {
                if(key.StartsWith("Codex\n",StringComparison.Ordinal))wanted.Add(key.Substring(6));
                if(key.StartsWith("Claude\n",StringComparison.Ordinal) && !names.ContainsKey(key)) {
                    string parent=key.Substring(7).Split('/')[0];
                    if(claude.TryGetValue(parent,out var title) || auto.TryGetValue(parent,out title))names[key]=title;
                }
            }
            if(wanted.Count>0 && now>=refreshAt) {
                refreshAt=now.AddSeconds(30);
                var updated=new Dictionary<string,string>();
                try { ReadIndex(Path.Combine(Paths.Root("CODEX_HOME",".codex"),"session_index.jsonl"),wanted,updated); }
                catch(Exception e) when(e is IOException || e is UnauthorizedAccessException || e is ArgumentException) {}
                try { ReadHost(Path.Combine(Paths.Home,@".t3\userdata\statev2.sqlite"),wanted,updated); }
                catch(Exception e) when(e is DllNotFoundException || e is EntryPointNotFoundException || e is BadImageFormatException) {}
                codex.Clear();
                foreach(var pair in updated)codex[pair.Key]=pair.Value;
            }
            foreach(var id in wanted)if(codex.TryGetValue(id,out var title))names["Codex\n"+id]=title;
            return names;
        }
        internal static void ReadIndex(string path,HashSet<string> wanted,Dictionary<string,string> names) {
            if(!File.Exists(path))return;
            var json=new JavaScriptSerializer{MaxJsonLength=16384,RecursionLimit=6};
            using(var file=new FileStream(path,FileMode.Open,FileAccess.Read,FileShare.ReadWrite|FileShare.Delete)) {
                if(file.Length>4194304) file.Position=file.Length-4194304;
                using(var input=new StreamReader(file,Encoding.UTF8)) {
                    if(file.Position>0)input.ReadLine();
                    string line;
                    while((line=input.ReadLine())!=null) {
                        if(line.Length>16384)continue;
                        try {
                            var obj=json.DeserializeObject(line) as Dictionary<string,object>;
                            string id=obj.Str("id");
                            if(wanted.Contains(id) && obj.TryGetValue("thread_name",out var field)) {
                                var title=Clean(field as string);
                                if(title!="")names[id]=title;
                            }
                        }catch(Exception e) when(e is ArgumentException || e is InvalidOperationException || e is FormatException || e is OverflowException) {}
                    }
                }
            }
        }

        // Windows' built-in SQLite. Read-only, no busy retries or migrations.
        const string Library="winsqlite3.dll";
        [DllImport(Library,CallingConvention=CallingConvention.Cdecl)] static extern int sqlite3_open_v2(byte[] path,out IntPtr db,int flags,IntPtr vfs);
        [DllImport(Library,CallingConvention=CallingConvention.Cdecl)] static extern int sqlite3_prepare_v2(IntPtr db,byte[] sql,int size,out IntPtr stmt,IntPtr tail);
        [DllImport(Library,CallingConvention=CallingConvention.Cdecl)] static extern int sqlite3_step(IntPtr stmt);
        [DllImport(Library,CallingConvention=CallingConvention.Cdecl)] static extern IntPtr sqlite3_column_text16(IntPtr stmt,int i);
        [DllImport(Library,CallingConvention=CallingConvention.Cdecl)] static extern int sqlite3_finalize(IntPtr stmt);
        [DllImport(Library,CallingConvention=CallingConvention.Cdecl)] static extern int sqlite3_close(IntPtr db);
        [DllImport(Library,CallingConvention=CallingConvention.Cdecl)] static extern int sqlite3_column_count(IntPtr stmt);
        internal static void ReadHost(string path,HashSet<string> wanted,Dictionary<string,string> names) {
            if(!File.Exists(path))return;
            const string sql=@"SELECT substr(p.provider_thread_id,-36),substr(t.title,1,192)
                FROM orchestration_v2_projection_provider_threads p
                JOIN orchestration_v2_projection_threads t ON p.thread_id=t.thread_id
                WHERE p.driver='codex' AND t.deleted_at IS NULL AND substr(p.provider_thread_id,-37,1)=':'
                AND length(t.title)>0 ORDER BY p.updated_at DESC LIMIT 4096";
            var found=new HashSet<string>();
            Query(path,sql,row=>{
                var id=row[0];
                if(!wanted.Contains(id) || !Guid.TryParseExact(id,"D",out _) || !found.Add(id))return;
                var title=Clean(row[1]);
                if(title!="")names[id]=title;
            });
        }
        internal static bool Query(string path,string sql,Action<string[]> consume) {
            IntPtr db=IntPtr.Zero,stmt=IntPtr.Zero;
            try {
                if(sqlite3_open_v2(Encoding.UTF8.GetBytes(path+"\0"),out db,1,IntPtr.Zero)!=0)return false;
                if(sqlite3_prepare_v2(db,Encoding.UTF8.GetBytes(sql+"\0"),-1,out stmt,IntPtr.Zero)!=0)return false;
                int status,columns=sqlite3_column_count(stmt);
                while((status=sqlite3_step(stmt))==100) {
                    var row=new string[columns];
                    for(int i=0;i<columns;i++)row[i]=Marshal.PtrToStringUni(sqlite3_column_text16(stmt,i))??"";
                    consume(row);
                }
                return status==101;
            }finally {
                if(stmt!=IntPtr.Zero)sqlite3_finalize(stmt);
                if(db!=IntPtr.Zero)sqlite3_close(db);
            }
        }
    }
}
