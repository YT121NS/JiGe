using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Linq;
using System.Windows.Forms;
using Microsoft.Win32;

namespace JiGe {
    internal sealed partial class ControlPanelWindow {

        CheckBox Toggle(Panel parent,string label,bool value,Action<bool> change,int x,int y,int width) {
            var option=new PanelSwitch(this) {Text=label,Checked=value,Font=normal,ForeColor=ink,BackColor=surface};
            Place(parent,option,x,y,width,29);
            option.CheckedChanged+=delegate {change(option.Checked);};
            return option;
        }
        PanelChoice Choice(Panel parent,string[] choices,int selected,Action<int> change,int x,int y,int width) {
            var item=new PanelChoice(this,choices,selected,change);
            Place(parent,item,x,y,width,30);
            return item;
        }
        PanelNumber Number(Panel parent,int value,int min,int max,Action<int> change,int x,int y,int width) {
            var item=new PanelNumber(this,value,min,max,change);
            Place(parent,item,x,y,width,34);
            return item;
        }
        PanelNumber AppearanceSlider(Panel parent,int value,int min,int max,int x,int y,int width,Action<int> previewChange,Action commit,out Label suffix) {
            var amount=Number(parent,value,min,max,n=>{previewChange(n);commit();},x,y,Math.Min(105,width-22));
            amount.AccessibleName=min==50?"组件缩放":"组件透明度";
            suffix=Label("%",small,true); suffix.AutoEllipsis=false;
            Place(parent,suffix,x+Math.Min(105,width-22)+4,y,24,34);
            return amount;
        }
        // Compact functional groups: larger controls and consistent whitespace
        // without separating labels from their values on a large window.
        int CompactSettingsWidth(Panel card) {return Math.Min(card.ClientSize.Width,P(536));}
        Rectangle SettingsColumn(Panel card,int index,int columns,int y,int height) {
            int pad=P(24),gap=P(columns==3?16:24);
            int span=Math.Max(columns,CompactSettingsWidth(card)-pad*2-gap*(columns-1));
            int start=pad+index*gap+span*index/columns;
            int end=pad+index*gap+span*(index+1)/columns;
            return new Rectangle(start,P(y),Math.Max(1,end-start),P(height));
        }
        void FitSettingsPair(Panel card,int col,Label label,Control field,int y,Label suffix=null) {
            var column=SettingsColumn(card,col,2,y,36);
            int trailing=suffix==null?0:P(28);
            int available=Math.Max(P(48),column.Width-P(80)-trailing-P(8));
            int preferred=field is PanelChoice?P(192):P(120);
            int valueWidth=Math.Min(available,preferred);
            int left=column.Right-trailing-valueWidth;
            label.SetBounds(column.Left,column.Top,Math.Max(1,left-column.Left-P(8)),column.Height);
            field.SetBounds(left,column.Top+(column.Height-field.Height)/2,valueWidth,field.Height);
            if(suffix!=null)suffix.SetBounds(column.Right-P(24),column.Top,P(24),column.Height);
        }
        void FitSettingsControl(Panel card,int col,Control field,int y,int height=32) {
            var column=SettingsColumn(card,col,2,y,height);
            field.Bounds=column;
        }
        void Result(bool ok,string yes="已保存") { message.Text=ok?yes:"保存失败，请检查设置目录权限。"; }
        static string LayoutDisplayName(int mode) {return mode==1?"横向排列":mode==3?"纵向排列":"网格排列";} 
        void RenderAppearance() {
            refreshAdvancedTheme=null;refreshDockTheme=null;
            hint.Text="调整桌面组件，不影响设备读取。";
            var settings=testMode?(DockPreferencesFixturePath==null?new WidgetUiPreferences():WidgetUiPreferences.Load(DockPreferencesFixturePath)):WidgetUiPreferences.Load();
            var top=Card(0,422);
            Panel left=new SmoothPanel {BackColor=surface,AccessibleName="显示方式"};
            Panel right=new SmoothPanel {BackColor=surface,AccessibleName="桌面预览"};
            Place(top,left,13,13,300,328); Place(top,right,330,13,270,328);
            Place(left,Label("显示方式",cardTitle),7,0,170,30);
            Place(right,Label("桌面预览",cardTitle),10,0,170,30);
            var preview=new SmoothPanel { BackColor=surface,AccessibleName="桌面组件实时预览" };
            Place(right,preview,10,40,250,250);
            preview.Resize+=delegate { RoundedControl(preview,P(14)); preview.Invalidate(); };
            var legend=Label("示例设备 · "+settings.PageSize+" 台 · "+LayoutDisplayName(settings.Layout),small,true);
            legend.TextAlign=ContentAlignment.MiddleCenter;
            Place(right,legend,10,295,250,23);
            preview.Paint+=delegate(object sender,PaintEventArgs e) {
                var g=e.Graphics; g.SmoothingMode=SmoothingMode.AntiAlias;
                var field=preview.ClientRectangle;
                if(field.Width<2 || field.Height<2)return;
                g.Clear(surface);
                using(var clip=Round(new Rectangle(1,1,Math.Max(1,field.Width-3),Math.Max(1,field.Height-3)),P(14)))
                using(var bg=new LinearGradientBrush(field,Color.FromArgb(230,244,237),Color.FromArgb(180,205,191),38))g.FillPath(bg,clip);
                var layout=new WidgetUiLayout(settings.PageSize,settings.Layout,settings.Dense,settings.ShowPercent,settings.ItemGap,settings.LayoutTheme);
                var sample=new System.Collections.Generic.List<WidgetDevice>();
                for(int j=0;j<layout.Count;j++) {
                    var d=new WidgetDevice("design-preview-"+j,new[]{"Z 示例鼠标","A 示例键盘","B 示例耳机","Y 示例手柄"}[j%4]+" "+(j/4+1));d.Kind=new[]{"mouse","keyboard","headset","gamepad"}[j%4];
                    var value=new Reading("设计预览"){Level=new[]{"75%","26%","58%","94%"}[j%4],Online="已响应",Charge="未充电"};
                    d.Apply(true,value,DateTime.UtcNow);sample.Add(d);
                }
                var sorted=Widget.SortTileCandidates(sample,new WidgetOrder(),false,settings.SortMode,d=>d.Name);
                var fake=sorted.Select((d,j)=>{PointF pos=layout.At(j);return new WidgetTile{Device=d,Reading=d.Last,X=pos.X,Y=pos.Y,Alpha=1,Fill=WidgetArt.Fill(d.Last)};}).ToArray();
                float factor=Math.Min((preview.Width-P(14))/layout.Width,(preview.Height-P(16))/layout.PanelHeight);
                factor=Math.Min(factor,Math.Max(.15f,settings.Scale*scale/130f));
                if(factor<=0)return;
                PaintCachedPreview(g,preview.ClientSize,"desktop|"+String.Join("|",settings.Encode()),gg=>{
                using(var backdrop=new Bitmap(28,20)) {
                    using(var bg=Graphics.FromImage(backdrop))
                    using(var painter=new LinearGradientBrush(new Rectangle(0,0,28,20),Color.FromArgb(211,233,222),Color.FromArgb(117,157,139),38))
                        bg.FillRectangle(painter,0,0,28,20);
                    using(var image=WidgetArt.Render(layout.Width,layout.PanelHeight,factor,settings.Opacity,fake,0,"","",settings,
                        backdrop:(settings.BlurStrength>0||settings.WidgetTheme==3||settings.WidgetTheme==WidgetUiPreferences.ClearGlassTheme)?backdrop:null))
                        gg.DrawImageUnscaled(image,(preview.Width-image.Width)/2,(preview.Height-image.Height)/2);
                } });
            };
            Action syncDenseHelp=null;
            Action refreshChargePreview=null;
            PanelNumber scaleField=null,opacityField=null;
            string previousSkin=settings.SkinToken;
            var previousAppearance=ControlAppearancePresets.Capture(settings);
            Action save=delegate {
                if(!testMode || DockPreferencesFixturePath!=null) {
                    var values=ControlAppearancePresets.Capture(settings);
                    var changes=values.Where(p=>!previousAppearance.ContainsKey(p.Key)||previousAppearance[p.Key]!=p.Value).ToDictionary(p=>p.Key,p=>p.Value,StringComparer.Ordinal);
                    var latest=testMode?WidgetUiPreferences.Load(DockPreferencesFixturePath):WidgetUiPreferences.Load();
                    
                    if(settings.LocalSkin==null&&latest.LocalSkin!=null&&settings.SkinToken!=previousSkin)changes["theme"]=settings.WidgetTheme;
                    // A theme switch changes effective blur automatically; it is not a manual edit.
                    if(changes.ContainsKey("theme"))changes.Remove("blur");
                    var next=new ControlAppearancePreset("preview","preview",false,changes).ApplyTo(latest);
                    bool saved=changes.Count==0 || (testMode?next.Save(DockPreferencesFixturePath):next.Save());
                    Result(saved);
                    if(saved){
                        // Theme changes persist only the settings changed in this panel, never stale opacity/scale from a prior snapshot.
                        settings.Opacity=next.Opacity;settings.Scale=next.Scale;settings.CopyBlurOverridesFrom(next);settings.StarIconStyle=next.StarIconStyle;
                        if(opacityField!=null)opacityField.Value=settings.Opacity;
                        if(scaleField!=null)scaleField.Value=settings.Scale;
                        previousSkin=settings.SkinToken;previousAppearance=ControlAppearancePresets.Capture(settings);
                    }
                }
                legend.Text="示例设备 · "+settings.PageSize+" 台 · "+LayoutDisplayName(settings.Layout); preview.Invalidate(); if(syncDenseHelp!=null)syncDenseHelp(); if(refreshChargePreview!=null)refreshChargePreview();
            };
            Place(left,Label("主题",normal),8,41,110,32);
            Action<int> themeChanged=null;
            PanelChoice theme=null;
            var themeNames=settings.LocalSkin==null?ThemeCatalog.Names:ThemeCatalog.Names.Concat(new[]{settings.SkinName}).ToArray();
            theme=Choice(left,themeNames,settings.LocalSkin==null?settings.WidgetTheme:ThemeCatalog.Count,
                n=>{if(themeChanged!=null&&n<ThemeCatalog.Count)themeChanged(n);},120,42,137);
            Place(left,Label("排列",normal),8,83,110,32);
            var layoutModes=new[]{2,1,3};
            var layoutChoice=Choice(left,new[]{"网格排列","横向排列","纵向排列"},Array.IndexOf(layoutModes,settings.LayoutTheme==14?1:settings.Layout),
                n=>{settings.Layout=layoutModes[n];save();},120,84,137);
            layoutChoice.FieldName=layoutChoice.AccessibleName="排列方式";layoutChoice.Enabled=settings.LayoutTheme!=14;if(!layoutChoice.Enabled)tips.SetToolTip(layoutChoice,"Kitty 花园专属横向排列，其他主题原有设置不变。");
            Place(left,Label("显示设备",normal),8,125,110,32);
            var countChoice=Choice(left,Enumerable.Range(1,(settings.LayoutTheme==14||settings.WidgetTheme==13)?4:WidgetUiLayout.MaxPageDevices).Select(n=>n+" 台").ToArray(),Math.Min(settings.PageSize,(settings.LayoutTheme==14||settings.WidgetTheme==13)?4:WidgetUiLayout.MaxPageDevices)-1,
                n=>{settings.PageSize=n+1;save();},120,126,137);
            countChoice.FieldName=countChoice.AccessibleName="显示设备数量";
            var countHelp=Label("根据已连接设备数量显示。",small,true);
            Place(left,countHelp,8,161,252,27);
            countHelp.AutoEllipsis=false;
            Func<string> capText=()=>"桌面最多同时管理 12 台设备，每页最多显示 "+((settings.LayoutTheme==14||settings.WidgetTheme==13)?4:6)+" 台，超出自动分页。鼠标悬停组件，滚动滚轮即可换页。"; var capHelp=Label(capText(),normal,true);
            capHelp.AccessibleName="桌面设备上限与分页说明";capHelp.AutoEllipsis=false;
            Place(top,capHelp,22,350,540,52);
            const int sw=252;
            var battery=Toggle(left,"显示电量",settings.ShowPercent,b=>{settings.ShowPercent=b;save();},8,194,sw);
            Place(left,Label("组件行为",cardTitle),7,236,165,28);

            var pin=Toggle(left,"始终置顶",settings.AlwaysOnTop,b=>{
                settings.AlwaysOnTop=b;
                if(!testMode){var live=WidgetUiPreferences.Load();live.AlwaysOnTop=b;Result(live.Save());}
            },8,278,sw);
            left.Paint+=delegate(object sender,PaintEventArgs e) {
                using(var line=new Pen(border)) foreach(int y in new[]{77,117,187,230,315})
                    e.Graphics.DrawLine(line,P(8),P(y),left.Width-P(8),P(y));
            };
            Action size=delegate {
                int gap=P(12), inner=top.ClientSize.Width-P(26);
                int w=Math.Max(P(196),(int)(inner*.53));
                left.Width=w; right.Left=left.Right+gap; right.Width=Math.Max(P(126),inner-w-gap);
                preview.Width=legend.Width=Math.Max(P(75),right.Width-P(20));
                theme.Left=layoutChoice.Left=countChoice.Left=Math.Max(P(83),left.Width-P(157));
                theme.Width=layoutChoice.Width=countChoice.Width=Math.Max(P(112),left.Width-theme.Left-P(7)); countHelp.Width=left.Width-P(16);
                battery.Width=pin.Width=left.Width-P(16); capHelp.Width=top.Width-P(44);
            };
            top.Resize+=delegate {size();}; size();

            var gallery=RenderThemeGallery(435,settings);
            Label denseHelp=null; CheckBox denseToggle=null;
            syncDenseHelp=delegate {
                if(denseHelp==null||denseToggle==null)return;
                bool garden=settings.LayoutTheme==14;
                denseToggle.Enabled=!garden;
                denseToggle.Checked=!garden&&settings.Dense;
                if(garden){denseHelp.Text="当前主题固定间距。";return;}
                var regular=new WidgetUiLayout(4,settings.Layout,false,settings.ShowPercent,settings.ItemGap,settings.LayoutTheme);
                var dense=new WidgetUiLayout(4,settings.Layout,true,settings.ShowPercent,settings.ItemGap,settings.LayoutTheme);
                bool horizontal=dense.Pitch<regular.Pitch, vertical=dense.RowSpacing<regular.RowSpacing;
                denseHelp.Text=horizontal&&vertical?"":
                    horizontal?"横向可收紧，纵向保留装饰。":
                    vertical?"横向保留装饰，纵向可收紧。":
                    "保留装饰空间，当前间距不变。";
                denseHelp.AccessibleName="紧凑间距适用说明";
            };
            themeChanged=n=>{
                if(settings.LocalSkin!=null||settings.WidgetTheme!=n){settings.UseNative(n);if(n==13)settings.PageSize=Math.Min(4,settings.PageSize);settings.Accent=ThemeCatalog.Accent(n);save();}
                theme.ReplaceChoices(ThemeCatalog.Names,settings.WidgetTheme);layoutChoice.Enabled=true;layoutChoice.ReplaceChoices(new[]{"网格排列","横向排列","纵向排列"},Array.IndexOf(layoutModes,settings.Layout));countChoice.ReplaceChoices(Enumerable.Range(1,(settings.LayoutTheme==14||settings.WidgetTheme==13)?4:WidgetUiLayout.MaxPageDevices).Select(x=>x+" 台").ToArray(),Math.Min(settings.PageSize,(settings.LayoutTheme==14||settings.WidgetTheme==13)?4:WidgetUiLayout.MaxPageDevices)-1);capHelp.Text=capText();
                gallery.Item2(); syncDenseHelp();
                if(refreshAdvancedTheme!=null)refreshAdvancedTheme();
                if(refreshDockTheme!=null)refreshDockTheme();
            };
            gallery.Item3(n=>themeChanged(n));
            // Appearance presets remain on disk; the unused management entry is no longer exposed.
            int offset=gallery.Item1;
            var options=Card(offset,356);
            CardText(options,"细节设置","大小、透明度和动画可分别调整。");
            var scaleLabel=Label("缩放",normal);
            var opacityLabel=Label("不透明度",normal);
            Place(options,scaleLabel,24,120,80,36); Place(options,opacityLabel,280,120,80,36);
            Label scaleSuffix,opacitySuffix;
            scaleField=AppearanceSlider(options,settings.Scale,50,200,104,120,138,n=>{settings.Scale=n;preview.Invalidate();},save,out scaleSuffix);
            opacityField=AppearanceSlider(options,settings.Opacity,45,100,360,120,138,n=>{settings.Opacity=n;preview.Invalidate();},save,out opacitySuffix);
            denseToggle=Toggle(options,"紧凑间距",settings.LayoutTheme!=14&&settings.Dense,b=>{if(settings.LayoutTheme!=14&&settings.Dense!=b){settings.Dense=b;save();}},280,72,200);
            denseHelp=Label("",small,true); denseHelp.AutoEllipsis=false; Place(options,denseHelp,280,103,210,28);
            denseHelp.AccessibleName="紧凑间距适用说明"; syncDenseHelp();
            tips.SetToolTip(denseToggle,"青瓷远山、黑冰糖、赌桌绿横向设有最小间距；两款奢华主题纵排也保留装饰空间。调整卡片间距后，紧凑间距的效果可能变化。");
            var charge=Toggle(options,"充电动画",settings.ChargeEffect,b=>{settings.ChargeEffect=b;save();},24,168,200);
            var motionLabel=Label("动画强度",normal);Place(options,motionLabel,280,168,80,36);
            var motionChoice=Choice(options,new[]{"关闭动效","轻柔动效","标准动效","活泼动效"},settings.Motion,n=>{settings.Motion=n;save();},360,168,124);
            motionChoice.FieldName=motionChoice.AccessibleName="充电动画强度";
            Action fitDetails=delegate {
                FitSettingsControl(options,0,denseToggle,68);
                
                var hintBounds=SettingsColumn(options,1,2,68,36);
                denseHelp.Bounds=hintBounds;
                FitSettingsPair(options,0,scaleLabel,scaleField,123,scaleSuffix);
                FitSettingsPair(options,1,opacityLabel,opacityField,123,opacitySuffix);
                FitSettingsControl(options,0,charge,177,36);
                FitSettingsPair(options,1,motionLabel,motionChoice,177);
            };
            options.Resize+=delegate{fitDetails();};fitDetails();
            options.Paint+=delegate(object sender,PaintEventArgs e) {
                using(var separator=new Pen(border)) e.Graphics.DrawLine(separator,P(24),P(168),Math.Max(P(25),CompactSettingsWidth(options)-P(24)),P(168));
            };
            // Keep the actual live production preview and its controls in the
            // same compact functional group; the outer reading card may be wider.
            var chargeGroup=new SmoothPanel{BackColor=surface,AccessibleName="充电动效预览区"};
            Place(options,chargeGroup,8,221,528,116);
            Action fitChargeGroup=delegate { chargeGroup.Width=Math.Max(1,CompactSettingsWidth(options)-P(8)); };
            options.Resize+=delegate{fitChargeGroup();};fitChargeGroup();
            refreshChargePreview=RenderChargingDemo(chargeGroup,settings,0);
            int resetTop=RenderDockSettings(RenderAdvancedAppearance(offset+368,settings,save),settings);
            var reset=Card(resetTop,96); CardText(reset,"恢复组件默认样式","不会清除设备、历史或控制面板设置。");
            var resetButton=Button("恢复默认",false); PlaceRight(reset,resetButton,56,112);
            resetButton.Click+=delegate {
                if(MessageBox.Show(this,"恢复默认组件样式？",Text,MessageBoxButtons.YesNo,MessageBoxIcon.Question)!=DialogResult.Yes) return;
                if(testMode)return;
                var restored=RestoreDefaultAppearance(WidgetUiPreferences.Load());
                if(restored.Save()) PaintPage(true); else Result(false);
            };
        }

        internal static WidgetUiPreferences RestoreDefaultAppearance(WidgetUiPreferences from) {
            var defaults=new ControlAppearancePreset("preview","preview",true,ControlAppearancePresets.Capture(new WidgetUiPreferences()));
            var restored=defaults.ApplyTo(from);restored.ResetAllDockStyles();restored.ResetBlurOverrides();restored.StarIconStyle=-1;return restored;
        }

        void RenderNotifications() {
            hint.Text="仅根据确认的电量提醒；游戏期间可减少打扰。";
            var options=testMode?new UiNotificationOptions():UiNotificationOptions.Load();
            NoticePreviewController motionPreview=null;Action apply=delegate {Result(testMode || options.Save());if(motionPreview!=null)motionPreview.Refresh();};
            var top=Card(0,164);
            var left=new SmoothPanel {BackColor=surface};
            var right=new SmoothPanel {BackColor=surface};
            Place(top,left,16,8,250,148); Place(top,right,288,8,250,148);
            Place(left,Label("电量提醒",cardTitle),0,0,126,30);
            Place(right,Label("免打扰",cardTitle),0,0,126,30);
            var enabled=Toggle(left,"低电量提醒",options.Enabled,b=>{options.Enabled=b;apply();},0,48,200);

            var sound=Toggle(left,"播放提示音",options.Sound,b=>{options.Sound=b;apply();},0,84,200);
            var quiet=Toggle(right,"免打扰模式",options.DoNotDisturb,b=>{options.DoNotDisturb=b;apply();},0,48,200);
            var quietHelp=Label("暂停电量弹窗与提示音，组件照常显示。",small,true); Place(right,quietHelp,0,80,210,40);
            var gameHelp=Label("游戏模式另见通用设置。",small,true); Place(right,gameHelp,0,120,210,24);
            Action fit=delegate {
                int half=Math.Max(P(179),(top.Width-P(52))/2);
                left.Width=right.Width=half;
                right.Left=left.Right+P(16);
                enabled.Width=sound.Width=quiet.Width=quietHelp.Width=gameHelp.Width=half-P(12);
            };
            top.Resize+=delegate {fit();}; fit();
            top.Paint+=delegate(object sender,PaintEventArgs e) {
                using(var pen=new Pen(border))e.Graphics.DrawLine(pen,left.Right+P(6),P(16),left.Right+P(6),top.Height-P(16));
            };



            var threshold=Card(176,144); CardText(threshold,"提醒阈值","由高到低：低电量、警告、紧急。三个值必须严格递减。");
            var lowLabel=Label("低电量 %",normal);
            var warnLabel=Label("警告 %",normal);
            var criticalLabel=Label("紧急 %",normal);
            Place(threshold,lowLabel,24,72,112,24);
            PanelNumber low=null;low=Number(threshold,options.Low,3,99,n=> { if(n>options.Warning){options.Low=n;apply();}else {low.Value=options.Low;message.Text="低电量应高于警告阈值。";} },24,100,112);
            low.AccessibleName="低电量阈值";
            Place(threshold,warnLabel,180,72,112,24);
            PanelNumber warning=null;warning=Number(threshold,options.Warning,2,98,n=> { if(n<options.Low && n>options.Critical){options.Warning=n;apply();}else {warning.Value=options.Warning;message.Text="警告应介于低电量和紧急之间。";} },180,100,112);
            warning.AccessibleName="警告电量阈值";
            Place(threshold,criticalLabel,334,72,112,24);
            PanelNumber critical=null;critical=Number(threshold,options.Critical,1,97,n=> { if(n<options.Warning){options.Critical=n;apply();}else {critical.Value=options.Critical;message.Text="紧急应低于警告阈值。";} },334,100,112);
            critical.AccessibleName="紧急电量阈值";
            Label[] thresholdLabels={lowLabel,warnLabel,criticalLabel};PanelNumber[] thresholdFields={low,warning,critical};
            Action fitThreshold=delegate {
                for(int i=0;i<thresholdFields.Length;i++){
                    var cell=SettingsColumn(threshold,i,3,68,26);
                    thresholdLabels[i].Bounds=cell;
                    thresholdFields[i].SetBounds(cell.Left,P(96),cell.Width,P(34));
                }
            };
            threshold.Resize+=delegate{fitThreshold();};fitThreshold();

            var presentation=Card(332,208); CardText(presentation,"提醒样式","自动避让组件与屏幕边缘，停留时间与提示音可调。");
            var secondsLabel=Label("停留秒数",normal);
            var volumeLabel=Label("音量 %",normal);
            Place(presentation,secondsLabel,24,72,96,36);
            var seconds=Number(presentation,options.Seconds,2,15,n=>{options.Seconds=n;apply();},128,72,144);
            seconds.AccessibleName="提醒停留秒数";
            Place(presentation,volumeLabel,24,116,96,36);
            var volume=Number(presentation,options.Volume,0,100,n=>{options.Volume=n;apply();},128,116,144);
            volume.AccessibleName="提醒音量";
            var preview=Button("试听",false); Place(presentation,preview,288,116,104,36);motionPreview=new NoticePreviewController(this,options);presentation.Controls.Add(motionPreview.View);Panel game=null;bool fittingNotice=false;
            Action fitPresentation=delegate {
                if(fittingNotice)return;fittingNotice=true;try{int max=CompactSettingsWidth(presentation);
                int fieldWidth=Math.Min(P(144),Math.Max(P(84),max-P(280)));
                seconds.SetBounds(P(128),P(73),fieldWidth,P(34));
                volume.SetBounds(P(128),P(117),fieldWidth,P(34));
                int buttonLeft=volume.Right+P(16);
                preview.SetBounds(buttonLeft,P(116),Math.Min(P(104),Math.Max(P(72),max-P(24)-buttonLeft)),P(36));
                int previewLeft=Math.Max(P(412),preview.Right+P(16));bool beside=presentation.Width-previewLeft-P(20)>=P(276);int logicalHeight=beside?208:416; foreach(Label noticeHelp in presentation.Controls.OfType<Label>().Where(l=>l.Text=="自动避让组件与屏幕边缘，停留时间与提示音可调。"))noticeHelp.Width=Math.Max(1,(beside?previewLeft-P(16):presentation.Width-P(20))-noticeHelp.Left);
                if(beside)motionPreview.View.SetBounds(previewLeft,P(48),Math.Max(1,presentation.Width-previewLeft-P(20)),P(148));else motionPreview.View.SetBounds(P(24),P(212),Math.Max(1,presentation.Width-P(48)),P(192));
                if(presentation.Height!=P(logicalHeight))presentation.Height=P(logicalHeight);if(game!=null){game.Tag=332+logicalHeight+12;game.Top=P((int)game.Tag)-ContentPosition();ArrangeContentScroll();}
                }finally{fittingNotice=false;}
            };
            presentation.Resize+=delegate{fitPresentation();};fitPresentation();
            preview.Click+=delegate {
                
                motionPreview.PreviewSound();
            };
            game=Card(552,105); CardText(game,"游戏模式","游戏模式可暂停部分动效、减少弹窗，按需隐藏组件。");
            var gameSettings=Button("游戏模式设置",false); Place(game,gameSettings,18,65,142,32);
            gameSettings.Click+=delegate {Navigate(5);};fitPresentation();
        }

        const string StartupValue=FirstRunState.StartupValue;
        const string StartupKey=FirstRunState.StartupKey;
        string StartupCommand {
            get { return "\""+Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"几格桌面组件.exe")+"\""; }
        }
        string ActiveStartupValue {get{return ApplicationPaths.Isolated?StartupValue+"Candidate":StartupValue;}}
        bool StartupEnabled() {
            
            try {
                using(var run=Registry.CurrentUser.OpenSubKey(StartupKey,false))
                    return run!=null && String.Equals(run.GetValue(ActiveStartupValue) as string,StartupCommand,StringComparison.OrdinalIgnoreCase)
                        && FirstRunState.StartupAllowed(ActiveStartupValue);
            } catch(UnauthorizedAccessException) {} catch(System.Security.SecurityException) {} catch(IOException) {}
            return false;
        }
        bool Startup(bool enable) {
            
            if(enable && !File.Exists(Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"几格桌面组件.exe"))) return false;
            try {
                if(enable && !FirstRunState.StartupAllowed(ActiveStartupValue)){
                    if(message!=null)message.Text=FirstRunState.StartupBlocked;
                    return false;
                }
                using(var run=Registry.CurrentUser.CreateSubKey(StartupKey)) {
                    if(run==null) return false;
                    if(enable && ApplicationPaths.Isolated && run.GetValue(StartupValue)!=null){
                        if(message!=null)message.Text="请先关闭正式版自启，避免两个版本同时启动。";
                        return false;
                    }
                    if(enable)run.SetValue(ActiveStartupValue,StartupCommand,RegistryValueKind.String);
                    else if(String.Equals(run.GetValue(ActiveStartupValue) as string,StartupCommand,StringComparison.OrdinalIgnoreCase))
                        run.DeleteValue(ActiveStartupValue,false);
                    return true;
                }
            } catch(UnauthorizedAccessException) {} catch(System.Security.SecurityException) {} catch(IOException) {}
            return false;
        }
        void RenderSettings() {
            hint.Text="本地保存 · 默认不设置开机自启。";
            var appearance=Card(0,111); CardText(appearance,"控制面板","默认使用白色，也可手动切换深色或跟随系统。");
            var themes=new[]{"跟随系统","浅色","深色"};
            var themeButtons=new Button[themes.Length];
            Action updateThemeButtons=delegate {
                for(int i=0;i<themeButtons.Length;i++) {
                    bool active=i==prefs.Theme;
                    themeButtons[i].Text=(active?"✓  ":"")+themes[i];
                    themeButtons[i].AccessibleDescription=active?"当前控制面板主题":"可设为控制面板主题";
                    StyleButton(themeButtons[i],active,false);
                }
            };
            for(int i=0;i<themes.Length;i++) {
                int index=i;
                var b=themeButtons[i]=Button(themes[i],false);
                b.AccessibleName=themes[i]+"主题";
                Place(appearance,b,18+104*i,67,99,31);
                b.Click+=delegate {
                    if(prefs.Theme==index)return;
                    prefs.Theme=index; Save(); RestyleCurrentPanel(); updateThemeButtons();
                };
            }
            updateThemeButtons();
            var remember=Toggle(appearance,"记住窗口位置",prefs.Remember,b=>{prefs.Remember=b;Save();},342,68,166);
            PlaceRight(appearance,remember,67,165);
            var ws=WidgetUiPreferences.Load();
            var widget=Card(124,223); CardText(widget,"组件与显示器","改动会同步到正在运行的桌面组件。");
            var screens=new[]{"使用主屏幕"}.Concat(Screen.AllScreens.Select((s,i)=>"显示器 "+(i+1)+(s.Primary?"（主屏）":""))).ToArray();
            Choice(widget,screens,Math.Min(screens.Length-1,ws.Monitor),i=>{ws.Monitor=i;Result(ws.Save());},18,68,165);
            Choice(widget,new[]{"默认右下","靠右显示","靠左显示","靠底显示"},ws.Anchor,i=>{ws.Anchor=i;Result(ws.Save());},200,68,125);
            Toggle(widget,"始终置顶",ws.AlwaysOnTop,b=>{ws.AlwaysOnTop=b;Result(ws.Save());},18,109,115);
            Toggle(widget,"鼠标穿透",ws.WindowClickThrough,b=>{ws.WindowClickThrough=b;Result(ws.Save());},146,109,121);
            

            Toggle(widget,"吸附屏幕边缘",ws.SnapEnabled,b=>{ws.SnapEnabled=b;Result(ws.Save());},18,146,142);
            Toggle(widget,"贴边自动收起",ws.EdgeAutoHide,b=>{ws.EdgeAutoHide=b;Result(ws.Save());},174,146,161);
            RenderGeneralGameSettings(360); RenderNotificationGameExtras(UiNotificationOptions.Load(),753);
            var start=Card(912,111); CardText(start,"启动与操作","开机仅启动桌面组件，不自动弹开控制面板。");
            bool syncingStartup=false;CheckBox autorun=null;
            autorun=Toggle(start,"开机自启",StartupEnabled(),b=>{
                if(syncingStartup)return;
                message.Text="";
                bool written=Startup(b), actual=StartupEnabled();
                syncingStartup=true;try{autorun.Checked=actual;}finally{syncingStartup=false;}
                if(written&&actual==b)message.Text=b?"已开启开机自启":"已关闭开机自启";
                else if(message.Text.Length==0)message.Text="无法更新 Windows 启动项，请检查启动应用设置和程序路径。";
            },18,72,120);

            tips.SetToolTip(autorun,ApplicationPaths.Isolated?"候选版自启单独设置。正式版自启未关闭时拒绝两个版本同时启动。":"登录 Windows 后自动启动桌面组件，不打开控制面板。若系统禁用了启动项，请先在 Windows 启动设置中启用。");
            var hotkeys=Button("设置全局快捷键",false); Place(start,hotkeys,150,72,133,28);
            Toggle(start,"紧凑侧栏",prefs.Compact,b=>{prefs.Compact=b;Save();Arrange();},305,72,116);
            hotkeys.Click+=delegate {EditWidgetHotkeys();};
            var tools=Card(1036,123); CardText(tools,"数据与维护","备份仅含控制面板设置和设备别名，不包含历史与图片。");
            var export=Button("导出配置",false); Place(tools,export,18,73,90,31);
            var import=Button("导入配置",false); Place(tools,import,122,73,90,31);
            var diagnostic=Button("兼容诊断",false); Place(tools,diagnostic,226,73,92,31);
            diagnostic.Click+=delegate{RunDiagnostics();};
            export.Click+=delegate {
                using(var pick=new SaveFileDialog{FileName="几格面板设置.json",Filter="JSON 配置|*.json"}) {
                    if(pick.ShowDialog(this)==DialogResult.OK) Result(prefs.Export(pick.FileName),"已导出配置。");
                }
            };
            import.Click+=delegate {
                using(var pick=new OpenFileDialog{Multiselect=false,Filter="JSON 配置|*.json"}) {
                    if(pick.ShowDialog(this)!=DialogResult.OK) return;
                    var newPrefs=ControlPreferences.Import(pick.FileName);
                    if(newPrefs==null) { message.Text="配置不兼容或文件已损坏。";return; }
                    if(MessageBox.Show(this,"应用此文件的面板主题、侧栏和设备别名设置？",Text,MessageBoxButtons.YesNo)!=DialogResult.Yes) return;
                    prefs.Theme=newPrefs.Theme; prefs.Compact=newPrefs.Compact; prefs.Remember=newPrefs.Remember;
                    prefs.Devices=newPrefs.Devices; Save(); ApplyTheme(); PaintPage();
                }
            };
            var updateRoute=Card(1175,116); CardText(updateRoute,"软件更新线路","智能选择默认优先国内 Gitee，必要时自动尝试 GitHub。"); var routes=Choice(updateRoute,new[]{"智能选择（默认）","国内线路（Gitee）","国际线路（GitHub）"},(int)UpdateRouteSettings.Load(),i=>{if(UpdateRouteSettings.Save((UpdateRoute)i)){UpdateSource=null;message.Text="更新线路已保存";}else message.Text="更新线路保存失败";},18,73,200);routes.AccessibleName="软件更新线路"; var offline=Card(1303,81); CardText(offline,"隐私","设备读取和历史存储都在本机。兼容报告仅在你选择导出时保存。");
        }
    }
}








