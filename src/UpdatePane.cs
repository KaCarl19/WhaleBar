using System;
using System.Diagnostics;
using System.Drawing;
using System.Threading;
using System.Threading.Tasks;
using static WhaleBar.Ocean;

namespace WhaleBar {
    sealed partial class Float {
        CancellationTokenSource updateCheck;
        GitHubRelease release;
        bool checkFailed,linkFailed;

        async void CheckForUpdates() {
            if(updateCheck!=null || closing)return;
            using(var check=new CancellationTokenSource(TimeSpan.FromSeconds(12))) {
                updateCheck=check;
                checkFailed=linkFailed=false;release=null;paneMessage="";
                Invalidate();
                try {
                    var found=await Task.Run(()=>GitHubRelease.Fetch(check.Token));
                    if(!closing)release=found;
                }catch(Exception) {
                    checkFailed=true;
                }finally{
                    updateCheck=null;
                    if(!closing && !IsDisposed && pane==Pane.Updates)Invalidate();
                }
            }
        }

        void OpenReleaseLink(string url) {
            try {
                using(Process.Start(new ProcessStartInfo(url){UseShellExecute=true})){}
                linkFailed=false;
            }catch(System.ComponentModel.Win32Exception){linkFailed=true;}
            catch(InvalidOperationException){linkFailed=true;}
            Invalidate();
        }

        void UpdatePane(Graphics g) {
            bool checking=updateCheck!=null;
            var result=release;
            bool newer=result?.Newer==true;
            string status=checking?L.T("正在检查…"):checkFailed?L.T("检查失败，请重试"):result==null?L.T("尚未检查"):
                newer?L.T("发现新版本"):result.Latest==GitHubRelease.Current?L.T("已是最新版本"):L.T("本机版本更高");
            Box(g,15,152,326,82,12,Sea);
            Label(g,L.T("当前版本"),29,161,159,23,12,Sub);
            Label(g,"v"+GitHubRelease.Current,29,184,145,38,20,Ocean.Text,true);
            Label(g,L.T("最新稳定版"),192,161,135,23,12,Sub,false,2);
            Label(g,result==null?"—":"v"+result.Latest,174,184,153,38,20,newer?Aqua:Ocean.Text,true,2);
            Dot(g,checking || result==null && !checkFailed?Sub:checkFailed?Gold:Aqua,24,256,4);
            Label(g,status,37,241,300,30,13,checkFailed?Gold:Ocean.Text,true);
            if(newer && (result.MsiUrl!=null || result.ZipUrl!=null)) {
                if(result.MsiUrl!=null)ButtonAt(g,L.T("下载安装版")+"  MSI",16,276,157,30,()=>OpenReleaseLink(result.MsiUrl),result.MsiUrl,true);
                if(result.ZipUrl!=null)ButtonAt(g,L.T("下载免安装版")+"  ZIP",182,276,157,30,()=>OpenReleaseLink(result.ZipUrl),result.ZipUrl,true);
            }else{
                Label(g,newer?L.T("安装包尚未就绪，请查看发布页"):L.T("手动检查时才会访问 GitHub"),17,274,322,26,12,Sub);
            }
            string hint=linkFailed?L.T("无法打开浏览器，点击复制发布页链接"):newer?L.T("下载后先退出浮窗，再安装或解压"):L.T("不会上传对话、用量或电脑占用");
            string notes=result?.Notes??GitHubRelease.Releases+"latest";
            Label(g,linkFailed || paneMessage==""?hint:paneMessage,17,309,322,26,12,linkFailed?Gold:Sub);
            if(linkFailed)Link(16,308,324,28,notes,()=>{CopySetting(notes);linkFailed=false;});
            LineAt(g,Footer,W);
            ButtonAt(g,checking?L.T("正在检查…"):L.T("检查更新"),16,Footer+8,157,29,
                checking?null:(Action)CheckForUpdates,L.T("检查 GitHub 更新"),!checking);
            ButtonAt(g,L.T("查看发布页")+"  ↗",182,Footer+8,157,29,()=>OpenReleaseLink(notes),notes);
        }
    }
}
