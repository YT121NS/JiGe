using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Linq;
using System.Windows.Forms;

namespace JiGe {
    internal sealed partial class ControlPanelWindow {
        string chosenAppearancePreset;
        Action refreshAdvancedTheme;
        int RenderPresetManager(int y) {
            var library=new ControlAppearancePresets();
            var entries=library.All().ToArray();
            int index=Array.FindIndex(entries,p=>p.Id==chosenAppearancePreset);
            if(index<0) index=0;
            var selected=entries[index];
            var present=Card(y,112);
            CardText(present,"外观预设","官方主题不可修改；自定义预设只记录外观与显示偏好。");
            Choice(present,entries.Select(p=>(p.Official?"官方 · ":"自定义 · ")+p.Name).ToArray(),index,i=>{
                selected=entries[i]; chosenAppearancePreset=selected.Id;
            },16,68,197);
            var apply=Button("应用",true); Place(present,apply,222,68,62,30);
            var save=Button("另存",false); Place(present,save,293,68,62,30);
            var menuButton=Button("···",false); Place(present,menuButton,364,68,46,30);
            menuButton.AccessibleName="管理外观预设";
            tips.SetToolTip(menuButton,"重命名、复制、更新、删除、导入和导出");
            save.Enabled=library.CanWrite;
            apply.Click+=delegate {
                if(testMode) return;
                var next=selected.ApplyTo(WidgetUiPreferences.Load());
                if(next.Save()) { PaintPage(true); Result(true,next.ThemeWarning.Length>0?next.ThemeWarning:"已应用："+selected.Name); }
                else Result(false);
            };
            save.Click+=delegate {
                if(testMode)return;
                string name=PresetName("另存当前样式",library.FreeName("新外观预设"));
                if(name==null)return;
                SavedPreset(library.Add(name,WidgetUiPreferences.Load()));
            };
            if(!library.CanWrite) message.Text="自定义预设文件无法读取，已保留原文件；官方预设仍可用。";
            menuButton.Click+=delegate {
                var menu=PanelMenu();
                var rename=menu.Items.Add("重命名",null,delegate {
                    if(testMode)return;
                    string name=PresetName("重命名预设",selected.Name); if(name==null)return;
                    if(library.Rename(selected,name)) {PaintPage(true);Result(true,"预设已重命名。");} else PresetFailed();
                });
                var duplicate=menu.Items.Add("复制为自定义预设",null,delegate {
                    if(testMode)return;
                    string name=PresetName("复制外观预设",library.FreeName(selected.Name+" 副本"));
                    if(name!=null) SavedPreset(library.Duplicate(selected,name));
                });
                var update=menu.Items.Add("用当前组件外观更新",null,delegate {
                    if(testMode || MessageBox.Show(this,"用当前组件的外观替换这个自定义预设？",Text,MessageBoxButtons.YesNo)!=DialogResult.Yes)return;
                    if(library.Update(selected,WidgetUiPreferences.Load())) Result(true,"预设已更新。"); else PresetFailed();
                });
                var delete=menu.Items.Add("删除预设",null,delegate {
                    if(testMode || MessageBox.Show(this,"删除自定义预设「"+selected.Name+"」？当前应用的外观不会变化。",Text,MessageBoxButtons.YesNo)!=DialogResult.Yes)return;
                    if(library.Delete(selected)) {chosenAppearancePreset=null; PaintPage(true);Result(true,"已删除预设。");} else PresetFailed();
                });
                rename.Enabled=update.Enabled=delete.Enabled=library.CanWrite&&!selected.Official;
                duplicate.Enabled=library.CanWrite;
                menu.Items.Add(new ToolStripSeparator());
                var import=menu.Items.Add("导入预设…",null,delegate {
                    if(testMode)return;
                    using(var file=new OpenFileDialog {CheckFileExists=true,Multiselect=false,Filter="几格外观预设 (*.json)|*.json"}) {
                        if(file.ShowDialog(this)!=DialogResult.OK)return;
                        string name; WidgetUiPreferences style;
                        if(!library.ReadImport(file.FileName,out name,out style)){message.Text="无法识别这个外观预设文件。";return;}
                        if(style.ThemeWarning.Length>0){message.Text=style.ThemeWarning+"未导入，请先补齐本地主题。";return;}
                        name=PresetName("导入并保存为自定义预设",library.FreeName(name));
                        if(name!=null)SavedPreset(library.Add(name,style));
                    }
                });
                import.Enabled=library.CanWrite;
                menu.Items.Add("导出预设…",null,delegate {
                    if(testMode)return;
                    using(var file=new SaveFileDialog {Filter="几格外观预设 (*.json)|*.json",FileName="几格外观预设.json",AddExtension=true,DefaultExt="json"}) {
                        if(file.ShowDialog(this)==DialogResult.OK)Result(library.Export(selected,file.FileName),"已导出外观，不包含设备或账户数据。");
                    }
                });
                menu.Closed+=delegate {DisposePanelMenuLater(menu);};
                menu.Show(menuButton,0,menuButton.Height);
            };
            return y+124;
        }
        void SavedPreset(ControlAppearancePreset preset) {
            if(preset==null){PresetFailed();return;}
            chosenAppearancePreset=preset.Id;PaintPage(true);Result(true,"已保存预设："+preset.Name);
        }
        void PresetFailed() { message.Text="预设保存失败，请检查名称是否重复、数量或目录权限。"; }
        string PresetName(string titleText,string initial) {
            using(var dialog=new Form {
                Text=titleText,StartPosition=FormStartPosition.CenterParent,FormBorderStyle=FormBorderStyle.FixedDialog,
                MinimizeBox=false,MaximizeBox=false,ShowInTaskbar=false,ClientSize=new Size(P(355),P(128)),BackColor=paper
            }) {
                var box=new TextBox {Text=initial,MaxLength=36,Font=normal,BackColor=surface,ForeColor=ink,AccessibleName="预设名称"};
                var ok=Button("保存",true);ok.DialogResult=DialogResult.OK;
                var cancel=Button("取消",false);cancel.DialogResult=DialogResult.Cancel;
                Place(dialog,box,16,20,323,32);Place(dialog,ok,149,73,87,31);Place(dialog,cancel,251,73,87,31);
                dialog.AcceptButton=ok;dialog.CancelButton=cancel;box.SelectAll();
                return dialog.ShowDialog(this)==DialogResult.OK?box.Text.Trim():null;
            }
        }

        int RenderAdvancedAppearance(int y,WidgetUiPreferences appearance,Action save) {
            var panel=Card(y,388);
            CardText(panel,"高级外观","颜色、轮廓和间距只影响显示，不更改设备读取。");
            var blurLabel=Label("模糊强度",normal);
            Place(panel,blurLabel,24,72,80,36);
            var blur=Number(panel,appearance.BlurStrength,0,100,n=>{appearance.BlurStrength=n;save();},104,72,100);
            blur.AccessibleName="模糊强度";
            var blurHelp=Label("仅轻透磨砂、液态玻璃、白透玻璃适用",small,true);
            blurHelp.AutoEllipsis=false; Place(panel,blurHelp,24,108,440,24);
            var cornerLabel=Label("圆角",normal);
            Place(panel,cornerLabel,280,72,80,36);
            var corner=Number(panel,appearance.CornerRadius,4,44,n=>{appearance.CornerRadius=n;save();},360,72,100);
            corner.AccessibleName="圆角";
            var ringWidthLabel=Label("环粗细",normal);
            Place(panel,ringWidthLabel,24,152,80,36);
            var ringWidth=Number(panel,appearance.RingWidth,1,8,n=>{appearance.RingWidth=n;save();},104,152,100);
            ringWidth.AccessibleName="环粗细";
            var spacingLabel=Label("卡片间距",normal);
            Place(panel,spacingLabel,280,152,80,36);
            var spacing=Number(panel,appearance.ItemGap,0,24,n=>{appearance.ItemGap=n;save();},360,152,100);
            spacing.AccessibleName="卡片间距";
            var iconLabel=Label("图标风格",normal);
            Place(panel,iconLabel,24,200,80,36);
            var iconNames=new[]{"白色实心","线性","轮廓"};
            var icon=Choice(panel,iconNames,appearance.WidgetTheme==13?appearance.EffectiveStarIconStyle:appearance.IconStyle,n=>{if(appearance.WidgetTheme==13)appearance.StarIconStyle=n;else appearance.IconStyle=n;save();},104,200,128);
            icon.FieldName=icon.AccessibleName="图标风格";
            var sortLabel=Label("排序方式",normal);
            Place(panel,sortLabel,280,200,80,36);
            var sort=Choice(panel,new[]{"保留当前顺序","按名称排序","低电优先"},appearance.SortMode,n=>{appearance.SortMode=n;save();},360,200,144);
            sort.FieldName=sort.AccessibleName="排序方式";tips.SetToolTip(sort,"名称或低电量排序会跨设备类型重新排列；低电量优先将未知和缓存电量放在已知实时电量后。");
            var warningToggle=Toggle(panel,"使用低电警示色",appearance.UseWarningColors,b=>{appearance.UseWarningColors=b;save();},24,248,220);
            var colors=new[]{0x80FFCA,0x83BCFF,0xBD9CFF,0xFF91BE};
            var ringNames=new[]{"主题默认","薄荷绿","蓝色","紫色","粉色","自选色"};
            var ringLabel=Label("快捷环色",normal);
            Place(panel,ringLabel,24,292,88,36);
            PanelChoice ringChoice=null;Action pickRing=null;
            var ringSwatch=ColorSample(panel,253,294,"快捷环色样色");
            var ringCustom=Button("自定义…",false);Place(panel,ringCustom,286,292,112,32);
            refreshAdvancedTheme=delegate {
                blur.Value=appearance.BlurStrength;
                bool pixel=appearance.WidgetTheme==13,garden=appearance.LayoutTheme==14;bool locked=ThemeCatalog.Luxury(appearance.WidgetTheme)||pixel||garden;
                blur.Enabled=corner.Enabled=ringWidth.Enabled=spacing.Enabled=!(pixel||garden);icon.Enabled=true;icon.ReplaceChoices(iconNames,pixel?appearance.EffectiveStarIconStyle:appearance.IconStyle);
                string fixedHelp="星旅像素使用固定像素边框及间距；这些设置不适用。排序及低电警示仍可调整。";
                foreach(Control item in new Control[]{blur,corner,ringWidth,spacing}){item.AccessibleDescription=pixel?fixedHelp:"";tips.SetToolTip(item,pixel?fixedHelp:"");}
                blurHelp.Text=garden?"Kitty 花园使用原始多层云朵，不适用额外模糊、圆角、环粗细与间距。":pixel?"星旅像素：固定像素轮廓，不适用模糊、圆角及环粗细。":"仅轻透磨砂、液态玻璃、白透玻璃适用";
                int themeAccent=appearance.DefaultAccent;
                int id=locked||appearance.Accent==themeAccent?0:Array.IndexOf(colors,appearance.Accent)+1;
                if(!locked && id==0 && appearance.Accent!=themeAccent)id=5;
                ringChoice.ReplaceChoices(ringNames,id);
                ringChoice.Enabled=ringCustom.Enabled=!locked;
                string help=pixel?"星旅像素使用原始像素能量环配色":locked?"老钱风使用主题默认金色，暂不支持自定义环色":"选择快捷环色或自定义颜色";
                ringChoice.Cursor=ringCustom.Cursor=locked?Cursors.Default:Cursors.Hand;
                ringChoice.AccessibleDescription=help;ringCustom.AccessibleDescription=help;
                tips.SetToolTip(ringChoice,help);tips.SetToolTip(ringCustom,help);
                var rgb=FromRgb(locked?themeAccent:appearance.Accent);
                SetColorSample(ringSwatch,rgb,"快捷环色");
            };
            pickRing=delegate {
                if(appearance.LayoutTheme==14||ThemeCatalog.Luxury(appearance.WidgetTheme)||appearance.WidgetTheme==13)return;
                using(var picker=new ModernColorPicker(this,FromRgb(appearance.Accent))) {
                    if(picker.ShowDialog(this)==DialogResult.OK){appearance.Accent=picker.Color.ToArgb()&0xFFFFFF;save();}
                }
                refreshAdvancedTheme();
            };
            ringChoice=Choice(panel,ringNames,0,n=>{
                if(appearance.LayoutTheme==14||ThemeCatalog.Luxury(appearance.WidgetTheme)||appearance.WidgetTheme==13){refreshAdvancedTheme();return;}
                if(n==5){pickRing();return;}
                appearance.Accent=n==0?appearance.DefaultAccent:colors[n-1];save();refreshAdvancedTheme();
            },112,292,139);
            ringChoice.FieldName=ringChoice.AccessibleName="快捷环色";
            ringCustom.AccessibleName="自定义快捷环色";
            ringCustom.Click+=delegate {pickRing();};
            refreshAdvancedTheme();
            var tints=new[]{-1,0xE6F1FF,0xDDF6EE,0xF0E8FC,0xFFE9E4,0xFFF1DB,0x233044};
            var names=new[]{"冷白（默认）","雾蓝","薄荷","淡紫","浅珊瑚","奶油","曜石"};
            Action syncTint=null;
            var tintLabel=Label("磨砂底色",normal);Place(panel,tintLabel,24,340,88,36);
            var tintChoice=Choice(panel,names,0,n=>{
                if(n>=tints.Length)return;
                appearance.FrostTint=tints[n];save();if(syncTint!=null)syncTint();
            },112,340,139);
            var swatch=ColorSample(panel,253,342,"磨砂底色样色");
            var customTint=Button("自定义…",false);
            Place(panel,customTint,286,340,112,32);
            syncTint=delegate {
                var color=WidgetPalette.FrostBase(appearance);
                SetColorSample(swatch,color,"磨砂底色");
                int atTint=Array.IndexOf(tints,appearance.FrostTint);
                tintChoice.ReplaceChoices(atTint<0?names.Concat(new[]{"自定义颜色"}).ToArray():names,atTint<0?tints.Length:atTint);
            };
            customTint.Click+=delegate {
                using(var picker=new ModernColorPicker(this,WidgetPalette.FrostBase(appearance))) {
                    if(picker.ShowDialog(this)!=DialogResult.OK)return;
                    appearance.FrostTint=picker.Color.ToArgb()&0xFFFFFF;save();syncTint();
                }
            };
            var tintHelp=Label("仅限极简磨砂使用",small,true);
            tintHelp.AutoEllipsis=false;Place(panel,tintHelp,24,378,225,24);
            Action fitAdvanced=delegate {
                FitSettingsPair(panel,0,blurLabel,blur,72);
                FitSettingsPair(panel,1,cornerLabel,corner,72);
                blurHelp.Bounds=SettingsColumn(panel,0,1,108,24);
                FitSettingsPair(panel,0,ringWidthLabel,ringWidth,140);
                FitSettingsPair(panel,1,spacingLabel,spacing,140);
                FitSettingsPair(panel,0,iconLabel,icon,184);
                FitSettingsPair(panel,1,sortLabel,sort,184);
                warningToggle.Bounds=SettingsColumn(panel,0,2,228,32);
                FitColorRow(panel,ringLabel,ringChoice,ringSwatch,ringCustom,272);
                FitColorRow(panel,tintLabel,tintChoice,swatch,customTint,316);
                tintHelp.Bounds=SettingsColumn(panel,0,1,352,24);
            };
            panel.Resize+=delegate{fitAdvanced();};fitAdvanced();
            syncTint();
            tintChoice.Enabled=customTint.Enabled=appearance.WidgetTheme!=13;
            if(appearance.WidgetTheme==13){tips.SetToolTip(tintChoice,"星旅像素背景固定，不适用磨砂底色");tips.SetToolTip(customTint,"星旅像素背景固定，不适用磨砂底色");}
            return y+400;
        }
        void FitColorRow(Panel panel,Label label,PanelChoice choice,Panel sample,Button custom,int y) {
            var row=SettingsColumn(panel,0,1,y,36);
            int labelWidth=P(80),gap=P(12),sampleWidth=P(28);
            int buttonWidth=Math.Min(P(112),Math.Max(P(80),row.Width/4));
            label.SetBounds(row.Left,row.Top,labelWidth,row.Height);
            int right=row.Right-buttonWidth;
            custom.SetBounds(right,row.Top+(row.Height-custom.Height)/2,buttonWidth,custom.Height);
            int sampleLeft=right-gap-sampleWidth;
            sample.SetBounds(sampleLeft,row.Top+(row.Height-sampleWidth)/2,sampleWidth,sampleWidth);
            int choiceLeft=row.Left+labelWidth+gap;
            choice.SetBounds(choiceLeft,row.Top+(row.Height-choice.Height)/2,Math.Max(1,sampleLeft-gap-choiceLeft),choice.Height);
        }
        Panel ColorSample(Panel parent,int x,int y,string name) {
            var sample=new SmoothPanel {BackColor=surface,AccessibleName=name};
            Place(parent,sample,x,y,26,26);
            sample.Paint+=delegate(object sender,PaintEventArgs e) {
                var g=e.Graphics;g.SmoothingMode=SmoothingMode.AntiAlias;
                var bounds=new Rectangle(P(3),P(3),sample.Width-P(6),sample.Height-P(6));
                var color=sample.Tag is Color?(Color)sample.Tag:Color.Transparent;
                using(var path=Round(bounds,P(6)))using(var fill=new SolidBrush(color))using(var rim=new Pen(border,Math.Max(1,scale))){
                    g.FillPath(fill,path);g.DrawPath(rim,path);
                }
            };
            return sample;
        }
        void SetColorSample(Panel sample,Color color,string name) {
            sample.Tag=color;
            var rgb="#"+(color.ToArgb()&0xFFFFFF).ToString("X6");
            sample.AccessibleDescription=rgb;tips.SetToolTip(sample,name+" "+rgb);sample.Invalidate();
        }
        static Color FromRgb(int color) {
            return Color.FromArgb(255,(color>>16)&255,(color>>8)&255,color&255);
        }
    }
}



