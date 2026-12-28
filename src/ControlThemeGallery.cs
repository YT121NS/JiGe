using System;
using System.Drawing;
using System.Linq;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace JiGe {
    internal sealed partial class ControlPanelWindow {
        readonly bool[] themeGalleryExpanded=new bool[3];
        readonly Bitmap[] themeThumbCache=new Bitmap[ThemeCatalog.Count];
        readonly bool[] adaptiveThumbDark=new bool[ThemeCatalog.Count];
        readonly Timer themeWarmTimer=new Timer{Interval=70};
        void StartThemeThumbWarmup(){
            themeWarmTimer.Tick+=delegate {
                // One thumbnail per quiet UI turn, no background worker and no
                // device read. Never prewarm during interaction or transitions.
                if(IsDisposed||!Visible||WindowState==FormWindowState.Minimized||Control.MouseButtons!=MouseButtons.None||pageMotionTimer.Enabled||navMotionTimer.Enabled)return;
                int i=Array.FindIndex(themeThumbCache,b=>b==null);
                if(i<0){themeWarmTimer.Stop();return;}
                GetThemeThumb(i);
            };
            themeWarmTimer.Start();
        }
        void DisposeThemeThumbs(){themeWarmTimer.Stop();themeWarmTimer.Dispose();foreach(var b in themeThumbCache)if(b!=null)b.Dispose();}
        Bitmap GetThemeThumb(int i){
                if(ThemeCatalog.Adaptive(i) && themeThumbCache[i]!=null && adaptiveThumbDark[i]!=dark) {themeThumbCache[i].Dispose();themeThumbCache[i]=null;}
                if(themeThumbCache[i]!=null)return themeThumbCache[i];
                if(ThemeCatalog.Adaptive(i))adaptiveThumbDark[i]=dark;
                var backdropColor=Color.FromArgb(47,65,92);
                var opts=new WidgetUiPreferences {WidgetTheme=i,Accent=ThemeCatalog.Accent(i),ShowPercent=true};
                var layout=new WidgetUiLayout(2,1,true,true,opts.ItemGap,opts.LayoutTheme);
                var samples=new WidgetTile[2];
                for(int j=0;j<2;j++) {
                    var device=new WidgetDevice("theme-preview-"+j,"示例设备");device.Kind=j==0?"mouse":"keyboard";
                    var reading=new Reading("设计预览"){Level=j==0?"86%":"52%",Online="已响应",Charge="未充电"};
                    var at=layout.At(j);samples[j]=new WidgetTile{Device=device,Reading=reading,X=at.X,Y=at.Y,Alpha=1,Fill=WidgetArt.Fill(reading)};
                }
                // Cache the actual native-pixel component cutout, not a tiny
                // screenshot of a whole backdrop. The material still samples
                // the same neutral blue background; the area outside its
                // silhouette is transparent. No per-hover rendering.
                float zoom=Math.Min(P(208)/(float)layout.Width,P(96)/(float)layout.PanelHeight);
                using(var bg=new Bitmap(192,108)) {
                    bool lightAdaptive=ThemeCatalog.Adaptive(i)&&!dark;
                    using(var g=Graphics.FromImage(bg)) using(var b=new LinearGradientBrush(new Rectangle(0,0,192,108),lightAdaptive?Color.FromArgb(217,227,239):backdropColor,lightAdaptive?Color.FromArgb(249,251,253):Color.FromArgb(94,118,139),35))g.FillRectangle(b,0,0,192,108);
                    themeThumbCache[i]=WidgetArt.Render(layout.Width,layout.PanelHeight,zoom,100,samples,0,"","",opts,
                        backdrop:bg,foreground:lightAdaptive?Color.FromArgb(25,39,48):Color.White);
                }
                return themeThumbCache[i];
        }
        void FitGalleryCaption(PanelButton tile,int themeId) {
            string name=ThemeCatalog.Name(themeId);
            int available=Math.Max(1,tile.Width-P(6));
            // Only the Latin name can exceed the four-column narrow tile.
            // Word-wrap it explicitly without shrinking the UI font.
            if(themeId==4 && TextRenderer.MeasureText(name,tile.Font).Width>available)name="Windows 11\n风格";
            tile.Text=name;
            int textHeight=Math.Max(P(24),TextRenderer.MeasureText(name,tile.Font).Height+P(3));
            tile.Padding=new Padding(P(3),Math.Max(P(20),tile.Height-textHeight-P(6)),P(3),P(6));
        }
        // Cache small thumbnails using the production renderer, not static demo screenshots.
        Tuple<int,Action,Action<Action<int>>> RenderThemeGallery(int y,WidgetUiPreferences current) {
            var groups=ThemeCatalog.AppearanceGroups;
            var names=new[]{"官方简约","个性化","老钱风"};
            int groupsCount=groups.Length;
            var tops=new int[groupsCount];var heights=new int[groupsCount];var full=new int[groupsCount];
            var before=new int[groupsCount];var started=new long[groupsCount];var changing=new bool[groupsCount];
            int total=92;for(int k=0;k<groupsCount;k++){full[k]=((groups[k].Length+3)/4)*136+9;heights[k]=themeGalleryExpanded[k]?full[k]:0;tops[k]=total;total+=42+heights[k];}
            int oldHeight=total+14;
            var panel=Card(y,oldHeight);
            CardText(panel,"主题库",ThemeCatalog.Count+" 款主题，按风格选择 · 点击立即应用。");
            var active=Label("当前主题："+current.SkinName,normal);Place(panel,active,18,64,420,24);
            var tiles=new PanelButton[ThemeCatalog.Count];
            var headings=new Label[groupsCount];var counts=new Label[groupsCount];var toggles=new Button[groupsCount];var panes=new SmoothPanel[groupsCount];
            var tileX=new int[ThemeCatalog.Count];var tileY=new int[ThemeCatalog.Count];var tileGroup=new int[ThemeCatalog.Count];
            var clock=System.Diagnostics.Stopwatch.StartNew();var timer=new Timer{Interval=15};
            Action arrange=null;Action<int> setToggle=null;
            for(int group=0;group<groupsCount;group++) {
                int groupIndex=group;
                headings[group]=Label(names[group],bold);Place(panel,headings[group],18,tops[group]+2,160,34);
                counts[group]=Label(groups[group].Length+" 款主题",small,true);counts[group].TextAlign=ContentAlignment.MiddleRight;
                Place(panel,counts[group],355,tops[group]+2,76,34);
                var toggle=toggles[group]=Button("",themeGalleryExpanded[group]);Place(panel,toggle,438,tops[group]+4,82,30);
                toggle.AccessibleDescription="仅展开或收起该分类；保留其他分类与当前主题";
                var pane=panes[group]=new SmoothPanel{BackColor=surface,TabStop=false};Place(panel,pane,16,tops[group]+42,Math.Max(1,(panel.Width-P(32))),Math.Max(1,heights[group]));pane.Visible=heights[group]>0;
                toggle.Click+=delegate{
                    int i=groupIndex;themeGalleryExpanded[i]=!themeGalleryExpanded[i];before[i]=heights[i];started[i]=clock.ElapsedMilliseconds;changing[i]=true;setToggle(i);
                    if(current.Motion==0){heights[i]=themeGalleryExpanded[i]?full[i]:0;changing[i]=false;arrange();}else timer.Start();
                };toggle.BringToFront();
                for(int j=0;j<groups[group].Length;j++){
                    int id=groups[group][j];tileX[id]=j%4;tileY[id]=j/4*136;tileGroup[id]=group;
                }
            }
            setToggle=i=>{var b=toggles[i];bool open=themeGalleryExpanded[i];b.Text=open?"收起  ▼":"展开  ▶";b.AccessibleName=names[i]+(open?"收起":"展开");StyleButton(b,open,false);b.Invalidate();};
            for(int i=0;i<groupsCount;i++)setToggle(i);
            panel.Paint+=delegate(object sender,PaintEventArgs e) {
                using(var line=new Pen(border))foreach(int top in tops.Select(n=>n-3))
                    e.Graphics.DrawLine(line,P(18),P(top),panel.ClientSize.Width-P(18),P(top));
            };
            Action<int> choose=null;


            Action sync=delegate {
                for(int i=0;i<tiles.Length;i++){
                    if(tiles[i]==null)continue;bool selected=current.LocalSkin==null&&current.WidgetTheme==i;
                    tiles[i].Tag=selected;
                    FitGalleryCaption(tiles[i],i);
                    tiles[i].AccessibleDescription=selected?"当前主题":"点击立即应用";
                    StyleButton(tiles[i],selected,false);
                    tiles[i].Invalidate();
                }
                active.Text="当前主题："+current.SkinName;
            };
            for(int i=0;i<tiles.Length;i++) {
                int themeId=i;
                var tile=tiles[i]=(PanelButton)Button(ThemeCatalog.Name(i),i==current.WidgetTheme);
                tile.Font=small;tile.Padding=new Padding(P(3),P(72),P(3),P(6));
                tile.AccessibleName=ThemeCatalog.Name(i)+"主题";
                tile.Click+=delegate {if(choose!=null)choose(themeId);};
                tile.ExtraPaint=g=>{
                    if(tile.IsDisposed)return;
                    var thumb=GetThemeThumb(themeId);
                    int maxWidth=Math.Max(1,tile.Width-P(12));
                    int maxHeight=Math.Max(1,tile.Padding.Top-P(8));
                    float factor=Math.Min(1f,Math.Min(maxWidth/(float)thumb.Width,maxHeight/(float)thumb.Height));
                    int targetWidth=Math.Max(1,(int)Math.Round(thumb.Width*factor));
                    int targetHeight=Math.Max(1,(int)Math.Round(thumb.Height*factor));
                    var bounds=new Rectangle((tile.Width-targetWidth)/2,P(4)+(maxHeight-targetHeight)/2,targetWidth,targetHeight);
                    var state=g.Save();g.SetClip(new Rectangle(P(3),P(2),tile.Width-P(6),maxHeight+P(4)));
                    g.InterpolationMode=InterpolationMode.HighQualityBicubic;g.PixelOffsetMode=PixelOffsetMode.HighQuality;
                    g.DrawImage(thumb,bounds);g.Restore(state);
                    if(current.LocalSkin==null&&current.WidgetTheme==themeId)DrawCheck(g,green,new Point(tile.Width-P(16),P(8)),P(10));
                };
                Place(panes[tileGroup[i]],tile,tileX[i]*140,tileY[i],132,128);
            }
            Action fit=delegate {
                int step=Math.Max(P(60),(panel.Width-P(32))/4);
                for(int k=0;k<groupsCount;k++){counts[k].Left=panel.Width-P(184);toggles[k].Left=panel.Width-P(100);panes[k].Width=Math.Max(1,panel.Width-P(32));}
                for(int i=0;i<tiles.Length;i++){if(tiles[i]==null)continue;tiles[i].Left=tileX[i]*step;tiles[i].Width=Math.Max(P(50),step-P(8));FitGalleryCaption(tiles[i],i);}
            };
            bool layingOut=false;
            arrange=delegate {
                if(layingOut||panel.IsDisposed)return;layingOut=true;
                int pos=ContentPosition();int top=92;int delta=0;
                list.SuspendLayout();panel.SuspendLayout();
                try{
                    for(int k=0;k<groupsCount;k++){
                        tops[k]=top;headings[k].Top=counts[k].Top=P(top+2);toggles[k].Top=P(top+4);
                        panes[k].Top=P(top+42);panes[k].Height=Math.Max(1,P(heights[k]));panes[k].Visible=heights[k]>0;
                        top+=42+heights[k];
                    }
                    int next=top+14;delta=next-oldHeight;oldHeight=next;panel.Height=P(next);
                    if(delta!=0)foreach(Control card in list.Controls.Cast<Control>().Where(c=>c.Tag is int&&(int)c.Tag>y)){
                        int tag=(int)card.Tag+delta;card.Tag=tag;card.Top=P(tag)+list.AutoScrollPosition.Y;
                    }
                    panel.Invalidate();fit();
                }finally{panel.ResumeLayout(false);list.ResumeLayout(false);layingOut=false;}
                ArrangeContentScroll();SetContentScroll(pos);
            };
            timer.Tick+=delegate{
                bool any=false;long now=clock.ElapsedMilliseconds;
                for(int i=0;i<groupsCount;i++)if(changing[i]){
                    double t=Math.Min(1,(now-started[i])/260.0);double eased=1-Math.Pow(1-t,3);int to=themeGalleryExpanded[i]?full[i]:0;
                    heights[i]=(int)Math.Round(before[i]+(to-before[i])*eased);
                    changing[i]=t<1;if(changing[i])any=true;
                }
                arrange();if(!any)timer.Stop();
            };
            panel.Disposed+=delegate{timer.Stop();timer.Dispose();};
            panel.Resize+=delegate{if(!layingOut)fit();};
            fit();sync();
            return Tuple.Create(y+oldHeight+12,sync,(Action<Action<int>>)(cb=>choose=cb));
        }
    }
}

