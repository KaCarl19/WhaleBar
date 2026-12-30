using System;
using System.Collections.Generic;
using System.IO;
using System.Net;
using System.Text;
using System.Threading;
using System.Web.Script.Serialization;

namespace WhaleBar {
    // Only read public metadata. Never launch a URL or command supplied by a response.
    sealed class GitHubRelease {
        internal const string Releases="https://github.com/KaCarl19/WhaleBar/releases/";
        const string Endpoint="https://api.github.com/repos/KaCarl19/WhaleBar/releases/latest";
        internal const string Installer="WhaleBar-Setup-x64.msi", Portable="WhaleBar-Windows-x64.zip";
        internal static readonly Version Current=new Version(typeof(GitHubRelease).Assembly.GetName().Version.ToString(3));
        const int MaxBytes=256*1024;
        readonly string tag;
        internal readonly Version Latest;
        internal readonly string MsiUrl,ZipUrl;
        internal string Notes=>Releases+"tag/"+tag;
        internal bool Newer=>Latest>Current;

        GitHubRelease(string tag,Version version,object[] assets) {
            this.tag=tag;Latest=version;
            string prefix=Releases+"download/"+tag+"/";
            foreach(var a in assets) {
                var asset=a as Dictionary<string,object>;
                if(Field(asset,"state")!="uploaded")continue;
                string name=Field(asset,"name");
                if(name==Installer)MsiUrl=prefix+Installer;
                if(name==Portable)ZipUrl=prefix+Portable;
            }
        }
        static string Field(Dictionary<string,object> item,string key)=>
            item!=null && item.TryGetValue(key,out var value)?value as string:null;

        internal static GitHubRelease Read(Stream input) {
            var bytes=new byte[MaxBytes+1];
            int used=0,count;
            while((count=input.Read(bytes,used,bytes.Length-used))!=0) {
                used+=count;
                if(used>MaxBytes)throw new InvalidDataException();
            }
            var json=new JavaScriptSerializer{MaxJsonLength=MaxBytes,RecursionLimit=16};
            var item=json.DeserializeObject(new UTF8Encoding(false,true).GetString(bytes,0,used)) as Dictionary<string,object>;
            string tag=Field(item,"tag_name");
            if(string.IsNullOrEmpty(tag) || tag.Length>32 || tag[0]!='v' ||
                !Version.TryParse(tag.Substring(1),out var v) || v.Build<0 || v.Revision>=0 || tag!="v"+v ||
                !item.TryGetValue("draft",out var draft) || !Equals(false,draft) ||
                !item.TryGetValue("prerelease",out var preview) || !Equals(false,preview) ||
                !item.TryGetValue("assets",out var assets) || !(assets is object[] files))
                throw new InvalidDataException();
            return new GitHubRelease(tag,v,files);
        }

        internal static GitHubRelease Fetch(CancellationToken token) {
            token.ThrowIfCancellationRequested();
            var request=WebRequest.CreateHttp(Endpoint);
            request.UserAgent="WhaleBar-Update";
            request.Accept="application/vnd.github+json";
            request.AllowAutoRedirect=false;
            request.Timeout=request.ReadWriteTimeout=10000;
            request.CachePolicy=new System.Net.Cache.RequestCachePolicy(System.Net.Cache.RequestCacheLevel.NoCacheNoStore);
            using(token.Register(request.Abort)) {
                try {
                    using(var response=(HttpWebResponse)request.GetResponse()) {
                        if(response.StatusCode!=HttpStatusCode.OK || response.ContentLength>MaxBytes)
                            throw new InvalidDataException();
                        using(var input=response.GetResponseStream())return Read(input);
                    }
                }catch(WebException e) {
                    e.Response?.Dispose();
                    throw;
                }
            }
        }
    }
}
