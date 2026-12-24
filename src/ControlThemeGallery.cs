using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace JiGe {
    internal sealed partial class ControlPanelWindow {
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
                var layout=new WidgetUiLayout(2,1,true,true,opts.ItemGap,opts.WidgetTheme);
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
            var panel=Card(y,756);
            CardText(panel,"主题库","13 款主题，按风格选择 · 点击立即应用。");
            var tiles=new PanelButton[ThemeCatalog.Count];
            var groups=ThemeCatalog.GalleryGroups;
            var names=new[]{"官方简约","个性化","老钱风"};
            var tops=new[]{68,256,580};
            var counts=new Label[groups.Length];
            var tileX=new int[ThemeCatalog.Count];
            var tileY=new int[ThemeCatalog.Count];
            for(int group=0;group<groups.Length;group++) {
                Place(panel,Label(names[group],bold),18,tops[group],160,23);
                counts[group]=Label(groups[group].Length+" 款主题",small,true);
                counts[group].TextAlign=ContentAlignment.MiddleRight;
                Place(panel,counts[group],400,tops[group],76,23);
                for(int j=0;j<groups[group].Length;j++){
                    tileX[groups[group][j]]=j%4;
                    tileY[groups[group][j]]=tops[group]+28+j/4*136;
                }
            }
            panel.Paint+=delegate(object sender,PaintEventArgs e) {
                using(var line=new Pen(border))foreach(int top in new[]{244,568})
                    e.Graphics.DrawLine(line,P(18),P(top),panel.ClientSize.Width-P(18),P(top));
            };
            Action<int> choose=null;


            Action sync=delegate {
                for(int i=0;i<tiles.Length;i++){
                    bool selected=current.WidgetTheme==i;
                    tiles[i].Tag=selected;
                    FitGalleryCaption(tiles[i],i);
                    tiles[i].AccessibleDescription=selected?"当前主题":"点击立即应用";
                    StyleButton(tiles[i],selected,false);
                    tiles[i].Invalidate();
                }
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
                    if(current.WidgetTheme==themeId)DrawCheck(g,green,new Point(tile.Width-P(16),P(8)),P(10));
                };
                Place(panel,tile,16+tileX[i]*140,tileY[i],132,128);
            }
            Action fit=delegate {
                foreach(var count in counts)count.Left=panel.Width-P(94);
                int step=Math.Max(P(60),(panel.Width-P(32))/4);
                for(int i=0;i<tiles.Length;i++) {
                    tiles[i].Left=P(16)+tileX[i]*step;
                    tiles[i].Width=Math.Max(P(50),step-P(8));
                    FitGalleryCaption(tiles[i],i);
                }
            };
            panel.Resize+=delegate {fit();};
            fit();sync();
            return Tuple.Create(y+768,sync,(Action<Action<int>>)(cb=>choose=cb));
        }
    }
}
