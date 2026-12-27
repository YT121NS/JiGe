using System;
using System.Drawing;
using System.IO;
using System.Windows.Forms;

namespace JiGe {
internal sealed partial class ThemeCenterM1Page {
    bool importing;
    static bool ThemePackage(string file) {
        if(String.IsNullOrWhiteSpace(file))return false;
        return file.EndsWith(".jigetheme",StringComparison.OrdinalIgnoreCase)||
            file.EndsWith(".zip",StringComparison.OrdinalIgnoreCase);
    }
    string DropFile(IDataObject data) {
        if(data==null||fixture||page!="我的"||importing)return null;
        try{
            var files=data.GetData(DataFormats.FileDrop,false) as string[];
            return files!=null && files.Length==1 && ThemePackage(files[0])?files[0]:null;
        }catch(System.Runtime.InteropServices.ExternalException){return null;}
    }
    void WireThemeImport(){
        // The file picker is always available, including desktops without OLE drag/drop.
        try{AllowDrop=true;}catch(InvalidOperationException){return;}
        DragEnter+=delegate(object sender,DragEventArgs e){
            e.Effect=(e.AllowedEffect&DragDropEffects.Copy)!=0 && DropFile(e.Data)!=null?
                DragDropEffects.Copy:DragDropEffects.None;
        };
        DragDrop+=delegate(object sender,DragEventArgs e){
            var f=DropFile(e.Data);
            if(f!=null&&(e.AllowedEffect&DragDropEffects.Copy)!=0)ImportThemeFile(f);
        };
    }
    void ImportThemeFile(string file){
        if(importing||fixture||page!="我的")return;
        if(!ThemePackage(file)){Problem("请选择 .jigetheme 或 .zip 主题包。");return;}
        importing=true;
        try{ChangeLocal(()=>ThemeStore.Install(file,ConfirmThemeImport));}
        finally{importing=false;}
    }
    // Render only the staged, validated theme with the very same widget artwork as the gallery.
    bool ConfirmThemeImport(LocalTheme next,LocalTheme previous){
        bool replacing=previous!=null;
        var owner=FindForm();
        using(var image=NativeCover(new Item{Id=next.Id,Name=next.Name,Skin=next}))
        using(var dialog=new Form{
            Text=replacing?"更新组件主题":"安装组件主题",Name="ConfirmTheme",AutoScaleMode=AutoScaleMode.None,
            ClientSize=new Size(U(430),U(394)),Font=F(14),BackColor=paper,ForeColor=ink,
            FormBorderStyle=FormBorderStyle.FixedDialog,StartPosition=FormStartPosition.CenterParent,
            ShowInTaskbar=false,ShowIcon=false,MaximizeBox=false,MinimizeBox=false
        }){
            L(dialog,next.Name,22,14,386,33,19,true);
            L(dialog,next.Author+"   ·   "+(replacing?previous.Version+" → ":"")+next.Version,22,48,386,23,14,false,true);
            var art=Box(dialog,22,83,386,166,subtle);
            Put(art,new PictureBox{Image=image,SizeMode=PictureBoxSizeMode.Zoom,BackColor=Color.Transparent,AccessibleName="组件预览"},12,10,362,146);
            L(dialog,"主题编号  "+next.Id,22,260,386,24,14,false,true);
            L(dialog,active==next.Id?"更新后桌面组件会同步切换到新版本。":"安装后可在「我的主题」中应用，当前外观保持不变。",22,287,386,27,14);
            var cancel=new Capsule(surface,ink,border){Text="取消",DialogResult=DialogResult.Cancel,AccessibleName="cancel-theme"};
            var accept=new Capsule(green,paper,green){Text=replacing?"确认更新":"确认安装",DialogResult=DialogResult.OK,AccessibleName="confirm-theme"};
            Put(dialog,cancel,180,338,102,36);Put(dialog,accept,294,338,114,36);
            dialog.AcceptButton=accept;dialog.CancelButton=cancel;
#if M3_TEST
            dialog.StartPosition=FormStartPosition.Manual;
            dialog.Location=new Point(-16000,-16000);
#endif
            return dialog.ShowDialog(owner)==DialogResult.OK;
        }
    }
}
}
