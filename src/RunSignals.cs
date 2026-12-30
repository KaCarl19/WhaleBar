using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using Obj=System.Collections.Generic.Dictionary<string,object>;

namespace WhaleBar {
    // Keep outcomes, never the command, tool result, prompt or path.
    sealed class Outcome {
        public DateTime At;
        public string Run,Family;
        public bool Error;
        static readonly Regex validation=new Regex(
            @"^(?:(?:[^\r\n]*[\\/])?(?:pwsh|powershell|bash|sh)(?:\.exe)?[""']?\s+(?:-(?:NoProfile|NonInteractive)\s+)*-(?:c|command)\s+['""]?)?(?:dotnet(?:\.exe)?\s+(?<type>test|build)|(?:npm|pnpm|yarn|cargo|go)\s+(?:run\s+)?(?<type>test|build|check|lint)|(?:python3?(?:\.exe)?\s+-m\s+)?(?<type>pytest|unittest)|(?<type>msbuild|tsc|vitest|jest|eslint))\b",
            RegexOptions.IgnoreCase|RegexOptions.CultureInvariant,TimeSpan.FromMilliseconds(30));
        static string Category(object raw) {
            string cmd=raw as string;
            if(raw is object[] parts) {
                if(parts.Length>64 || parts.Any(x=>!(x is string)))return "";
                cmd=string.Join(" ",parts.Cast<string>());
            }
            // A compound shell invocation exposes only its final exit status.
            // Never assign that status to a test occurring somewhere in the script.
            if(string.IsNullOrWhiteSpace(cmd) || cmd.Length>2048 ||
                cmd.IndexOfAny(new[]{';','&','|','\r','\n','\x60','$','(',')'})>=0)return "";
            try {
                var m=validation.Match(cmd.TrimStart().TrimStart('"','\''));
                return m.Success?m.Groups["type"].Value.ToLowerInvariant():"";
            } catch(RegexMatchTimeoutException){return "";}
        }
        public static string Command(Obj obj) {
            if(obj==null || !obj.TryGetValue("command",out var value))return "";
            return Category(value);
        }
    }

    sealed partial class Decode {
        readonly Dictionary<string,Tuple<string,string,DateTime>> pendingTools=new Dictionary<string,Tuple<string,string,DateTime>>();
        void Result(string run,string call,string family,bool error,DateTime at) {
            if(call=="" || run=="" || !book.Intent.Enabled)return;
            string key=run+"\n"+call;
            if(book.Outcomes.TryGetValue(key,out var previous) && previous.At>=at)return;
            if(book.Outcomes.Count>=16000){book.Partial=true;return;}
            book.Outcomes[key]=new Outcome{At=at,Run=run,Family=family,Error=error};
        }
        void CodexCommand(Obj p,DateTime at) {
            string turn=p.Str("turn_id").Or(started);
            if(turn=="" || p.Str("thread_id").Or(session)!=session || started!="" && started!=turn)return;
            var item=p.Str("type")=="exec_command_end"?p:p.Map("item");
            if(item==null || item!=p && item.Str("type")!="CommandExecution")return;
            string status=item.Str("status").ToLowerInvariant();
            if(status!="" && status!="completed" && status!="success" && status!="failed")return;
            if(!item.TryGetValue("exit_code",out var code) && !item.TryGetValue("exitCode",out code))return;
            if(!(code is int n) || n<0 || status=="failed" && n==0)return;
            string family=Outcome.Command(item);
            // A non-zero search/grep exit is not evidence of a failed build.
            if(family!="")Result("Codex\n"+session+"\nturn/"+turn,item.Str("call_id").Or(item.Str("id")),family,n!=0,at);
        }
        void ClaudeCalls(Receipt r,Obj message) {
            if(r.Id=="" || !message.TryGetValue("content",out var body) || !(body is object[] blocks))return;
            foreach(var block in blocks.OfType<Obj>().Where(b=>b.Str("type")=="tool_use" && b.Str("id")!="")) {
                bool shell=block.Str("name")=="Bash";
                string family=shell?Outcome.Command(block.Map("input")):"";
                if(shell && family=="")continue;
                if(pendingTools.Count>=256)pendingTools.Remove(pendingTools.First().Key);
                pendingTools[r.Session+"\n"+block.Str("id")]=Tuple.Create(r.RunKey,family, r.At);
            }
        }
        bool ClaudeResults(Obj d,object content,DateTime at) {
            if(!(content is object[] parts))return false;
            bool found=false;
            string sid=d.Str("sessionId").Or(fileSession)+(d.Str("agentId")==""?"":"/"+d.Str("agentId"));
            foreach(var block in parts.OfType<Obj>().Where(b=>b.Str("type")=="tool_result")) {
                found=true;
                string id=block.Str("tool_use_id"),key=sid+"\n"+id;
                if(!pendingTools.TryGetValue(key,out var pair) || pair.Item3>at || at-pair.Item3>TimeSpan.FromHours(1))continue;
                pendingTools.Remove(key);
                if(block.TryGetValue("is_error",out var error) && error is bool fail)
                    Result(pair.Item1,id,pair.Item2,fail,at);
            }
            return found;
        }
        void ApiResult(Obj d,DateTime at) {
            string source=d.Str("provider").ToLowerInvariant(),id=d.Str("id"),sid=d.Str("session");
            string family=d.Str("kind");
            if(!Regex.IsMatch(source,@"^[a-z0-9][a-z0-9_.-]{0,47}$") || id=="" || sid=="" || d.Str("call_id")=="" ||
                !new[]{"test","build","tool","instruction","context","incomplete"}.Contains(family) ||
                !d.TryGetValue("ok",out var ok) || !(ok is bool success))throw new FormatException();
            Result(source+"\n"+sid+"\nresponse/"+source+"\n"+id,d.Str("call_id"),family=="tool"?"":family,!success,at);
        }
    }
}
