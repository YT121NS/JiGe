using System;using System.Drawing;using System.Windows.Forms;using System.Diagnostics;using System.Drawing.Drawing2D;
namespace JiGe{
sealed class AudioPixelSlider:Control{
 internal int Value{get{return value;}set{this.value=Math.Max(0,Math.Min(100,value));Invalidate();if(Changed!=null)Changed();}}int value;internal Action Changed;internal Action<int,bool> LiveInput;
 internal AudioPixelSlider(int n){value=n;SetStyle(ControlStyles.UserPaint|ControlStyles.OptimizedDoubleBuffer|ControlStyles.AllPaintingInWmPaint,true);TabStop=true;}
 protected override void OnMouseDown(MouseEventArgs e){base.OnMouseDown(e);Capture=true;Set(e.X);if(LiveInput!=null)LiveInput(Value,false);}
 protected override void OnMouseMove(MouseEventArgs e){base.OnMouseMove(e);if(Capture){Set(e.X);if(LiveInput!=null)LiveInput(Value,false);}}
 protected override void OnMouseUp(MouseEventArgs e){base.OnMouseUp(e);if(Capture&&LiveInput!=null)LiveInput(Value,true);Capture=false;}
 protected override void OnKeyDown(KeyEventArgs e){base.OnKeyDown(e);if(e.KeyCode==Keys.Left)Value-=1;if(e.KeyCode==Keys.Right)Value+=1;if(LiveInput!=null&&(e.KeyCode==Keys.Left||e.KeyCode==Keys.Right))LiveInput(Value,true);}
 void Set(int x){float scale=StarMiniScale.X(this);double logical=x/Math.Max(.01f,scale);Value=(int)Math.Round(Math.Max(0,Math.Min(1,(logical-5.0)/Math.Max(1,StarMiniScale.Size(this).Width-10)))*100);}
 internal void FixtureDrag(int x){OnMouseDown(new MouseEventArgs(MouseButtons.Left,1,x,Height/2,0));OnMouseUp(new MouseEventArgs(MouseButtons.Left,1,x,Height/2,0));}
 protected override void OnPaint(PaintEventArgs e){var g=e.Graphics;using(StarMiniScale.Begin(g,this)){var logical=StarMiniScale.Size(this);int Width=logical.Width,Height=logical.Height;StarSkin.Blit(g,this);var frame=new Rectangle(3,Height/2-5,Width-6,10);StarSkin.Box(g,frame,StarSkin.C(0x1a0f3e),Enabled?StarSkin.C(0xc780ff):StarSkin.C(0x6b5b85),2);if(!Enabled)return;int w=Math.Max(1,(int)((Width-14)*Value/100f));StarSkin.F(g,StarSkin.Cyan,7,Height/2-3,w,6);StarSkin.F(g,StarSkin.Pale,7,Height/2-3,w,1);int x=7+w;StarSkin.Box(g,new Rectangle(x-4,Height/2-8,9,16),StarSkin.C(0xc3aae6),StarSkin.C(0x8d6dc2),2);StarSkin.F(g,StarSkin.C(0xf3dffe),x-2,Height/2-5,4,2);}}
}
sealed class V74AudioPanel:Form{
 internal Action RequestMorphClose,LiveOutMute,LiveInMute,LiveGame,LiveDnd;internal Action<int> LiveAction;internal StarButton CloseButton,MinButton,OutMute,InMute,Game,Dnd;internal StarButton[] Actions;internal AudioPixelSelector Outputs,Inputs;internal AudioPixelSlider Out,In;internal bool OutputMuted,InputMuted,Available=true;internal int DeviceIconStyle=2;internal void SetDeviceIconStyle(int n){if(DeviceIconStyle==n)return;DeviceIconStyle=n;Invalidate();}internal string LastAction="";readonly System.Windows.Forms.Timer idle=new System.Windows.Forms.Timer{Interval=16};readonly Stopwatch clock=new Stopwatch();
 internal bool OrnamentRunning{get{return idle.Enabled;}} internal double OrnamentElapsed{get{return clock.Elapsed.TotalMilliseconds;}} internal V74AudioPanel(){FormBorderStyle=FormBorderStyle.None;StartPosition=FormStartPosition.Manual;ShowInTaskbar=false;AutoScaleMode=AutoScaleMode.None;DoubleBuffered=true;ClientSize=new Size(360,394);BackColor=StarSkin.Bg;
 CloseButton=new StarButton("×"){Bare=true,Compact=true};MinButton=new StarButton("−"){Bare=true,Compact=true};CloseButton.SetBounds(315,7,28,29);MinButton.SetBounds(284,7,28,29);CloseButton.Click+=delegate{if(RequestMorphClose!=null)RequestMorphClose();};MinButton.Click+=delegate{if(RequestMorphClose!=null)RequestMorphClose();};Controls.Add(CloseButton);Controls.Add(MinButton);
 Outputs=Selector(22,76,230,new[]{"模拟耳机 · USB","模拟扬声器"});Inputs=Selector(22,179,316,new[]{"模拟麦克风 · USB","模拟阵列麦克风"});
 Out=new AudioPixelSlider(68){AccessibleName="输出音量"};In=new AudioPixelSlider(52){AccessibleName="输入音量"};Out.SetBounds(22,111,181,26);In.SetBounds(22,214,181,26);Out.Changed=In.Changed=delegate{Invalidate();};Controls.Add(Out);Controls.Add(In);
 OutMute=new StarButton("静音");InMute=new StarButton("静音");OutMute.Compact=InMute.Compact=true;OutMute.SetBounds(279,110,61,27);InMute.SetBounds(279,213,61,27);
 OutMute.Click+=delegate{if(LiveOutMute!=null){LiveOutMute();return;}OutputMuted=!OutputMuted;OutMute.Active=OutputMuted;OutMute.Text=OutputMuted?"解除":"静音";Invalidate();};InMute.Click+=delegate{if(LiveInMute!=null){LiveInMute();return;}InputMuted=!InputMuted;InMute.Active=InputMuted;InMute.Text=InputMuted?"解除":"静音";Invalidate();};Controls.Add(OutMute);Controls.Add(InMute);
 Game=new StarButton("游戏模式"){ToggleRow=true,Compact=true,ToggleGlyph="game"};Dnd=new StarButton("免打扰"){ToggleRow=true,Compact=true,ToggleGlyph="bell"};Game.SetBounds(20,254,320,32);Dnd.SetBounds(20,286,320,32);Game.Click+=delegate{if(LiveGame!=null){LiveGame();return;}Game.Active=!Game.Active;Sync();};Dnd.Click+=delegate{if(LiveDnd!=null){LiveDnd();return;}Dnd.Active=!Dnd.Active;};Controls.Add(Game);Controls.Add(Dnd);
 string[] cap={"隐藏组件","刷新电量","恢复鼠标","控制面板"};Actions=new StarButton[4];for(int i=0;i<4;i++){string t=cap[i];int slot=i;var b=new StarButton(t){ActionIcon=true,Compact=true};b.SetBounds(18+82*i,329,78,50);b.Click+=delegate{LastAction=t;if(LiveAction!=null)LiveAction(slot);};Actions[i]=b;Controls.Add(b);}
 idle.Tick+=delegate{Invalidate(StarMiniScale.Physical(this,new Rectangle(267,48,77,67)));};VisibleChanged+=delegate{Sync();};}
 AudioPixelSelector Selector(int x,int y,int w,string[] names){var b=new AudioPixelSelector(names);b.SetBounds(x,y,w,29);b.SelectedIndexChanged+=delegate{Invalidate();};Controls.Add(b);return b;}
 internal void SetUnavailable(){Available=false;Outputs.Enabled=Inputs.Enabled=Out.Enabled=In.Enabled=OutMute.Enabled=InMute.Enabled=false;Outputs.SelectedIndex=Inputs.SelectedIndex=-1;Invalidate();}
 internal void Sync(){if(Visible&&!Game.Active){if(!idle.Enabled){clock.Restart();idle.Start();}}else{idle.Stop();clock.Reset();}}
 protected override void Dispose(bool d){if(d)idle.Dispose();base.Dispose(d);}
 internal bool SuppressTransitionRocket; protected override void OnPaintBackground(PaintEventArgs e){using(StarMiniScale.Begin(e.Graphics,this))StarSkin.Frame(e.Graphics,new Rectangle(Point.Empty,StarMiniScale.Size(this)),true);}
 protected override void OnPaint(PaintEventArgs e){var g=e.Graphics;using(StarMiniScale.Begin(g,this)){var logical=StarMiniScale.Size(this);int Width=logical.Width,Height=logical.Height;WidgetArt.DrawStarHeaderGlyph(g,2,DeviceIconStyle,20,10);StarSkin.T(g,"音频",StarSkin.Pale,new Rectangle(48,6,216,29),17,true);StarSkin.F(g,StarSkin.C(0xbe6cf1),16,43,327,2);
 StarSkin.T(g,"音频输出",StarSkin.Pale,new Rectangle(22,49,220,25),15,true);StarSkin.T(g,Out.Enabled?Out.Value+"%":"—",StarSkin.Pale,new Rectangle(212,110,62,27),14,true,ContentAlignment.MiddleCenter);
 StarSkin.F(g,StarSkin.C(0xa46bcf),20,151,320,1);StarSkin.Sprite(g,new[]{"0011100","0100010","0100010","0100010","0011100","1000001","0100010","0011100","0001000","0011100"},22,159,2,new[]{StarSkin.Pale});StarSkin.T(g,"麦克风输入",StarSkin.Pale,new Rectangle(42,155,220,23),15,true);StarSkin.T(g,In.Enabled?In.Value+"%":"—",StarSkin.Pale,new Rectangle(212,213,62,27),14,true,ContentAlignment.MiddleCenter);
 StarSkin.F(g,StarSkin.C(0xa46bcf),20,248,320,1);
 double m=OrnamentRunning?clock.Elapsed.TotalMilliseconds:0;int dy=(int)Math.Round(3*Math.Sin(m/300));if(!SuppressTransitionRocket)StarSkin.Rocket(g,284,54+dy,2);StarSkin.AssetFit(g,"rocket-star",new Rectangle(267,52,12,14));StarSkin.Spark(g,337,100,StarSkin.C(0xffd78f),1);
 }}
}

sealed class AudioPixelSelector:Control {
 internal string[] Items=new string[0];int current=-1;internal Action SelectedIndexChanged;
 internal int SelectedIndex{get{return current;}set{int n=value<0?-1:Math.Min(value,Items.Length-1);if(n==current)return;current=n;Invalidate();if(SelectedIndexChanged!=null)SelectedIndexChanged();}}
 internal bool ChoiceOpen{get{return menu.Visible;}} readonly ContextMenuStrip menu=new ContextMenuStrip();
 sealed class Colors:ProfessionalColorTable {
  public override Color MenuItemSelected{get{return StarSkin.C(0x3d2b66);}} public override Color MenuItemBorder{get{return StarSkin.C(0x9d74d5);}} public override Color MenuBorder{get{return StarSkin.C(0x72559c);}} public override Color ToolStripDropDownBackground{get{return StarSkin.C(0x1b1239);}} public override Color ImageMarginGradientBegin{get{return StarSkin.C(0x1b1239);}}public override Color ImageMarginGradientMiddle{get{return StarSkin.C(0x1b1239);}}public override Color ImageMarginGradientEnd{get{return StarSkin.C(0x1b1239);}}
 }
 internal AudioPixelSelector(string[] names){Items=names;current=names.Length>0?0:-1;TabStop=true;SetStyle(ControlStyles.UserPaint|ControlStyles.OptimizedDoubleBuffer|ControlStyles.AllPaintingInWmPaint,true);menu.Renderer=new ToolStripProfessionalRenderer(new Colors()){RoundedEdges=false};menu.BackColor=StarSkin.C(0x1b1239);menu.ForeColor=StarSkin.Pale;menu.ShowImageMargin=false;AccessibleName="模拟音频设备选择";}
 protected override void OnClick(EventArgs e){base.OnClick(e);if(Enabled)ShowChoices();}
 protected override void OnKeyDown(KeyEventArgs e){base.OnKeyDown(e);if(!Enabled)return;if(e.KeyCode==Keys.Down)SelectedIndex=Math.Min(Items.Length-1,current+1);else if(e.KeyCode==Keys.Up)SelectedIndex=Math.Max(0,current-1);else if(e.KeyCode==Keys.Enter||e.KeyCode==Keys.Space)ShowChoices();}
 void ShowChoices(){menu.Items.Clear();for(int i=0;i<Items.Length;i++){int j=i;var item=new ToolStripMenuItem(Items[i]);item.ForeColor=StarSkin.Pale;item.BackColor=StarSkin.C(0x1b1239);item.Checked=j==current;item.Click+=delegate{SelectedIndex=j;};menu.Items.Add(item);}menu.Show(this,new Point(0,Height));}
 protected override void OnPaint(PaintEventArgs e){var g=e.Graphics;using(StarMiniScale.Begin(g,this)){var logical=StarMiniScale.Size(this);int Width=logical.Width,Height=logical.Height;StarSkin.Blit(g,this);Color edge=Enabled?StarSkin.C(0x76629a):StarSkin.C(0x514366);StarSkin.Box(g,new Rectangle(1,1,Width-3,Height-3),StarSkin.C(0x21163e),edge,3);if(current>=0&&current<Items.Length)StarSkin.T(g,Items[current],Enabled?StarSkin.Pale:StarSkin.Dim,new Rectangle(12,1,Width-39,Height-3),13);else StarSkin.T(g,"不可读取",StarSkin.Dim,new Rectangle(12,1,Width-39,Height-3),13);StarSkin.F(g,edge,Width-29,7,1,Height-14);int x=Width-18,y=Height/2-2;StarSkin.F(g,StarSkin.Dim,x-4,y,2,2);StarSkin.F(g,StarSkin.Dim,x+4,y,2,2);StarSkin.F(g,StarSkin.Dim,x-2,y+2,7,2);StarSkin.F(g,StarSkin.Dim,x,y+4,3,2);}}
 protected override void Dispose(bool d){if(d)menu.Dispose();base.Dispose(d);}
}

}

