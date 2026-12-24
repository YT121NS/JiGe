using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Windows.Forms;
namespace JiGe {
    // Design prototype: use the same existing liquid-glass optical renderer over a
    // known backdrop sample supplied by our native preview fixture. Real desktop
    // sampling must be connected and validated before this design is promoted.
    internal static class AppleMiniDesign {
        internal static Bitmap Material(Image sample,Size size,PointF pointer,PointF motion,float energy){
            if(sample==null||size.Width<2||size.Height<2)return null;
            var b=new Bitmap(size.Width,size.Height,PixelFormat.Format32bppPArgb);
            using(var g=Graphics.FromImage(b)){
                var r=new Rectangle(0,0,size.Width,size.Height);g.InterpolationMode=InterpolationMode.HighQualityBicubic;g.SmoothingMode=SmoothingMode.AntiAlias;
                g.DrawImage(sample,r);using(var refraction=GlassLens.Render(sample,size.Width,size.Height,25,1,true,motion,energy,pointer,blurStrength:16)){if(refraction!=null)g.DrawImage(refraction,r);}
                // Regular rather than clear glass for text-rich popovers. Retain the
                // live direction and surface texture, but maintain dark text contrast.
                using(var tint=new SolidBrush(Color.FromArgb(120,247,249,252)))g.FillRectangle(tint,r);
                using(var shine=new LinearGradientBrush(r,Color.FromArgb(65,255,255,255),Color.FromArgb(30,214,224,235),90f))g.FillRectangle(shine,r);
            }return b;
        }
        static GraphicsPath Pill(RectangleF r,float d){
            d=Math.Max(1,Math.Min(d,Math.Min(r.Width,r.Height)));
            var p=new GraphicsPath();p.AddArc(r.Left,r.Top,d,d,180,90);p.AddArc(r.Right-d,r.Top,d,d,270,90);p.AddArc(r.Right-d,r.Bottom-d,d,d,0,90);p.AddArc(r.Left,r.Bottom-d,d,d,90,90);p.CloseFigure();return p;
        }
        internal static void Tile(Graphics g,Rectangle box,string text,Font font,Color ink,Color accent,float hover,bool down,bool focused,bool enabled,float switchProgress,Bitmap surface=null,float travel=0,float actionPulse=0,PointF contact=default(PointF),float actionTime=0,float switchLift=0,int luxury=0){
            bool toggle=IsToggle(text);
            bool on=toggle&&Has(text,"关闭");
            string label=Has(text,"游戏模式")?"游戏模式":Has(text,"勿扰")?"免打扰":text;
            if(accent.IsEmpty)accent=Color.FromArgb(24,128,110);
            float s=box.Width/(toggle?149.4f:71.1f);
            if(!toggle){UtilityGlass(g,box,text,accent,hover,down,focused,enabled,actionPulse,contact,actionTime,s,surface,luxury);return;}
            float press=0;
            var r=new RectangleF(1+press,1+press,box.Width-2-2*press,box.Height-2-2*press);
            if(r.Width<2||r.Height<2)return;
            Color tint=luxury!=0?Color.FromArgb(210+(int)(24*hover),LuxuryMiniSkin.Card(luxury)):Color.FromArgb(225+(int)(24*hover),250,251,253);
            Color fg=luxury!=0?LuxuryMiniSkin.Ink(luxury):Color.FromArgb(31,39,49);
            using(var shape=Pill(r,Math.Min(34*s,r.Height-1)))
            using(var fill=new SolidBrush(tint))
            using(var edge=new Pen(Color.FromArgb(luxury!=0?(on?140:focused?220:105):focused?125:45,luxury!=0?LuxuryMiniSkin.Gold(luxury):Color.FromArgb(102,127,139)),Math.Max(.7f,s))){
                g.FillPath(fill,shape);g.DrawPath(edge,shape);
            }
            if(toggle){
                float q=Math.Max(0,Math.Min(1,switchProgress));
                // iOS 26-inspired: ordinary pill at rest, optically clear enlarged lens in motion.
                float glass=Math.Max(down?1f:0f,Math.Max(0,Math.Min(1,switchLift)));
                float cy=r.Height/2+r.Y,tw=49*s,th=25*s,tx=7*s,ty=cy-th/2;
                var track=new RectangleF(tx,ty,tw,th);
                Color rail=luxury!=0?Blend(LuxuryMiniSkin.Background(luxury),LuxuryMiniSkin.Gold(luxury),.15f):Color.FromArgb(201,209,215);
                using(var path=Pill(track,th))
                using(var fill=new LinearGradientBrush(track,Blend(rail,Color.White,.10f),Blend(rail,Color.Black,.08f),90f))
                using(var active=new LinearGradientBrush(track,Blend(accent,Color.White,.18f),accent,90f))
                using(var edge=new Pen(Color.FromArgb(115,luxury!=0?LuxuryMiniSkin.Gold(luxury):Color.White),Math.Max(.7f,s))){
                    g.FillPath(fill,path);var clip=g.Save();g.SetClip(path);
                    float coverage=tw*q; if(coverage>0)g.FillRectangle(active,tx,ty,coverage,th);
                    g.Restore(clip);g.DrawPath(edge,path);
                }
                float w=(27+13*glass)*s,h=(19+11*glass)*s;
                float cx=tx+14.6f*s+(tw-29.2f*s)*q, x=cx-w/2,y=cy-h/2-1.3f*s*glass;
                var knob=new RectangleF(x,y,w,h);
                using(var shadowPath=Pill(new RectangleF(x,y+1.8f*s,w,h),h))
                using(var shadow=new SolidBrush(Color.FromArgb((int)(27+19*glass),Color.Black)))g.FillPath(shadow,shadowPath);
                using(var lensShape=Pill(knob,h)){
                    // Composite the very same card and track that exist underneath this knob;
                    // the optical renderer samples their pixels, not an invented tint.
                    if(surface!=null&&glass>.01f){
                        g.Flush();
                        using(var source=(Bitmap)surface.Clone()){
                            var uv=new RectangleF(knob.X/source.Width,knob.Y/source.Height,knob.Width/source.Width,knob.Height/source.Height);
                            using(var optical=GlassLens.Render(source,w,h,h/2,1,true,new PointF(travel,0),glass,new PointF(travel*.48f,-.12f),uv,0)){
                                var clip=g.Save();g.SetClip(lensShape);if(optical!=null)g.DrawImage(optical,knob);g.Restore(clip);
                            }
                        }
                    }
                    // Fade the solid rest thumb into transparent glass during travel.
                    using(var fill=new SolidBrush(Color.FromArgb((int)(240-220*glass),luxury!=0?LuxuryMiniSkin.Gold(luxury):Color.White)))g.FillPath(fill,lensShape);
                    using(var glint=new LinearGradientBrush(knob,Color.FromArgb((int)(235-25*glass),255,255,255),Color.FromArgb((int)(95+65*glass),255,255,255),135f+travel*35f)){
                        using(var pen=new Pen(glint,Math.Max(.65f,(.75f+.25f*glass)*s)))g.DrawPath(pen,lensShape);
                    }
                    if(glass>.05f){
                        var inner=new RectangleF(x+1.5f*s,y+1.5f*s,w-3*s,h-3*s);
                        using(var rim=Pill(inner,inner.Height))
                        using(var light=new LinearGradientBrush(inner,Color.FromArgb((int)(60*glass),255,255,255),Color.FromArgb((int)(65*glass),42,65,70),55f))
                        using(var pen=new Pen(light,.65f*s))g.DrawPath(pen,rim);
                    }
                }
                // Icon follows the lens, with a quiet contrast-adjusted foreground.
                ActionGlyph(g,text,new RectangleF(cx-6.4f*s,cy-6.4f*s-1.3f*s*glass,12.8f*s,12.8f*s),(luxury!=0?Blend(LuxuryMiniSkin.Background(luxury),LuxuryMiniSkin.Ink(luxury),glass*.6f):Blend(Color.FromArgb(75,93,103),Color.FromArgb(22,100,91),q)));
                g.TextRenderingHint=System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
                using(var title=new Font("Microsoft YaHei UI",Math.Max(8,10*s),FontStyle.Bold))
                using(var sub=new Font("Microsoft YaHei UI",Math.Max(7,8*s)))
                using(var textBrush=new SolidBrush(fg))
                
                using(var fmt=new StringFormat{LineAlignment=StringAlignment.Center,Trimming=StringTrimming.EllipsisCharacter,FormatFlags=StringFormatFlags.NoWrap}){
                    g.DrawString(label,title,textBrush,new RectangleF(63*s,5*s,box.Width-66*s,20*s),fmt);
                                        var sr=new RectangleF(63*s,24*s,box.Width-66*s,18*s);
                    // Text transitions with the glass rather than snapping at the final frame.
                    float fade=Math.Max(0,Math.Min(1,(q-.18f)/.64f));
                    using(var offBrush=new SolidBrush(Color.FromArgb((int)(255*(1-fade)),luxury!=0?LuxuryMiniSkin.Muted(luxury):Color.FromArgb(94,104,113))))
                    using(var onBrush=new SolidBrush(Color.FromArgb((int)(255*fade),accent))){
                        if(fade<1)g.DrawString("已关闭",sub,offBrush,new RectangleF(sr.X,sr.Y+2*s*fade,sr.Width,sr.Height),fmt);
                        if(fade>0)g.DrawString("已开启",sub,onBrush,new RectangleF(sr.X,sr.Y-2*s*(1-fade),sr.Width,sr.Height),fmt);
                    }
                }
            }else{
                float d=21*s;ActionGlyph(g,text,new RectangleF((box.Width-d)/2,10*s,d,d),fg);
                using(var title=new Font("Microsoft YaHei UI",Math.Max(7,8.5f*s)))TextRenderer.DrawText(g,label,title,new Rectangle(1,(int)(33*s),box.Width-2,Math.Max(1,box.Height-(int)(33*s)-3)),fg,TextFormatFlags.HorizontalCenter|TextFormatFlags.VerticalCenter|TextFormatFlags.SingleLine|TextFormatFlags.EndEllipsis|TextFormatFlags.NoPadding);
            }
        }
        static void UtilityGlass(Graphics g,Rectangle box,string text,Color accent,float hover,bool down,bool focused,bool enabled,float pulse,PointF contact,float elapsed,float s,Bitmap surface,int luxury){
            float active=Math.Max(down?1f:0f,Math.Max(0,pulse));
            float lift=Math.Max(.28f*hover,active);
            // Reserve a few pixels within the hit box for visible physical lift and soft return.
            float inset=(3.1f-2.3f*lift)*s,dy=-.8f*lift*s;
            var r=new RectangleF(inset,inset+dy,box.Width-2*inset,box.Height-2*inset);
            if(r.Width<2||r.Height<2)return;
            float round=(32+3*lift)*s;
            var fg=luxury!=0?LuxuryMiniSkin.Ink(luxury):Color.FromArgb(31,39,49);
            float px=Math.Max(0,Math.Min(1,contact.X)),py=Math.Max(0,Math.Min(1,contact.Y));
            if(contact==PointF.Empty){px=.5f;py=.5f;}
            float optical=Math.Min(1,.47f*hover+.72f*active);
            using(var shape=Pill(r,round)){
                using(var shadowPath=Pill(new RectangleF(r.X,r.Y+1.2f*s+1.7f*lift*s,r.Width,r.Height),round))
                using(var shadow=new SolidBrush(Color.FromArgb((int)(10+32*lift),20,44,52)))g.FillPath(shadow,shadowPath);
                if(surface!=null&&optical>.01f){
                    g.Flush();
                    using(var sample=(Bitmap)surface.Clone()){
                        var uv=new RectangleF(r.X/sample.Width,r.Y/sample.Height,r.Width/sample.Width,r.Height/sample.Height);
                        using(var lens=GlassLens.Render(sample,r.Width,r.Height,round/2,1,true,new PointF((px-.5f)*1.5f,(py-.5f)*1.5f),optical,new PointF(px*2-1,py*2-1),uv,0)){
                            var clip=g.Save();g.SetClip(shape);if(lens!=null)g.DrawImage(lens,r);g.Restore(clip);
                        }
                    }
                }
                using(var fill=new SolidBrush(Color.FromArgb((int)(229-129*optical),luxury!=0?LuxuryMiniSkin.Card(luxury):Color.FromArgb(250,252,253))))g.FillPath(fill,shape);
                // Wide soft illumination flows from the actual pointer contact with no detached halo.
                if(lift>.01f){
                    using(var glow=new PathGradientBrush(shape)){
                        glow.CenterPoint=new PointF(r.Left+r.Width*px,r.Top+r.Height*py);
                        glow.CenterColor=Color.FromArgb((int)(117*lift),luxury!=0?LuxuryMiniSkin.Gold(luxury):Color.White);
                        glow.SurroundColors=new[]{Color.FromArgb(0,255,255,255)};
                        glow.FocusScales=new PointF(.18f,.10f);
                        g.FillPath(glow,shape);
                    }
                }
                using(var rim=new LinearGradientBrush(r,Color.FromArgb((int)(137+108*lift),luxury!=0?LuxuryMiniSkin.Gold(luxury):Color.White),Color.FromArgb((int)(78+50*lift),luxury!=0?Color.FromArgb(130,95,38):Color.FromArgb(67,113,119)),115f))
                using(var pen=new Pen(rim,Math.Max(.65f,(.8f+.35f*lift)*s)))g.DrawPath(pen,shape);
                if(lift>.03f){
                    var inner=new RectangleF(r.Left+1.3f*s,r.Top+1.3f*s,r.Width-2.6f*s,r.Height-2.6f*s);
                    using(var edge=Pill(inner,round-2*s))
                    using(var pen=new Pen(Color.FromArgb((int)(58*lift),Color.White),.65f*s))g.DrawPath(pen,edge);
                }
            }
            // The UI remains legible while its material deforms. Only refresh rotates.
            float d=21*s;var icon=new RectangleF((box.Width-d)/2,10*s-.8f*lift*s,d,d);
            if(Has(text,"刷新电量")&&elapsed>0&&elapsed<1){
                var saved=g.Save();g.TranslateTransform(icon.X+d/2,icon.Y+d/2);g.RotateTransform(360f*elapsed);
                ActionGlyph(g,text,new RectangleF(-d/2,-d/2,d,d),fg);g.Restore(saved);
            }else ActionGlyph(g,text,icon,fg);
            g.TextRenderingHint=System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
            using(var font=new Font("Microsoft YaHei UI",Math.Max(7,8.5f*s)))
            using(var brush=new SolidBrush(fg))
            using(var fmt=new StringFormat{Alignment=StringAlignment.Center,LineAlignment=StringAlignment.Center,FormatFlags=StringFormatFlags.NoWrap,Trimming=StringTrimming.EllipsisCharacter}){
                g.DrawString(text,font,brush,new RectangleF(1,33*s-.5f*lift*s,box.Width-2,Math.Max(1,box.Height-33*s-3)),fmt);
            }
        }
        internal static bool IsToggle(string text){return Has(text,"游戏模式")||Has(text,"勿扰");}
        internal static bool IsOn(string text){return Has(text,"关闭");}
        static Color Blend(Color a,Color b,float q){q=Math.Max(0,Math.Min(1,q));return Color.FromArgb((int)(a.R+(b.R-a.R)*q),(int)(a.G+(b.G-a.G)*q),(int)(a.B+(b.B-a.B)*q));}
        static bool Has(string text,string word){return (text??"").IndexOf(word,StringComparison.Ordinal)>=0;}
        internal static bool HasActionGlyph(string text){return Has(text,"组件")||Has(text,"游戏模式")||Has(text,"勿扰")||Has(text,"刷新电量")||Has(text,"恢复鼠标")||Has(text,"控制面板");}
        internal static void ActionGlyph(Graphics g,string text,RectangleF rect,Color ink){
            if(!HasActionGlyph(text))return;var saved=g.Save();float scale=Math.Min(rect.Width,rect.Height)/20f;g.TranslateTransform(rect.X+rect.Width/2,rect.Y+rect.Height/2);g.ScaleTransform(scale,scale);g.SmoothingMode=SmoothingMode.AntiAlias;
            using(var p=new Pen(ink,1.55f){StartCap=LineCap.Round,EndCap=LineCap.Round,LineJoin=LineJoin.Round}){
                if(Has(text,"组件")){g.DrawRectangle(p,-8,-6,16,12);g.DrawLine(p,-8,-2,8,-2);g.DrawLine(p,1,2,5,2);if(Has(text,"隐藏"))g.DrawLine(p,5,6,9,10);}
                else if(Has(text,"游戏模式")){using(var a=new GraphicsPath()){a.AddBezier(-7,-3,-11,2,-7,7,-4,4);a.AddLine(-4,4,4,4);a.AddBezier(4,4,7,7,11,2,7,-3);a.AddBezier(7,-3,6,-7,-6,-7,-7,-3);g.DrawPath(p,a);}g.DrawLine(p,-6,0,-2,0);g.DrawLine(p,-4,-2,-4,2);g.DrawEllipse(p,3,-1,1.6f,1.6f);g.DrawEllipse(p,6,1,1.6f,1.6f);}
                else if(Has(text,"勿扰")){using(var a=new GraphicsPath()){a.AddBezier(2,-8,-8,-8,-11,5,-1,8);a.AddBezier(-1,8,6,11,9,3,8,1);a.AddBezier(8,1,2,4,-2,-2,2,-8);g.DrawPath(p,a);}}
                else if(Has(text,"刷新电量")){g.DrawArc(p,-7,-7,14,14,35,265);g.DrawLines(p,new[]{new PointF(5,-7),new PointF(7,-2),new PointF(2,-2)});}
                else if(Has(text,"恢复鼠标")){using(var a=new GraphicsPath()){a.AddArc(-5,-8,10,16,0,360);g.DrawPath(p,a);}g.DrawLine(p,0,-7,0,-2);g.DrawLine(p,-9,6,-6,6);g.DrawLine(p,-9,6,-7,3);}
                else {g.DrawLine(p,-8,-5,8,-5);g.DrawLine(p,-8,0,8,0);g.DrawLine(p,-8,5,8,5);g.DrawEllipse(p,-5,-7,4,4);g.DrawEllipse(p,2,-2,4,4);g.DrawEllipse(p,-1,3,4,4);}
            }g.Restore(saved);
        }
    }
}