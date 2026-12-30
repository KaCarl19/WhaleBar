using System;
using System.IO;
using System.Reflection;
using System.Diagnostics;
using System.Collections.Generic;
using System.Linq;
using System.Text;

// Build-time only. Uses the Windows Installer automation interface and Windows' cabinet tool.
static class Installer {
    static readonly string Version=AssemblyName.GetAssemblyName(Path.GetFullPath("release/WhaleBar/WhaleBar.exe")).Version.ToString(3);
    const string Upgrade="{58DA7DD9-050B-4709-B56D-B55D0BD9081B}";
    static readonly object engine=Activator.CreateInstance(Type.GetTypeFromProgID("WindowsInstaller.Installer",true));
    static object db;
    static readonly Dictionary<string,string[]> columns=new Dictionary<string,string[]>();
    static object Call(object o,string method,params object[] args)=>
        o.GetType().InvokeMember(method,BindingFlags.InvokeMethod,null,o,args);
    static object Get(object o,string prop,params object[] args)=>
        o.GetType().InvokeMember(prop,BindingFlags.GetProperty,null,o,args);
    static void Set(object o,string prop,params object[] args)=>
        o.GetType().InvokeMember(prop,BindingFlags.SetProperty,null,o,args);
    static string Q(string name)=>"`"+name+"`";
    static object Execute(string sql,object record=null) {
        try {
            var view=Call(db,"OpenView",sql);
            if(record==null)Call(view,"Execute");else Call(view,"Execute",record);
            return view;
        }catch(Exception ex) {
            var detail=Call(engine,"LastErrorRecord");
            throw new Exception(sql+"\n"+(detail==null?"":Call(detail,"FormatText")),ex);
        }
    }
    static void Table(string name,string fields,string primary=null) {
        string[] parts=fields.Split(',');
        var names=columns[name]=parts.Select(x=>x.Split(' ')[0]).ToArray();
        string decl=string.Join(", ",parts.Select((x,i)=>Q(names[i])+x.Substring(names[i].Length)));
        Execute("CREATE TABLE "+Q(name)+" ("+decl+" PRIMARY KEY "+string.Join(", ",(primary??names[0]).Split(' ').Select(Q))+")");
    }
    static void Row(string table,params object[] fields) {
        var names=columns[table];
        if(fields.Length>names.Length)throw new Exception(table);
        var use=Enumerable.Range(0,fields.Length).Where(i=>fields[i]!=null).ToArray();
        string cols=string.Join(", ",use.Select(i=>Q(names[i])));
        string values=string.Join(", ",use.Select(i=>fields[i] is int?fields[i].ToString():"'"+fields[i].ToString().Replace("'","''")+"'"));
        Execute("INSERT INTO "+Q(table)+" ("+cols+") VALUES ("+values+")");
    }
    static string NewId()=>Guid.NewGuid().ToString("B").ToUpperInvariant();
    static void Properties() {
        object summary=Get(db,"SummaryInformation",20);
        void Field(int id,object value)=>Set(summary,"Property",id,value);
        Field(2,"Installation Database");Field(3,"WhaleBar");Field(4,"WhaleBar");Field(7,"x64;1033");
        Field(9,NewId());Field(14,500);Field(15,10);Field(18,"WhaleBar installer builder");Field(19,2);
        Call(summary,"Persist");
        Table("Property","Property CHAR(72) NOT NULL,Value CHAR(0) NOT NULL LOCALIZABLE");
        void Prop(string key,string val)=>Row("Property",key,val);
        Prop("ProductName","WhaleBar");Prop("Manufacturer","WhaleBar");Prop("ProductLanguage","1033");
        Prop("ProductVersion",Version);Prop("ProductCode",NewId());Prop("UpgradeCode",Upgrade);
        Prop("SecureCustomProperties","WH_OLDER;WH_NEWER");Prop("ARPNOMODIFY","1");
        Prop("ARPPRODUCTICON","AppIcon");Prop("DefaultUIFont","BodyFont");
        Table("Upgrade","UpgradeCode CHAR(38) NOT NULL,VersionMin CHAR(20),VersionMax CHAR(20),Language CHAR(255),Attributes LONG NOT NULL,Remove CHAR(255),ActionProperty CHAR(72) NOT NULL","UpgradeCode VersionMin VersionMax Language Attributes");
        Row("Upgrade",Upgrade,null,Version,null,512,null,"WH_OLDER");
        Row("Upgrade",Upgrade,Version,null,null,2,null,"WH_NEWER");
        Table("LaunchCondition","Condition CHAR(255) NOT NULL,Description CHAR(255) NOT NULL LOCALIZABLE");
        Row("LaunchCondition","NOT WH_NEWER OR Installed","A newer version is already installed.");
        Row("LaunchCondition","VersionNT64 OR Installed","WhaleBar requires 64-bit Windows.");
    }
    static void Stream(string table,string name,string path) {
        var rec=Call(engine,"CreateRecord",2);
        Set(rec,"StringData",1,name);Call(rec,"SetStream",2,Path.GetFullPath(path));
        Execute("INSERT INTO "+Q(table)+" (`Name`, `Data`) VALUES (?, ?)",rec);
    }
    static void Files(string folder,string work) {
        Table("Directory","Directory CHAR(72) NOT NULL,Directory_Parent CHAR(72),DefaultDir CHAR(255) NOT NULL LOCALIZABLE");
        void Dir(string key,string parent,string name)=>Row("Directory",key,parent,name);
        Dir("TARGETDIR",null,"SourceDir");
        Dir("LocalAppDataFolder","TARGETDIR",".");Dir("AppPrograms","LocalAppDataFolder","Programs");
        Dir("INSTALLDIR","AppPrograms","WhaleBar");Dir("DocsDir","INSTALLDIR","docs");
        Dir("DesignDir","INSTALLDIR","design");Dir("BridgeDir","INSTALLDIR","bridge");
        Dir("DesktopFolder","TARGETDIR",".");Dir("ProgramMenuFolder","TARGETDIR",".");
        Table("Component","Component CHAR(72) NOT NULL,ComponentId CHAR(38),Directory_ CHAR(72) NOT NULL,Attributes SHORT NOT NULL,Condition CHAR(255),KeyPath CHAR(72)");
        Table("Feature","Feature CHAR(38) NOT NULL,Feature_Parent CHAR(38),Title CHAR(64) LOCALIZABLE,Description CHAR(255) LOCALIZABLE,Display SHORT,Level SHORT NOT NULL,Directory_ CHAR(72),Attributes SHORT NOT NULL");
        Row("Feature","WhaleBar",null,"WhaleBar",null,1,1,"INSTALLDIR",0);
        Table("FeatureComponents","Feature_ CHAR(38) NOT NULL,Component_ CHAR(72) NOT NULL","Feature_ Component_");
        Table("Registry","Registry CHAR(72) NOT NULL,Root SHORT NOT NULL,Key CHAR(255) NOT NULL LOCALIZABLE,Name CHAR(255) LOCALIZABLE,Value CHAR(0) LOCALIZABLE,Component_ CHAR(72) NOT NULL");
        void Component(string id,string guid,string directory) {
            Row("Component",id,guid,directory,260,null,id);
            Row("Registry",id,1,@"Software\WhaleBar\Installer",id,Version,id);
            Row("FeatureComponents","WhaleBar",id);
        }
        Component("Widget","{CD38E955-7A0D-43C7-B291-1EBC8DF1315F}","INSTALLDIR");
        Component("Docs","{551B1BAE-8478-4001-8E49-76E86DDD11F5}","DocsDir");
        Component("Design","{E13716AA-C261-406A-AFDA-20CF56773F7C}","DesignDir");
        Component("Bridge","{9BA7AAA2-7634-4856-B7B6-848C34E52B7F}","BridgeDir");
        Table("File","File CHAR(72) NOT NULL,Component_ CHAR(72) NOT NULL,FileName CHAR(255) NOT NULL LOCALIZABLE,FileSize LONG NOT NULL,Version CHAR(72),Language CHAR(20),Attributes SHORT,Sequence SHORT NOT NULL");
        Table("Media","DiskId SHORT NOT NULL,LastSequence SHORT NOT NULL,DiskPrompt CHAR(64) LOCALIZABLE,Cabinet CHAR(255),VolumeLabel CHAR(32),Source CHAR(72)");
        var ddf=new List<string>{".OPTION EXPLICIT",".Set CabinetNameTemplate=WhaleBar.cab",".Set DiskDirectory1=.",".Set CompressionType=MSZIP",".Set Cabinet=on",".Set Compress=on",".Set MaxDiskSize=0"};
        int seq=0;
        void Add(string id,string component,string path,string alias=null) {
            var file=new FileInfo(Path.Combine(folder,path));
            if(!file.Exists)throw new FileNotFoundException(path);
            Row("File",id,component,alias==null?file.Name:alias+"|"+file.Name,checked((int)file.Length),id=="Exe"?Version+".0":null,null,512,++seq);
            File.Copy(file.FullName,Path.Combine(work,id));
            ddf.Add(id+" "+id);
        }
        Add("Exe","Widget","WhaleBar.exe");Add("Guide","Widget","README.md");
        Add("Rates","Docs","docs/rates.md");Add("Protocol","Docs","docs/protocol.md");
        Add("Characters","Docs","docs/characters.md","CHARAC~1.MD");
        Add("Widgets","Design","design/widgets.html","WIDGETS.HTM");Add("Adapter","Bridge","bridge/whalebar.py");
        File.WriteAllLines(Path.Combine(work,"files.ddf"),ddf,Encoding.ASCII);
        using(var proc=Process.Start(new ProcessStartInfo(Path.Combine(Environment.SystemDirectory,"makecab.exe"),"/F files.ddf"){
            WorkingDirectory=work,UseShellExecute=false,CreateNoWindow=true})) {
            proc.WaitForExit();if(proc.ExitCode!=0)throw new Exception("Cabinet generation failed");
        }
        Row("Media",1,seq,null,"#WhaleBar.cab");
        Stream("_Streams","WhaleBar.cab",Path.Combine(work,"WhaleBar.cab"));
        Table("Icon","Name CHAR(72) NOT NULL,Data OBJECT NOT NULL");
        Stream("Icon","AppIcon","out/WhaleBar.ico");
        Table("Shortcut","Shortcut CHAR(72) NOT NULL,Directory_ CHAR(72) NOT NULL,Name CHAR(128) NOT NULL LOCALIZABLE,Component_ CHAR(72) NOT NULL,Target CHAR(72) NOT NULL,Arguments CHAR(255),Description CHAR(255) LOCALIZABLE,Hotkey SHORT,Icon_ CHAR(72),IconIndex SHORT,ShowCmd SHORT,WkDir CHAR(72),DisplayResourceDLL CHAR(255),DisplayResourceId SHORT,DescriptionResourceDLL CHAR(255),DescriptionResourceId SHORT");
        foreach(string target in new[]{"DesktopFolder","ProgramMenuFolder"})
            Row("Shortcut",target,target,"WhaleBar","Widget","[#Exe]",null,"WhaleBar",null,null,null,1,"INSTALLDIR");
    }
    static void Sequences() {
        void Sequence(string table,string actions) {
            Table(table,"Action CHAR(72) NOT NULL,Condition CHAR(255),Sequence SHORT");
            foreach(string entry in actions.Split(' ')) {
                string[] pair=entry.Split(':');
                Row(table,pair[1],pair.Length>2?pair[2].Replace('+',' '):null,int.Parse(pair[0]));
            }
        }
        const string cost="800:CostInitialize 900:FileCost 1000:CostFinalize ";
        const string check="25:FindRelatedProducts:NOT+Installed 100:LaunchConditions 700:ValidateProductID ";
        Sequence("InstallExecuteSequence",check+cost+
            "1200:InstallValidate 1500:InstallInitialize 1510:RemoveExistingProducts:WH_OLDER 1600:ProcessComponents "+
            "1800:UnpublishFeatures 2600:RemoveRegistryValues 3200:RemoveShortcuts "+
            "3500:RemoveFiles 3600:RemoveFolders 3700:CreateFolders 4000:InstallFiles 4500:CreateShortcuts "+
            "5000:WriteRegistryValues 6000:RegisterUser 6100:RegisterProduct 6200:PublishFeatures 6400:PublishProduct 6600:InstallFinalize");
        Sequence("InstallUISequence",check+cost+"1100:Welcome:NOT+Installed 1300:ExecuteAction");
        Sequence("AdminExecuteSequence",cost+"1400:InstallValidate 1500:InstallInitialize 3900:InstallAdminPackage 4000:InstallFiles 6600:InstallFinalize");
        Sequence("AdminUISequence",cost+"1300:ExecuteAction");
        Table("TextStyle","TextStyle CHAR(72) NOT NULL,FaceName CHAR(32) NOT NULL LOCALIZABLE,Size SHORT NOT NULL,Color LONG,StyleBits SHORT");
        Row("TextStyle","BodyFont","Segoe UI",9);
        Row("TextStyle","HeadingFont","Segoe UI",13,0,1);
        Table("Dialog","Dialog CHAR(72) NOT NULL,HCentering SHORT NOT NULL,VCentering SHORT NOT NULL,Width SHORT NOT NULL,Height SHORT NOT NULL,Attributes LONG,Title CHAR(128) LOCALIZABLE,Control_First CHAR(50) NOT NULL,Control_Default CHAR(50),Control_Cancel CHAR(50)");
        Row("Dialog","Welcome",50,50,321,149,3,"WhaleBar Setup","Install","Install","Cancel");
        Table("Control","Dialog_ CHAR(72) NOT NULL,Control CHAR(50) NOT NULL,Type CHAR(20) NOT NULL,X SHORT NOT NULL,Y SHORT NOT NULL,Width SHORT NOT NULL,Height SHORT NOT NULL,Attributes LONG,Property CHAR(50),Text CHAR(0) LOCALIZABLE,Control_Next CHAR(50),Help CHAR(50) LOCALIZABLE","Dialog_ Control");
        Row("Control","Welcome","Heading","Text",16,13,282,20,3,null,"{\\HeadingFont}Install WhaleBar");
        Row("Control","Welcome","Intro","Text",16,41,286,53,3,null,"Install for your Windows account. Open WhaleBar from the desktop or Start menu after setup. Existing preferences are kept.");
        Row("Control","Welcome","Line","Line",0,100,321,0,1);
        Row("Control","Welcome","Install","PushButton",154,114,72,21,3,null,"&Install","Cancel");
        Row("Control","Welcome","Cancel","PushButton",234,114,72,21,3,null,"&Cancel","Install");
        Table("ControlEvent","Dialog_ CHAR(72) NOT NULL,Control_ CHAR(50) NOT NULL,Event CHAR(50) NOT NULL,Argument CHAR(255) NOT NULL LOCALIZABLE,Condition CHAR(255),Ordering SHORT","Dialog_ Control_ Event Argument Condition");
        Row("ControlEvent","Welcome","Install","EndDialog","Return","1",1);
        Row("ControlEvent","Welcome","Cancel","EndDialog","Exit","1",1);
    }
    static void Main() {
        string work=Path.GetFullPath("out/msi-"+Guid.NewGuid().ToString("N"));
        string target=Path.GetFullPath("release/WhaleBar-Setup-x64.msi");
        Directory.CreateDirectory(work);
        try {
            db=Call(engine,"OpenDatabase",target,3);
            Properties();Files(Path.GetFullPath("release/WhaleBar"),work);Sequences();
            Call(db,"Commit");
            Console.WriteLine("Built "+target);
        }finally{
            foreach(var path in Directory.GetFiles(work))File.Delete(path);
            Directory.Delete(work);
        }
    }
}
