using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.Windows.Forms;
using System.IO;
using System.Text;
using System.Threading;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Collections.Generic;
namespace JiGe {
sealed class V7Mini:Form {
 internal double OrnamentElapsed{get{return motion.Elapsed.TotalMilliseconds;}}internal Action RequestMorphClose;internal int Kind,Level,Current;internal int DeviceIconStyle=2;
 internal void SetDeviceIconStyle(int n){if(DeviceIconStyle==n)return;DeviceIconStyle=n;if(ScanButton!=null)ScanButton.Invalidate();Invalidate();} internal bool Linked=true,Charging,GameOn,DndOn,WidgetHidden,Scanning,Hovered;internal bool WarningColors=true;
 internal Action<int> LiveDpi,LiveAction;internal Action LiveGame,LiveDnd,LiveScan;internal bool Writable; internal string Model,LastAction="",Feedback="";
 internal StarButton[] Dpi,Actions;internal StarButton Game,Dnd,CloseButton,MinButton;internal Button ScanButton;
 readonly System.Windows.Forms.Timer idle=new System.Windows.Forms.Timer{Interval=16},scan=new System.Windows.Forms.Timer{Interval=16},clear=new System.Windows.Forms.Timer{Interval=1200},move=new System.Windows.Forms.Timer{Interval=16};
 readonly Stopwatch motion=new Stopwatch(),scanClock=new Stopwatch(),moveClock=new Stopwatch();
 internal bool OrnamentRunning{get{return idle.Enabled;}} internal bool Moving{get{return move.Enabled;}} internal double Alpha=1;internal int Shift; bool opening; Point anchor;
 sealed class IconButton:Button {
  readonly V7Mini owner;
  internal IconButton(V7Mini o){owner=o;Text=o.Model;AccessibleName=o.Model+"，点击扫描";FlatStyle=FlatStyle.Flat;FlatAppearance.BorderSize=0;SetStyle(ControlStyles.UserPaint|ControlStyles.AllPaintingInWmPaint|ControlStyles.OptimizedDoubleBuffer,true);}
  protected override void OnMouseEnter(EventArgs e){base.OnMouseEnter(e);owner.Hovered=true;owner.Invalidate();}
  protected override void OnMouseLeave(EventArgs e){base.OnMouseLeave(e);owner.Hovered=false;owner.Invalidate();}
  internal void TestHover(bool v){if(v)OnMouseEnter(EventArgs.Empty);else OnMouseLeave(EventArgs.Empty);}
  protected override void OnPaint(PaintEventArgs e){var g=e.Graphics;using(StarMiniScale.Begin(g,this)){var logical=StarMiniScale.Size(this);int Width=logical.Width,Height=logical.Height;StarSkin.Blit(g,this);Color c=owner.Scanning?StarSkin.Cyan:owner.Linked?StarSkin.Dim:StarSkin.C(0x77648c);
   for(int i=0;i<2;i++)for(int j=0;j<2;j++){int x=i==0?4:Width-5,y=j==0?4:Height-5;StarSkin.F(g,c,i==0?x:x-11,y,12,2);StarSkin.F(g,c,x,j==0?y:y-11,2,12);}
   if(owner.Kind==3)WidgetArt.DrawStarEquipmentGlyph(g,3,owner.DeviceIconStyle,new Rectangle(6,9,65,48));else {var iconBounds=new Rectangle(owner.Kind==0?18:8,10,owner.Kind==0?40:61,46);if(owner.DeviceIconStyle==0)iconBounds.Inflate(2,2);WidgetArt.DrawStarEquipmentGlyph(g,owner.Kind,owner.DeviceIconStyle,iconBounds,owner.Kind==0);}
   if(!owner.Linked)using(var b=new SolidBrush(Color.FromArgb(150,StarSkin.Bg)))g.FillRectangle(b,12,11,Width-24,Height-22);
   if(owner.Scanning){int y=6+(int)(Math.Min(1,owner.scanClock.ElapsedMilliseconds/520.0)*(Height-13));StarSkin.F(g,StarSkin.C(0x36466c),5,y-2,Width-10,5);StarSkin.F(g,StarSkin.Cyan,5,y,Width-10,2);StarSkin.F(g,StarSkin.Pale,12,y,Width-24,1);StarSkin.F(g,StarSkin.Pink,4,y-3,2,6);StarSkin.F(g,StarSkin.Pink,Width-6,y-3,2,6);}
  }}
 }
 internal V7Mini(int kind,string model,QuickDpiState state,int level){Kind=kind;Model=model;Level=level;Current=state.Current;Writable=state.Writable;FormBorderStyle=FormBorderStyle.None;StartPosition=FormStartPosition.Manual;ShowInTaskbar=false;AutoScaleMode=AutoScaleMode.None;ClientSize=new Size(380,kind==0?392:300);BackColor=StarSkin.Bg;DoubleBuffered=true;
  int[] stages=kind==0?state.Stages:new int[0];Dpi=new StarButton[stages.Length];int pitch=282/Math.Max(1,stages.Length);
  for(int i=0;i<stages.Length;i++){int stage=stages[i],slot=i;var b=new StarButton(stage.ToString());b.Enabled=Writable;b.SetBounds(79+pitch*i,145,pitch-5,38);b.Active=stage==Current;b.Click+=delegate{if(!Linked||!Writable)return;if(LiveDpi!=null){LiveDpi(slot);return;}Current=stage;for(int j=0;j<Dpi.Length;j++)Dpi[j].Active=stages[j]==Current;Notice("模拟档位已切换");};Dpi[i]=b;Controls.Add(b);}
  Game=new StarButton("游戏模式"){ToggleRow=true,ToggleGlyph="game"};Dnd=new StarButton("免打扰"){ToggleRow=true,ToggleGlyph="bell"};Game.SetBounds(21,kind==0?188:145,338,kind==0?48:36);Dnd.SetBounds(21,kind==0?236:182,338,kind==0?48:36);
  Game.Click+=delegate{if(LiveGame!=null){LiveGame();return;}GameOn=!GameOn;Game.Active=GameOn;SyncActivity();Notice(GameOn?"模拟游戏模式已开启":"模拟游戏模式已关闭");};Dnd.Click+=delegate{if(LiveDnd!=null){LiveDnd();return;}DndOn=!DndOn;Dnd.Active=DndOn;Notice(DndOn?"模拟免打扰已开启":"模拟免打扰已关闭");};Controls.Add(Game);Controls.Add(Dnd);
  string[] captions={"隐藏组件","刷新电量","恢复鼠标","控制面板"};Actions=new StarButton[4];for(int i=0;i<4;i++){int j=i;var b=new StarButton(captions[i]){ActionIcon=true};b.SetBounds(20+86*i,kind==0?301:229,81,kind==0?70:55);b.Click+=delegate{LastAction=captions[j];if(LiveAction!=null){LiveAction(j);return;}if(j==0){WidgetHidden=!WidgetHidden;SyncActivity();Notice(WidgetHidden?"模拟组件已隐藏":"模拟组件已显示");}else Notice("模拟："+LastAction);};Actions[i]=b;Controls.Add(b);}
  CloseButton=new StarButton("×"){Bare=true};CloseButton.SetBounds(329,10,31,30);CloseButton.Click+=delegate{if(RequestMorphClose!=null)RequestMorphClose();else CloseAnimated();};Controls.Add(CloseButton);MinButton=new StarButton("−"){Bare=true};MinButton.SetBounds(298,10,30,30);MinButton.Click+=delegate{if(RequestMorphClose!=null)RequestMorphClose();else CloseAnimated();};Controls.Add(MinButton);
  ScanButton=new IconButton(this);ScanButton.SetBounds(33,69,77,67);ScanButton.Click+=delegate{if(!Linked||GameOn||Scanning||!Visible)return;Scanning=true;scanClock.Restart();scan.Start();ScanButton.Invalidate();if(LiveScan!=null)LiveScan();};Controls.Add(ScanButton);
  scan.Tick+=delegate{if(scanClock.ElapsedMilliseconds>=520)StopScan();ScanButton.Invalidate();};idle.Tick+=delegate{Invalidate(StarMiniScale.Physical(this,new Rectangle(265,58,91,85)));Invalidate(StarMiniScale.Physical(this,new Rectangle(118,61,145,83)));};clear.Tick+=delegate{Feedback="";Invalidate();clear.Stop();};VisibleChanged+=delegate{SyncActivity();};
  move.Tick+=delegate{double q=Math.Min(1,moveClock.ElapsedMilliseconds/(opening?480.0:420.0));double ease=q*q*(3-2*q);double p=opening?ease:1-ease;ApplyPixelFold(p);if(q>=1){move.Stop();moveClock.Stop();if(!opening){Hide();Alpha=0;}else{ApplyPixelFold(1);Location=anchor;}SyncActivity();}};
 }
 internal void Notice(string message){Feedback=message;Invalidate();clear.Stop();clear.Start();}
 internal void FixtureHover(bool v){((IconButton)ScanButton).TestHover(v);}
 internal void StopScan(){Scanning=false;scan.Stop();scanClock.Reset();ScanButton.Invalidate();}
 internal void SyncActivity(){if(ScanButton==null)return;if(Visible&&!GameOn&&!WidgetHidden){if(!idle.Enabled){motion.Restart();idle.Start();}}else{idle.Stop();motion.Reset();Invalidate();}ScanButton.Enabled=Linked&&!GameOn&&Visible;if(!ScanButton.Enabled)StopScan();}
 internal void SetState(bool linked,int level,bool charging){if(level>100||level<-1||(!linked&&level!=-1))throw new ArgumentException("fixture");Linked=linked;Level=level;Charging=linked&&charging;Actions[1].Enabled=Linked;foreach(var b in Dpi)b.Enabled=Linked&&Writable;SyncActivity();ScanButton.Invalidate();Invalidate();}
  internal void SetLiveDpi(QuickDpiState state){
  if(Kind!=0)return;
  foreach(var old in Dpi){Controls.Remove(old);old.Dispose();}
  var stages=state.Stages;Current=state.Current;Writable=state.Writable;
  int count=Math.Max(1,stages.Length),pitch=Math.Max(1,282/count);
  Dpi=new StarButton[stages.Length];
  for(int i=0;i<stages.Length;i++){int slot=i;int stage=stages[i];var b=new StarButton(stage.ToString()){Enabled=Linked&&Writable&&stage>0,Active=state.ActiveIndex>=0?state.ActiveIndex==i:stage==Current};b.SetBounds(79+pitch*i,145,Math.Max(1,pitch-5),38);b.Click+=delegate{if(Linked&&Writable&&LiveDpi!=null)LiveDpi(slot);};Dpi[i]=b;Controls.Add(b);}
  Invalidate();
 }
 internal int PixelSourceX=190,PixelSourceY=100;internal double PixelProgress=1;
 void ApplyPixelFold(double p){PixelProgress=Math.Max(0,Math.Min(1,p));Alpha=PixelProgress<=0?0:1;Shift=0;Location=anchor;Opacity=1;
  Region old=Region;if(PixelProgress>=.999){Region=null;if(old!=null)old.Dispose();Invalidate();return;}
  var r=new Region();r.MakeEmpty();double mid=PixelSourceY;double reach=(Height+16)*PixelProgress;int strips=0;
  for(int yy=0;yy<Height;yy+=8){int h=Math.Min(8,Height-yy);double dist=Math.Abs(yy+h*.5-mid);double local=Math.Max(0,PixelProgress*1.62-dist/Math.Max(1,Height)*.68);if(dist>reach)continue;int half=(int)(Math.Max(PixelSourceX,Width-PixelSourceX)*Math.Min(1,local)/8)*8;int left=Math.Max(0,PixelSourceX-half),right=Math.Min(Width,PixelSourceX+half);if(right>left){r.Union(new Rectangle(left,yy,right-left,h));strips++;}}
  if(strips==0)r.Union(new Rectangle(Math.Max(0,PixelSourceX-4),Math.Max(0,PixelSourceY-4),8,8));Region=r;if(old!=null)old.Dispose();Invalidate();
 }
 internal void OpenAnimated(){if(Visible)return;anchor=Location;opening=true;ApplyPixelFold(.01);Show();moveClock.Restart();move.Start();}
 internal void CloseAnimated(){if(!Visible||Moving)return;opening=false;anchor=Location;moveClock.Restart();move.Start();}
 protected override void Dispose(bool d){if(d){idle.Dispose();scan.Dispose();clear.Dispose();move.Dispose();}base.Dispose(d);}
 internal bool SuppressTransitionRocket; protected override void OnPaintBackground(PaintEventArgs e){using(StarMiniScale.Begin(e.Graphics,this))StarSkin.Frame(e.Graphics,new Rectangle(Point.Empty,StarMiniScale.Size(this)),true);}
 protected override void OnPaint(PaintEventArgs e){var g=e.Graphics;using(StarMiniScale.Begin(g,this)){var logical=StarMiniScale.Size(this);int Width=logical.Width,Height=logical.Height;double m=OrnamentRunning?motion.Elapsed.TotalMilliseconds:0;if(Kind==3)WidgetArt.DrawStarEquipmentGlyph(g,3,DeviceIconStyle,DeviceIconStyle==0?new Rectangle(20,11,30,20):new Rectangle(21,12,28,18));else WidgetArt.DrawStarHeaderGlyph(g,Kind,DeviceIconStyle,22,14);StarSkin.T(g,Kind==0?"鼠标控制":Kind==3?"手柄信息":"键盘信息",StarSkin.Pale,new Rectangle(Kind==0?53:61,8,215,32),21,true);StarSkin.F(g,StarSkin.C(0xbe6cf1),16,51,Width-33,2);
  if(Linked&&Level>=0)StarSkin.MiniLevel(g,Level,new Rectangle(127,69,136,65),WarningColors&&!Charging&&Level<=20?(Level<=5?Color.FromArgb(255,98,108):Level<=10?Color.FromArgb(255,159,67):Color.FromArgb(255,209,102)):StarSkin.Pale);
  else if(Linked){StarSkin.Chain(g,177,80,4);StarSkin.T(g,"电量未知",StarSkin.Dim,new Rectangle(124,104,140,22),16,true,ContentAlignment.MiddleCenter);StarSkin.UnknownBar(g,new Rectangle(166,127,62,10));}
  else StarSkin.T(g,"未连接",StarSkin.Dim,new Rectangle(124,81,140,41),23,true,ContentAlignment.MiddleCenter);
  if(Charging){StarSkin.Bolt(g,245,80,2,StarSkin.C(0xffd78f));if(Level>=0){StarSkin.Bar(g,new Rectangle(165,127,62,10),Level,StarSkin.Cyan);if(OrnamentRunning&&Level>0){int x=167+(int)((m/22)%Math.Max(1,Math.Round(55*Level/100.0)));StarSkin.F(g,StarSkin.Pale,x,130,2,1);}}}
  if(Hovered&&Linked&&!Charging&&Level>=0)StarSkin.T(g,Model,StarSkin.Dim,new Rectangle(116,127,149,16),11,false,ContentAlignment.MiddleCenter);
  int drift=(int)Math.Round(4*Math.Sin(2*Math.PI*m/1800));if(!SuppressTransitionRocket)StarSkin.Rocket(g,283,71+drift,3);if(OrnamentRunning&&!SuppressTransitionRocket){int l=2+(int)(2*(.5+.5*Math.Sin(m/72)));StarSkin.F(g,StarSkin.C(0xff925d),279-l,124+drift,5,3);StarSkin.F(g,StarSkin.C(0xefa848),276-l,128+drift,2,2);}
  StarSkin.AssetFit(g,"rocket-star",new Rectangle(261,65,Math.Sin(m/180)>.1?19:16,Math.Sin(m/180)>.1?20:17));StarSkin.AssetFit(g,"rocket-star",new Rectangle(343,119,Math.Sin(m/210)>.1?12:10,Math.Sin(m/210)>.1?14:12));StarSkin.Spark(g,120,127,Math.Sin(m/180)>.1?StarSkin.Pale:StarSkin.C(0xaf72cc),1);
  if(Kind==0){StarSkin.T(g,"DPI",StarSkin.Pale,new Rectangle(22,145,52,38),19,true);if(Dpi.Length==0)StarSkin.T(g,"本设备暂不支持 DPI",StarSkin.Dim,new Rectangle(79,145,276,38),15,false,ContentAlignment.MiddleCenter);else if(!Writable)StarSkin.T(g,"只读",StarSkin.Dim,new Rectangle(22,173,52,12),10);for(int x=21;x<359;x+=5)StarSkin.F(g,StarSkin.C(0xa46bcf),x,185,2,1);}
  if(Feedback!="")StarSkin.T(g,Feedback,StarSkin.Dim,new Rectangle(22,Kind==0?372:285,336,13),10,false,ContentAlignment.MiddleCenter);
 }}
}
static class V7MiniPreview {
 [DllImport("user32.dll")]static extern IntPtr GetThreadDesktop(uint t);[DllImport("kernel32.dll")]static extern uint GetCurrentThreadId();[DllImport("user32.dll",CharSet=CharSet.Unicode)]static extern bool GetUserObjectInformation(IntPtr h,int n,StringBuilder s,int bytes,out int needed);
 static string Dir;static StreamWriter timing;static int checks;
 static void Assert(bool b,string s){if(!b)throw new Exception(s);checks++;}
 static void Pump(int ms){var sw=Stopwatch.StartNew();while(sw.ElapsedMilliseconds<ms){Application.DoEvents();Thread.Sleep(1);}}
 static Bitmap Shot(Form f){var b=new Bitmap(f.ClientSize.Width,f.ClientSize.Height,PixelFormat.Format32bppArgb);f.DrawToBitmap(b,new Rectangle(0,0,b.Width,b.Height));return b;}
 static Bitmap Frame(V7Mini f){var b=new Bitmap(400,412,PixelFormat.Format32bppArgb);using(var g=Graphics.FromImage(b)){g.Clear(StarSkin.C(0x130a2a));if(f.Visible&&f.Alpha>0){using(var s=Shot(f))using(var a=new ImageAttributes()){a.SetColorMatrix(new ColorMatrix{Matrix33=(float)f.Alpha});g.DrawImage(s,new Rectangle(10,4+f.Shift,s.Width,s.Height),0,0,s.Width,s.Height,GraphicsUnit.Pixel,a);}}}return b;}
 static void Save(V7Mini f,string name){Application.DoEvents();using(var b=Shot(f))b.Save(Path.Combine(Dir,name+".png"),ImageFormat.Png);}
 static void Capture(V7Mini f,string tag,int duration,Action trigger){var frames=new List<Bitmap>();var rows=new List<string>();trigger();var sw=Stopwatch.StartNew();double next=0;while(sw.Elapsed.TotalMilliseconds<duration){Application.DoEvents();if(sw.Elapsed.TotalMilliseconds+.25<next){Thread.Sleep(1);continue;}double at=sw.Elapsed.TotalMilliseconds;frames.Add(Frame(f));rows.Add(String.Join(",",tag,(frames.Count-1).ToString(),at.ToString("F3",System.Globalization.CultureInfo.InvariantCulture),(sw.Elapsed.TotalMilliseconds-at).ToString("F3",System.Globalization.CultureInfo.InvariantCulture),f.Visible.ToString(),f.OrnamentRunning.ToString(),f.Scanning.ToString(),f.Alpha.ToString("F3",System.Globalization.CultureInfo.InvariantCulture),f.Current.ToString(),f.Level.ToString(),f.Linked.ToString(),f.Charging.ToString(),f.GameOn.ToString(),f.DndOn.ToString(),f.WidgetHidden.ToString(),f.LastAction));next+=1000.0/30;while(next<sw.Elapsed.TotalMilliseconds)next+=1000.0/30;}for(int i=0;i<frames.Count;i++){frames[i].Save(Path.Combine(Dir,tag+"-"+i.ToString("0000")+".png"),ImageFormat.Png);timing.WriteLine(rows[i]);frames[i].Dispose();}timing.Flush();Pump(30);}
 [STAThread]static int Main(string[] args){try{Dir=args[0];Directory.CreateDirectory(Dir);var desk=new StringBuilder(256);int n;Assert(GetUserObjectInformation(GetThreadDesktop(GetCurrentThreadId()),2,desk,512,out n)&&desk.ToString().StartsWith("JiGeCornerProof-"),"not isolated desktop");Application.EnableVisualStyles();Application.SetCompatibleTextRenderingDefault(false);timing=new StreamWriter(Path.Combine(Dir,"mini-timing.csv"),false,new UTF8Encoding(true)){AutoFlush=true};timing.WriteLine("sequence,frame,elapsed_ms,native_capture_ms,visible,ornament,scan,alpha,dpi,battery,connected,charging,game,dnd,widget_hidden,last_action");
 using(var mouse=new V7Mini(0,"模拟鼠标 · M84",new QuickDpiState(1600,new[]{400,800,1600,3200},2,true,"模拟设备提供档位"),84))using(var key=new V7Mini(1,"模拟键盘 · K62",QuickDpiState.Empty("键盘无DPI"),62)){
  mouse.Location=new Point(30,30);key.Location=new Point(30,30);Capture(mouse,"open-mouse",650,delegate{mouse.OpenAnimated();});Assert(mouse.Visible&&!mouse.Moving&&mouse.ClientSize==new Size(380,392)&&mouse.OrnamentRunning,"mouse open");Save(mouse,"mouse-normal");Capture(mouse,"ornament",1800,delegate{});
  Capture(mouse,"hover",380,delegate{mouse.FixtureHover(true);Assert(mouse.Hovered&&mouse.Model=="模拟鼠标 · M84","tooltip model");});mouse.FixtureHover(false);
  Capture(mouse,"scan",700,delegate{mouse.ScanButton.PerformClick();Assert(mouse.Scanning,"scan start");});Assert(!mouse.Scanning,"scan stop");
  for(int i=0;i<4;i++){int j=i;Capture(mouse,"dpi"+i,340,delegate{mouse.Dpi[j].PerformClick();Assert(mouse.Dpi[j].Flashing&&mouse.Current==int.Parse(mouse.Dpi[j].Text)&&mouse.Dpi[j].Active,"dpi");});}
  for(int i=0;i<4;i++){int j=i;Capture(mouse,"action"+i,340,delegate{mouse.Actions[j].PerformClick();Assert(mouse.LastAction==mouse.Actions[j].Text&&mouse.Actions[j].Flashing,"action");});}
  Assert(mouse.WidgetHidden&&!mouse.OrnamentRunning,"hide stop");mouse.Actions[0].PerformClick();Pump(100);Assert(mouse.OrnamentRunning&&!mouse.WidgetHidden,"hide resume");
  Capture(mouse,"game",420,delegate{mouse.Game.PerformClick();Assert(mouse.GameOn&&!mouse.OrnamentRunning&&!mouse.Scanning,"game stop");});mouse.Game.PerformClick();Pump(50);Assert(mouse.OrnamentRunning,"game resume");
  Capture(mouse,"dnd",420,delegate{mouse.Dnd.PerformClick();Assert(mouse.DndOn,"dnd");});mouse.Dnd.PerformClick();
  mouse.SetState(true,84,true);Pump(260);mouse.Feedback="";mouse.Invalidate();Pump(25);Save(mouse,"mouse-charging");Capture(mouse,"charging",800,delegate{});
  mouse.SetState(true,-1,false);Pump(60);Save(mouse,"mouse-unknown");Assert(mouse.Level==-1&&mouse.Linked,"unknown");
  mouse.SetState(false,-1,false);Pump(60);Save(mouse,"mouse-disconnected");Assert(!mouse.Linked&&mouse.Level==-1&&!mouse.ScanButton.Enabled&&!mouse.Actions[1].Enabled&&!mouse.Dpi[0].Enabled,"disconnect");
  mouse.SetState(true,84,false);Pump(30);Capture(mouse,"close-mouse",565,delegate{mouse.CloseButton.PerformClick();});Assert(!mouse.Visible&&!mouse.OrnamentRunning&&!mouse.Scanning&&!mouse.Moving,"close");
  Capture(key,"open-key",650,delegate{key.OpenAnimated();});Assert(key.Visible&&key.ClientSize==new Size(380,300)&&key.Dpi.Length==0,"keyboard");Save(key,"keyboard-normal");
  Capture(key,"key-scan",700,delegate{key.ScanButton.PerformClick();Assert(key.Scanning,"keyboard scan");});Assert(!key.Scanning,"keyboard scan stop");
  key.SetState(true,62,true);Pump(70);Save(key,"keyboard-charging");key.SetState(true,-1,false);Pump(70);Save(key,"keyboard-unknown");key.SetState(false,-1,false);Pump(70);Save(key,"keyboard-disconnected");Assert(!key.Linked&&!key.ScanButton.Enabled,"keyboard disconnected");key.SetState(true,62,false);Capture(key,"close-key",565,delegate{key.MinButton.PerformClick();});Assert(!key.Visible&&!key.OrnamentRunning,"keyboard minimize");
 }
 using(var u=new V7Mini(0,"模拟设备 · 无DPI",QuickDpiState.Empty("不支持"),-1))using(var r=new V7Mini(0,"模拟设备 · 只读",new QuickDpiState(800,new[]{400,800,1600,3200},1,false,"模拟只读"),84)){u.Show();Pump(70);Save(u,"mouse-dpi-unsupported");Assert(u.Dpi.Length==0&&u.Current==-1,"unsupported");u.Hide();r.Show();Pump(70);Save(r,"mouse-dpi-readonly");foreach(var b in r.Dpi){Assert(!b.Enabled,"readonly");b.PerformClick();}Assert(r.Current==800,"readonly changed");r.Hide();}
 StarSkin.DisposeFrames();File.WriteAllText(Path.Combine(Dir,"fixture-mini.log"),"PASS "+checks+" assertions. Isolated WinForms mouse380x392/keyboard380x300, mock native clicks and hover, scanning, native form opacity/location transitions, supported/unsupported/read-only DPI, charging/unknown/disconnected, game/hide/close stop and resume; no physical hardware/settings/audio access. Capture target30fps, actual timestamps, native alpha composition not DWM display FPS. "+desk,Encoding.UTF8);return 0;
 }catch(Exception ex){File.WriteAllText(Path.Combine(Dir??args[0],"fixture-mini.log"),ex.ToString(),Encoding.UTF8);return 1;}finally{if(timing!=null)timing.Dispose();}}
}
}





