using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Web.Script.Serialization;

namespace WhaleBar {
    // Keys are UI literals. Never pass a rendered message, title, prompt or model through this lookup.
    static class L {
        public const string Auto="auto",Chinese="zh-CN";
        public static readonly string[] Codes={Auto,Chinese,"zh-TW","en","ja","ko"};
        static readonly string[] names={"","简体中文","繁體中文","English","日本語","한국어"};
        static readonly string[] fonts={"Segoe UI","Microsoft YaHei UI","Microsoft JhengHei UI","Segoe UI","Yu Gothic UI","Malgun Gothic"};
        static readonly Dictionary<string,string> original=new Dictionary<string,string>();
        static volatile Dictionary<string,string> current=original;
        public static string Code {get;private set;}=Chinese;
        public static string Normalize(string choice)=>Array.IndexOf(Codes,choice)>=0?choice:Auto;
        public static string Resolve(string choice,string system) {
            choice=Normalize(choice);
            if(choice!=Auto)return choice;
            var tag=(system??"").Replace('_','-').ToLowerInvariant().Split('-');
            switch(tag[0]) {
                case "zh":
                    if(Array.IndexOf(tag,"hans")>=0)return Chinese;
                    foreach(var part in tag)if(part=="tw" || part=="hk" || part=="mo" || part=="hant" || part=="cht")return "zh-TW";
                    return Chinese;
                case "ja":case "ko":return tag[0];
                default:return "en";
            }
        }
        public static string T(string source)=>source!=null && current.TryGetValue(source,out var text)?text:source;
        public static string Name(string code)=>code==Auto?T("跟随系统"):names[Array.IndexOf(Codes,code)];
        public static string Font(string code)=>fonts[Array.IndexOf(Codes,code)];
        internal static Dictionary<string,string> Read(string code) {
            if(code==Chinese)return original;
            using(var stream=typeof(L).Assembly.GetManifestResourceStream("WhaleBar.lang."+code+".json")) {
                if(stream==null)return original;
                using(var reader=new StreamReader(stream))
                    return new JavaScriptSerializer().Deserialize<Dictionary<string,string>>(reader.ReadToEnd());
            }
        }
        public static void Apply(string preference) {
            string next=Resolve(preference,CultureInfo.CurrentUICulture.Name);
            if(Code==next)return;
            var pack=Read(next);
            Code=pack==original?Chinese:next;
            current=pack;
            Ocean.InterfaceFont=Font(Code);
        }
    }
}
