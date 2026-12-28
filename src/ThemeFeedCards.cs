using System;
using System.Drawing;
using System.Linq;
using System.Collections.Generic;
using System.Windows.Forms;
namespace JiGe {
 internal sealed partial class ThemeCenterM1Page {
    // The controls own no images. Item.Cover is shared with the detail view.
    sealed class FeedSlot {
        internal Item Current;
        internal Label Name,State,Empty;
        internal PictureBox Picture;
        internal Button Detail,Action;
    }
    readonly List<FeedSlot> feedSlots=new List<FeedSlot>();
    Label feedLabel,pageLabel;
    void MakeFeedSlot(Item item,Control box,Control art){
        var slot=new FeedSlot();
        slot.Name=L(box,"",12,95,216,29,17,true);
        slot.State=L(box,"",12,124,222,21,12,false,true);
        slot.Empty=L(art,"加载封面…",53,19,157,40,13,false,true);
        slot.Picture=new PictureBox{SizeMode=PictureBoxSizeMode.Zoom,BackColor=Color.Transparent,Cursor=Cursors.Hand};
        Put(art,slot.Picture,10,4,207,71);
        Action detail=delegate{if(slot.Detail.Enabled)Open(slot.Current);};
        slot.Picture.Click+=delegate{detail();};
        slot.Detail=B(box,"detail-"+item.Id,"查看详情",12,146,105,28,detail);
        slot.Action=B(box,(item.Installed?"apply-":"get-")+item.Id,"",125,146,109,28,delegate{
            var current=slot.Current;
            if(current.Installed)ApplyThemeItem(current);else DownloadClick(current);
        },true);
        feedSlots.Add(slot);
        BindSlot(slot,item);
    }
    void BindSlot(FeedSlot s,Item i){
        s.Current=i;
        s.Name.Text=i.Name;
        s.State.Text=i.Status(active)+" · "+i.Size;
        s.Picture.Image=i.Skin==null?null:Cover(i);
        s.Picture.AccessibleName=i.Name+"预览";
        s.Empty.Text=coverMiss.Contains(i.Id)?"封面暂不可用":"加载封面…";
        s.Empty.Visible=i.Skin==null;s.Picture.Visible=i.Skin!=null;
        s.Detail.Enabled=i.Skin!=null&&busyId==null;
        s.Action.Text=i.Installed?(i.Id==active?"已应用":"应用"):i.Downloading?"取消 "+i.Progress+"%":i.Failed?"重试":CatalogClient.Bundled?"安装":"下载";
        s.Action.Enabled=i.Installed?i.Id!=active:i.Remote.Compatible&&(busyId==null||i.Downloading);
        if(i.Downloading)transferStatus=s.State;
        buttons[s.Action.AccessibleName=(i.Installed?"apply-":"get-")+i.Id]=s.Action;
        buttons[s.Detail.AccessibleName="detail-"+i.Id]=s.Detail;
    }
    // Once the new page has been rebound, dispose only covers no current
    // PictureBox can still reference. The tiny validated metadata is retained.
    void TrimFeedCovers(){
        var live=new HashSet<Item>(feedSlots.Select(s=>s.Current));
        foreach(var i in online.Values)
            if(i.Cover!=null&&!live.Contains(i)){
                i.Cover.Dispose();i.Cover=null;
            }
    }
    void ChangePageControls(){
        if(page!="广场"||feedLabel==null||feedLabel.IsDisposed)return;
        feedLabel.Text=feedStatus;
        if(pageLabel!=null&&!pageLabel.IsDisposed)pageLabel.Text=pageNumber+" / "+CatalogPins.Pages.Length;
        Button b;
        if(buttons.TryGetValue("previous",out b))b.Enabled=pageNumber>1;
        if(buttons.TryGetValue("next",out b))b.Enabled=pageNumber<CatalogPins.Pages.Length;
        for(int k=0;k<4;k++)if(buttons.TryGetValue("mode-"+k,out b)){
            b.Enabled=busyId==null;
            designOwner.ReviewM1Style(b,k==scenario);
        }
        if(buttons.TryGetValue("reload",out b))b.Enabled=busyId==null;
    }
    void CommitPage(){
        if(page!="广场"||IsDisposed)return;
        var rows=CatalogItems().Where(i=>query.Length==0||i.Name.IndexOf(query,StringComparison.OrdinalIgnoreCase)>=0).ToArray();
        if(rows.Length!=feedSlots.Count||feedLabel==null||feedLabel.IsDisposed){
            Render();return;
        }
        // Prepare every visible bitmap before changing any of the live controls.
        foreach(var row in rows)if(row.Skin!=null)Cover(row);
        foreach(var s in feedSlots){buttons.Remove(s.Detail.AccessibleName);buttons.Remove(s.Action.AccessibleName);}
        for(int j=0;j<rows.Length;j++)BindSlot(feedSlots[j],rows[j]);
        TrimFeedCovers();
        ChangePageControls();
        if(noticeLabel!=null&&!noticeLabel.IsDisposed)noticeLabel.Text=toast;
        if(!showFavorites&&searchBox!=null&&!searchBox.IsDisposed)searchBox.Text=query;
        if(operation!=null&&busyId==null)coverTimer.Start();
    }
 }
}

