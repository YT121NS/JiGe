using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;
namespace JiGe {
 internal class UtilityPanelForm : Form {
  internal readonly Color Paper,Surface,Ink,Muted,Green,Border,Soft,AccentText;
  readonly Font title=new Font("Microsoft YaHei UI",18,FontStyle.Bold), heading=new Font("Microsoft YaHei UI",11,FontStyle.Bold), regular=new Font("Microsoft YaHei UI",10), small=new Font("Microsoft YaHei UI",9), display=new Font("Segoe UI",21,FontStyle.Bold);
  internal readonly bool Dark;
  protected UtilityPanelForm(string caption,int w,int h,bool? dark=null) {
   Dark=dark??ControlPreferences.Load().Theme==2;
   Paper=Dark?Color.FromArgb(25,29,34):Color.FromArgb(241,246,251);
   Surface=Dark?Color.FromArgb(36,41,46):Color.FromArgb(254,253,251);
   Ink=Dark?Color.FromArgb(241,245,246):Color.FromArgb(25,39,48);
   Muted=Dark?Color.FromArgb(192,204,212):Color.FromArgb(63,81,95);
   Green=Dark?Color.FromArgb(147,227,205):Color.FromArgb(0,113,91);
   Border=Dark?Color.FromArgb(70,87,100):Color.FromArgb(215,227,234);
   Soft=Dark?Color.FromArgb(41,62,62):Color.FromArgb(232,244,240);
   AccentText=Dark?Color.FromArgb(24,48,43):Color.White;
   Text="几格 · "+caption;Font=regular;BackColor=Paper;ForeColor=Ink;AutoScaleMode=AutoScaleMode.Dpi;
   ClientSize=new Size(w,h);FormBorderStyle=FormBorderStyle.FixedDialog;MaximizeBox=MinimizeBox=false;StartPosition=FormStartPosition.CenterParent;
   DoubleBuffered=true;ShowInTaskbar=false;
  }
  internal void Header(string text,string sub) {
   Caption(this,text,24,12,600,40,2);Caption(this,sub,24,52,600,24,-1);
  }
  internal Label Caption(Control host,string value,int x,int y,int w,int h,int emphasis=0) {
   var l=new Label{Text=value,Bounds=new Rectangle(x,y,w,h),TextAlign=ContentAlignment.MiddleLeft,Font=emphasis==2?title:emphasis==1?heading:emphasis==3?display:emphasis==-1?small:regular,ForeColor=emphasis<0?Muted:Ink,BackColor=Color.Transparent,AutoEllipsis=true};
   host.Controls.Add(l);return l;
  }
  internal Panel Card(Control host,int x,int y,int w,int h,bool soft=false) {
   var c=new UtilityCard(soft?Soft:Surface,Border){Bounds=new Rectangle(x,y,w,h),BackColor=soft?Soft:Surface};host.Controls.Add(c);return c;
  }
  internal Button Action(Control host,string value,int x,int y,int w,int h,bool primary,Action click=null) {
   var b=new UtilityButton(this,primary){Text=value,Bounds=new Rectangle(x,y,w,h),Font=regular,AccessibleName=value};
   if(click!=null)b.Click+=delegate{click();};host.Controls.Add(b);return b;
  }
  internal ComboBox Choice(Control host,int x,int y,int w,int h) {
   var box=new ComboBox{DropDownStyle=ComboBoxStyle.DropDownList,DrawMode=DrawMode.OwnerDrawFixed,ItemHeight=27,Bounds=new Rectangle(x,y,w,h),FlatStyle=FlatStyle.Flat,BackColor=Surface,ForeColor=Ink,Font=regular};
   box.DrawItem+=delegate(object sender,DrawItemEventArgs e){if(e.Index<0)return;var selected=(e.State&DrawItemState.Selected)!=0;using(var brush=new SolidBrush(selected?Soft:Surface))e.Graphics.FillRectangle(brush,e.Bounds);TextRenderer.DrawText(e.Graphics,box.Items[e.Index].ToString(),regular,new Rectangle(e.Bounds.X+6,e.Bounds.Y,e.Bounds.Width-12,e.Bounds.Height),Ink,TextFormatFlags.VerticalCenter|TextFormatFlags.EndEllipsis|TextFormatFlags.NoPrefix);};
   host.Controls.Add(box);return box;
  }
  internal static GraphicsPath Rounded(RectangleF r,float d) {
   var p=new GraphicsPath();float m=Math.Min(d,Math.Min(r.Width,r.Height));p.AddArc(r.X,r.Y,m,m,180,90);p.AddArc(r.Right-m,r.Y,m,m,270,90);p.AddArc(r.Right-m,r.Bottom-m,m,m,0,90);p.AddArc(r.X,r.Bottom-m,m,m,90,90);p.CloseFigure();return p;
  }
  internal static Color Mix(Color a,Color b,float amount){return Color.FromArgb((int)(a.R+(b.R-a.R)*amount),(int)(a.G+(b.G-a.G)*amount),(int)(a.B+(b.B-a.B)*amount));}
  sealed class UtilityCard:Panel {
   readonly Color fill,border;internal UtilityCard(Color f,Color b){fill=f;border=b;DoubleBuffered=true;SetStyle(ControlStyles.ResizeRedraw,true);}
   protected override void OnPaintBackground(PaintEventArgs e){e.Graphics.Clear(Parent==null?BackColor:Parent.BackColor);e.Graphics.SmoothingMode=SmoothingMode.AntiAlias;if(Width<4||Height<4)return;using(var shape=Rounded(new RectangleF(1,1,Width-3,Height-3),32))using(var brush=new SolidBrush(fill))using(var pen=new Pen(border)){e.Graphics.FillPath(brush,shape);e.Graphics.DrawPath(pen,shape);}}
  }
  // Same 280ms positive-lobe return formula as mini QuickActionButton.Refresh.
  internal static float UtilityPulse(float t){return t>=1?0f:(float)Math.Max(0,Math.Exp(-5.3*t)*Math.Cos(6.5*t));}
  internal static void PreviewButton(Button target,string phase,PointF pointer){((UtilityButton)target).ApplyPointer(phase,pointer);}
  internal static void HintTutorialButton(Button target){((UtilityButton)target).EnableHint();} internal static void TutorialPrimary(Button target,bool primary){((UtilityButton)target).SetPrimary(primary);} internal static void SoftenFooterButton(Button target){((UtilityButton)target).FooterStyle=true;}
  sealed class UtilityButton:Button {
   internal bool FooterStyle;
   readonly UtilityPanelForm f;bool primary;bool hot,pressed,hint;readonly System.Diagnostics.Stopwatch hintClock=new System.Diagnostics.Stopwatch();float hoverAmount,utilityPulse;PointF contact;readonly System.Diagnostics.Stopwatch utilityClock=new System.Diagnostics.Stopwatch();bool utilityBusy;
   readonly Timer motion=new Timer{Interval=16};
   internal UtilityButton(UtilityPanelForm f,bool primary){this.f=f;this.primary=primary;FlatStyle=FlatStyle.Flat;FlatAppearance.BorderSize=0;Cursor=Cursors.Hand;SetStyle(ControlStyles.OptimizedDoubleBuffer|ControlStyles.AllPaintingInWmPaint|ControlStyles.UserPaint|ControlStyles.ResizeRedraw,true);
    motion.Tick+=delegate{
     float h=hot&&Enabled?1:0;hoverAmount+=(h-hoverAmount)*.23f;
     if(Math.Abs(hoverAmount-h)<.012f)hoverAmount=h;
     if(utilityBusy){float t=Math.Min(1f,(float)utilityClock.Elapsed.TotalMilliseconds/280f);utilityPulse=UtilityPulse(t);if(t>=1){utilityClock.Stop();utilityBusy=false;utilityPulse=0;}}
     if(!hint&&!utilityBusy&&hoverAmount==h)motion.Stop();Invalidate();
    };}
   internal void SetPrimary(bool value){primary=value;Invalidate();} internal void EnableHint(){hint=true;hintClock.Restart();if(SystemInformation.IsMenuAnimationEnabled&&!SystemInformation.HighContrast)motion.Start();} internal void ApplyPointer(string phase,PointF pos){contact=pos;if(phase=="enter"||phase=="move")hot=true;else if(phase=="down"){hot=true;pressed=true;}else if(phase=="up"){if(pressed&&Enabled&&!SystemInformation.HighContrast&&SystemInformation.IsMenuAnimationEnabled){utilityClock.Restart();utilityBusy=true;utilityPulse=1;}pressed=false;}else if(phase=="leave"){hot=pressed=false;}
    if(SystemInformation.HighContrast||!SystemInformation.IsMenuAnimationEnabled){hoverAmount=hot&&Enabled?1:0;utilityBusy=false;utilityPulse=0;utilityClock.Stop();Invalidate();}else{motion.Start();Invalidate();}}
   PointF Contact(MouseEventArgs e){return new PointF(Math.Max(-1,Math.Min(1,2f*e.X/Math.Max(1,Width)-1)),Math.Max(-1,Math.Min(1,2f*e.Y/Math.Max(1,Height)-1)));}
   protected override void OnMouseEnter(EventArgs e){ApplyPointer("enter",new PointF(0,0));base.OnMouseEnter(e);}protected override void OnMouseLeave(EventArgs e){ApplyPointer("leave",contact);base.OnMouseLeave(e);}
   protected override void OnMouseMove(MouseEventArgs e){ApplyPointer("move",Contact(e));base.OnMouseMove(e);}
   protected override void OnMouseDown(MouseEventArgs e){ApplyPointer("down",Contact(e));base.OnMouseDown(e);}protected override void OnMouseUp(MouseEventArgs e){ApplyPointer("up",Contact(e));base.OnMouseUp(e);}
   protected override void Dispose(bool disposing){if(disposing)motion.Dispose();base.Dispose(disposing);}
   protected override void OnPaint(PaintEventArgs e){var g=e.Graphics;g.SmoothingMode=SmoothingMode.AntiAlias;g.Clear(Parent==null?f.Paper:Parent.BackColor);var bounds=new Rectangle(1,1,Width-3,Height-3);if(bounds.Width<=1||bounds.Height<=1)return;
    float active=Enabled?Math.Max(pressed?1f:0f,Math.Max(0,utilityPulse)):0f,hover=Enabled?hoverAmount:0;
    float breath=hint&&Enabled&&!SystemInformation.HighContrast?(SystemInformation.IsMenuAnimationEnabled?(float)(.5-.5*Math.Cos(hintClock.Elapsed.TotalMilliseconds*2*Math.PI/2400)):.35f):0;float idleBreath=breath*(1-Math.Min(1,Math.Max(hover,active)));float lift=Math.Max(.28f*hover,active),optical=Math.Min(1,.47f*hover+.72f*active);
    float scale=g.DpiX/96f,inset=(3.1f-2.3f*lift)*scale,dy=-.8f*lift*scale;
    var r=Rectangle.Round(new RectangleF(inset,inset+dy,Width-2*inset,Height-2*inset));r.Intersect(bounds);
    if(r.Width<4||r.Height<4)return;
    Color baseFill=primary?f.Green:f.Surface;if(!Enabled)baseFill=Mix(f.Surface,f.Border,.2f);else if(hint&&idleBreath>.001f)baseFill=Mix(baseFill,f.Dark?Color.FromArgb(65,146,127):Color.White,.15f*idleBreath);
    using(var p=Rounded(r,FooterStyle?r.Height:Math.Min(28,r.Height)))using(var source=new Bitmap(r.Width,r.Height,System.Drawing.Imaging.PixelFormat.Format32bppPArgb)){
     using(var sg=Graphics.FromImage(source))using(var tint=new LinearGradientBrush(new Rectangle(Point.Empty,r.Size),Mix(baseFill,Color.White,(f.Dark?.08f:.13f)+.10f*lift+idleBreath*.10f),baseFill,110f))sg.FillRectangle(tint,0,0,r.Width,r.Height);
     using(var gradient=new LinearGradientBrush(r,Mix(baseFill,Color.White,(f.Dark?.08f:.13f)+.10f*lift+idleBreath*.10f),baseFill,110f))g.FillPath(gradient,p);
     if(optical>.01f&&!SystemInformation.HighContrast){using(var lens=GlassLens.Render(source,r.Width,r.Height,Math.Min(14,r.Height/2),1,true,new PointF(contact.X*.75f,contact.Y*.75f),optical,contact,blurStrength:0))if(lens!=null)using(var texture=new TextureBrush(lens,WrapMode.Clamp)){texture.ScaleTransform(r.Width/(float)lens.Width,r.Height/(float)lens.Height,MatrixOrder.Append);texture.TranslateTransform(r.X,r.Y,MatrixOrder.Append);g.FillPath(texture,p);}
      using(var veil=new SolidBrush(Color.FromArgb(primary?65:20,baseFill)))g.FillPath(veil,p);
      using(var glow=new PathGradientBrush(p)){glow.CenterPoint=new PointF(r.X+r.Width*(contact.X*.37f+.5f),r.Y+r.Height*(contact.Y*.31f+.5f));glow.CenterColor=Color.FromArgb((int)(lift*(f.Dark?116:150)),Color.White);glow.SurroundColors=new[]{Color.Transparent};glow.FocusScales=new PointF(.18f,.06f);g.FillPath(glow,p);}
     }
     using(var pen=new Pen(primary&&Enabled?Mix(f.Green,Color.White,.2f+lift*.38f+idleBreath*.45f):Mix(f.Border,Color.White,lift*.6f+idleBreath*.25f),1+lift*.6f))g.DrawPath(pen,p); if(hint&&Enabled&&!SystemInformation.HighContrast){var inside=RectangleF.Inflate(r,-2.2f*scale,-2.2f*scale);if(inside.Width>4&&inside.Height>4)using(var rimPath=Rounded(inside,inside.Height))using(var glow=new LinearGradientBrush(inside,Color.FromArgb((int)(32+185*idleBreath),Color.White),Color.FromArgb((int)(12+70*idleBreath),f.Dark?Color.White:f.Green),105f))using(var rimPen=new Pen(glow,Math.Max(.75f,1.15f*scale)))g.DrawPath(rimPen,rimPath);}
     if(lift>.02f){var inner=Rectangle.Inflate(r,-2,-2);if(inner.Width>4&&inner.Height>4)using(var lip=Rounded(inner,FooterStyle?inner.Height:Math.Min(24,inner.Height)))using(var sheen=new LinearGradientBrush(inner,Color.FromArgb((int)(20+170*lift),Color.White),Color.FromArgb((int)(15+60*lift),f.Dark?Color.White:Color.FromArgb(53,91,110)),110+contact.X*58))using(var rim=new Pen(sheen,.9f))g.DrawPath(rim,lip);}
    }
    TextRenderer.DrawText(g,Text,Font,bounds,!Enabled?f.Muted:primary?f.AccentText:f.Ink,TextFormatFlags.HorizontalCenter|TextFormatFlags.VerticalCenter|TextFormatFlags.NoPrefix|TextFormatFlags.EndEllipsis);
   }
  }
  internal bool PreviewMode=false;protected override bool ShowWithoutActivation{get{return PreviewMode||base.ShowWithoutActivation;}}
  protected override void Dispose(bool disposing){base.Dispose(disposing);if(disposing){title.Dispose();heading.Dispose();regular.Dispose();small.Dispose();display.Dispose();}}
 }
}