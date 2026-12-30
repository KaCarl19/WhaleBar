using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using static WhaleBar.Ocean;

namespace WhaleBar {
    sealed partial class Float {
        internal static readonly string[] SortLabels={"最近活动","累计用量","每分钟","CPU","内存","标题"};
        bool sortOpen;
        internal static IGrouping<string,Receipt>[] OrderThreads(IGrouping<string,Receipt>[] items,Snapshot snapshot,
            Dictionary<string,SessionUsage> usage,int sort,bool ascending) {
            return OrderItems(items,g=>g.Key,g=>g,snapshot,usage,sort,ascending);
        }
        internal static string[] ResourceKeys(IGrouping<string,Receipt>[] sessions,Snapshot snapshot,
            Dictionary<string,SessionUsage> usage,int sort,bool ascending) {
            var items=sessions.ToDictionary(g=>g.Key);
            var extra=usage.Where(p=>!items.ContainsKey(p.Key) && (p.Value.Automatic || p.Value.Reading!=null)).Select(p=>p.Key).ToArray();
            if(extra.Length==0)return sessions.Select(g=>g.Key).ToArray();
            // Live sessions without a receipt have no token rate or activity timestamp in this window.
            var keys=sessions.Select(g=>g.Key).Concat(extra).ToArray();
            if(sort==0)return keys;
            return OrderItems(keys,k=>k,k=>items.TryGetValue(k,out var group)?group:null,snapshot,usage,sort,ascending);
        }
        static T[] OrderItems<T>(T[] items,Func<T,string> key,Func<T,IEnumerable<Receipt>> rows,Snapshot snapshot,
            Dictionary<string,SessionUsage> usage,int sort,bool ascending) {
            if(sort==5)return (ascending?items.OrderBy(g=>snapshot.Title(key(g)),StringComparer.CurrentCultureIgnoreCase):
                items.OrderByDescending(g=>snapshot.Title(key(g)),StringComparer.CurrentCultureIgnoreCase)).ToArray();
            if(sort==0)return ascending?items.Reverse().ToArray():items;
            double? Value(T item) {
                string k=key(item);
                switch(sort) {
                    case 1:return snapshot.Totals.TryGetValue(k,out var total)?total.Value:(double?)null;
                    case 2:return rows(item)?.Where(r=>r.At>snapshot.At.AddMinutes(-1)).Sum(r=>r.Total);
                    case 3:return usage[k].SortCpu;
                    case 4:return usage[k].SortBytes;
                    default:return null;
                }
            }
            // Keep unknown observations last in both directions, and ties in recent activity order.
            return items.OrderBy(g=>{
                double? n=Value(g);
                return n.HasValue?(ascending?n.Value:-n.Value):double.PositiveInfinity;
            }).ToArray();
        }
        void SortButton(Graphics g) {
            int y=Footer+8;
            string text=L.T(SortLabels[prefs.SortIndex])+(prefs.SortAscending?" ↑":" ↓");
            ButtonAt(g,L.T("排序  ")+text,109,y,111,29,()=>{sortOpen=!sortOpen;Invalidate();},
                L.T("点击切换排序，再点同一项反转顺序。\n共享总量和未知值排在单独读数之后。\n当前时段 ")+focusTotal.ToString("N0")+" Token",sortOpen);
        }
        void SortChoices(Graphics g) {
            int y=Footer-122;
            Link(0,109,W,Footer-109,L.T("关闭排序"),()=>{sortOpen=false;Invalidate();});
            Box(g,9,y,W-18,119,13,Border);
            Box(g,10,y+1,W-20,117,12,Ink);
            Label(g,L.T("排序方式"),21,y+4,100,27,12,Ocean.Text,true);
            Label(g,L.T("再点一次切换升降序"),122,y+4,210,27,11,Sub,false,2);
            for(int i=0;i<SortLabels.Length;i++) {
                int index=i;
                bool on=prefs.SortIndex==i;
                ButtonAt(g,L.T(SortLabels[i])+(on?prefs.SortAscending?" ↑":" ↓":""),19+108*(i%3),y+33+39*(i/3),101,33,()=>{
                    prefs.SortAscending=on?!prefs.SortAscending:index==5;
                    prefs.SortIndex=index;sortOpen=false;page=0;
                    RefreshView();Save();OpenPage(1);Invalidate();
                },i==3 || i==4?L.T("优先按本条上报或单独关联进程排序。共享总量和缺失值排在末尾。"):L.T(SortLabels[i]),on);
            }
        }
    }
}
