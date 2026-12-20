using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using System.Xml.Serialization;
using Microsoft.Win32;
[assembly:System.Reflection.AssemblyVersion("0.0.44.0")]
[assembly:System.Reflection.AssemblyProduct("wan&minihp_desktop_better")]
public class Pack{
 public string Name;
 public bool Keep;public int Size=2;
 public List<string> Paths=new List<string>();
 public Pack Copy(){return new Pack{Keep=Keep,Name=Name,Size=Size,Paths=Paths.ToList()};}
}

public class Bar {
 int modeValue;public int Mode{get{return modeValue;}set{modeValue=value==2?3:value;}}
 public double PopupCenter=-1;
 public double Anchor(){return PopupCenter>=0&&PopupCenter<=100?PopupCenter:Position+Length*.5;}
 public int GridX,GridY;
 public bool CustomGrid(){return Mode==3&&GridX>=1&&GridX<=8&&GridY>=1&&GridY<=6;}
 public int PanelWidth(){return CustomGrid()?Math.Max(256,GridX*94+20):668;}
 public int PanelHeight(){return CustomGrid()?GridY*94+50:322;}
 public List<Pack> Groups=new List<Pack>();
 public List<Pack> CollectGroups(){
  var result=new List<Pack>();
  var seen=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
  foreach(var g in Groups){
   var copy=g.Copy();copy.Paths=copy.Paths.Where(p=>Pins.Contains(p)&&seen.Add(p)).ToList();
   if(copy.Paths.Count>0||copy.Keep)result.Add(copy);
  }
  var left=Pins.Where(p=>!seen.Contains(p)).ToList();
  for(int i=0;i<left.Count;i+=6){
   int n=result.Count+1;while(result.Any(g=>g.Name=="分组 "+n))n++;
   result.Add(new Pack{Name="分组 "+n,Paths=left.Skip(i).Take(6).ToList()});
  }
  return result;
 }

 public int Edge=0, Start=40, Length=20, Size=30,Inset=0;
 public bool Square; public bool Straight;
 public bool HalfStart;
 public int Sensitivity=3;
 public bool AutoScroll=true;
 [XmlIgnore] public double Position{get{return Start+(HalfStart?.5:0);}}
 public bool SetStart(string text){
  decimal x;if(!decimal.TryParse(text.Replace(',','.'),System.Globalization.NumberStyles.AllowDecimalPoint,System.Globalization.CultureInfo.InvariantCulture,out x)||x<0||x>99||x*2!=decimal.Truncate(x*2))return false;
  Start=(int)x;HalfStart=x!=Start;return true;
 }
 public List<string> Pins=new List<string>();
 public bool Hit(Point p,Rectangle r){
  if(!r.Contains(p))return false;
  int x=p.X-r.Left,y=p.Y-r.Top;
  double t=Edge<2?100.0*x/r.Width:100.0*y/r.Height;
  return t>=Position && t<Position+Length && new[]{y,r.Height-1-y,x,r.Width-1-x}[Edge]<2;
 }
}
public class Use {public string Path; public int Count;}
public class Config { public int SettingsTone; public int SurfaceColor; public int SurfaceFinish; public int CircleFade=6; public int PanelFade=-1;
 public Bar[] Bars;
 public bool Suggest=true;
 public List<Use> History=new List<Use>();
 public static Config Fresh(){return new Config{Bars=new[]{new Bar{Pins={Environment.GetFolderPath(Environment.SpecialFolder.UserProfile)}}}};}
 public static Config Read(string path){
  using(var s=File.OpenRead(path))return (Config)new XmlSerializer(typeof(Config)).Deserialize(s);
 }
 public void Save(string path){
  using(var s=File.Create(path+".tmp"))new XmlSerializer(typeof(Config)).Serialize(s,this);
  if(File.Exists(path))File.Replace(path+".tmp",path,null);else File.Move(path+".tmp",path);
 }
}
class Dock:Form {
 static readonly Stream logoStream=typeof(Dock).Assembly.GetManifestResourceStream("Dock.ico");
 static readonly Icon logo=new Icon(logoStream,32,32);
 static readonly Stream smallStream=typeof(Dock).Assembly.GetManifestResourceStream("Dock.ico");
 static readonly Icon smallLogo=new Icon(smallStream,SystemInformation.SmallIconSize);

 const string Title="wan&minihp_desktop_better";
 const string RunKey=@"Software\Microsoft\Windows\CurrentVersion\Run";
 static string root=AppDomain.CurrentDomain.BaseDirectory, file=root+"settings.xml";
 static string[] edges={"上","下","左","右"};
 Config cfg;
 NotifyIcon tray=new NotifyIcon();
 Timer timer=new Timer{Interval=32};
 Bar bar;
 
 int offset;
 bool busy,armed=true;
 string folder;

 [StructLayout(LayoutKind.Sequential)] struct Rect {public int L,T,R,B;}
 [DllImport("user32.dll")] static extern IntPtr GetForegroundWindow();
 [DllImport("user32.dll")] static extern bool GetWindowRect(IntPtr h,out Rect r);
 [DllImport("user32.dll")] static extern IntPtr GetShellWindow();
 [DllImport("shell32.dll")] static extern int SHQueryUserNotificationState(out int state);
 static bool Permit(int state,bool known,bool covers){return known && state==5 && !covers;}
 [DllImport("user32.dll",CharSet=CharSet.Unicode)]static extern int GetClassName(IntPtr h,System.Text.StringBuilder name,int length);
 [DllImport("user32.dll")]static extern uint GetWindowThreadProcessId(IntPtr h,out uint pid);
 static bool DesktopHost(IntPtr h){
  var shell=GetShellWindow();if(shell==IntPtr.Zero)return false;
  if(h==shell)return true;
  uint a,b;
  if(GetWindowThreadProcessId(shell,out a)==0||GetWindowThreadProcessId(h,out b)==0||a!=b||a==0)return false;
  var name=new System.Text.StringBuilder(64);
  return GetClassName(h,name,64)>0&&name.ToString()=="WorkerW";
 }
 bool Safe(){
  int state; Rect r;
  var h=GetForegroundWindow();
  if(h==IntPtr.Zero||SHQueryUserNotificationState(out state)!=0||!GetWindowRect(h,out r))return false;
  var b=Screen.FromHandle(h).Bounds;
  bool full=r.L<=b.Left+1&&r.T<=b.Top+1&&r.R>=b.Right-1&&r.B>=b.Bottom-1;
  return Permit(state,r.R>r.L&&r.B>r.T,full&&h!=Handle&&!DesktopHost(h));
 }
 protected override bool ShowWithoutActivation{get{return true;}}
 Dock(Config c){
  InitBoard();SetupAdd();InitCard();cfg=c;Preferences.PrepareTheme(cfg); Text=Title; FormBorderStyle=FormBorderStyle.None; ShowInTaskbar=false; TopMost=true;
  BackColor=TransparencyKey=Color.Fuchsia; StartPosition=FormStartPosition.Manual; Opacity=.012; DoubleBuffered=true;
  Font=new Font("Microsoft YaHei UI",10); KeyPreview=true;
  KeyDown+=(s,e)=>{if(e.KeyCode==Keys.Escape)Dismiss();};
  MouseWheel+=(s,e)=>Manual(e.Delta);
  Icon=logo;tray.Icon=smallLogo;tray.Text=Title+" 0.0.44";
  var m=new ContextMenuStrip();
  m.Items.Add("调整栏与设置",null,(s,e)=>Edit());
  m.Items.Add("退出",null,(s,e)=>Quit());
  tray.ContextMenuStrip=m;tray.DoubleClick+=OpenFromTray;tray.Visible=true;
  Action poll=()=>{if(addMenu.Visible){if(!Safe())Dismiss();else if(Control.MouseButtons!=MouseButtons.None&&!menuRect.Contains(Cursor.Position))HideAdd();return;}if(!busy&&!m.Visible){var pt=Cursor.Position;if(!Visible){var screen=Screen.PrimaryScreen.Bounds;if(pt.X>screen.Left+2&&pt.X<screen.Right-3&&pt.Y>screen.Top+2&&pt.Y<screen.Bottom-3){armed=true;return;}}TickAt(pt,Safe());}};framePoll=poll;timer.Tick+=(s,e)=>{if(!pulsing||Now-last>22)poll();};
  var nativeWindow=Handle;StartIcons(this);WarmPins();prepareLater.Tick+=(s,e)=>Prepare();
  timer.Interval=cfg.Bars.Any(b=>b.Mode==3)?12:32;timer.Start();
 }
 void Quit(){StopPulse();board.Dispose();prepareLater.Dispose();ForgetPrepared();if(wallClock!=null)wallClock.Dispose();timer.Stop();FreeTiles();HideAdd();addMenu.Dispose();if(menuArt!=null)menuArt.Dispose();tray.Visible=false;tray.Dispose();ClearCard();pane.Dispose();if(sheet!=null)sheet.Dispose();glass.Dispose();Dispose();Application.ExitThread();}

 // Passive per-pixel surface. The owner supplies the original circular hit regions.
 sealed class Surface:Form {
  [DllImport("gdi32.dll")] static extern IntPtr CreateCompatibleDC(IntPtr h);
  [DllImport("gdi32.dll")] static extern IntPtr SelectObject(IntPtr h,IntPtr o);
  [DllImport("gdi32.dll")] static extern bool DeleteObject(IntPtr o);
  [DllImport("gdi32.dll")] static extern bool DeleteDC(IntPtr h);
  [DllImport("user32.dll",SetLastError=true)] static extern bool UpdateLayeredWindow(IntPtr hwnd,IntPtr dst,ref Point pos,ref Size size,IntPtr src,ref Point zero,int key,ref int blend,int flags);
  IntPtr dc=CreateCompatibleDC(IntPtr.Zero),original,image;
  Size extent;
  protected override CreateParams CreateParams{get{var c=base.CreateParams;c.ExStyle|=0x80000|(interactive?0:0x20|0x08000000)|0x80;return c;}}
  protected override bool ShowWithoutActivation{get{return true;}}
  bool interactive;public Surface(bool active=false){interactive=active;FormBorderStyle=FormBorderStyle.None;ShowInTaskbar=false;TopMost=true;StartPosition=FormStartPosition.Manual;Text=Title+(active?" · Folder":" · Glass");}
  [DllImport("user32.dll")]static extern bool PostMessage(IntPtr hwnd,int msg,IntPtr w,IntPtr l);
  public void TestKey(Keys k){PostMessage(Handle,0x100,(IntPtr)(int)k,IntPtr.Zero);PostMessage(Handle,0x101,(IntPtr)(int)k,IntPtr.Zero);Application.DoEvents();}
  public void TestWheel(int delta){PostMessage(Handle,0x20A,(IntPtr)(delta<<16),IntPtr.Zero);Application.DoEvents();}
  public void TestClick(Rectangle r){var point=(IntPtr)(((r.Y+8)<<16)|(r.X+8));PostMessage(Handle,0x201,(IntPtr)1,point);PostMessage(Handle,0x202,IntPtr.Zero,point);Application.DoEvents();}
  public void TestMove(Rectangle r){OnMouseMove(new MouseEventArgs(MouseButtons.None,0,r.X+8,r.Y+8,0));}

  [StructLayout(LayoutKind.Sequential)]struct Header {
   public int size,w,h;public short planes,bits;public int mode,bytes,px,py,used,important;
  }
  [DllImport("gdi32.dll",SetLastError=true)]static extern IntPtr CreateDIBSection(IntPtr h,ref Header info,uint mode,out IntPtr pixels,IntPtr section,uint offset);
  public Bitmap Buffer(Size size){
   Header info=new Header{size=40,w=size.Width,h=-size.Height,planes=1,bits=32};
   IntPtr pixels;var next=CreateDIBSection(dc,ref info,0,out pixels,IntPtr.Zero,0);
   if(next==IntPtr.Zero)throw new System.ComponentModel.Win32Exception();
   var prev=SelectObject(dc,next);
   if(image==IntPtr.Zero)original=prev;else DeleteObject(image);
   image=next;extent=size;
   return new Bitmap(size.Width,size.Height,size.Width*4,System.Drawing.Imaging.PixelFormat.Format32bppPArgb,pixels);
  }
  public void Cache(Bitmap frame){
   var next=frame.GetHbitmap(Color.FromArgb(0));var prev=SelectObject(dc,next);
   if(image==IntPtr.Zero)original=prev;else DeleteObject(image);
   image=next;extent=frame.Size;
  }
  public void Present(Point p,byte alpha){
   Point zero=Point.Empty;int blend=0x1000000|(alpha<<16);
   if(!UpdateLayeredWindow(Handle,IntPtr.Zero,ref p,ref extent,dc,ref zero,0,ref blend,2))throw new System.ComponentModel.Win32Exception();
  }
  protected override void Dispose(bool disposing){
   if(dc!=IntPtr.Zero){SelectObject(dc,original);DeleteObject(image);DeleteDC(dc);dc=IntPtr.Zero;}
   base.Dispose(disposing);
  }
 }
 sealed class Frost {
  readonly Rectangle area;
  readonly Color[,] colors;
  const int step=16;
  Frost(Rectangle screen,Color[,] values){area=screen;colors=values;}
  public static Frost Make(Image source,Rectangle screen,Rectangle span,string style,bool tile){
   Rectangle target=style=="22"?span:screen;
   int w=screen.Width/step+2,h=screen.Height/step+2;
   var pixels=new Color[w,h];
   using(var tiny=new Bitmap(w,h)){
    using(var g=Graphics.FromImage(tiny)){
     g.Clear(SystemColors.Desktop);
     g.InterpolationMode=InterpolationMode.HighQualityBicubic;g.PixelOffsetMode=PixelOffsetMode.HighQuality;
     float sx=(float)target.Width/source.Width,sy=(float)target.Height/source.Height;
     if(style=="22"||style=="10")sx=sy=Math.Max(sx,sy);
     else if(style=="6")sx=sy=Math.Min(sx,sy);
     else if(style!="2")sx=sy=1;
     float width=source.Width*sx,height=source.Height*sy;
     if(tile){
      using(var t=new TextureBrush(source,WrapMode.Tile)){t.ScaleTransform(1f/step,1f/step);g.FillRectangle(t,0,0,w,h);}
     }else using(var attr=new System.Drawing.Imaging.ImageAttributes()){
      attr.SetWrapMode(WrapMode.TileFlipXY);
      var dest=new RectangleF((target.Left-screen.Left+(target.Width-width)/2)/step+.5f,(target.Top-screen.Top+(target.Height-height)/2)/step+.5f,width/step,height/step);
      g.DrawImage(source,new[]{new PointF(dest.Left,dest.Top),new PointF(dest.Right,dest.Top),new PointF(dest.Left,dest.Bottom)},new RectangleF(0,0,source.Width,source.Height),GraphicsUnit.Pixel,attr);
     }
    }
    for(int y=0;y<h;y++)for(int x=0;x<w;x++)pixels[x,y]=tiny.GetPixel(Math.Min(x,(screen.Width-1)/step),Math.Min(y,(screen.Height-1)/step));
   }
   for(int pass=0;pass<4;pass++){
    var result=new Color[w,h];
    for(int y=0;y<h;y++)for(int x=0;x<w;x++){
     int r=0,g=0,b=0;
     for(int k=-2;k<=2;k++){
      var c=pixels[Clamp(x+(pass%2==0?k:0),0,w-1),Clamp(y+(pass%2==1?k:0),0,h-1)];
      r+=c.R;g+=c.G;b+=c.B;
     }
     result[x,y]=Color.FromArgb(r/5,g/5,b/5);
    }
    pixels=result;
   }
   return new Frost(screen,pixels);
  }
  static Color Blend(Color a,Color b,double f){return Color.FromArgb((int)(a.R+(b.R-a.R)*f),(int)(a.G+(b.G-a.G)*f),(int)(a.B+(b.B-a.B)*f));}
  public Color At(int x,int y){return Blend(Raw(x,y),Color.FromArgb(238,247,255),.49);}
  public Color Raw(int x,int y){
   double u=Clamp(x-area.Left,0,area.Width-1)/(double)step,v=Clamp(y-area.Top,0,area.Height-1)/(double)step;
   int i=(int)u,j=(int)v;
   var c=Blend(Blend(colors[i,j],colors[i+1,j],u-i),Blend(colors[i,j+1],colors[i+1,j+1],u-i),v-j);
   return c;
  }
 }
 static volatile Frost wallpaper;
 string wallpaperKey;
 void ReloadWall(){
  try{
   string path,style;bool tile;
   using(var key=Registry.CurrentUser.OpenSubKey(@"Control Panel\Desktop")){
    path=key.GetValue("WallPaper","").ToString();style=key.GetValue("WallpaperStyle","10").ToString();tile=key.GetValue("TileWallpaper","0").ToString()=="1";
   }
   if(path.Length<3||path[1]!=':'||path[2]!='\\'||new DriveInfo(path.Substring(0,3)).DriveType!=DriveType.Fixed)throw new IOException();
   var screen=Screen.PrimaryScreen.Bounds;var span=SystemInformation.VirtualScreen;
   string id=path+"|"+File.GetLastWriteTimeUtc(path).Ticks+"|"+screen+span+style+tile;
   if(id==wallpaperKey)return;
   using(var stream=new FileStream(path,FileMode.Open,FileAccess.Read,FileShare.ReadWrite|FileShare.Delete))
   using(var img=Image.FromStream(stream)){
    wallpaper=Frost.Make(img,screen,span,style,tile);wallpaperKey=id;
   }
  }catch(Exception){wallpaper=null;wallpaperKey=null;}
 }
 System.Threading.Timer wallClock;
 int loading;
 void StartWall(){
  wallClock=new System.Threading.Timer(o=>{
   if(System.Threading.Interlocked.Exchange(ref loading,1)!=0)return;
   try{var before=wallpaper;ReloadWall();
    if(before!=wallpaper&&!IsDisposed&&IsHandleCreated)BeginInvoke(new Action(()=>{
     if(editing!=null&&!editing.IsDisposed)editing.ResetBackdrop();
     if(!IsDisposed&&Visible&&bar!=null&&!busy&&folder==null&&Safe()){PaintSheet();Frame(Now);}
    }));
   }catch(InvalidOperationException){}finally{System.Threading.Interlocked.Exchange(ref loading,0);}
  },null,0,15000);
 }
 static GraphicsPath FramePath(Rectangle r,bool square){
  if(square)return Rounded(r,Math.Max(2,(int)Math.Round(r.Width*.255)));
  var p=new GraphicsPath();p.AddEllipse(r);return p;
 }
 static void FillFrame(Graphics g,Brush brush,Rectangle r,bool square){
  using(var path=FramePath(r,square))g.FillPath(brush,path);
 }
 void UnderGlass(Graphics g,Rectangle r){
  var map=wallpaper;int x=Left+r.X,y=Top+r.Y;
  Color a=map==null?Color.FromArgb(188,215,231):map.At(x+6,y+6);
  Color b=map==null?Color.FromArgb(169,201,222):map.At(x+r.Width-6,y+r.Height-6);
  var state=g.Save();g.SmoothingMode=SmoothingMode.AntiAlias;
  using(var brush=new LinearGradientBrush(Rectangle.Inflate(r,1,1),Color.FromArgb(Alpha(cfg.CircleFade),a),Color.FromArgb(Alpha(cfg.CircleFade),b),48f))FillFrame(g,brush,r,bar!=null&&bar.Square);
  g.Restore(state);
 }
 void VerifyFrost(){
  using(var sample=new Bitmap(800,240)){
   using(var g=Graphics.FromImage(sample)){
    g.Clear(Color.CornflowerBlue);g.FillRectangle(Brushes.Coral,400,0,400,240);
   }
   var area=new Rectangle(0,0,800,240);
   var m=Frost.Make(sample,area,area,"10",false);
   Check(m.At(60,100).B>m.At(60,100).R&&m.At(720,100).R>m.At(720,100).B,"wall regions");
   Check(Math.Abs(m.At(399,100).R-m.At(401,100).R)<6,"wall blurred boundary");
   var span=Frost.Make(sample,new Rectangle(400,0,400,240),area,"22",false);
   Check(span.At(460,100).R>span.At(460,100).B,"wall span");
   wallpaper=m;
   using(var frame=new Bitmap(800,120))using(var g=Graphics.FromImage(frame)){
    g.Clear(Color.White);for(int i=0;i<8;i++){var r=new Rectangle(14+100*i,24,72,72);UnderGlass(g,r);Lens(g,r,null,false);}
    frame.Save(root+"test/frost-044.png",System.Drawing.Imaging.ImageFormat.Png);
   }
   wallpaper=null;
  }
  Check(Alpha(0)==255&&Alpha(100)==0&&Alpha(6)==240,"fade limits");
  ReloadWall();File.WriteAllText(root+"test/wall-status021.txt",wallpaper==null?"fallback":"local wallpaper loaded");wallpaper=null;
 }

 static int Alpha(int fade){return (int)Math.Round(255*(100-Clamp(fade,0,100))/100.0);}
 static void Lens(Graphics g,Rectangle rect,Bitmap pic,bool hot,int fade=6,bool square=false){
  double strength=Math.Min(1,Alpha(fade)/240.0);
  var save=g.Save();float d=rect.Width;
  g.TranslateTransform(rect.X,rect.Y);g.ScaleTransform(d/58,d/58);
  g.SmoothingMode=SmoothingMode.AntiAlias;
  g.InterpolationMode=InterpolationMode.HighQualityBicubic;
  for(int i=5;i>0;i--)using(var sh=new Pen(Color.FromArgb((int)((3+i)*strength),7,18,44),2*i))using(var p=FramePath(new Rectangle(1,4,56,56),square))g.DrawPath(sh,p);
  using(var gel=new LinearGradientBrush(new Rectangle(-1,-1,60,60),Color.White,Color.Black,67f)){
   gel.InterpolationColors=new ColorBlend{Positions=new[]{0f,.18f,.43f,.72f,.91f,1f},Colors=new[]{
    Color.FromArgb(102,239,249,255),Color.FromArgb(60,197,221,251),Color.FromArgb(41,139,173,215),Color.FromArgb(51,60,93,150),Color.FromArgb(75,155,199,242),Color.FromArgb(108,221,243,255)}};
   if(strength<1){var ramp=gel.InterpolationColors;ramp.Colors=ramp.Colors.Select(c=>Color.FromArgb((int)(c.A*strength),c)).ToArray();gel.InterpolationColors=ramp;}
   FillFrame(g,gel,new Rectangle(0,0,58,58),square);
  }
  if(hot)using(var glow=new SolidBrush(Color.FromArgb(51,189,230,255)))FillFrame(g,glow,new Rectangle(0,0,58,58),square);
  using(var rim=new LinearGradientBrush(new Rectangle(-1,-1,60,60),Color.FromArgb(113,255,255,255),Color.FromArgb(27,230,244,255),56f))
  using(var pen=new Pen(rim,1f))using(var p=FramePath(new Rectangle(1,1,56,56),square))g.DrawPath(pen,p);
  if(pic!=null){g.Restore(save);g.DrawImage(pic,rect.X+14,rect.Y+14,rect.Width-28,rect.Height-28);return;}
  using(var pen=new Pen(Color.White,2.7f)){pen.StartCap=pen.EndCap=LineCap.Round;g.DrawLine(pen,19,29,39,29);g.DrawLine(pen,29,19,29,39);}
  g.Restore(save);
 }
 Surface glass=new Surface();
 Stopwatch clock=Stopwatch.StartNew();
 double Now{get{return clock.Elapsed.TotalMilliseconds;}}
 double phase,last,leave=-1;
 bool inward;
 Panel hovered;
 Bitmap sheet;
 static bool review;
 List<string> trace=new List<string>();
 // UI owns every cached bitmap. Only the dedicated STA calls shell icon extraction.
 static readonly Dictionary<string,Bitmap> readyIcons=new Dictionary<string,Bitmap>(StringComparer.OrdinalIgnoreCase);
 static readonly Dictionary<string,Dictionary<Control,Action>> waiting=new Dictionary<string,Dictionary<Control,Action>>(StringComparer.OrdinalIgnoreCase);
 static readonly System.Collections.Concurrent.BlockingCollection<Action> jobs=new System.Collections.Concurrent.BlockingCollection<Action>(256);
 static Control dispatcher;
 static Bitmap placeholder;
 static void StartIcons(Control owner){
  if(dispatcher!=null)return;
  dispatcher=owner;placeholder=SystemIcons.Application.ToBitmap();
  var worker=new System.Threading.Thread(()=>{foreach(var job in jobs.GetConsumingEnumerable())job();});
  worker.IsBackground=true;worker.SetApartmentState(System.Threading.ApartmentState.STA);worker.Start();
 }
 static Bitmap LoadIcon(string path,bool small,Control target,Action refresh){
  if(dispatcher==null)return Picture(path,small);
  string id=(small?"s":"l")+path;Bitmap found;
  if(readyIcons.TryGetValue(id,out found))return (Bitmap)found.Clone();
  Dictionary<Control,Action> listeners;
  if(!waiting.TryGetValue(id,out listeners)){
   listeners=new Dictionary<Control,Action>();waiting[id]=listeners;
   if(!jobs.TryAdd(()=>{
    Bitmap result;
    try{result=Picture(path,small);}catch(Exception){result=SystemIcons.Application.ToBitmap();}
    try{dispatcher.BeginInvoke(new Action(()=>{
     waiting.Remove(id);
     if(readyIcons.Count>=384){string first=readyIcons.Keys.First();readyIcons[first].Dispose();readyIcons.Remove(first);}
     readyIcons[id]=result;
     foreach(var pair in listeners)if(!pair.Key.IsDisposed&&!pair.Key.Disposing)pair.Value();
    }));}catch(InvalidOperationException){result.Dispose();}
   })){waiting.Remove(id);return null;}
  }
  if(target!=null)listeners[target]=refresh;
  return null;
 }
 void WarmPins(){
  foreach(var path in cfg.Bars.SelectMany(t=>t.Pins).Distinct().Take(48)){
   using(var copy=LoadIcon(path,false,null,null)){}
  }
 }
 static bool FolderAt(string path){
  if(string.IsNullOrEmpty(path))return false;
  string ext=Path.GetExtension(path);
  if(string.Equals(ext,".lnk",StringComparison.OrdinalIgnoreCase)||string.Equals(ext,".url",StringComparison.OrdinalIgnoreCase)||string.Equals(ext,".exe",StringComparison.OrdinalIgnoreCase))return false;
  return Directory.Exists(path);
 }
 static Dictionary<string,string> labels=new Dictionary<string,string>(StringComparer.OrdinalIgnoreCase);
 static string Caption(string path){
  if(!FolderAt(path))return null;
  string name;
  if(labels.TryGetValue(path,out name))return name;
  if(labels.Count>256)labels.Clear();
  return labels[path]=ReadCaption(path);
 }
 void UpdateSprite(Panel b,string path){
  Bitmap sprite;
  if(bar==null||!sprites.TryGetValue(b,out sprite))return;
  Bitmap pic=LoadIcon(path,false,null,null);if(pic==null)return;
  var old=b.Tag as Bitmap;b.Tag=pic;if(old!=null)old.Dispose();
  using(var g=Graphics.FromImage(sprite)){g.Clear(Color.Transparent);Lens(g,new Rectangle(6,6,b.Width,b.Height),pic,false,cfg.CircleFade,bar.Square);}
  if(Visible&&bar!=null&&!arranging&&folder==null&&!busy&&Safe()){PaintSheet();Frame(Now);}
 }

 static string ReadCaption(string path){
  if(path==null)return null;
  Info info;SHGetFileInfo(path,0,out info,(uint)Marshal.SizeOf(typeof(Info)),0x200);
  return string.IsNullOrWhiteSpace(info.name)?new DirectoryInfo(path).Name:info.name;
 }
 Dictionary<Panel,Rectangle> tags=new Dictionary<Panel,Rectangle>();
 void PaintSheet(){
  if(showBoard&&single<0)return;if(sheet==null||sheet.Size!=Size){if(sheet!=null)sheet.Dispose();sheet=glass.Buffer(Size);}
  using(var g=Graphics.FromImage(sheet)){g.Clear(Color.Transparent);DrawWheel(g);}
 }
 static double Ease(double t){return t*t*(3-2*t);}
 void Frame(double now){
  if(showBoard){PresentBoard();if(single<0)return;}
  double t=Ease(phase);int delta=(int)Math.Round((1-t)*22)*(bar.Edge%2==0?-1:1);
  var pos=new Point(Left+(bar.Edge>=2?delta:0),Top+(bar.Edge<2?delta:0));
  {
   glass.Present(pos,(byte)Math.Max(1,Math.Round(t*255)));
   if(!glass.Visible)glass.Show(this);
  }

  if(review&&folder==null&&trace.Count<300)trace.Add(string.Format(System.Globalization.CultureInfo.InvariantCulture,"{0:F2},{1:F4},{2}",now,t,delta));
 }
 [DllImport("kernel32.dll",CharSet=CharSet.Unicode)]static extern IntPtr CreateWaitableTimerEx(IntPtr attr,string name,uint flags,uint access);
 [DllImport("kernel32.dll")]static extern bool SetWaitableTimer(IntPtr h,ref long due,int period,IntPtr fn,IntPtr arg,bool resume);
 [DllImport("kernel32.dll")]static extern uint WaitForSingleObject(IntPtr h,uint ms);
 [DllImport("kernel32.dll")]static extern bool CloseHandle(IntPtr h);
 [DllImport("user32.dll")]static extern uint MsgWaitForMultipleObjectsEx(uint n,IntPtr handles,uint ms,uint mask,uint flags);
 Action framePoll;
 volatile bool pulsing;
 int generation;
 void StopPulse(){pulsing=false;System.Threading.Interlocked.Increment(ref generation);}
 void StartPulse(){
  if(pulsing||testing||IsDisposed)return;
  int token=System.Threading.Interlocked.Increment(ref generation);
  pulsing=true;int queued=0;
  System.Threading.ThreadPool.QueueUserWorkItem(delegate(object unused){
   IntPtr wait=CreateWaitableTimerEx(IntPtr.Zero,null,2,0x100002);
   try{
    double end=Now+280;
    while(generation==token&&Now<end&&wait!=IntPtr.Zero){
     long due=-65000;
     if(!SetWaitableTimer(wait,ref due,0,IntPtr.Zero,IntPtr.Zero,false)||WaitForSingleObject(wait,40)!=0)break;
     if(generation!=token||System.Threading.Interlocked.Exchange(ref queued,1)!=0)continue;
     BeginInvoke(new Action(delegate{
      try{if(generation==token&&!IsDisposed)framePoll();}
      finally{System.Threading.Interlocked.Exchange(ref queued,0);}
     }));
    }
   }catch(InvalidOperationException){if(!IsDisposed&&IsHandleCreated&&token==generation)throw;}
   finally{if(wait!=IntPtr.Zero)CloseHandle(wait);if(generation==token)pulsing=false;}
  });
 }
 void Animate(double now){
  double prior=phase;
  phase=Math.Max(0,Math.Min(1,phase+(now-last)/(showBoard&&single<0&&bar.Mode==3?(inward?90:-102):(inward?205:-162))));
  last=now;
  if(!inward&&phase<=0){if(review)Frame(now);Dismiss();armed=true;return;}
  if(prior!=phase)Frame(now);if(showBoard&&single<0&&bar.Mode==3){if(phase>0&&phase<1)StartPulse();else if(pulsing)StopPulse();}
 }
 void Dismiss(){
  CloseBoard();if(pressed)ReleaseDrag(downPoint,true);
  HideAdd();
  ClearCard();glass.Hide();Hide();folder=null;bar=null;armed=false;phase=0;leave=-1;
  timer.Interval=cfg.Bars.Any(b=>b.Mode==3)?12:32;
  if(review&&trace.Count>0&&sheet!=null){
   review=false;
   try{sheet.Save(root+"wheel-002.png",System.Drawing.Imaging.ImageFormat.Png);File.WriteAllLines(root+"timing.csv",trace.ToArray());}catch(IOException){}
  }
 }

 // Windows virtualizes both the screen coordinates and the DPI for an unaware process.
 [DllImport("user32.dll")]static extern uint GetDpiForSystem();
 static double ScaleFactor(){try{return GetDpiForSystem()/96.0;}catch(EntryPointNotFoundException){return 1;}}
 static int Clamp(int v,int lo,int hi){return Math.Max(lo,Math.Min(hi,v));}
 static bool Overlap(Bar a,Bar b){
  return a.Edge==b.Edge&&a.Position<b.Position+b.Length&&b.Position<a.Position+a.Length;
 }
 class LayoutInfo{
  public int step,depth,slots,span,maxInset,minInset;
  public Rectangle wheel,bridge;
  public LayoutInfo(Bar a,Rectangle screen,Rectangle work,double dpi,int count,bool names){
   bool hor=a.Edge<2,rev=a.Edge%2==1;
   int len=hor?work.Width:work.Height,d=a.Size+28;
   names=true;step=names?(hor?Math.Max(94,d+12):d+36):d+12;
   depth=17+(names?(hor?d+65:128):d+39);
   slots=Math.Max(1,Math.Min(5,len/step-1));
   span=(slots+1)*step;
   int near=new[]{work.Top-screen.Top,screen.Bottom-work.Bottom,work.Left-screen.Left,screen.Right-work.Right}[a.Edge];
   int space=hor?work.Height:work.Width;
   int max=near+Math.Max(0,space-depth-(hor?257:388));
   minInset=(int)Math.Ceiling(near/dpi);maxInset=Math.Max(minInset,(int)Math.Floor(max/dpi));
   int gap=Clamp((int)Math.Round(a.Inset*dpi),near,max)-near;
   int axis=hor?screen.Width:screen.Height;
   int start=(hor?screen.Left:screen.Top)+(int)(axis*a.Position/100.0);
   int end=(hor?screen.Left:screen.Top)+(int)Math.Ceiling(axis*(a.Position+a.Length)/100.0);
   int origin=hor?work.Left:work.Top;
   int mid=(hor?screen.Left:screen.Top)+(int)(axis*a.Anchor()/100);
   int pos=Clamp(mid-span/2,origin,origin+len-span);
   wheel=hor?new Rectangle(pos,rev?work.Bottom-depth-gap:work.Top+gap,span,depth):
             new Rectangle(rev?work.Right-depth-gap:work.Left+gap,pos,depth,span);
   // Union with the trigger segment keeps the approach path usable even at corners.
   var strip=hor?new Rectangle(start,rev?screen.Bottom-2:screen.Top,end-start,2):
                 new Rectangle(rev?screen.Right-2:screen.Left,start,2,end-start);
   bridge=Rectangle.Union(wheel,strip);
  }
 }
 static LayoutInfo LayoutFor(Bar a,int count,bool names){
  var s=Screen.PrimaryScreen;return new LayoutInfo(a,s.Bounds,s.WorkingArea,ScaleFactor(),count,names);
 }
 Rectangle approach;
 static void VerifyGeometry(){
  foreach(var size in new[]{new Size(1280,720),new Size(1920,1080),new Size(2560,1440),new Size(3840,2160),new Size(1080,1920)})
  foreach(double dpi in new[]{1.0,1.25,1.5,2.0})for(int edge=0;edge<4;edge++){
   var s=new Rectangle(Point.Empty,size);var work=Rectangle.FromLTRB(30,24,s.Right-41,s.Bottom-50);
   var a=new Bar{Edge=edge,Inset=80,Start=edge%2==0?0:90,Length=10};
   var g=new LayoutInfo(a,s,work,dpi,6,true);var b=g.wheel;
   Check(work.Contains(b)&&new[]{b.Top,s.Bottom-b.Bottom,b.Left,s.Right-b.Right}[edge]==Math.Round(80*dpi),"dpi placement");
   a.Inset=9999;g=new LayoutInfo(a,s,work,dpi,6,true);
   Check(work.Contains(g.wheel)&&g.bridge.Contains(g.wheel),"clamp");
   a.Inset=0;b=new LayoutInfo(a,s,work,dpi,6,true).wheel;
   Check(new[]{b.Top-work.Top,work.Bottom-b.Bottom,b.Left-work.Left,work.Right-b.Right}[edge]==0,"legacy");
  }
  Check(!Overlap(new Bar(),new Bar{Start=60})&&Overlap(new Bar(),new Bar{Start=59}),"adjacency");
 }
 double blockedRetry=-1;
 void TickAt(Point p,bool safe){
  var r=Screen.PrimaryScreen.Bounds;
  var hit=cfg.Bars.FirstOrDefault(a=>a.Hit(p,r));
  if(hit==null){armed=true;blockedRetry=-1;}
  if(!safe){bool wasOpen=Visible;if(Visible){trace.Clear();Dismiss();}if(hit!=null){if(armed||wasOpen||blockedRetry>=0)blockedRetry=Now+180;armed=false;}return;}
  if(!Visible){
   if(!armed&&blockedRetry>=0&&Now>=blockedRetry)armed=true;
   if(hit==null||!armed)return;
   blockedRetry=-1;
   bar=hit;offset=0;armed=false;inward=true;leave=-1;phase=0;
   Render();if(!testing&&!Safe()){Dismiss();blockedRetry=Now+180;return;}
   Show();last=Now;if(bar.Mode==3&&packs.Count>0){OpenBoard(-1);last=Now;StartPulse();}else Frame(last);timer.Interval=10;return;
  }
  BoardTick();
  if(pressed||holding>=0){leave=-1;return;}
  if(hit!=null&&hit!=bar&&folder==null&&armed){bar=hit;offset=0;armed=false;leave=-1;inward=true;Render();}
  var zone=approach;zone.Inflate(10,12);
  double now=Now;
  if((showBoard&&Rectangle.Inflate(boardRect,14,14).Contains(p))||zone.Contains(p)||hit==bar||(folder!=null&&Rectangle.Inflate(Rectangle.Union(showBoard?boardRect:Bounds,target),12,12).Contains(p))){leave=-1;inward=true;}
  else if(leave<0)leave=now;
  else if(now-leave>=240)inward=false;
  Animate(now);StepCard(now);if(!showBoard)Advance(p,now);
 }
 bool testing;
 void Save(){try{cfg.Save(file);}catch(Exception e){MessageBox.Show("保存失败 "+e.Message,Title);}}

 Preferences editing,prepared;
 readonly Timer prepareLater=new Timer{Interval=1800};
 void ForgetPrepared(){if(prepared!=null){prepared.Dispose();prepared=null;}}
 void Schedule(){
  prepareLater.Stop();
  if(!testing&&!IsDisposed)prepareLater.Start();
 }
 void Prepare(){
  if(Visible||busy||editing!=null||testing||prepared!=null)return;
  prepareLater.Stop();
  try{
   prepared=new Preferences(cfg,false);
   prepared.Prime();
  }catch(Exception ex){ForgetPrepared();Debug.WriteLine(ex.GetType().Name);}
 }
 Preferences TakeSettings(){
  prepareLater.Stop();
  if(prepared!=null){
   if(prepared.Matches(cfg)){var w=prepared;prepared=null;return w;}
   ForgetPrepared();
  }
  return new Preferences(cfg,testing);
 }

 [DllImport("user32.dll")]static extern bool IsWindowVisible(IntPtr h);
 [DllImport("user32.dll")]static extern bool IsWindowEnabled(IntPtr h);
 [DllImport("user32.dll")]static extern bool IsIconic(IntPtr h);
 [DllImport("user32.dll")]static extern bool ShowWindow(IntPtr h,int cmd);
 [DllImport("user32.dll")]static extern bool SetForegroundWindow(IntPtr h);
 static void RevealSettings(Preferences w){
  if(w==null||w.IsDisposed||w.Disposing||!w.IsHandleCreated||!w.Visible)return;
  var h=w.Handle;
  if(!IsWindowEnabled(h))return;
  // A hidden process launch can leave the native window hidden even after Form.Shown.
  if(IsIconic(h))ShowWindow(h,9);
  if(!IsWindowVisible(h))ShowWindow(h,5);
  if(!Screen.AllScreens.Any(m=>m.WorkingArea.IntersectsWith(w.Bounds))){
   var area=Screen.PrimaryScreen.WorkingArea;
   w.Location=new Point(area.Left+Math.Max(0,(area.Width-w.Width)/2),area.Top+Math.Max(0,(area.Height-w.Height)/2));
  }
  if(GetForegroundWindow()!=h){w.BringToFront();w.Activate();SetForegroundWindow(h);}
 }

 void OpenFromTray(object sender,EventArgs args){Edit();}
 bool entryProbe;
 void Edit(){
  if(editing!=null){RevealSettings(editing);return;}
  Dismiss();busy=true;
  try{using(var w=TakeSettings()){
    editing=w;
    w.GateFirstFrame();
    w.Shown+=(sender,args)=>{
     if(w.IsDisposed||w.Disposing)return;
     if(!IsWindowVisible(w.Handle))ShowWindow(w.Handle,5);
     w.PresentFirstFrame();
     if(!w.IsDisposed)RevealSettings(w);
    };
    Exception failure=null;
    if(testing)w.Shown+=(s,e)=>w.BeginInvoke(new Action(()=>{try{if(entryProbe){w.VerifyClose();return;}Check(w.Icon==logo&&tray.Icon==smallLogo&&smallLogo.Width>=16,"app icons");Check(IsWindowVisible(w.Handle)&&IsWindowEnabled(w.Handle),"native settings visibility");w.Verify();}catch(Exception ex){failure=ex;w.Close();}}));
    if(w.ShowDialog()==DialogResult.OK&&!testing){cfg=w.Result;timer.Interval=cfg.Bars.Any(b=>b.Mode==3)?12:32;WarmPins();}
    Preferences.PrepareTheme(cfg);if(failure!=null)throw failure;
   }}
  finally{editing=null;busy=false;Schedule();}
 }
 sealed class Preferences:Form,IMessageFilter{
  static Color bg=Color.FromArgb(25,22,26),rail=Color.FromArgb(29,25,30),tile=Color.FromArgb(41,36,42),sub=Color.FromArgb(190,188,178),ink=Color.FromArgb(248,246,237),blue=Color.FromArgb(255,194,93);
  static Font Face(int size,bool bold){return new Font("Microsoft YaHei UI",size,bold?FontStyle.Bold:FontStyle.Regular,GraphicsUnit.Pixel);}

  static Color line=Color.FromArgb(78,76,69),sea=Color.FromArgb(95,226,195);
  static void Quality(Graphics g){g.SmoothingMode=SmoothingMode.AntiAlias;g.TextRenderingHint=System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;}
  static void Symbol(Graphics g,int n,int x,int y,Color c){
   var state=g.Save();Quality(g);g.TranslateTransform(x,y);
   using(var p=new Pen(c,1.6f))using(var b=new SolidBrush(c)){
    p.StartCap=p.EndCap=LineCap.Round;
    if(n==0){g.DrawLine(p,-8,-4,8,-4);g.DrawLine(p,-8,4,8,4);g.FillEllipse(b,-6,-7,6,6);g.FillEllipse(b,1,1,6,6);}
    if(n==1){g.DrawEllipse(p,-8,-8,16,16);g.FillEllipse(b,-3,-3,6,6);g.FillEllipse(b,3,-8,5,5);}
    if(n==2){g.DrawArc(p,-8,-8,16,16,-57,294);g.DrawLine(p,0,-10,0,-1);}
    if(n==3){for(int i=0;i<4;i++){g.DrawBezier(p,0,-9,0,-3,3,0,9,0);g.RotateTransform(90);}}
    if(n==4){g.DrawArc(p,-5,-8,10,12,180,180);Pill(g,new Rectangle(-7,-2,14,11),3,Color.Transparent,c);g.FillEllipse(b,-1,2,3,3);}
   }
   g.Restore(state);
  }
  // Each child owns its complete pixel surface. Parent drawing is isolated so
  // Graphics.Clear and parent-sized gradients cannot erase a sibling's buffer.
  static void PaintBackdrop(Control child,Graphics surface,Action<Control,PaintEventArgs> background,Action<Control,PaintEventArgs> foreground){
   var parent=child.Parent;
   surface.Clear(parent==null?bg:parent.BackColor);
   if(parent==null)return;
   var state=surface.Save();
   try{
    surface.TranslateTransform(-child.Left,-child.Top);
    var clip=new Rectangle(child.Left,child.Top,child.Width,child.Height);
    surface.SetClip(clip);
    var args=new PaintEventArgs(surface,clip);
    background(parent,args);foreground(parent,args);
   }finally{surface.Restore(state);}
  }
  class CaptionText:Label{
   public CaptionText(){
    SetStyle(ControlStyles.UserPaint|ControlStyles.AllPaintingInWmPaint|ControlStyles.OptimizedDoubleBuffer|ControlStyles.ResizeRedraw,true);
    BackColor=Color.Transparent;
   }
   protected override void OnPaintBackground(PaintEventArgs e){}
   protected override void OnPaint(PaintEventArgs e){
    if(Width<1||Height<1)return;
    using(var frame=new Bitmap(Width,Height,System.Drawing.Imaging.PixelFormat.Format32bppPArgb))
    using(var surface=Graphics.FromImage(frame)){
     PaintBackdrop(this,surface,InvokePaintBackground,InvokePaint);
     Quality(surface);LabelAt(surface,Text,ClientRectangle,(int)Font.Size,ForeColor,Font.Bold,false);
     e.Graphics.DrawImageUnscaled(frame,0,0);
    }
   }
  }
  class SoftButton:Button{
   bool hot,pressed;
   public int icon=-1,swatch=-1;
   public SoftButton(){
    SetStyle(ControlStyles.UserPaint|ControlStyles.AllPaintingInWmPaint|ControlStyles.OptimizedDoubleBuffer|ControlStyles.ResizeRedraw,true);
    UseVisualStyleBackColor=false;
   }
   protected override void OnPaintBackground(PaintEventArgs e){}
   protected override void OnMouseEnter(EventArgs e){hot=true;Invalidate();base.OnMouseEnter(e);}
   protected override void OnMouseLeave(EventArgs e){hot=false;Invalidate();base.OnMouseLeave(e);}
   protected override void OnMouseDown(MouseEventArgs e){if(e.Button==MouseButtons.Left)pressed=true;Invalidate();base.OnMouseDown(e);}
   protected override void OnMouseUp(MouseEventArgs e){pressed=false;Invalidate();base.OnMouseUp(e);}
   protected override void OnMouseCaptureChanged(EventArgs e){if(!Capture)pressed=false;Invalidate();base.OnMouseCaptureChanged(e);}
   protected override void OnKeyDown(KeyEventArgs e){if(e.KeyCode==Keys.Space)pressed=true;Invalidate();base.OnKeyDown(e);}
   protected override void OnKeyUp(KeyEventArgs e){pressed=false;Invalidate();base.OnKeyUp(e);}
   protected override void OnGotFocus(EventArgs e){Invalidate();base.OnGotFocus(e);}
   protected override void OnLostFocus(EventArgs e){pressed=false;Invalidate();base.OnLostFocus(e);}
   protected override void OnChangeUICues(UICuesEventArgs e){Invalidate();base.OnChangeUICues(e);}
   protected override void OnEnabledChanged(EventArgs e){Invalidate();base.OnEnabledChanged(e);}
   protected override void OnPaint(PaintEventArgs e){
    if(Width<1||Height<1)return;
    using(var frame=new Bitmap(Width,Height,System.Drawing.Imaging.PixelFormat.Format32bppPArgb))
    using(var g=Graphics.FromImage(frame)){
     PaintBackdrop(this,g,InvokePaintBackground,InvokePaint);Quality(g);
     bool active=ForeColor==blue;
     Color fill=BackColor;
     if(Enabled&&pressed)fill=Mix(fill,ink,.075);
     else if(Enabled&&hot)fill=Mix(fill,ink,.035);
     Color border=Focused&&ShowFocusCues?blue:active?Color.FromArgb(44,blue):Color.Transparent;
     if(swatch>=0){
      int x=Width/2-15;
      Color[] samples={Color.FromArgb(154,123,239),Color.FromArgb(237,154,65),Color.FromArgb(35,181,160),Color.FromArgb(46,126,246),Color.FromArgb(235,99,142)};
      using(var b=new SolidBrush(samples[swatch]))g.FillEllipse(b,x,6,30,30);
      if(active)using(var p=new Pen(Color.White,2.5f))g.DrawLines(p,new Point[]{new Point(x+8,21),new Point(x+13,26),new Point(x+23,16)});
      if(active||hot||Focused)using(var p=new Pen(Focused&&ShowFocusCues?ink:blue,1.5f))g.DrawEllipse(p,x-3,3,36,36);
      e.Graphics.DrawImageUnscaled(frame,0,0);return;
     }
     if(finish==2&&BackColor!=blue){
      fill=Color.FromArgb(BackColor==rail&&!hot&&!active?0:active?190:hot?135:86,fill);
      if(active&&bg.GetBrightness()>.5&&!hot&&!pressed)fill=Color.FromArgb(169,255,255,255);
     }
     if(cream&&!pressed&&Enabled&&BackColor!=rail)Pill(g,new Rectangle(1,3,Width-3,Height-4),Math.Min(20,(Height-4)/2),Color.FromArgb(hot?25:16,64,52,33),Color.Transparent);
     Pill(g,new Rectangle(1,1,Width-3,Height-3),Math.Min(20,(Height-4)/2),fill,border);
     Color text=Enabled?ForeColor:sub;
     if(icon>=0){
      Symbol(g,icon,24,Height/2,text);
      LabelAt(g,Text,new Rectangle(45,0,Width-50,Height),15,text,active,false);
     }else LabelAt(g,Text,new Rectangle(Padding.Left,0,Width-Padding.Horizontal,Height),14,text,active||BackColor==blue,TextAlign==ContentAlignment.MiddleCenter);
     e.Graphics.DrawImageUnscaled(frame,0,0);
    }
   }
  }
  class Field:Panel{
   public Field(){DoubleBuffered=true;ResizeRedraw=true;}
   protected override void OnPaintBackground(PaintEventArgs e){}
   protected override void OnPaint(PaintEventArgs e){
    if(Width<1||Height<1)return;
    using(var frame=new Bitmap(Width,Height,System.Drawing.Imaging.PixelFormat.Format32bppPArgb))
    using(var g=Graphics.FromImage(frame)){
     PaintBackdrop(this,g,InvokePaintBackground,InvokePaint);Quality(g);
     Pill(g,new Rectangle(1,1,Width-3,Height-3),8,bg,ContainsFocus?blue:line);
     e.Graphics.DrawImageUnscaled(frame,0,0);
    }
   }
  }

  class Tile:Panel{
   public bool Flat; public Tile(){DoubleBuffered=true;BackColor=tile;ResizeRedraw=true;}
   protected override void OnPaint(PaintEventArgs e){
    var g=e.Graphics;Quality(g);g.Clear(bg);if(Flat){base.OnPaint(e);return;}
    Pill(g,new Rectangle(1,1,Width-3,Height-3),10,tile,Color.Transparent);
if(finish>0){using(var shape=Rounded(new Rectangle(2,2,Width-5,Height-5),16))using(var brush=new LinearGradientBrush(ClientRectangle,Color.FromArgb(finish==2?20:10,blue),Color.FromArgb(0,blue),65f))g.FillPath(brush,shape);}
base.OnPaint(e);
   }
  }
  class Toggle:CheckBox{
   public Toggle(){
    Size=new Size(44,26);Cursor=Cursors.Hand;
    SetStyle(ControlStyles.UserPaint|ControlStyles.AllPaintingInWmPaint|ControlStyles.OptimizedDoubleBuffer|ControlStyles.ResizeRedraw,true);
   }
   protected override void OnPaintBackground(PaintEventArgs e){}
   protected override void OnGotFocus(EventArgs e){Invalidate();base.OnGotFocus(e);}
   protected override void OnLostFocus(EventArgs e){Invalidate();base.OnLostFocus(e);}
   protected override void OnPaint(PaintEventArgs e){
    if(Width<1||Height<1)return;
    using(var frame=new Bitmap(Width,Height,System.Drawing.Imaging.PixelFormat.Format32bppPArgb))
    using(var g=Graphics.FromImage(frame)){
     PaintBackdrop(this,g,InvokePaintBackground,InvokePaint);Quality(g);
     Pill(g,new Rectangle(2,2,40,22),11,Checked?blue:line,Focused&&ShowFocusCues?blue:Color.Transparent);
     using(var brush=new SolidBrush(Checked?PrimaryInk:ink))g.FillEllipse(brush,Checked?23:5,5,16,16);
     e.Graphics.DrawImageUnscaled(frame,0,0);
    }
   }
  }

  static Label Txt(Control c,string t,int x,int y,int width,int height,int size,bool bold,Color color){
   var l=new CaptionText{Text=t,UseMnemonic=false,AutoEllipsis=true,ForeColor=color,Font=Face(size,bold),Bounds=new Rectangle(x,y,width,height),TextAlign=ContentAlignment.MiddleLeft};c.Controls.Add(l);return l;
  }
  static Button Btn(Control c,string t,int x,int y,int width,int height,Action click){
   var b=new SoftButton{Text=t,UseMnemonic=false,FlatStyle=FlatStyle.Flat,BackColor=tile,ForeColor=ink,Cursor=Cursors.Hand,Bounds=new Rectangle(x,y,width,height),Font=Face(14,false)};
   b.FlatAppearance.BorderSize=0;b.Click+=(s,e)=>click();c.Controls.Add(b);return b;
  }
  static void RightSide(Control c){c.Anchor=AnchorStyles.Top|AnchorStyles.Right;}
  static void Stretch(Control c){c.Anchor=AnchorStyles.Left|AnchorStyles.Top|AnchorStyles.Right;}
  // One scroll model serves the settings pages and the shortcut library.
  sealed class ThinRail:Control{
   int maximum,page,value,dragOrigin,dragValue;
   bool hot;
   public event EventHandler ValueChanged;
   public int Value{get{return value;}set{int next=Clamp(value,0,maximum);if(this.value==next)return;this.value=next;Invalidate();if(ValueChanged!=null)ValueChanged(this,EventArgs.Empty);}}
   public int Maximum{get{return maximum;}}
   public ThinRail(){DoubleBuffered=true;Width=16;TabStop=true;AccessibleName="滚动位置";Cursor=Cursors.Hand;}
   public void Range(int total,int visible){page=Math.Max(1,visible);maximum=Math.Max(0,total-page);Visible=maximum>0;Value=value;Invalidate();}
   Rectangle Thumb{
    get{int height=Math.Min(Height,Math.Max(28,(int)(Height*(double)page/(maximum+page))));int top=maximum==0?0:(int)((Height-height)*(double)value/maximum);return new Rectangle(hot||Capture?4:6,top,hot||Capture?8:4,height);}
   }
   protected override void OnPaint(PaintEventArgs e){
    if(finish!=0&&(Parent is ScrollViewport||Parent is EntryList||Parent is GroupRows))PaintBackdrop(this,e.Graphics,InvokePaintBackground,InvokePaint);else e.Graphics.Clear(Parent==null?bg:Parent.BackColor);Quality(e.Graphics);
    if(maximum>0)Pill(e.Graphics,Thumb,3,Capture?blue:hot?sub:Color.FromArgb(112,sub),Color.Transparent);
    if(Focused&&ShowFocusCues)ControlPaint.DrawFocusRectangle(e.Graphics,ClientRectangle,sub,bg);
   }
   protected override void OnMouseEnter(EventArgs e){hot=true;Invalidate();base.OnMouseEnter(e);}
   protected override void OnMouseLeave(EventArgs e){hot=false;Invalidate();base.OnMouseLeave(e);}
   protected override void OnMouseDown(MouseEventArgs e){base.OnMouseDown(e);if(e.Button!=MouseButtons.Left)return;Focus();if(!Thumb.Contains(e.Location))Value+=(e.Y<Thumb.Top?-page:page);dragOrigin=e.Y;dragValue=value;Capture=true;}
   protected override void OnMouseMove(MouseEventArgs e){base.OnMouseMove(e);if(Capture)Value=dragValue+(int)((e.Y-dragOrigin)*(double)maximum/Math.Max(1,Height-Thumb.Height));}
   protected override void OnMouseUp(MouseEventArgs e){Capture=false;Invalidate();base.OnMouseUp(e);}
   protected override bool IsInputKey(Keys k){return k==Keys.Up||k==Keys.Down||k==Keys.Home||k==Keys.End||k==Keys.PageUp||k==Keys.PageDown||base.IsInputKey(k);}
   protected override void OnKeyDown(KeyEventArgs e){
    if(e.KeyCode==Keys.Home)Value=0;else if(e.KeyCode==Keys.End)Value=maximum;
    else if(e.KeyCode==Keys.PageDown)Value+=page;else if(e.KeyCode==Keys.PageUp)Value-=page;
    else if(e.KeyCode==Keys.Down)Value+=32;else if(e.KeyCode==Keys.Up)Value-=32;
    base.OnKeyDown(e);
   }
  }
  sealed class ScrollViewport:Panel{
   public readonly ThinRail Rail=new ThinRail();
   int contentHeight;
   public ScrollViewport(){DoubleBuffered=true;AutoScroll=false;Controls.Add(Rail);Rail.ValueChanged+=(s,e)=>PositionPages();}
   public new Point AutoScrollPosition{get{return new Point(0,-Rail.Value);}set{Rail.Value=value.Y;}}
   public void SetRange(int height){contentHeight=height;Rail.SetBounds(Math.Max(0,Width-16),4,16,Math.Max(1,Height-8));Rail.Range(contentHeight,ClientSize.Height);PositionPages();}
   void PositionPages(){foreach(Control c in Controls)if(c!=Rail)c.Top=-58-Rail.Value;Rail.BringToFront();}
   protected override void OnSizeChanged(EventArgs e){base.OnSizeChanged(e);if(Rail!=null)SetRange(contentHeight);}
   protected override void OnMouseWheel(MouseEventArgs e){Rail.Value-=(int)Math.Round(e.Delta/120.0*64);var handled=e as HandledMouseEventArgs;if(handled!=null)handled.Handled=true;}
   public new void ScrollControlIntoView(Control child){
    int y=-58;Control current=child;
    while(current!=null&&current.Parent!=this){y+=current.Top;current=current.Parent;}
    if(current==null)return;
    if(y<Rail.Value)Rail.Value=y;
    else if(y+child.Height>Rail.Value+Height)Rail.Value=Math.Max(0,y+Math.Min(child.Height,Height)-Height);
   }
  }
  sealed class EntryList:Control{
   public Func<string,string> GroupOf;
   public List<string> Paths=new List<string>();
   public int SelectedIndex=-1;
   int top;
   readonly ThinRail rail=new ThinRail();
   readonly Dictionary<string,Bitmap> icons=new Dictionary<string,Bitmap>();
   public EntryList(){DoubleBuffered=true;TabStop=true;Controls.Add(rail);rail.ValueChanged+=(s,e)=>{top=rail.Value;Invalidate();};AccessibleName="此栏固定入口";}
   public void RefreshItems(){SelectedIndex=Math.Min(SelectedIndex,Paths.Count-1);rail.Range(Paths.Count,Math.Max(1,Height/44));Invalidate();}
   protected override void OnResize(EventArgs e){base.OnResize(e);rail.SetBounds(Width-16,0,16,Height);RefreshItems();}
   protected override void OnPaint(PaintEventArgs e){
    var g=e.Graphics;if(finish!=0)PaintBackdrop(this,g,InvokePaintBackground,InvokePaint);else g.Clear(bg);Quality(g);int count=Math.Max(1,Height/44);
    for(int i=top;i<Math.Min(Paths.Count,top+count);i++){
     int y=(i-top)*44;bool selected=i==SelectedIndex;
     if(selected)Pill(g,new Rectangle(0,y,Width-20,42),6,tint,Focused?blue:Color.Transparent);
     Bitmap icon;if(!icons.TryGetValue(Paths[i],out icon)){icon=LoadIcon(Paths[i],false,this,Invalidate);if(icon!=null)icons.Add(Paths[i],icon);else icon=placeholder;}g.DrawImage(icon,10,y+8,28,28);
     LabelAt(g,Caption(Paths[i])??Path.GetFileNameWithoutExtension(Paths[i]),new Rectangle(50,y+3,Width-130,22),14,ink,false,false);
     LabelAt(g,(FolderAt(Paths[i])?"文件夹":"固定入口")+(GroupOf==null?"":"  "+GroupOf(Paths[i])),new Rectangle(50,y+23,Width-130,17),11,sub,false,false);
     if(selected)LabelAt(g,"已选择",new Rectangle(Width-90,y,65,44),11,sub,false,true);
    }
    if(Paths.Count==0)LabelAt(g,"还没有入口，搜索名称即可添加。",ClientRectangle,14,sub,false,true);
    if(Focused&&ShowFocusCues)ControlPaint.DrawFocusRectangle(g,ClientRectangle,sub,bg);
   }
   protected override void OnMouseDown(MouseEventArgs e){base.OnMouseDown(e);Focus();if(e.X<Width-18){SelectedIndex=Math.Min(Paths.Count-1,top+e.Y/44);Invalidate();}}
   protected override void OnMouseWheel(MouseEventArgs e){rail.Value-=e.Delta/120;var handled=e as HandledMouseEventArgs;if(handled!=null)handled.Handled=true;}
   protected override bool IsInputKey(Keys key){return key==Keys.Up||key==Keys.Down||key==Keys.Home||key==Keys.End;}
   protected override void OnKeyDown(KeyEventArgs e){if(Paths.Count>0){if(e.KeyCode==Keys.Up)SelectedIndex=Clamp(SelectedIndex-1,0,Paths.Count-1);else if(e.KeyCode==Keys.Down)SelectedIndex=Clamp(SelectedIndex+1,0,Paths.Count-1);else if(e.KeyCode==Keys.Home)SelectedIndex=0;else if(e.KeyCode==Keys.End)SelectedIndex=Paths.Count-1;if(SelectedIndex<top)rail.Value=SelectedIndex;else if(SelectedIndex>=top+Height/44)rail.Value=SelectedIndex-Height/44+1;Invalidate();}base.OnKeyDown(e);}
   protected override void Dispose(bool disposing){if(disposing)foreach(var image in icons.Values)image.Dispose();base.Dispose(disposing);}
  }
  sealed class BufferedPane:Panel{public BufferedPane(){DoubleBuffered=true;ResizeRedraw=true;}}
  Panel side=new BufferedPane(),foot=new BufferedPane();
  ScrollViewport body=new ScrollViewport();
  Panel general=new BufferedPane(),wheels=new BufferedPane(),appearance=new BufferedPane();

  List<Button> links=new List<Button>();
  List<Panel> pages=new List<Panel>();
  Toggle auto=new Toggle(),suggest=new Toggle();
  Label status;
  Button save,add;
  bool old,dirty,test;
  const string Hint="保存后，轮盘将应用新设置";
  string command="\""+Application.ExecutablePath+"\"";
  public Config Result;
  Config original;

  sealed class Map:Control{
   Row row;
   bool names;
   int mode;
   Point down;
   Bar initial;
   Rectangle display,boardPreview;
   Point left,right,wheel,mid,begin,endPoint;
   bool horizontal,reverse;
   double ratio;
   int max,min;
   bool syncing;
   static Color mint=Color.FromArgb(108,231,199);
   public Map(Row r){
    row=r;names=r.source.Pins.Any(FolderAt);
    DoubleBuffered=true;ResizeRedraw=true;TabStop=true;BackColor=tile;
    AccessibleName="拖动触发区、手柄或轮盘调整位置";
   }
   Point At(int along,int inward){
    return horizontal?new Point(display.Left+along,reverse?display.Bottom-inward:display.Top+inward):
      new Point(reverse?display.Right-inward:display.Left+inward,display.Top+along);
   }
   public void Reflow(){var a=row.Parse();if(a!=null)Measure(a);Invalidate();}
   int Axis{get{return horizontal?display.Width:display.Height;}}
   void Measure(Bar a){
    horizontal=a.Edge<2;reverse=a.Edge%2==1;
    var screen=Screen.PrimaryScreen.Bounds;
    ratio=Math.Min((Width-40.0)/screen.Width,(Height-40.0)/screen.Height);
    int w=(int)Math.Round(screen.Width*ratio),h=(int)Math.Round(screen.Height*ratio);
    display=new Rectangle((Width-w)/2,(Height-h)/2,w,h);
    var g=LayoutFor(a,a.Pins.Count,names);max=g.maxInset;min=g.minInset;
    int l=(int)Math.Round(Axis*a.Position/100.0),r=(int)Math.Round(Axis*(a.Position+a.Length)/100.0);
    mid=At((l+r)/2,-3);
    begin=At(l,-3);endPoint=At(r,-3);
    left=At(Math.Min(l,(l+r)/2-12),-3);right=At(Math.Max(r,(l+r)/2+12),-3);
    var rect=g.wheel;
    int gap=new[]{rect.Top-screen.Top,screen.Bottom-rect.Bottom,rect.Left-screen.Left,screen.Right-rect.Right}[a.Edge];
    double along=horizontal?rect.Left-screen.Left:rect.Top-screen.Top;
    int margin=Math.Min(Reach,Math.Max(8,Axis/2-3))+2;
    wheel=At(Clamp((int)Math.Round((along+g.span*.5)*ratio),margin,Axis-margin),Math.Max(13,(int)Math.Round((gap+g.depth*.5)*ratio)));
    boardPreview=Rectangle.Empty;
    if(a.Mode==3){
     int bw=Math.Min(w-8,Math.Max(26,(int)((a.Mode==3?a.PanelWidth()+34:244)*ratio))),bh=Math.Min(h-8,Math.Max(26,(int)((a.Mode==3?a.PanelHeight()+62:270)*ratio)));
     int axisMid=(int)Math.Round(Axis*a.Anchor()/100);
     int u=horizontal?display.Left+axisMid-bw/2:reverse?display.Right-bw-(int)(gap*ratio)-4:display.Left+(int)(gap*ratio)+4;
     int v=!horizontal?display.Top+axisMid-bh/2:reverse?display.Bottom-bh-(int)(gap*ratio)-4:display.Top+(int)(gap*ratio)+4;
     boardPreview=new Rectangle(Clamp(u,display.Left+2,display.Right-bw-2),Clamp(v,display.Top+2,display.Bottom-bh-2),bw,bh);
    }
   }
   static void Dot(Graphics g,Point p,int radius,Color c){
    using(var b=new SolidBrush(c))g.FillEllipse(b,p.X-radius,p.Y-radius,2*radius,2*radius);
   }
   int Reach{get{return 45;}}
   protected override void OnPaint(PaintEventArgs e){
    var g=e.Graphics;g.SmoothingMode=SmoothingMode.AntiAlias;
    if(finish!=0)PaintBackdrop(this,g,InvokePaintBackground,InvokePaint);
    var a=row.Parse();
    if(a==null){LabelAt(g,"请检查数值范围，再拖动预览",ClientRectangle,14,Color.Salmon,false,true);return;}
    Measure(a);
    var area=display;
    using(var shell=Rounded(area,10))
    using(var grad=new LinearGradientBrush(area,tile,bg,58f))
    using(var outline=new Pen(line,1.0f)){g.FillPath(grad,shell);g.DrawPath(outline,shell);}
    int center=horizontal?wheel.X-area.X:wheel.Y-area.Y;
    int reach=Math.Min(Reach,Math.Max(8,Axis/2-3));
    int inward=horizontal?(reverse?area.Bottom-wheel.Y:wheel.Y-area.Y):(reverse?area.Right-wheel.X:wheel.X-area.X);

    using(var dot=new SolidBrush(Color.FromArgb(37,142,184,226)))for(int x=area.Left+12;x<area.Right-6;x+=17)for(int y=area.Top+12;y<area.Bottom-6;y+=17)g.FillEllipse(dot,x,y,1.4f,1.4f);
    using(var p=new Pen(Color.FromArgb(189,180,211,238),1)){
     p.DashStyle=DashStyle.Dot;g.DrawLine(p,At(center,2),wheel);
    }
    using(var p=new Pen(Color.FromArgb(120,mint),2))g.DrawLine(p,left,right);
    using(var p=new Pen(mint,6)){p.StartCap=p.EndCap=LineCap.Round;g.DrawLine(p,begin,endPoint);}
    foreach(var pt in new[]{left,right}){Dot(g,pt,7,rail);Dot(g,pt,6,mint);Dot(g,pt,3,rail);}
    int radius=Clamp((int)Math.Round(a.Size*ratio*.55),4,7);
    if(!boardPreview.IsEmpty){
     var b=boardPreview;Pill(g,b,6,Mix(tile,blue,.17),blue);
     int nx=a.CustomGrid()?a.GridX:a.Mode==3?4:2,ny=a.CustomGrid()?a.GridY:2;int dot=Clamp(Math.Min(b.Width/nx,b.Height/ny)-2,2,6);
     for(int i=0;i<nx;i++)for(int j=0;j<ny;j++)Pill(g,new Rectangle(b.Left+(2*i+1)*b.Width/(2*nx)-dot/2,b.Top+(2*j+1)*b.Height/(2*ny)-dot/2,dot,dot),2,blue,Color.Transparent);
    }else for(int i=-2;i<=2;i++){
     var pt=At(center+i*(reach-6)/2,inward+(a.Straight?0:2-i*i));
     if(a.Square){Pill(g,new Rectangle(pt.X-radius-1,pt.Y-radius-1,2*radius+2,2*radius+2),3,blue,Color.FromArgb(140,Color.White));continue;}
     Dot(g,pt,radius+3,Color.FromArgb(40,112,185,255));Dot(g,pt,radius+1,Color.FromArgb(217,153,61));Dot(g,pt,radius,blue);Dot(g,new Point(pt.X-1,pt.Y-2),1,Color.White);
    }
    var scr=Screen.PrimaryScreen.Bounds;
    if(area.Width>178){
     int y=area.Top+area.Height/2;
     if(Math.Abs(wheel.Y-y)<34||(!horizontal&&Math.Abs(wheel.X-area.Left-area.Width/2)<95))y=area.Bottom-37;
     if(!horizontal&&Math.Abs(wheel.Y-y)<Reach+24)y=area.Top+32;
     if(!boardPreview.IsEmpty&&boardPreview.IntersectsWith(new Rectangle(area.Left,y-20,area.Width,42)))y=boardPreview.Top-area.Top>area.Bottom-boardPreview.Bottom?area.Top+28:area.Bottom-28;
     LabelAt(g,"主屏   "+scr.Width+" × "+scr.Height,new Rectangle(area.X,y-19,area.Width,19),12,sub,false,true);
     string msg="中心 "+a.Anchor().ToString("0.#")+"%   ·   距边 "+a.Inset+" dp";
     if(a.Inset>max||a.Inset<min)msg+="  →  "+Clamp(a.Inset,min,max)+" dp";
     LabelAt(g,msg,new Rectangle(area.X,y+1,area.Width,22),13,blue,true,true);
    }
   }
   public void VerifyIndependent(){
    for(int j=0;j<4;j++){
     row.choices[j].PerformClick();row.popupCenter.PerformClick();var before=row.Parse();
     Sim(4,j<2?20:0,j<2?0:20,false);var shifted=row.Parse();
     Check(shifted.Anchor()>50&&shifted.Position==before.Position&&shifted.Inset==before.Inset,"board position "+j);
     Sim(4,-15,-15,true);Check(row.anchor==shifted.Anchor(),"board cancel "+j);
    }
    row.choices[0].PerformClick();
   }
   int dragMid;
   int Hit(Point p){
    if(row.Parse()==null)return 0;
    int axis=horizontal?p.X:p.Y,lo=horizontal?left.X:left.Y,hi=horizontal?right.X:right.Y;
    int normal=horizontal?p.Y-left.Y:p.X-left.X;
    if(Math.Abs(normal)<=7){
     if(axis>=lo-2&&axis<=hi+2&&Math.Abs(2*axis-lo-hi)<=Math.Max(3,hi-lo-14))return 1;
     if(Math.Abs(axis-lo)<=9&&axis<=(lo+hi)/2)return 2;
     if(Math.Abs(axis-hi)<=9)return 3;
     if(axis>=lo&&axis<=hi)return 1;
    }
    if(!boardPreview.IsEmpty)return boardPreview.Contains(p)?4:0;
    if(Math.Abs(axis-(horizontal?wheel.X:wheel.Y))<=Reach+6&&Math.Abs(horizontal?p.Y-wheel.Y:p.X-wheel.X)<=11)return 4;
    return 0;
   }
   protected override void OnMouseDown(MouseEventArgs e){
    base.OnMouseDown(e);if(e.Button!=MouseButtons.Left||mode!=0)return;
    var a=row.Parse();if(a==null)return;
    Focus();Measure(a);Refresh();mode=Hit(e.Location);if(mode==0)return;
    dragMid=horizontal?(boardPreview.IsEmpty?wheel.X:boardPreview.Left+boardPreview.Width/2)-display.Left:(boardPreview.IsEmpty?wheel.Y:boardPreview.Top+boardPreview.Height/2)-display.Top;initial=a;down=e.Location;Capture=true;
   }
   void Sync(double start,int length,int inset){
    if(syncing)return;syncing=true;
    try{
     row.fields[0].Text=start.ToString();row.fields[1].Text=length.ToString();row.fields[3].Text=inset.ToString();
    }finally{syncing=false;}Invalidate();
   }

   void Drag(Point p){
    if(mode==0||syncing)return;
    int x=p.X-down.X,y=p.Y-down.Y;
    int delta=(int)Math.Round((horizontal?x:y)*100.0/Axis);
    double s=initial.Position,end=s+initial.Length;int l=initial.Length,d=initial.Inset;
    if(mode==1)s=Math.Max(0,Math.Min(100-l,s+delta));
    else if(mode==2){l=Clamp(l-delta,1,(int)end);s=end-l;}
    else if(mode==3)l=Clamp(l+delta,1,(int)(100-s));
    else{
     int along=horizontal?x:y;

     double next=along==0?initial.Anchor():Math.Round(1000.0*(dragMid+along)/Axis)/10;
     next=Math.Max(0,Math.Min(100,next));
     if(row.anchor!=next){row.anchor=next;var prefs=FindForm() as Preferences;if(prefs!=null)prefs.Changed();}
     int shift=(horizontal?y:x)*(reverse?-1:1);
     if(shift!=0)d=Clamp(Clamp(d,min,max)+(int)Math.Round(shift/(ratio*ScaleFactor())),0,max);
    }
    Sync(s,l,d);
   }
   protected override void OnMouseMove(MouseEventArgs e){
    base.OnMouseMove(e);
    if(mode!=0){Drag(e.Location);return;}
    int h=Hit(e.Location);Cursor=h==0?Cursors.Default:h==1?Cursors.Hand:h==4?Cursors.SizeAll:!horizontal?Cursors.SizeNS:Cursors.SizeWE;
   }
   // WinForms releases capture before it raises MouseUp. Commit at WM_LBUTTONUP.
   protected override void WndProc(ref Message m){
    if(m.Msg==0x202&&mode!=0){
     long p=m.LParam.ToInt64();Drag(new Point((short)p,(short)(p>>16)));mode=0;
    }
    base.WndProc(ref m);
   }
   protected override void OnMouseUp(MouseEventArgs e){
    if(mode!=0&&e.Button==MouseButtons.Left){Drag(e.Location);mode=0;Capture=false;}
    base.OnMouseUp(e);
   }
   void Abort(){if(mode==0)return;mode=0;Capture=false;row.anchor=initial.Anchor();Sync(initial.Position,initial.Length,initial.Inset);}
   protected override void OnMouseCaptureChanged(EventArgs e){if(!Capture)Abort();base.OnMouseCaptureChanged(e);}
   protected override void OnLostFocus(EventArgs e){Abort();base.OnLostFocus(e);}
   protected override bool ProcessCmdKey(ref Message m,Keys k){if(k==Keys.Escape&&mode!=0){Abort();return true;}return base.ProcessCmdKey(ref m,k);}
   [DllImport("user32.dll")]static extern IntPtr SendMessage(IntPtr h,int msg,IntPtr w,IntPtr l);
   static IntPtr Pack(Point p){return (IntPtr)((p.X&65535)|(p.Y<<16));}
   void Sim(int kind,int dx,int dy,bool cancel){
    Reflow();Refresh();Point p=kind==1?mid:kind==2?left:kind==3?right:boardPreview.IsEmpty?wheel:new Point(boardPreview.Left+boardPreview.Width/2,boardPreview.Top+boardPreview.Height/2);
    SendMessage(Handle,0x201,(IntPtr)1,Pack(p));Check(mode==kind&&Capture,"capture "+kind);
    p.Offset(dx,dy);SendMessage(Handle,0x200,(IntPtr)1,Pack(p));
    if(cancel)Capture=false;
    SendMessage(Handle,0x202,IntPtr.Zero,Pack(p));Check(mode==0&&!Capture,"release");Refresh();
   }
   public void Exercise(){
    var a=row.Parse();Sim(1,25,0,false);var b=row.Parse();Check(b.Position>a.Position&&b.Length==a.Length,"move "+a.Position+" -> "+b.Position+" len "+b.Length);
    Check(a.Anchor()==b.Anchor(),"trigger independent");
    Sim(4,24,0,false);var moved=row.Parse();Check(moved.Anchor()!=b.Anchor()&&moved.Position==b.Position&&moved.Inset==b.Inset,"wheel independent");
    Sim(4,-20,10,true);Check(row.anchor==moved.Anchor(),"anchor undo");
    Sim(2,-32,0,false);var c=row.Parse();Check(c.Position<b.Position&&c.Position+c.Length==b.Position+b.Length,"start handle");
    Sim(3,35,0,false);Check(row.Parse().Length>c.Length,"end handle");
    Sim(4,0,32,false);int d=row.Parse().Inset;Check(d>0,"distance drag");
    Sim(4,0,-15,true);Check(row.Parse().Inset==d,"lost capture");
    var pt=wheel;row.fields[3].Text="40";Refresh();Check(wheel.Y<pt.Y,"numeric "+pt+" "+wheel);
    Sim(4,0,29,false);
    int keep=row.Parse().Inset;
    for(int j=1;j<4;j++){
     row.choices[j].PerformClick();row.fields[3].Text="45";
     Sim(4,j==1?0:j==2?15:-15,j==1?-15:0,false);Check(row.Parse().Inset>45,"inward "+j);
     Sim(4,j==1?0:j==2?-15:15,j==1?15:0,false);Check(Math.Abs(row.Parse().Inset-45)<=1,"outward "+j);
    }
    row.choices[0].PerformClick();row.fields[3].Text=keep.ToString();Refresh();
    var before=row.Parse();Sync(0,1,keep);Sim(1,21,0,false);Check(row.Parse().Start>0&&row.Parse().Length==1,"short move");
    Sim(2,-80,0,false);Check(row.Parse().Start==0,"left bound");Sim(3,600,0,false);Check(row.Parse().Length==100,"right bound");
    Sync(before.Position,before.Length,keep);Refresh();
   }
  }
  sealed class GroupRows:Control{
   readonly Row row;readonly Preferences owner;
   readonly ThinRail rail=new ThinRail();
   readonly ToolTip hint=new ToolTip();
   readonly Timer pan=new Timer{Interval=170};
   const int left=138,step=50,high=60;
   int cols{get{return Math.Max(1,(Width-left-20)/step);}}
   int Lines(Pack pack){return pack.Paths.Count/cols+1;}
   int count{get{return row.groups.Sum(p=>Lines(p))+1;}}
   string drag;Point origin;bool moved;int hot=-1;
   public GroupRows(Preferences form,Row r){
    owner=form;row=r;DoubleBuffered=true;TabStop=true;AccessibleName="分组管理";
    Controls.Add(rail);rail.ValueChanged+=(s,e)=>Invalidate();
    pan.Tick+=(s,e)=>{if(moved){var p=PointToClient(Cursor.Position);if(p.Y<14)rail.Value--;if(p.Y>Height-14)rail.Value++;}};
    MouseCaptureChanged+=(s,e)=>{if(!Capture&&drag!=null&&Control.MouseButtons!=MouseButtons.None)CancelDrag();};
    Disposed+=(s,e)=>{hint.Dispose();pan.Dispose();};
   }
   public void LayoutGroups(){rail.SetBounds(Width-16,0,16,Height);rail.Range(count,Math.Max(1,Height/high));Invalidate();}
   protected override void OnResize(EventArgs e){base.OnResize(e);if(row!=null)LayoutGroups();}
   protected override void OnMouseWheel(MouseEventArgs e){rail.Value-=Math.Sign(e.Delta);var h=e as HandledMouseEventArgs;if(h!=null)h.Handled=true;}
   protected override void OnPaint(PaintEventArgs e){
    var g=e.Graphics;PaintBackdrop(this,g,InvokePaintBackground,InvokePaint);Quality(g);
    int y=-rail.Value*high;
    for(int n=0;n<row.groups.Count;n++){
     var group=row.groups[n];int height=Lines(group)*high;
     if(y+height>0&&y<Height){
      if(n==hot)Pill(g,new Rectangle(0,y,Width-18,height),10,tint,Color.Transparent);
      using(var pen=new Pen(line)){g.DrawLine(pen,0,y,Width-20,y);g.DrawLine(pen,left-10,y+6,left-10,y+height-6);}
      int top=Math.Max(0,y);
      LabelAt(g,group.Name,new Rectangle(9,top,114,60),14,ink,true,false);
      for(int j=Math.Max(0,-y/high*cols);j<=group.Paths.Count;j++){
       int x=left+j%cols*step,v=y+j/cols*high+9;if(v>=Height)break;
       var rect=new Rectangle(x,v,42,42);
       bool plus=j==group.Paths.Count;
       Pill(g,rect,11,plus?Color.FromArgb(26,blue):tile,plus||group.Paths[j]==drag?blue:line);
       if(plus)LabelAt(g,"＋",rect,21,blue,false,true);
       else using(var pic=LoadIcon(group.Paths[j],false,this,Invalidate))g.DrawImage(pic??placeholder,x+6,v+6,30,30);
      }
     }
     y+=height;
    }
    if(y<Height)LabelAt(g,"＋  新建分组",new Rectangle(8,y,160,high),14,blue,true,false);
   }
   int Hit(Point p,out int cell){
    cell=-1;if(!ClientRectangle.Contains(p))return -1;
    int y=p.Y/high+rail.Value;
    for(int i=0;i<row.groups.Count;i++){
     if(y<Lines(row.groups[i])){if(p.X>=left)cell=y*cols+(p.X-left)/step;return i;}
     y-=Lines(row.groups[i]);
    }
    return y==0&&p.X<170?row.groups.Count:-1;
   }
   void Apply(){row.entries.RefreshItems();LayoutGroups();owner.Changed();row.preview.Reflow();}
   public void VerifyDrag(){
    var start=new Point(left+20,28);var end=new Point(left+20,88);
    SendMessage(Handle,513,(IntPtr)1,PackPoint(start));SendMessage(Handle,512,(IntPtr)1,PackPoint(end));SendMessage(Handle,514,IntPtr.Zero,PackPoint(end));
    Check(row.groups[1].Paths.Count==2&&row.groups[0].Paths.Count==1&&!Capture,"drag across");
    for(int k=0;k<5;k++)Rename(null,"测试 "+k);
    Check(rail.Visible&&rail.Value>0,"group independent scrolling");rail.Value=0;
   }
   public void Insert(Pack target,IEnumerable<string> paths){
    foreach(var path in paths)if(!row.pins.Contains(path,StringComparer.OrdinalIgnoreCase)){row.pins.Add(path);target.Paths.Add(path);}
    Apply();
   }
   public void Transfer(string path,Pack target,int index){
    var src=row.groups.Find(p=>p.Paths.Contains(path));if(src==null)return;
    src.Paths.Remove(path);target.Paths.Insert(index<0?target.Paths.Count:Math.Min(index,target.Paths.Count),path);
    if(src!=target&&src.Paths.Count==0&&!src.Keep)row.groups.Remove(src);
    Apply();
   }
   public void Rename(Pack pack,string name){
    name=name.Trim();if(name.Length==0||name=="常用推荐"||row.groups.Any(p=>p!=pack&&p.Name==name)){owner.status.Text="请换一个不重复的组名";return;}
    if(pack==null){pack=new Pack();row.groups.Add(pack);}
    pack.Name=name;pack.Keep=true;Apply();rail.Value=row.groups.TakeWhile(p=>p!=pack).Sum(p=>Lines(p));
   }
   void NameBox(Pack pack){
    using(var f=new Form{Text=pack==null?"新建分组":"重命名分组",BackColor=bg,Icon=logo,ClientSize=new Size(334,126),FormBorderStyle=FormBorderStyle.FixedDialog,StartPosition=FormStartPosition.CenterParent,ShowInTaskbar=false,MaximizeBox=false,MinimizeBox=false}){
     var t=new TextBox{Text=pack==null?"":pack.Name,Bounds=new Rectangle(18,20,298,32),MaxLength=14,BackColor=tile,ForeColor=ink,Font=Face(15,false)};f.Controls.Add(t);
     f.CancelButton=Btn(f,"取消",136,74,86,32,()=>f.Close());f.AcceptButton=Btn(f,"确定",230,74,86,32,()=>f.DialogResult=DialogResult.OK);
     if(f.ShowDialog(owner)==DialogResult.OK)Rename(pack,t.Text);
    }
   }
   protected override void OnMouseDown(MouseEventArgs e){
    base.OnMouseDown(e);Focus();int j,i=Hit(e.Location,out j);if(i<0)return;
    if(i==row.groups.Count){if(e.Button==MouseButtons.Left)NameBox(null);return;}
    var p=row.groups[i];
    if(j<0){
     if(e.Button==MouseButtons.Right&&p.Paths.Count==0){row.groups.Remove(p);Apply();}
     else if(e.Clicks==2)NameBox(p);return;
    }
    if(j>p.Paths.Count)return;
    if(j==p.Paths.Count){
     if(e.Button==MouseButtons.Left)using(var f=new Finder(new Bar{Pins=row.pins},owner.test)){
      if(f.ShowDialog(owner)==DialogResult.OK)Insert(p,f.chosen.Where(File.Exists));
     }
     return;
    }
    var path=p.Paths[j];
    if(e.Button==MouseButtons.Right){
     if(MessageBox.Show(owner,"从此组移除「"+Path.GetFileNameWithoutExtension(path)+"」的入口？原文件会保留。","移除入口",MessageBoxButtons.OKCancel)==DialogResult.OK){row.pins.Remove(path);p.Paths.Remove(path);Apply();}return;
    }
    if(e.Button==MouseButtons.Left){moved=false;drag=path;origin=e.Location;Capture=true;Invalidate();}
   }
   protected override void OnMouseMove(MouseEventArgs e){
    int j,i=Hit(e.Location,out j);
    if(drag!=null){
     if(!moved&&Math.Abs(e.X-origin.X)+Math.Abs(e.Y-origin.Y)>5){moved=true;pan.Start();Cursor=Cursors.SizeAll;}
     if(moved){hot=i;Invalidate();}return;
    }
    string title="";
    if(i>=0&&i<row.groups.Count){var p=row.groups[i];title=j<0?p.Name+" · 双击改名"+(p.Paths.Count==0?" · 右键删除空组":""):j==p.Paths.Count?"添加到 "+p.Name:j<p.Paths.Count?Path.GetFileNameWithoutExtension(p.Paths[j])+" · 拖动排序或换组，右键移除":"";}
    if(hint.GetToolTip(this)!=title)hint.SetToolTip(this,title);
   }
   void CancelDrag(){pan.Stop();drag=null;moved=false;hot=-1;Capture=false;Cursor=Cursors.Default;Invalidate();}
   protected override void OnMouseUp(MouseEventArgs e){
    int j,i=Hit(e.Location,out j);if(moved&&drag!=null&&i>=0&&i<row.groups.Count)Transfer(drag,row.groups[i],j);CancelDrag();base.OnMouseUp(e);
   }
   protected override void OnLostFocus(EventArgs e){CancelDrag();base.OnLostFocus(e);}
   protected override bool ProcessCmdKey(ref Message m,Keys k){if(k==Keys.Escape&&drag!=null){CancelDrag();return true;}return base.ProcessCmdKey(ref m,k);}
  }

  class Row{public GroupRows manager;
   public Tile box; public Panel advanced; public Button advancedButton; public EntryList entries; public Button manage; public Label guide;
   public Label number;
   public double anchor;public Button popupCenter;public int mode,gx,gy;public Panel grid;public Label colCount,rowCount;public Button resetGrid;public Button assign;public Button[] modeButtons=new Button[3];public List<Pack> groups;
   public Button remove,center,arc,lineMode; public bool square,straight;public Button circle,squircle;
   public Button[] choices=new Button[4];
   public TextBox[] fields=new TextBox[4];
   public Map preview;
   public Button[] levels=new Button[5];
   public int sensitivity;
   public Toggle auto;
   public Label hint;
   public Bar source; public List<string> pins;
   public int edge;
   public Bar Parse(){
    var a=new Bar{PopupCenter=anchor,Mode=mode,GridX=gx,GridY=gy,Groups=groups.Select(g=>g.Copy()).ToList(),Edge=edge,Square=square,Straight=straight,Pins=new List<string>(pins),Sensitivity=sensitivity,AutoScroll=auto==null?source.AutoScroll:auto.Checked};
    if(!a.SetStart(fields[0].Text)||!int.TryParse(fields[1].Text,out a.Length)||!int.TryParse(fields[2].Text,out a.Size)||!int.TryParse(fields[3].Text,out a.Inset)||a.Inset<0||a.Inset>9999||a.Position<0||a.Position>99||a.Length<1||a.Length>100-a.Position||a.Size<20||a.Size>48)return null;
    return a;
   }
  }
  List<Row> slots=new List<Row>();
  [DllImport("dwmapi.dll")]static extern int DwmSetWindowAttribute(IntPtr h,int key,ref int value,int length);
  protected override void OnHandleCreated(EventArgs e){base.OnHandleCreated(e);int dark=bg.GetBrightness()<.5?1:0;DwmSetWindowAttribute(Handle,20,ref dark,4);int disableTransitions=1;DwmSetWindowAttribute(Handle,3,ref disableTransitions,4);}
  Rectangle preparedArea;
  public bool Matches(Config c){
   if(c!=original||preparedArea!=Screen.PrimaryScreen.WorkingArea||c.Bars.Length!=slots.Count)return false;
   for(int i=0;i<slots.Count;i++)if(!slots[i].pins.SequenceEqual(c.Bars[i].Pins))return false;
   using(var key=Registry.CurrentUser.OpenSubKey(RunKey)){
    var value=key==null?null:key.GetValue(Title);
    return old==command.Equals(value)&&auto.Enabled==(value==null||command.Equals(value));
   }
  }
  [DllImport("dwmapi.dll")]static extern int DwmFlush();
  [DllImport("dwmapi.dll")]static extern int DwmGetWindowAttribute(IntPtr h,int key,out int value,int length);
  [DllImport("user32.dll")]static extern bool RedrawWindow(IntPtr h,IntPtr rect,IntPtr region,uint flags);
  bool gated,cloaked;
  int painted;
  readonly Stopwatch startup=new Stopwatch();
  public void Prime(){
   preparedArea=Screen.PrimaryScreen.WorkingArea;
   Fit();
   using(var img=new Bitmap(Width,Height))DrawToBitmap(img,ClientRectangle);
  }
  public void GateFirstFrame(){
   startup.Restart();
   int one=1;
   cloaked=DwmSetWindowAttribute(Handle,13,ref one,4)==0;
   if(!cloaked)Opacity=0;
   gated=true;
   header.Paint+=(s,e)=>painted|=1;
   foot.Paint+=(s,e)=>painted|=2;
   side.Paint+=(s,e)=>painted|=4;
   wheels.Paint+=(s,e)=>painted|=8;
  }
  public void PresentFirstFrame(){
   if(!gated)return;
   bool hidden=false;int state;
   try{
    Fit();ResetBackdrop();painted=0;
    RedrawWindow(Handle,IntPtr.Zero,IntPtr.Zero,0x1|0x80|0x100|0x400);
    if(painted!=15)Refresh();
    DwmFlush();
    hidden=cloaked?(DwmGetWindowAttribute(Handle,14,out state,4)==0&&(state&1)!=0):Opacity==0;
   }finally{
    gated=false;
    if(cloaked){
     int zero=0;
     if(DwmSetWindowAttribute(Handle,13,ref zero,4)!=0){Close();}
    }else Opacity=1;
   }
   if(test){
    int after;bool ready=!cloaked||DwmGetWindowAttribute(Handle,14,out after,4)==0&&(after&1)==0;
    File.AppendAllText(root+"test/first044.txt","hidden="+hidden+" cloak="+cloaked+" paint="+painted+" shown="+ready+" ms="+startup.ElapsedMilliseconds+Environment.NewLine);
    if(!hidden||painted!=15||!ready){threadError=new Exception("incomplete first frame "+painted);Close();}
   }
  }
  readonly BufferedPane header=new BufferedPane();
  Button minimizeWin,zoomWin,closeWin;
  Label pageName;
  [DllImport("user32.dll")]static extern bool ReleaseCapture();
  int sizing;
  Point resizeFrom;
  Rectangle resizeRect;
  static int ResizeEdge(Point p,Size z){
   int x=p.X<7?1:p.X>=z.Width-7?2:0;
   return p.Y<7?3+x:p.Y>=z.Height-7?6+x:x;
  }
  Rectangle ResizeTo(Point p){
   int x=p.X-resizeFrom.X,y=p.Y-resizeFrom.Y;
   var b=resizeRect;
   bool l=sizing==1||sizing==4||sizing==7,r=sizing==2||sizing==5||sizing==8;
   return Rectangle.FromLTRB(l?Math.Min(b.Left+x,b.Right-MinimumSize.Width):b.Left,sizing>=3&&sizing<=5?Math.Min(b.Top+y,b.Bottom-MinimumSize.Height):b.Top,r?Math.Max(b.Right+x,b.Left+MinimumSize.Width):b.Right,sizing>=6?Math.Max(b.Bottom+y,b.Top+MinimumSize.Height):b.Bottom);
  }
  public bool PreFilterMessage(ref Message m){
   if((m.Msg!=512&&m.Msg!=513&&m.Msg!=514)||!Visible||!Enabled||WindowState!=FormWindowState.Normal)return false;
   var p=Cursor.Position;
   if(sizing!=0){
    if(m.Msg==514||!Capture){sizing=0;Capture=false;QueueBackdrop();return true;}
    if(m.Msg==512)Bounds=ResizeTo(p);
    return true;
   }
   if(m.Msg==514||Control.FromChildHandle(m.HWnd)==null||Control.FromChildHandle(m.HWnd).FindForm()!=this)return false;
   int edge=ResizeEdge(PointToClient(p),ClientSize);
   if(edge==0||Control.MouseButtons!=MouseButtons.None&&m.Msg!=513)return false;
   Cursor.Current=edge<3?Cursors.SizeWE:edge==3||edge==6?Cursors.SizeNS:edge==4||edge==8?Cursors.SizeNWSE:Cursors.SizeNESW;
   if(m.Msg==513){resizeRect=Bounds;resizeFrom=p;Capture=true;sizing=edge;}
   return true;
  }
  bool zooming;
  void Zoom(){
   if(zooming)return;
   zooming=true;backdropClock.Stop();
   try{
   if(WindowState==FormWindowState.Maximized)WindowState=FormWindowState.Normal;
   else{MaximizedBounds=Screen.FromControl(this).WorkingArea;WindowState=FormWindowState.Maximized;}
   }finally{zooming=false;Fit();if(sky==null||sky.Size!=ClientSize||skyOrigin!=PointToScreen(Point.Empty))skyDirty=true;Invalidate(true);Update();}
  }
  void DragTitle(object sender,MouseEventArgs e){
   if(e.Button!=MouseButtons.Left)return;
   if(e.Clicks>=2){Zoom();return;}
   if(WindowState==FormWindowState.Maximized){
    var p=Cursor.Position;double f=(p.X-Left)/(double)Width;
    WindowState=FormWindowState.Normal;Location=new Point(p.X-(int)(Width*f),p.Y-22);
   }
   ReleaseCapture();SendMessage(Handle,0xA1,(IntPtr)2,PackPoint(Cursor.Position));
  }
  void Chrome(){
   header.SetBounds(176,0,ClientSize.Width-176,58);header.Anchor=AnchorStyles.Top|AnchorStyles.Left|AnchorStyles.Right;
   header.BackColor=bg;Controls.Add(header);GlassLayer(header);
   header.MouseDown+=DragTitle;
   pageName=Txt(header,"布局",28,14,210,40,24,true,ink);pageName.MouseDown+=DragTitle;
   var mark=new PictureBox{Image=logo.ToBitmap(),SizeMode=PictureBoxSizeMode.Zoom,Bounds=new Rectangle(15,27,34,34),BackColor=Color.Transparent};
   side.Controls.Add(mark);mark.MouseDown+=DragTitle;mark.Disposed+=(s,e)=>mark.Image.Dispose();
   side.MouseDown+=(s,e)=>{if(e.Y<94)DragTitle(s,e);};
   minimizeWin=Btn(header,"─",header.Width-153,13,40,32,()=>WindowState=FormWindowState.Minimized);
   zoomWin=Btn(header,"□",header.Width-111,13,40,32,Zoom);
   closeWin=Btn(header,"×",header.Width-69,13,40,32,()=>Close());
   foreach(var b in new[]{minimizeWin,zoomWin,closeWin}){RightSide(b);b.Font=Face(17,false);b.ForeColor=ink;b.BackColor=tile;}
   minimizeWin.AccessibleName="最小化";zoomWin.AccessibleName="最大化";closeWin.AccessibleName="关闭";
   var previousState=WindowState;Resize+=(s,e)=>{if(previousState!=WindowState){previousState=WindowState;if(!zooming&&IsHandleCreated&&WindowState!=FormWindowState.Minimized)BeginInvoke(new Action(RepairFrame));}bool full=WindowState==FormWindowState.Maximized;zoomWin.Text=full?"❐":"□";zoomWin.AccessibleName=full?"还原":"最大化";};
   Shown+=(s,e)=>Application.AddMessageFilter(this);Disposed+=(s,e)=>Application.RemoveMessageFilter(this);MouseCaptureChanged+=(s,e)=>{if(!Capture)sizing=0;};


   int round=2;DwmSetWindowAttribute(Handle,33,ref round,4);
  }
  public Preferences(Config c,bool testing){Icon=logo;FormBorderStyle=FormBorderStyle.None;AllowTransparency=false;DoubleBuffered=true;
   SetSurface(c.SurfaceColor);finish=c.SurfaceFinish;surfaceChoice=c.SurfaceColor;finishChoice=c.SurfaceFinish;
   themeIndex=Clamp(c.SettingsTone,0,tones.Length-1);blue=Tone(themeIndex);
   original=c;test=testing;Text=Title+"  ·  设置";
   Font=Face(14,false);ForeColor=ink;BackColor=bg;
   StartPosition=FormStartPosition.CenterScreen;MinimumSize=new Size(805,560);
   ClientSize=new Size(1040,Math.Min(760,Screen.PrimaryScreen.WorkingArea.Height-70));AutoScaleMode=AutoScaleMode.None;
   side.BackColor=rail;side.SetBounds(0,0,176,ClientSize.Height);side.Anchor=AnchorStyles.Left|AnchorStyles.Top|AnchorStyles.Bottom;
   body.SetBounds(176,58,ClientSize.Width-176,ClientSize.Height-122);body.Anchor=AnchorStyles.Left|AnchorStyles.Right|AnchorStyles.Top|AnchorStyles.Bottom;body.BackColor=bg;
   foot.SetBounds(176,ClientSize.Height-64,ClientSize.Width-176,64);foot.Anchor=AnchorStyles.Left|AnchorStyles.Right|AnchorStyles.Bottom;foot.BackColor=bg;
   Controls.AddRange(new Control[]{side,body,foot});
   Chrome();Txt(side,"桌面设置",57,21,114,32,18,true,ink).MouseDown+=DragTitle;
   var product=Txt(side,"wan&minihp",57,51,112,22,11,false,sub);product.MouseDown+=DragTitle;
   var version=Txt(side,"0.0.44",20,side.Height-45,130,24,11,false,sub);version.Anchor=AnchorStyles.Left|AnchorStyles.Bottom;
   Page("布局",wheels,"布局","拖动绿条调整触发区，拖动蓝色面板独立调整弹出位置。");
   Page("外观",appearance,"外观","选择主题、强调色与面板质感。");
   Page("常规",general,"常规","启动与本机使用记录。");
   foreach(var p in new Control[]{side,body,foot,appearance,general,wheels})GlassLayer(p);
   backdropClock.Tick+=(s,e)=>PaintPendingBackdrop();Disposed+=(s,e)=>{backdropClock.Dispose();DropFrames();if(tintMap!=null)tintMap.Dispose();if(sky!=null)sky.Dispose();};SizeChanged+=(s,e)=>{if(moving!=null)StopMove();Invalidate(true);};
   foot.Paint+=(s,e)=>{using(var pen=new Pen(line))e.Graphics.DrawLine(pen,28,0,foot.Width-28,0);};
   status=Txt(foot,Hint,28,14,foot.Width-280,36,12,false,sub);Stretch(status);
   var cancel=Btn(foot,"取消",foot.Width-222,14,84,36,()=>Close());RightSide(cancel);CancelButton=cancel;
   save=Btn(foot,"保存更改",foot.Width-126,14,98,36,Commit);save.BackColor=blue;save.ForeColor=PrimaryInk;RightSide(save);AcceptButton=save;
   if(!test)using(var key=Registry.CurrentUser.OpenSubKey(RunKey)){
    var value=key==null?null:key.GetValue(Title);auto.Checked=command.Equals(value);auto.Enabled=value==null||auto.Checked;
   }
   old=auto.Checked;suggest.Checked=c.Suggest;
   Option(110,"登录时启动",auto.Enabled?"登录 Windows 后自动运行。":"启动项指向其他路径，请先检查。",auto);
   Option(202,"常用推荐","根据本工具的启动记录补位，固定入口优先。",suggest);
   Txt(general,"本机隐私",0,320,400,26,14,true,ink);
   Txt(general,"使用记录保存在本机程序目录，可以随时关闭推荐。",0,355,460,44,13,false,sub);
   general.Height=440;
   Shown+=(s,e)=>{if(!gated)BeginInvoke(new Action(RepairFrame));};Activated+=(s,e)=>{if(IsHandleCreated&&!IsDisposed)Invalidate(true);};ResizeBegin+=(s,e)=>StartMove();LocationChanged+=(s,e)=>{if(moving!=null&&moveWatch.ElapsedMilliseconds>=7){backdropClock.Stop();MoveFrame();}else QueueBackdrop();};ResizeEnd+=(s,e)=>StopMove();
   BuildColors();BuildAppearance();appearance.Height=650;RefreshGlass();
   add=Btn(wheels,"＋ 添加栏",wheels.Width-102,24,102,34,()=>{Append(new Bar{Edge=3});ShowBar(slots.Last());Changed();});RightSide(add);
   wheels.SuspendLayout();building=true;foreach(var bar in c.Bars)Append(bar);building=false;Arrange();wheels.ResumeLayout(false);
   body.SizeChanged+=(s,e)=>{Fit();};SelectPage(0);
   FormClosing+=(s,e)=>{if(dirty&&DialogResult!=DialogResult.OK&&!test&&e.CloseReason==CloseReason.UserClosing&&MessageBox.Show(this,"放弃尚未保存的修改？","设置",MessageBoxButtons.YesNo)!=DialogResult.Yes)e.Cancel=true;};
  }

  void Page(string name,Panel page,string title,string hint){
   int index=pages.Count;pages.Add(page);
   var button=Btn(side,name,12,108+index*51,152,43,()=>SelectPage(index));
   button.TextAlign=ContentAlignment.MiddleLeft;button.Padding=new Padding(12,0,0,0);((SoftButton)button).icon=index;links.Add(button);
   page.SetBounds(28,0,Math.Max(500,body.Width-72),460);page.BackColor=bg;page.Visible=false;body.Controls.Add(page);
   page.Tag=title;
   Stretch(Txt(page,hint,0,62,page.Width,24,13,false,sub));
  }
  int currentPage;
  void SelectPage(int index){
   pageName.Text=(string)pages[index].Tag;currentPage=index;body.AutoScrollPosition=Point.Empty;
   for(int i=0;i<pages.Count;i++){
    pages[i].Visible=i==index;links[i].BackColor=i==index?tint:rail;links[i].ForeColor=i==index?blue:sub;
   }
   Fit();
  }
  bool fitting;
  void Fit(){
   if(fitting)return;fitting=true;
   try{
    foreach(var page in pages)page.Width=Math.Max(500,body.Width-72);
    FitTabs();
    if(pages.Count>0)body.SetRange(pages[currentPage].Height-58);
   }finally{fitting=false;}
  }
  void Option(int y,string title,string hint,Toggle toggle){
   var box=new Panel{Bounds=new Rectangle(0,y,general.Width,82),BackColor=bg};
   general.Controls.Add(box);GlassLayer(box);Stretch(box);
   box.Paint+=(s,e)=>{using(var pen=new Pen(line))e.Graphics.DrawLine(pen,0,81,box.Width,81);};
   Txt(box,title,0,8,box.Width-90,28,15,true,ink);
   Stretch(Txt(box,hint,0,40,box.Width-78,25,13,false,sub));
   toggle.AccessibleName=title;toggle.Location=new Point(box.Width-48,24);box.Controls.Add(toggle);RightSide(toggle);toggle.CheckedChanged+=(s,e)=>Changed();
  }

  void Changed(){dirty=true;status.Text="●   有未保存的更改";status.ForeColor=blue;}
  void PickEdge(Row r,int edge){
   r.edge=edge;if(r.preview!=null)r.preview.Reflow();
   for(int i=0;i<4;i++){r.choices[i].BackColor=i==edge?tint:bg;r.choices[i].ForeColor=i==edge?blue:sub;}
   r.box.Invalidate();if(activeBar!=null && slots.Contains(activeBar))ShowBar(activeBar);
  }
  void SetSpeed(Row row,int level){
   row.sensitivity=level;
   for(int j=0;j<5;j++){
    row.levels[j].ForeColor=level==j+1?blue:sub;
    row.levels[j].BackColor=level==j+1?tint:bg;
   }
   if(row.hint!=null)row.hint.Text="滚轮每格 "+(level==5?3:level==4?2:1)+" 项   ·   按住图标或位置条拖动   ·   两端停留 "+(630-level*70)+" 毫秒自动滚动";
  }
  void AddPinControls(Row row){
   row.manager=new GroupRows(this,row);row.box.Controls.Add(row.manager);
   row.entries=new EntryList{Paths=row.pins,BackColor=bg};
   row.box.Controls.Add(row.entries);
   row.guide=Txt(row.box,"固定入口",0,0,280,28,16,true,ink);
   row.manage=Btn(row.box,"搜索添加",0,0,98,32,()=>{
    using(var finder=new Finder(new Bar{Pins=row.pins},test)){
     if(finder.ShowDialog(this)!=DialogResult.OK)return;
     int before=row.pins.Count;
     foreach(string path in finder.chosen)if(File.Exists(path)&&!row.pins.Contains(path,StringComparer.OrdinalIgnoreCase))row.pins.Add(path);
     if(row.pins.Count==before)return;
     row.entries.SelectedIndex=before;row.entries.RefreshItems();Arrange();Changed();
    }
   });
   var remove=Btn(row.box,"移除所选",0,0,96,32,()=>{
    int index=row.entries.SelectedIndex;if(index<0||index>=row.pins.Count)return;
    row.pins.RemoveAt(index);row.entries.RefreshItems();Arrange();Changed();
   });remove.Tag="remove-entry";
  }
  bool building;
  void FrameChoice(Row row,bool square){
   row.square=square;
   row.circle.Text=square?"圆形":"✓ 圆形";row.squircle.Text=square?"✓ 圆角方形":"圆角方形";
   row.circle.BackColor=square?tile:tint;row.circle.ForeColor=square?sub:blue;
   row.squircle.BackColor=square?tint:tile;row.squircle.ForeColor=square?blue:sub;
   if(row.preview!=null)row.preview.Reflow();
   if(materialPreview!=null)materialPreview.Invalidate();
  }
  void GridEdit(Row r,int dx,int dy){
   bool automatic=r.gx<1||r.gy<1;
   if(dx==0&&dy==0){r.gx=automatic?4:0;r.gy=automatic?2:0;}
   else{r.gx=Clamp((automatic?4:r.gx)+dx,1,8);r.gy=Clamp((automatic?2:r.gy)+dy,1,6);}
   GridText(r);r.preview.Reflow();Changed();
  }
  void GridText(Row r){
   bool auto=r.gx<1||r.gy<1;
   r.colCount.Text=(auto?4:r.gx)+" 列";r.rowCount.Text=(auto?2:r.gy)+" 行";
   r.resetGrid.Text=auto?"✓ 自动":"自动";r.resetGrid.AccessibleName=auto?"切换到固定网格":"恢复自动网格";
   r.resetGrid.ForeColor=auto?blue:sub;r.resetGrid.BackColor=auto?tint:tile;
  }
  void InitGrid(Row r){
   r.grid=new Panel{BackColor=Color.Transparent};r.box.Controls.Add(r.grid);
   Txt(r.grid,"每组网格",0,0,80,32,14,true,ink);
   Btn(r.grid,"−",84,0,34,32,()=>GridEdit(r,-1,0)).AccessibleName="减少列数";
   r.colCount=Txt(r.grid,"",119,0,54,32,14,true,ink);r.colCount.TextAlign=ContentAlignment.MiddleCenter;
   Btn(r.grid,"＋",174,0,34,32,()=>GridEdit(r,1,0)).AccessibleName="增加列数";
   Txt(r.grid,"×",219,0,20,32,14,false,sub);
   Btn(r.grid,"−",244,0,34,32,()=>GridEdit(r,0,-1)).AccessibleName="减少行数";
   r.rowCount=Txt(r.grid,"",279,0,54,32,14,true,ink);r.rowCount.TextAlign=ContentAlignment.MiddleCenter;
   Btn(r.grid,"＋",334,0,34,32,()=>GridEdit(r,0,1)).AccessibleName="增加行数";
   r.resetGrid=Btn(r.grid,"",389,0,83,32,()=>GridEdit(r,0,0));GridText(r);
  }
  void ModePick(Row r,int mode){
   r.mode=mode;r.grid.Visible=mode==3;
   int selected=mode==3?2:mode;string[] words={"普通栏","点击分组","大面板"};
   for(int j=0;j<3;j++){
    var b=r.modeButtons[j];b.Text=(j==selected?"✓ ":"")+words[j];
    b.BackColor=selected==j?tint:tile;b.ForeColor=selected==j?blue:sub;
   }
   if(r.preview!=null)r.preview.Reflow();r.assign.Enabled=mode!=0;
   if(mode!=0)r.groups=new Bar{Pins=r.pins,Groups=r.groups}.CollectGroups();
   r.manager.Visible=mode!=0;r.manager.LayoutGroups();
   r.entries.GroupOf=path=>{
    if(r.mode==0)return "";
    var group=r.groups.Find(x=>x.Paths.Contains(path));return group==null?"自动分组":group.Name;
   };
   r.entries.Invalidate();
  }
  void Assign(Row r){
   int i=r.entries.SelectedIndex;
   if(i<0||i>=r.pins.Count){status.Text="先在下方选中一个固定入口";return;}
   string path=r.pins[i];
   var groups=new Bar{Pins=r.pins,Groups=r.groups}.CollectGroups();
   using(var form=new Form{Text="移至分组",BackColor=bg,ForeColor=ink,Font=Font,ClientSize=new Size(410,224),FormBorderStyle=FormBorderStyle.FixedDialog,StartPosition=FormStartPosition.CenterParent,MinimizeBox=false,MaximizeBox=false,ShowInTaskbar=false}){
    Txt(form,"分组名称",24,15,350,26,16,true,ink);
    Txt(form,"输入新名称，或填写已有名称加入同一组。",24,45,360,25,13,false,sub);
    var field=new TextBox{Bounds=new Rectangle(26,82,354,32),MaxLength=14,BackColor=tile,ForeColor=ink,Text=groups.First(g=>g.Paths.Contains(path)).Name};
    form.Controls.Add(field);
    Txt(form,string.Join("  ·  ",groups.Select(g=>g.Name)),24,119,360,24,12,false,sub);
    form.CancelButton=Btn(form,"取消",190,166,84,36,()=>form.Close());
    form.AcceptButton=Btn(form,"确定",284,166,96,36,()=>{if(field.Text.Trim().Length>0)form.DialogResult=DialogResult.OK;});
    if(form.ShowDialog(this)!=DialogResult.OK)return;
    string name=field.Text.Trim();var dest=groups.Find(g=>g.Name==name);
    if(dest!=null&&dest.Paths.Contains(path))return;
    foreach(var g in groups)g.Paths.Remove(path);
    if(dest==null){dest=new Pack{Name=name};groups.Add(dest);}
    dest.Paths.Add(path);r.groups=groups.Where(g=>g.Paths.Count>0).ToList();r.entries.Invalidate();Changed();
   }
  }

  void Shape(Row row,bool straight){
   row.straight=straight;
   row.arc.Text=straight?"浅弧":"✓ 浅弧";row.lineMode.Text=straight?"✓ 直线":"直线";
   row.arc.BackColor=straight?tile:tint;row.arc.ForeColor=straight?sub:blue;
   row.lineMode.BackColor=straight?tint:tile;row.lineMode.ForeColor=straight?blue:sub;
   if(row.preview!=null)row.preview.Reflow();
   if(materialPreview!=null)materialPreview.Invalidate();
  }
  void Append(Bar source){
   var row=new Row{anchor=source.Anchor(),mode=source.Mode,gx=source.GridX,gy=source.GridY,groups=source.Groups.Select(g=>g.Copy()).ToList(),source=source,pins=new List<string>(source.Pins),box=new Tile{Flat=true,Width=wheels.Width,Height=780},edge=source.Edge};
   slots.Add(row);wheels.Controls.Add(row.box);
   row.number=Txt(row.box,"",0,0,300,28,16,true,ink);
   row.arc=Btn(row.box,"浅弧",46,0,62,32,()=>{Shape(row,false);Changed();});
   row.lineMode=Btn(row.box,"直线",110,0,62,32,()=>{Shape(row,true);Changed();});
   Shape(row,source.Straight);
   Txt(row.box,"底框",186,0,42,32,15,true,ink);
   row.circle=Btn(row.box,"圆形",229,0,68,32,()=>{FrameChoice(row,false);Changed();});
   row.squircle=Btn(row.box,"圆角方形",299,0,100,32,()=>{FrameChoice(row,true);Changed();});
   FrameChoice(row,source.Square);
   row.remove=Btn(row.box,"移除此栏",row.box.Width-86,0,86,30,()=>{
    if(slots.Count<2)return;
    if(!test&&row.pins.Count>0&&MessageBox.Show(this,"保存后移除此栏的入口引用，继续？","移除栏",MessageBoxButtons.YesNo)!=DialogResult.Yes)return;
    slots.Remove(row);row.box.Dispose();Arrange();Changed();
   });
   row.popupCenter=Btn(row.box,"弹窗居中",0,0,110,32,()=>{row.anchor=50;row.preview.Reflow();Changed();});
   row.center=Btn(row.box,"触发区居中",0,0,180,32,()=>{
    int length;
    if(!int.TryParse(row.fields[1].Text,out length)||length<1||length>100){status.Text="长度需要在 1–100% 之间";status.ForeColor=Color.Salmon;return;}
    row.fields[0].Text=((100-length)/2.0).ToString("0.#",System.Globalization.CultureInfo.InvariantCulture);row.preview.Reflow();
   });
   for(int i=0;i<4;i++){
    int edge=i;row.choices[i]=Btn(row.box,new[]{"顶部","底部","左侧","右侧"}[i],0,0,60,30,()=>{PickEdge(row,edge);Changed();});
   }
   string[] labels={"起点 %","触发长度 %","图标 px","弹出距离 dp"};
   double[] values={source.Position,source.Length,source.Size,source.Inset};
   for(int i=0;i<4;i++){
    var label=Txt(row.box,labels[i],0,0,110,22,12,false,sub);label.Tag="number-"+i;
    var input=new TextBox{Text=values[i].ToString(),BackColor=bg,ForeColor=ink,BorderStyle=BorderStyle.None,Font=Face(15,false),TextAlign=HorizontalAlignment.Left,MaxLength=4,AccessibleName=labels[i]};
    var frame=new Field{BackColor=bg};frame.Controls.Add(input);row.box.Controls.Add(frame);row.fields[i]=input;
    input.TextChanged+=(s,e)=>{Changed();if(row.preview!=null)row.preview.Reflow();};
    input.GotFocus+=(s,e)=>frame.Invalidate();input.LostFocus+=(s,e)=>frame.Invalidate();
   }
   row.preview=new Map(row){BackColor=bg};row.box.Controls.Add(row.preview);
   row.advanced=new Panel{BackColor=bg,Visible=false};row.box.Controls.Add(row.advanced);GlassLayer(row.box);GlassLayer(row.advanced);
   row.advancedButton=Btn(row.box,"高级  ▾",0,0,100,30,()=>{
    row.advanced.Visible=!row.advanced.Visible;row.advancedButton.Text=row.advanced.Visible?"高级  ▴":"高级  ▾";LayoutRow(row);Fit();
   });
   Txt(row.advanced,"滚动灵敏度",0,0,120,24,13,true,ink);
   row.sensitivity=Clamp(source.Sensitivity,1,5);
   for(int i=0;i<5;i++){
    int speed=i+1;row.levels[i]=Btn(row.advanced,new[]{"很慢","慢","标准","快","很快"}[i],i*76,34,70,30,()=>{SetSpeed(row,speed);Changed();});
   }
   Txt(row.advanced,"鼠标偏向两端自动滚动",0,77,260,26,13,false,ink);
   row.auto=new Toggle{Checked=source.AutoScroll,Location=new Point(400,77),AccessibleName="自动滚动"};row.advanced.Controls.Add(row.auto);row.auto.CheckedChanged+=(s,e)=>Changed();
   row.hint=Txt(row.advanced,"",0,111,460,24,12,false,sub);
   SetSpeed(row,row.sensitivity);PickEdge(row,source.Edge);AddPinControls(row);
   Txt(row.box,"打开方式",0,38,90,32,14,true,ink);
   for(int j=0;j<3;j++){int index=j==2?3:j;row.modeButtons[j]=Btn(row.box,"",0,0,104,32,()=>{ModePick(row,index);LayoutRow(row);Fit();Changed();});}
   InitGrid(row);row.assign=Btn(row.box,"移至分组",0,0,96,30,()=>Assign(row));ModePick(row,source.Mode);
   row.box.SizeChanged+=(s,e)=>LayoutRow(row);
   if(!building)Arrange();
  }
  void LayoutRow(Row row){
   if(row.entries==null)return;
   int width=row.box.Width;bool wide=width>=700;
   row.number.SetBounds(0,0,44,32);row.remove.SetBounds(width-86,0,86,30);
   int previewWidth=wide?width-260:width;
   int extra=row.mode==3?40:0;if(row.grid!=null)row.grid.SetBounds(0,76,width,34);
   row.preview.SetBounds(0,82+extra,previewWidth,wide?230:245);
   int x=wide?width-236:0,y=(wide?84:340)+extra;
   int panelWidth=wide?236:width;
   for(int i=0;i<4;i++)row.choices[i].SetBounds(x+i*(panelWidth/4),y,panelWidth/4-5,30);
   for(int i=0;i<4;i++){
    int column=i%2,lineIndex=i/2;
    var label=row.box.Controls.OfType<Label>().First(c=>(string)c.Tag=="number-"+i);
    int stride=panelWidth/2;
    label.SetBounds(x+column*stride,y+43+lineIndex*63,stride-10,21);
    var frame=row.fields[i].Parent;frame.SetBounds(x+column*stride,y+65+lineIndex*63,stride-10,32);
    row.fields[i].SetBounds(10,6,frame.Width-20,22);
   }
   row.center.SetBounds(x,y+175,panelWidth/2-4,32);row.popupCenter.SetBounds(x+panelWidth/2+2,y+175,panelWidth/2-6,32);
   int end=(wide?320:570)+extra;
   for(int j=0;j<3;j++)row.modeButtons[j].SetBounds(84+j*110,38,106,32);
   row.advancedButton.SetBounds(0,end,100,30);
   row.advanced.SetBounds(0,end+38,width,145);
   int listY=end+(row.advanced.Visible?195:48);
   row.assign.SetBounds(width-310,listY,96,30);row.guide.SetBounds(0,listY,width-318,28);row.guide.Text="固定入口  ·  "+row.pins.Count;
   row.manage.SetBounds(width-98,listY,98,30);
   row.entries.SetBounds(0,listY+42,width,wide?132:176);
   var remove=row.box.Controls.OfType<Button>().First(c=>(string)c.Tag=="remove-entry");remove.SetBounds(width-206,listY,96,30);
   bool plain=row.mode==0;
   row.entries.Visible=row.manage.Visible=row.guide.Visible=remove.Visible=plain;row.assign.Visible=false;
    int groupHeight=Math.Max(180,body.Height+58-row.box.Top-listY-40);
    row.manager.Visible=!plain;row.manager.SetBounds(0,listY,width,groupHeight);
   row.box.Height=listY+(plain?42+row.entries.Height:groupHeight)+16;
   row.box.Invalidate();wheels.Height=row.box.Bottom+24;
  }
  Button barChoice,previousBar,nextBar;
  Row activeBar;
  string TabName(Row row){
   string direction=new[]{"顶部","底部","左侧","右侧"}[row.edge];
   if(row.pins.Count>0&&row.pins.All(FolderAt))return "文件夹 · "+direction;
   if(row.pins.Any(p=>Path.GetFileNameWithoutExtension(p)=="5E对战平台"))return "游戏 · "+direction;
   if(row.pins.Any(p=>Path.GetFileNameWithoutExtension(p)=="Google Chrome"))return "应用 · "+direction;
   return "栏 "+(slots.IndexOf(row)+1)+" · "+direction;
  }
  sealed class MenuRenderer:ToolStripProfessionalRenderer{
   protected override void OnRenderToolStripBackground(ToolStripRenderEventArgs e){e.Graphics.Clear(tile);}
   protected override void OnRenderMenuItemBackground(ToolStripItemRenderEventArgs e){using(var b=new SolidBrush(e.Item.Selected?tint:tile))e.Graphics.FillRectangle(b,new Rectangle(Point.Empty,e.Item.Size));}
   protected override void OnRenderItemText(ToolStripItemTextRenderEventArgs e){e.TextColor=ink;base.OnRenderItemText(e);}
  }
  ContextMenuStrip barPopup;
  protected override void Dispose(bool disposing){
   if(disposing&&barPopup!=null){barPopup.Dispose();barPopup=null;}
   base.Dispose(disposing);
  }
  void BarMenu(){
   if(barPopup==null)barPopup=new ContextMenuStrip{Renderer=new MenuRenderer(),ShowImageMargin=false,Font=Face(14,false)};
   if(barPopup.Visible)barPopup.Close();
   while(barPopup.Items.Count>0)barPopup.Items[0].Dispose();
   foreach(var row in slots){
    var target=row;var item=new ToolStripMenuItem((row==activeBar?"✓  ":"    ")+TabName(row));
    item.Click+=(s,e)=>ShowBar(target);barPopup.Items.Add(item);
   }
   barPopup.Show(barChoice,new Point(0,barChoice.Height));
   if(test){
    Application.DoEvents();
    using(var bitmap=new Bitmap(barPopup.Width,barPopup.Height)){
     barPopup.DrawToBitmap(bitmap,new Rectangle(Point.Empty,barPopup.Size));
     bitmap.Save(root+"test/bar-selector-044.png",System.Drawing.Imaging.ImageFormat.Png);
    }
    barPopup.Close();
   }
  }

  void ShowBar(Row row){
   if(row==null)return;activeBar=row;
   foreach(var slot in slots)slot.box.Visible=slot==row;
   if(materialPreview!=null)materialPreview.Invalidate();
   if(barChoice!=null)barChoice.Text=TabName(row)+"   ·   "+(slots.IndexOf(row)+1)+" / "+slots.Count+"   ▾";
   Fit();
  }

  static readonly Color[] tones={Color.FromArgb(194,167,250),Color.FromArgb(255,194,93),Color.FromArgb(101,224,190),Color.FromArgb(129,195,255),Color.FromArgb(255,151,165)};
  static Color Mix(Color from,Color to,double amount){
   return Color.FromArgb((int)Math.Round(from.R+(to.R-from.R)*amount),(int)Math.Round(from.G+(to.G-from.G)*amount),(int)Math.Round(from.B+(to.B-from.B)*amount));
  }
  static Color tint{get{return Mix(bg,blue,bg.GetBrightness()>.5?.09:.14);}}
  int themeIndex;
  List<Button> swatches=new List<Button>();
  static int finish;
  public static Color OverlayBase{get{return tile;}}
  public static Color OverlayText{get{return ink;}}
  public static Color OverlayMuted{get{return sub;}}
  public static Color OverlayEdge{get{return line;}}
  public static Color OverlayAccent{get{return blue;}}
  public static Color OverlaySelected{get{return tint;}}
  public static void PrepareTheme(Config config){SetSurface(config.SurfaceColor);blue=Tone(config.SettingsTone);finish=config.SurfaceFinish;}
  List<Button> surfaceButtons=new List<Button>(),finishButtons=new List<Button>();
  static Color PrimaryInk{get{return blue.GetBrightness()>.55?Color.FromArgb(24,26,30):Color.White;}}
  static Color Tone(int index){
   Color[] dark={Color.FromArgb(175,160,218),Color.FromArgb(193,165,116),Color.FromArgb(92,188,161),Color.FromArgb(107,164,221),Color.FromArgb(219,133,153)};
   Color[] light={Color.FromArgb(112,92,164),Color.FromArgb(139,106,57),Color.FromArgb(37,120,98),Color.FromArgb(24,91,207),Color.FromArgb(156,68,91)};
   return (bg.GetBrightness()>.5?light:dark)[Clamp(index,0,4)];
  }

  protected override void OnPaintBackground(PaintEventArgs e){e.Graphics.Clear(BackColor);}
  void RepairFrame(){
   if(IsDisposed||!Visible||WindowState==FormWindowState.Minimized||moving!=null)return;
   ResetBackdrop();Refresh();
  }
  Bitmap tintMap;
  Frost cachedSource;
  Color cachedColor;
  Rectangle cachedBounds;
  void CacheTint(Frost map){
   var bounds=Screen.PrimaryScreen.Bounds;
   if(tintMap!=null&&cachedSource==map&&cachedColor==bg&&bounds==cachedBounds)return;
   if(tintMap!=null)tintMap.Dispose();
   cachedBounds=bounds;cachedColor=bg;cachedSource=map;
   tintMap=new Bitmap(bounds.Width/16+3,bounds.Height/16+3);
   for(int j=0;j<tintMap.Height;j++)for(int i=0;i<tintMap.Width;i++){
    var c=map.Raw(bounds.Left+16*i,bounds.Top+16*j);
    int v=(c.R+c.G+c.B)/3;
    tintMap.SetPixel(i,j,Mix(Mix(bg,Color.FromArgb(v,v,v),.32),c,.72));
   }
  }
  void Backdrop(Graphics output,int width,int height,bool preview){
   int w=(width+5)/6,h=(height+5)/6;
   using(var small=new Bitmap(w,h,System.Drawing.Imaging.PixelFormat.Format32bppPArgb)){
    using(var g=Graphics.FromImage(small)){
   bool dark=bg.GetBrightness()<.5;
   var map=wallpaper;
   var origin=IsHandleCreated?PointToScreen(Point.Empty):Point.Empty;
   double power=panelFade==null?0:panelFade.Position;
   var area=new Rectangle(0,0,w,h);
   using(var gradient=new LinearGradientBrush(area,Mix(bg,dark?Color.White:tile,dark?.06:.35),Mix(bg,rail,.72),52f))g.FillRectangle(gradient,area);
   if(map!=null&&power>0){
    CacheTint(map);
    var state=g.Save();
    g.InterpolationMode=InterpolationMode.Bilinear;
    using(var attr=new System.Drawing.Imaging.ImageAttributes()){
     var m=new System.Drawing.Imaging.ColorMatrix();m.Matrix33=(float)(.0095*power);
     attr.SetColorMatrix(m);
     var dest=new Rectangle(0,0,w,h);
     attr.SetWrapMode(WrapMode.TileFlipXY);g.DrawImage(tintMap,dest,(origin.X-cachedBounds.Left+8)/16f,(origin.Y-cachedBounds.Top+8)/16f,width/16f,height/16f,GraphicsUnit.Pixel,attr);
    }
    g.Restore(state);
   }
   using(var wash=new LinearGradientBrush(area,Color.FromArgb(dark?8:36,Color.White),Color.FromArgb(0,Color.White),78f))g.FillRectangle(wash,area);
    }
    var old=preview?null:output.Save();
    if(!preview)output.InterpolationMode=InterpolationMode.Bilinear;
    if(preview){RenderMotion(small);}else using(var edge=new System.Drawing.Imaging.ImageAttributes()){
     edge.SetWrapMode(WrapMode.TileFlipXY);
     output.DrawImage(small,new Rectangle(0,0,width,height),0,0,w,h,GraphicsUnit.Pixel,edge);
    }
    if(!preview)output.Restore(old);
   }
  }
  readonly System.Windows.Forms.Timer backdropClock=new System.Windows.Forms.Timer{Interval=12};
  bool skyDirty=true;
  Point skyOrigin;
  double skyPower=-1;
  Frost skyMap;

  sealed class MotionLayer:Control{
   public Bitmap Frame;
   public MotionLayer(){SetStyle(ControlStyles.Opaque|ControlStyles.AllPaintingInWmPaint|ControlStyles.UserPaint,true);TabStop=false;}
   protected override void OnPaint(PaintEventArgs e){if(Frame!=null)e.Graphics.DrawImageUnscaled(Frame,0,0);}
  }
  MotionLayer moving;
  Bitmap frozen,baseSky,composite,backFrame; int lockedRepaints; bool probePaint;
  bool drawingMove;double cpuMove;int framesMoved;
  void DropFrames(){
   if(frozen!=null)frozen.Dispose();if(baseSky!=null)baseSky.Dispose();if(composite!=null)composite.Dispose();
   if(backFrame!=null)backFrame.Dispose();frozen=baseSky=composite=backFrame=null;
  }
  void StartMove(){try{PrepareMove();}catch(ArgumentException){StopMove();DropFrames();}catch(System.Runtime.InteropServices.ExternalException){StopMove();DropFrames();}}
  void PrepareMove(){
   if(moving!=null||finish!=2||wallpaper==null||panelFade.Position<=0||sky==null||skyDirty||sky.Size!=ClientSize||WindowState!=FormWindowState.Normal)return;
   backdropClock.Stop();
   var format=System.Drawing.Imaging.PixelFormat.Format32bppArgb;
   using(var window=new Bitmap(Width,Height,format)){
    DrawToBitmap(window,new Rectangle(Point.Empty,Size));
    var p=PointToScreen(Point.Empty);
    var crop=new Rectangle(p.X-Left,p.Y-Top,ClientSize.Width,ClientSize.Height);
    if(!new Rectangle(Point.Empty,window.Size).Contains(crop))return;
    frozen=window.Clone(crop,format);
   }
   baseSky=new Bitmap(ClientSize.Width,ClientSize.Height,System.Drawing.Imaging.PixelFormat.Format32bppPArgb);composite=new Bitmap(ClientSize.Width,ClientSize.Height,baseSky.PixelFormat);backFrame=new Bitmap(ClientSize.Width,ClientSize.Height,baseSky.PixelFormat);BuildMask();
   moving=new MotionLayer{Bounds=ClientRectangle,Frame=frozen};Controls.Add(moving);moving.BringToFront();moving.Update();
  }
  void StopMove(){
   if(moving!=null){var layer=moving;moving=null;layer.Dispose();DropFrames();RepairFrame();}
   else QueueBackdrop();
  }
  // Only change pixels belonging to the glass, retaining text and opaque controls.
  unsafe void BuildMask(){
   var rect=ClientRectangle;var read=System.Drawing.Imaging.ImageLockMode.ReadOnly;
   var a=frozen.LockBits(rect,read,frozen.PixelFormat);
   var b=sky.LockBits(rect,read,sky.PixelFormat);
   var d=baseSky.LockBits(rect,System.Drawing.Imaging.ImageLockMode.WriteOnly,baseSky.PixelFormat);
   try{
    for(int y=0;y<rect.Height;y++){
     byte* src=(byte*)a.Scan0+y*a.Stride,old=(byte*)b.Scan0+y*b.Stride,dst=(byte*)d.Scan0+y*d.Stride;
     for(int x=0;x<rect.Width;x++,src+=4,old+=4,dst+=4){
      if(*(int*)src==*(int*)old){*(int*)dst=0;continue;}
      int diff=Math.Abs(src[0]-old[0])+Math.Abs(src[1]-old[1])+Math.Abs(src[2]-old[2]);
      int alpha=Clamp(diff*3,0,255);
      if(x<176||y>=rect.Height-64)alpha=Math.Max(alpha,49);
      for(int i=0;i<3;i++)dst[i]=(byte)Clamp(src[i]-(old[i]*(255-alpha)+127)/255,0,alpha);
      dst[3]=(byte)alpha;
     }
    }
   }finally{frozen.UnlockBits(a);sky.UnlockBits(b);baseSky.UnlockBits(d);}
  }
  unsafe void RenderMotion(Bitmap small){
   var read=System.Drawing.Imaging.ImageLockMode.ReadOnly;
   var r=new Rectangle(Point.Empty,composite.Size);
   var a=small.LockBits(new Rectangle(Point.Empty,small.Size),read,small.PixelFormat);
   var b=baseSky.LockBits(r,read,baseSky.PixelFormat);
   var target=backFrame;var d=target.LockBits(r,System.Drawing.Imaging.ImageLockMode.WriteOnly,target.PixelFormat);
   int w=small.Width,h=small.Height;
   try{
    if(probePaint && moving!=null){Check(moving.Frame!=target,"front buffer locked");moving.Refresh();lockedRepaints++;}
    System.Threading.Tasks.Parallel.For(0,h,new System.Threading.Tasks.ParallelOptions{MaxDegreeOfParallelism=4},j=>{
     uint* row=(uint*)((byte*)a.Scan0+j*a.Stride);
     uint* next=(uint*)((byte*)a.Scan0+Math.Min(h-1,j+1)*a.Stride);
     for(int y=j*6;y<Math.Min(r.Height,j*6+6);y++){
      uint* mask=(uint*)((byte*)b.Scan0+y*b.Stride);
      uint* dst=(uint*)((byte*)d.Scan0+y*d.Stride);
      int x=0;uint fy=(uint)(y-j*6)*256/6;
      uint c=BlendPixel(row[0],next[0],fy);
      for(int i=0;i<w;i++){
       int k=Math.Min(w-1,i+1);uint f=BlendPixel(row[k],next[k],fy);
       for(uint dx=0;dx<6&&x<r.Width;dx++,x++){
        uint m=mask[x],p=BlendPixel(c,f,dx*256/6);
        dst[x]=m==0?p:m>>24==255?m:(m+ScaleRGB(p,256-(m>>24)))|0xff000000u;
       }
       c=f;
      }
     }
    });
   }finally{small.UnlockBits(a);baseSky.UnlockBits(b);target.UnlockBits(d);}
   backFrame=composite;composite=target;
  }
  static uint ScaleRGB(uint c,uint t){return ((((c&0xff00ff)*t)>>8)&0xff00ff)|((((c&0xff00)*t)>>8)&0xff00);}
  static uint BlendPixel(uint a,uint b,uint t){
   uint inv=256-t;
   return 0xff000000u|(((((a&0xff00ff)*inv+(b&0xff00ff)*t)>>8)&0xff00ff))|((((a&0xff00)*inv+(b&0xff00)*t)>>8)&0xff00);
  }
  readonly Stopwatch moveWatch=Stopwatch.StartNew();
  void MoveFrame(){
   if(drawingMove||moving==null)return;
   if(sky==null||ClientSize!=baseSky.Size||sky.Size!=ClientSize||WindowState!=FormWindowState.Normal){StopMove();return;}
   var origin=PointToScreen(Point.Empty);if(origin==skyOrigin)return;
   moveWatch.Restart();drawingMove=true;var watchMove=Stopwatch.StartNew();
   try{
    Backdrop(null,sky.Width,sky.Height,true);

    skyOrigin=origin;moving.Frame=composite;moving.Invalidate();
   }finally{drawingMove=false;cpuMove+=watchMove.Elapsed.TotalMilliseconds;framesMoved++;}
  }
  void QueueBackdrop(){
   if(finish!=2||!IsHandleCreated||!Visible||wallpaper==null||panelFade==null)return;
   if(panelFade.Position==0&&skyPower==0)return;
   if(!backdropClock.Enabled)backdropClock.Start();
  }

  void PaintPendingBackdrop(){
   backdropClock.Stop();
   if(moving!=null){MoveFrame();return;}
   if(IsDisposed||finish!=2||!IsHandleCreated||!Visible)return;
   var nextOrigin=PointToScreen(Point.Empty);
   double power=panelFade==null?0:panelFade.Position;
   if(skyDirty||power!=skyPower||skyMap!=wallpaper||(power>0&&nextOrigin!=skyOrigin)){skyDirty=true;Invalidate(true);}
  }

  public void ResetBackdrop(){
   skyDirty=true;
   Invalidate(true);
  }

  Bitmap sky;
  void GlassLayer(Control c){
   c.Paint+=(s,e)=>{
    if(finish==0||ClientSize.Width<1||ClientSize.Height<1)return;
    if(sky==null||sky.Size!=ClientSize||skyDirty){
     if(sky==null||sky.Size!=ClientSize){if(sky!=null)sky.Dispose();sky=new Bitmap(ClientSize.Width,ClientSize.Height,System.Drawing.Imaging.PixelFormat.Format32bppPArgb);}
     using(var g=Graphics.FromImage(sky)){
      if(finish==2){skyOrigin=PointToScreen(Point.Empty);skyPower=panelFade==null?0:panelFade.Position;skyMap=wallpaper;Backdrop(g,sky.Width,sky.Height,false);}
      else using(var b=new LinearGradientBrush(ClientRectangle,Mix(bg,tile,.68),rail,38f))g.FillRectangle(b,ClientRectangle);
     }
    }
    skyDirty=false;int x=0,y=0;
    for(Control v=c;v!=null&&v!=this;v=v.Parent){x+=v.Left;y+=v.Top;}
    var clip=Rectangle.Intersect(e.ClipRectangle,new Rectangle(-x,-y,sky.Width,sky.Height));if(!clip.IsEmpty)e.Graphics.DrawImage(sky,clip,new Rectangle(x+clip.X,y+clip.Y,clip.Width,clip.Height),GraphicsUnit.Pixel);
    if(c==side||c==foot)using(var b=new SolidBrush(Color.FromArgb(49,rail)))e.Graphics.FillRectangle(b,c.ClientRectangle);
   };
  }
  void RefreshGlass(){
   skyDirty=true;
   if(panelFade!=null)panelFade.Enabled=finish==2;
   if(IsHandleCreated){int dark=bg.GetBrightness()<.5?1:0;DwmSetWindowAttribute(Handle,20,ref dark,4);int disableTransitions=1;DwmSetWindowAttribute(Handle,3,ref disableTransitions,4);}
   Invalidate(true);
  }
  sealed class FadeBar:Control{
   public int Value,Max;
   public Action UpdateDraft;
   public FadeBar(){DoubleBuffered=true;ResizeRedraw=true;TabStop=true;Cursor=Cursors.Hand;AccessibleRole=AccessibleRole.Slider;}
   int Run{get{return Math.Max(1,Width-84);}}
   double fraction;
   public double Position{get{return Capture?fraction:Value;}}
   void Change(int n){
    n=Clamp(n,0,Max);if(n==Value)return;
    fraction=Value=n;Invalidate();UpdateDraft();
   }
   void Seek(int x){
    double p=Math.Max(0,Math.Min(Max,(x-12)*Max/(double)Run));
    fraction=p;Value=(int)Math.Round(p);Invalidate();UpdateDraft();
   }
   protected override void OnMouseCaptureChanged(EventArgs e){
    base.OnMouseCaptureChanged(e);
    if(!Capture&&!IsDisposed&&UpdateDraft!=null&&fraction!=Value){fraction=Value;Invalidate();UpdateDraft();}
   }
   protected override void OnMouseDown(MouseEventArgs e){if(e.Button==MouseButtons.Left){Focus();Capture=true;Seek(e.X);}}
   protected override void OnMouseMove(MouseEventArgs e){if(Capture&&e.Button==MouseButtons.Left)Seek(e.X);}
   protected override void OnMouseUp(MouseEventArgs e){if(Capture){Seek(e.X);Capture=false;}}
   protected override void OnLostFocus(EventArgs e){Capture=false;Invalidate();base.OnLostFocus(e);}
   protected override void OnGotFocus(EventArgs e){Invalidate();base.OnGotFocus(e);}
   protected override bool IsInputKey(Keys k){return k==Keys.Left||k==Keys.Right||k==Keys.Home||k==Keys.End||base.IsInputKey(k);}
   protected override void OnKeyDown(KeyEventArgs e){
    switch(e.KeyCode){case Keys.Left:Change(Value-1);break;case Keys.Right:Change(Value+1);break;case Keys.Home:Change(0);break;case Keys.End:Change(Max);break;default:base.OnKeyDown(e);return;}e.Handled=true;
   }
   protected override void OnPaint(PaintEventArgs e){
    var g=e.Graphics;PaintBackdrop(this,g,InvokePaintBackground,InvokePaint);Quality(g);
    if(!Enabled){LabelAt(g,"选择轻透玻璃后可调",ClientRectangle,13,sub,false,false);return;}
    int y=Height/2,x=12+(int)Math.Round(Run*Position/(double)Max);
    using(var p=new Pen(Color.FromArgb(65,ink),5)){p.StartCap=p.EndCap=LineCap.Round;g.DrawLine(p,12,y,Run+12,y);p.Color=blue;if(x>12)g.DrawLine(p,12,y,x,y);}
    using(var b=new SolidBrush(blue))g.FillEllipse(b,x-8,y-8,16,16);
    g.FillEllipse(Brushes.White,x-5,y-5,10,10);
    if(Focused)using(var p=new Pen(ink,1.2f))g.DrawEllipse(p,x-10,y-10,20,20);
    LabelAt(g,Value+"%",new Rectangle(Width-56,0,56,Height),14,ink,true,true);
   }
   public void Exercise(){
    OnMouseDown(new MouseEventArgs(MouseButtons.Left,1,12,20,0));
    OnMouseMove(new MouseEventArgs(MouseButtons.Left,0,13,20,0));Check(Position>0&&Position<1,"fractional preview");OnMouseMove(new MouseEventArgs(MouseButtons.Left,0,Width,20,0));
    OnMouseUp(new MouseEventArgs(MouseButtons.Left,1,Width,20,0));
    Check(Value==Max&&!Capture,"slider drag");OnKeyDown(new KeyEventArgs(Keys.Home));Check(Value==0,"slider home");
    OnKeyDown(new KeyEventArgs(Keys.Right));Check(Value==1,"slider keyboard");
   }
  }
  FadeBar circles,panelFade;
  FadeBar AddFade(string name,int y,int max,int value){
   Txt(appearance,name,0,y,155,40,14,true,ink);
   var f=new FadeBar{AccessibleName=name,Max=max,Value=Clamp(value,0,max),Bounds=new Rectangle(160,y,appearance.Width-160,40)};
   appearance.Controls.Add(f);Stretch(f);
   f.UpdateDraft=()=>{materialPreview.Fade=circles.Value;if(f==panelFade){if(Visible)QueueBackdrop();else skyDirty=true;}else materialPreview.Invalidate();if(!dirty)Changed();};
   return f;
  }
  sealed class MaterialPreview:Control{public int Fade;
   public MaterialPreview(){DoubleBuffered=true;ResizeRedraw=true;}
   protected override void OnPaint(PaintEventArgs e){
    var g=e.Graphics;Quality(g);
    PaintBackdrop(this,g,InvokePaintBackground,InvokePaint);
    using(var shape=Rounded(new Rectangle(0,0,Width-1,Height-1),23)){
     g.SetClip(shape);
     if(finish==2){using(var veil=new SolidBrush(Color.FromArgb(22,tile)))g.FillRectangle(veil,ClientRectangle);}
     else using(var b=new LinearGradientBrush(ClientRectangle,finish==0?tile:rail,tile,33f))g.FillRectangle(b,ClientRectangle);
     for(int i=0;i<5;i++){
      int x=Width/2+(i-2)*83-34,y=Height/2-34;var form=FindForm() as Preferences;if(form==null||form.activeBar==null||!form.activeBar.straight)y+=9-(i-2)*(i-2)*5;
      using(var icon=new Bitmap(40,40))using(var f=Graphics.FromImage(icon)){
       Quality(f);
       if(i==0){Pill(f,new Rectangle(1,6,18,16),4,Color.Goldenrod,Color.Transparent);Pill(f,new Rectangle(1,10,38,25),4,Color.FromArgb(255,199,64),Color.Transparent);}
       if(i==1||i==2){using(var b=new SolidBrush(i==1?Color.RoyalBlue:Color.MediumSeaGreen))f.FillEllipse(b,1,1,38,38);
        if(i==1){f.FillPolygon(Brushes.White,new Point[]{new Point(9,31),new Point(24,24),new Point(16,16)});f.FillPolygon(Brushes.Salmon,new Point[]{new Point(31,9),new Point(24,24),new Point(16,16)});}
        else for(int k=0;k<3;k++)f.FillEllipse(Brushes.White,10+8*k,18,4,4);}
       if(i==3){Pill(f,new Rectangle(1,1,38,38),10,Color.FromArgb(231,80,119),Color.Transparent);LabelAt(f,"♫",new Rectangle(0,0,40,40),22,Color.White,true,true);}
       bool square=form!=null&&form.activeBar!=null&&form.activeBar.square;
       using(var glass=new SolidBrush(Color.FromArgb(Alpha(Fade),Mix(tile,rail,.62))))FillFrame(g,glass,new Rectangle(x,y,68,68),square);
       Lens(g,new Rectangle(x,y,68,68),i==4?null:icon,false,Fade,square);
      }
     }
    }
   }
  }

  MaterialPreview materialPreview;
  void BuildAppearance(){
   Txt(appearance,"主题",0,305,110,42,16,true,ink);
   string[] surfaces={"石墨","雾白","暖纸","雾蓝","米白"};
   for(int i=0;i<surfaces.Length;i++){
    int index=i;var b=Btn(appearance,surfaces[i],108+i*78,305,76,42,()=>SelectSurface(index));surfaceButtons.Add(b);
   }
   Txt(appearance,"材质",0,449,110,42,16,true,ink);
   string[] materials={"纯色","柔和渐变","轻透玻璃"};
   for(int i=0;i<materials.Length;i++){
    int index=i;var b=Btn(appearance,materials[i],122+i*134,449,128,42,()=>{finishChoice=finish=index;PaintAppearance();Changed();Invalidate(true);});finishButtons.Add(b);
   }
   circles=AddFade("图标底框透明度",503,100,original.CircleFade);
   panelFade=AddFade("壁纸透出强度",553,45,original.PanelFade<0?(finish==2?5:0):original.PanelFade);
   Txt(appearance,"轻透玻璃只透出模糊壁纸。0% 隐藏壁纸，文字始终清晰。",0,602,498,24,12,false,sub);
   materialPreview=new MaterialPreview{Fade=circles.Value,Bounds=new Rectangle(0,98,appearance.Width,177)};appearance.Controls.Add(materialPreview);Stretch(materialPreview);
   PaintAppearance();
  }
  void PaintAppearance(){
   string[] names={"石墨","雾白","暖纸","雾蓝","米白"};
   for(int i=0;i<surfaceButtons.Count;i++){surfaceButtons[i].Text=(surfaceChoice==i?"✓ ":"")+names[i];surfaceButtons[i].BackColor=surfaceChoice==i?tint:tile;surfaceButtons[i].ForeColor=surfaceChoice==i?blue:sub;}
   string[] materials={"纯色","柔和渐变","轻透玻璃"};
   for(int i=0;i<finishButtons.Count;i++){finishButtons[i].Text=(finishChoice==i?"✓ ":"")+materials[i];finishButtons[i].BackColor=finishChoice==i?tint:tile;finishButtons[i].ForeColor=finishChoice==i?blue:sub;}
   RefreshGlass();if(materialPreview!=null)materialPreview.Invalidate();if(save!=null)save.ForeColor=PrimaryInk;
  }
  void SelectSurface(int choice){
   Color[] before={bg,rail,tile,ink,sub,line,blue,tint};
   surfaceChoice=choice;SetSurface(choice);blue=Tone(themeIndex);
   Color[] after={bg,rail,tile,ink,sub,line,blue,tint};
   ApplySurface(this,before,after);
   foreach(var row in slots){PickEdge(row,row.edge);SetSpeed(row,row.sensitivity);row.preview.BackColor=bg;}
   PaintSwatches();PaintAppearance();SelectPage(currentPage);Changed();Invalidate(true);
  }
  void ApplySurface(Control control,Color[] before,Color[] after){
   for(int i=0;i<before.Length;i++)if(control.BackColor==before[i]){control.BackColor=after[i];break;}
   for(int i=0;i<before.Length;i++)if(control.ForeColor==before[i]){control.ForeColor=after[i];break;}
   foreach(Control child in control.Controls)ApplySurface(child,before,after);
  }
  int surfaceChoice,finishChoice;
  static bool cream;
  static void SetSurface(int choice){
   cream=choice==4;
   bool light=choice!=0;
   bg=choice==0?Color.FromArgb(26,27,30):choice==1?Color.FromArgb(247,247,246):choice==2?Color.FromArgb(247,244,237):Color.FromArgb(240,245,248);
   rail=light?Color.FromArgb(238,237,233):Color.FromArgb(20,21,23);
   tile=light?Color.FromArgb(253,252,249):Color.FromArgb(34,35,39);
   ink=light?Color.FromArgb(21,34,62):Color.FromArgb(232,233,235);
   sub=light?Color.FromArgb(61,72,96):Color.FromArgb(154,157,163);
   line=light?Color.FromArgb(224,223,219):Color.FromArgb(49,51,55);
   if(choice==1){bg=Color.FromArgb(249,250,251);rail=Color.FromArgb(225,228,232);tile=Color.White;ink=Color.FromArgb(30,33,38);sub=Color.FromArgb(71,76,83);line=Color.FromArgb(213,216,219);}
   if(choice==2){bg=Color.FromArgb(251,231,197);rail=Color.FromArgb(228,196,153);tile=Color.FromArgb(255,245,222);ink=Color.FromArgb(64,43,24);sub=Color.FromArgb(103,76,48);line=Color.FromArgb(207,177,134);}
   if(choice==3){bg=Color.FromArgb(215,235,250);rail=Color.FromArgb(173,207,233);tile=Color.FromArgb(239,249,255);ink=Color.FromArgb(16,46,73);sub=Color.FromArgb(48,78,102);line=Color.FromArgb(154,192,218);}
   if(cream){bg=Color.FromArgb(246,242,231);tile=Color.FromArgb(255,254,251);rail=Color.FromArgb(229,222,205);sub=Color.FromArgb(88,88,84);ink=Color.FromArgb(40,40,38);line=Color.FromArgb(219,217,209);}
   sea=light?Color.FromArgb(30,125,107):Color.FromArgb(91,192,167);
  }
  void BuildColors(){
   Txt(appearance,"强调色",0,377,110,42,16,true,ink);
   string[] names={"兰紫","琥珀","薄荷","晴蓝","珊瑚"};
   for(int i=0;i<names.Length;i++){int index=i;var button=Btn(appearance,names[i],122+i*80,377,62,42,()=>ChooseTone(index));((SoftButton)button).swatch=i;button.AccessibleName=names[i];button.Tag=names[i];swatches.Add(button);}
   PaintSwatches();
  }
  void PaintSwatches(){for(int i=0;i<swatches.Count;i++){var b=swatches[i];b.Text=(themeIndex==i?"✓ ":"")+(string)b.Tag;b.ForeColor=themeIndex==i?blue:sub;b.BackColor=themeIndex==i?tint:tile;}}
  void ChooseTone(int index){
   var old=blue;var oldTint=tint;themeIndex=index;blue=Tone(index);
   Recolor(this,old,oldTint);PaintSwatches();PaintAppearance();Changed();Invalidate(true);
  }
  void Recolor(Control parent,Color old,Color oldTint){foreach(Control item in parent.Controls){if(item.ForeColor==old)item.ForeColor=blue;if(item.BackColor==old)item.BackColor=blue;else if(item.BackColor==oldTint)item.BackColor=tint;Recolor(item,old,oldTint);}}

  void FitTabs(){
   if(barChoice==null)return;
   barChoice.SetBounds(0,104,Math.Max(220,wheels.Width-202),36);add.SetBounds(wheels.Width-102,104,102,36);
   previousBar.SetBounds(wheels.Width-192,104,34,36);nextBar.SetBounds(wheels.Width-150,104,34,36);
   foreach(var row in slots){if(row!=activeBar)continue;row.box.SetBounds(0,160,wheels.Width,row.box.Height);LayoutRow(row);}
   wheels.Height=activeBar==null?300:activeBar.box.Bottom+24;
  }
  void Arrange(){
   if(barChoice==null){
    barChoice=Btn(wheels,"",0,104,320,36,BarMenu);barChoice.TextAlign=ContentAlignment.MiddleLeft;barChoice.Padding=new Padding(12,0,0,0);
    previousBar=Btn(wheels,"‹",0,104,34,36,()=>ShowBar(slots[(slots.IndexOf(activeBar)+slots.Count-1)%slots.Count]));
    nextBar=Btn(wheels,"›",0,104,34,36,()=>ShowBar(slots[(slots.IndexOf(activeBar)+1)%slots.Count]));
   }
   foreach(var row in slots){row.number.Text="排列";row.remove.Visible=slots.Count>1;}
   ShowBar(slots.Contains(activeBar)?activeBar:slots.First());
  }

  void Commit(){
   var all=new List<Bar>();
   foreach(var r in slots){
    var a=r.Parse();if(a==null){SelectPage(0);ShowBar(r);body.ScrollControlIntoView(r.box);status.Text="轮盘 "+(all.Count+1)+" 的数值无效，请检查范围";status.ForeColor=Color.Salmon;return;}
    if(all.Any(other=>Overlap(a,other))){SelectPage(0);ShowBar(r);body.ScrollControlIntoView(r.box);status.Text="轮盘 "+(all.Count+1)+" 与同边触发区重叠，请调整";status.ForeColor=Color.Salmon;return;}
    if(a.Mode!=0||a.Groups.Count!=0)a.Groups=a.CollectGroups();
    all.Add(a);
   }
   var next=new Config{CircleFade=circles.Value,PanelFade=panelFade.Value,SurfaceColor=surfaceChoice,SurfaceFinish=finishChoice,SettingsTone=themeIndex,Bars=all.ToArray(),Suggest=suggest.Checked,History=original.History};
   try{
    next.Save(test?root+"test/prefs.xml":file);
    if(!test&&old!=auto.Checked)using(var k=Registry.CurrentUser.CreateSubKey(RunKey)){
     if(auto.Checked&&k.GetValue(Title)==null)k.SetValue(Title,command);
     else if(!auto.Checked&&command.Equals(k.GetValue(Title)))k.DeleteValue(Title,false);
     else throw new IOException("启动项已变化，请重新打开设置。");
    }
    Result=next;dirty=false;DialogResult=DialogResult.OK;Close();
   }catch(Exception e){if(test)throw;MessageBox.Show(this,e.Message);}
  }

  public sealed class Finder:Form{
   public class Link{public string path,name,source;public override string ToString(){return name+" "+source;}}
   readonly TextBox query=new TextBox();
   readonly MovingList list=new MovingList();
   readonly HashSet<string> pinned;
   public List<string> chosen=new List<string>();
   List<Link> catalog=new List<Link>();
   Button apply;
   Label total;
   bool ready;
   static void Scan(List<Link> dest,string rootPath,string group,bool deep){
    if(string.IsNullOrEmpty(rootPath))return;
    var todo=new Stack<string>();todo.Push(rootPath);
    while(todo.Count>0){
     var dir=todo.Pop();
     try{
      foreach(var info in new DirectoryInfo(dir).EnumerateFileSystemInfos()){
       if((info.Attributes&FileAttributes.ReparsePoint)!=0)continue;
       if(info is DirectoryInfo){if(deep)todo.Push(info.FullName);continue;}
       string ext=info.Extension.ToLowerInvariant();
       if(ext!=".lnk"&&ext!=".url"&&ext!=".appref-ms")continue;
       string subdir=dir.Substring(rootPath.Length).TrimStart('\\');
       dest.Add(new Link{path=info.FullName,name=Path.GetFileNameWithoutExtension(info.Name),source=group+(subdir.Length==0?"":"  /  "+subdir)});
      }
     }catch(UnauthorizedAccessException){}catch(IOException){}
    }
   }
   public static List<Link> Collect(){
    var found=new List<Link>();
    Scan(found,Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory),"桌面",false);
    Scan(found,Environment.GetFolderPath(Environment.SpecialFolder.CommonDesktopDirectory),"公共桌面",false);
    Scan(found,Environment.GetFolderPath(Environment.SpecialFolder.Programs),"开始菜单",true);
    Scan(found,Environment.GetFolderPath(Environment.SpecialFolder.CommonPrograms),"公共开始菜单",true);
    return found.GroupBy(x=>x.path,StringComparer.OrdinalIgnoreCase).Select(g=>g.First()).ToList();
   }
   void Filter(){
    string key=query.Text.Trim();
    var words=key.Split(new[]{' ','　'},StringSplitOptions.RemoveEmptyEntries);
    var result=catalog.Where(x=>words.All(w=>x.name.IndexOf(w,StringComparison.OrdinalIgnoreCase)>=0))
      .OrderBy(x=>pinned.Contains(x.path)).ThenBy(x=>x.name.Equals(key,StringComparison.OrdinalIgnoreCase)?0:x.name.StartsWith(key,StringComparison.OrdinalIgnoreCase)?1:2)
      .ThenBy(x=>x.name).ToArray();
    list.BeginUpdate();list.Items.Clear();list.Items.AddRange(result);
    if(result.Length>0)list.SelectedIndex=0;list.EndUpdate();SyncRail();UpdateCount();
   }
   void UpdateCount(){
    total.Text=!ready?"正在查找本机快捷方式…":list.Items.Count==0?"没有匹配项，试试更短的名称":list.Items.Count+" 个结果    ·    已选 "+chosen.Count+" 项";
    apply.Text=chosen.Count==0?"添加到轮盘":"添加 "+chosen.Count+" 项";
    apply.Enabled=chosen.Count>0||list.SelectedItem!=null&&!pinned.Contains(((Link)list.SelectedItem).path);
    apply.BackColor=apply.Enabled?blue:tile;apply.ForeColor=apply.Enabled?PrimaryInk:sub;
    list.Invalidate();
   }
   void ToggleCurrent(){
    var x=list.SelectedItem as Link;
    if(x==null||pinned.Contains(x.path))return;
    if(!chosen.Remove(x.path))chosen.Add(x.path);UpdateCount();
   }
   void Confirm(){
    if(chosen.Count==0)ToggleCurrent();if(chosen.Count==0)return;
    DialogResult=DialogResult.OK;Close();
   }
   readonly Dictionary<string,Bitmap> rowIcons=new Dictionary<string,Bitmap>();
   readonly Panel results=new Panel();
   readonly ThinRail resultRail=new ThinRail();
   sealed class MovingList:ListBox{
    public Action Moved;
    protected override void WndProc(ref Message m){base.WndProc(ref m);if(Moved!=null&&(m.Msg==0x20A||m.Msg==0x115||m.Msg==0x100))Moved();}
   }
   void SyncRail(){resultRail.Range(list.Items.Count,Math.Max(1,list.Height/list.ItemHeight));resultRail.Value=list.TopIndex;}
   void DrawRow(object sender,DrawItemEventArgs e){
    if(e.Index<0||e.Index>=list.Items.Count)return;
    var item=(Link)list.Items[e.Index];var g=e.Graphics;Quality(g);
    int y=e.Bounds.Y,width=e.Bounds.Width-18;
    bool fixedPin=pinned.Contains(item.path),marked=chosen.Contains(item.path),cursor=e.Index==list.SelectedIndex;
    using(var brush=new SolidBrush(bg))g.FillRectangle(brush,e.Bounds);
    if(cursor||marked)Pill(g,new Rectangle(2,y+1,width-3,54),6,tint,cursor&&list.Focused?blue:Color.Transparent);
    Pill(g,new Rectangle(12,y+20,15,15),4,marked?blue:Color.Transparent,marked?blue:line);
    if(marked||fixedPin)using(var pen=new Pen(marked?PrimaryInk:sub,1.8f))g.DrawLines(pen,new[]{new Point(15,y+27),new Point(18,y+30),new Point(24,y+23)});
    Bitmap icon;if(!rowIcons.TryGetValue(item.path,out icon)){icon=LoadIcon(item.path,false,list,list.Invalidate);if(icon!=null)rowIcons.Add(item.path,icon);else icon=placeholder;}
    g.DrawImage(icon,40,y+12,32,32);
    LabelAt(g,item.name,new Rectangle(85,y+6,width-180,23),14,fixedPin?sub:ink,false,false);
    LabelAt(g,item.source,new Rectangle(85,y+30,width-180,18),11,sub,false,false);
    LabelAt(g,fixedPin?"已添加":marked?"已选择":"",new Rectangle(width-82,y,76,56),11,marked?blue:sub,false,true);
   }
   protected override void Dispose(bool disposing){if(disposing)foreach(var icon in rowIcons.Values)icon.Dispose();base.Dispose(disposing);}

   public Finder(Bar a,bool test){Icon=logo;
    pinned=new HashSet<string>(a.Pins,StringComparer.OrdinalIgnoreCase);
    Text=Title+"   ·   搜索快捷方式";ClientSize=new Size(640,590);BackColor=bg;
    StartPosition=FormStartPosition.CenterScreen;FormBorderStyle=FormBorderStyle.FixedDialog;MaximizeBox=false;MinimizeBox=false;
    Txt(this,"添加快捷方式",24,16,570,36,22,true,ink);
    Txt(this,"按名称搜索桌面和开始菜单。勾选多项后可继续搜索。",25,51,520,25,13,false,sub);
    var frame=new Panel{Bounds=new Rectangle(24,88,592,44),BackColor=tile};
    frame.Paint+=(s,e)=>{Quality(e.Graphics);using(var p=new Pen(blue,2)){e.Graphics.DrawEllipse(p,15,13,13,13);e.Graphics.DrawLine(p,26,24,32,30);}};
    query.BorderStyle=BorderStyle.None;query.BackColor=tile;query.ForeColor=ink;query.Font=Face(16,false);query.AccessibleName="输入快捷方式名称";
    query.Bounds=new Rectangle(45,10,532,24);frame.Controls.Add(query);Controls.Add(frame);
    list.IntegralHeight=false;results.SetBounds(24,146,592,364);results.BackColor=bg;Controls.Add(results);list.Bounds=new Rectangle(0,0,592+SystemInformation.VerticalScrollBarWidth,364);list.BackColor=bg;list.ForeColor=ink;
    list.BorderStyle=BorderStyle.None;list.DrawMode=DrawMode.OwnerDrawFixed;list.ItemHeight=56;
    list.DrawItem+=DrawRow;results.Controls.Add(list);resultRail.SetBounds(576,0,16,364);results.Controls.Add(resultRail);resultRail.BringToFront();resultRail.ValueChanged+=(s,e)=>{if(list.Items.Count>0)list.TopIndex=resultRail.Value;};list.Moved=SyncRail;
    total=Txt(this,"",24,530,310,36,13,false,sub);
    var cancel=Btn(this,"取消",392,530,84,36,()=>Close());CancelButton=cancel;
    apply=Btn(this,"添加到轮盘",488,530,128,36,Confirm);AcceptButton=apply;
    query.TextChanged+=(s,e)=>Filter();
    query.KeyDown+=(s,e)=>{if((e.KeyCode==Keys.Down||e.KeyCode==Keys.Up)&&list.Items.Count>0){list.SelectedIndex=Clamp(list.SelectedIndex+(e.KeyCode==Keys.Down?1:-1),0,list.Items.Count-1);e.SuppressKeyPress=true;}};
    list.SelectedIndexChanged+=(s,e)=>UpdateCount();
    list.MouseClick+=(s,e)=>{if(e.Button==MouseButtons.Left&&list.IndexFromPoint(e.Location)>=0)ToggleCurrent();};
    list.KeyDown+=(s,e)=>{if(e.KeyCode==Keys.Space){ToggleCurrent();e.SuppressKeyPress=true;}};
    UpdateCount();
    Shown+=(s,e)=>{
     query.Focus();
     if(test)return;
     var work=new System.ComponentModel.BackgroundWorker();
     work.DoWork+=(o,k)=>k.Result=Collect();
     work.RunWorkerCompleted+=(o,k)=>{
      if(IsDisposed||!Visible)return;
      if(k.Error!=null){total.Text="无法读取，请使用手动添加";return;}
      catalog=(List<Link>)k.Result;ready=true;Filter();
     };
     work.RunWorkerAsync();
    };
   }
   public void Verify(string fixture){
    catalog.Clear();Scan(catalog,fixture,"开始菜单",true);ready=true;
    Check(catalog.Count==5&&catalog.Count(x=>pinned.Contains(x.path))==1,"fixture filter");
    query.Text="SPAce 编辑";Check(list.Items.Count==1,"words");
    var pt=(IntPtr)((21<<16)|23);SendMessage(list.Handle,513,(IntPtr)1,pt);SendMessage(list.Handle,514,IntPtr.Zero,pt);
    query.Text="音乐";Check(list.Items.Count==2&&chosen.Count==1,"keep and duplicate names");
    ToggleCurrent();query.Text="找不到的名字";Check(list.Items.Count==0&&chosen.Count==2,"empty");
    query.Text="";Application.DoEvents();
    Check(list.Items.Count==5&&list.ItemHeight==56,"compact result count");
    query.Text="音乐";SendMessage(query.Handle,0x100,(IntPtr)(int)Keys.Down,IntPtr.Zero);Application.DoEvents();Check(list.SelectedIndex==1,"query keyboard");
    query.Text="";
    using(var bmp=new Bitmap(Width,Height)){DrawToBitmap(bmp,new Rectangle(0,0,Width,Height));var loc=PointToScreen(Point.Empty);using(var view=bmp.Clone(new Rectangle(loc.X-Left,loc.Y-Top,ClientSize.Width,ClientSize.Height),bmp.PixelFormat))view.Save(root+"test/search-044.png",System.Drawing.Imaging.ImageFormat.Png);}
    list.SelectedIndex=list.Items.Count-1;ToggleCurrent();Check(chosen.Count==2,"pinned excluded");apply.PerformClick();
   }
  }

  public void VerifyClose(){closeWin.PerformClick();}
  public void VerifyCancel(){
   links[0].PerformClick();slots[0].fields[1].Text="31";slots[0].center.PerformClick();
   Check(slots[0].Parse().Position==34.5,"cancel draft");((Button)CancelButton).PerformClick();
  }
  public void Verify(){
   Application.DoEvents();Check(wheels.Visible&&links[0].Text=="布局"&&links[1].Text=="外观"&&links[2].Text=="常规","three pages");
   ClientSize=new Size(1040,760);Fit();Application.DoEvents();
   var one=slots[0];
   var capturePins=one.pins.ToList();one.pins.Clear();
   one.pins.Add(root+"test/示例空间/设计工作室/灵感收藏");
   one.pins.Add(root+"test/示例空间/设计工作室");
   one.pins.Add(root+"test/示例空间");
   one.entries.RefreshItems();Append(new Bar{Edge=2});Append(new Bar{Edge=3});ShowBar(one);
   for(int surface=0;surface<4;surface++){
    SelectSurface(surface);finish=finishChoice=0;PaintAppearance();
    links[0].PerformClick();Application.DoEvents();Snapshot(surface==0?"layout-dark":surface==2?"layout-light":"layout-surface-"+surface);
    links[1].PerformClick();Application.DoEvents();Snapshot("appearance-"+surface);
   }
   SelectSurface(0);links[0].PerformClick();while(slots.Count>1){var extra=slots.Last();slots.Remove(extra);extra.box.Dispose();}one.pins.Clear();one.pins.AddRange(capturePins);one.entries.RefreshItems();Arrange();
   one.preview.Exercise();int savedInset=one.Parse().Inset;
   Size=MinimumSize;Application.DoEvents();
   int initialCount=slots.Count;
   for(int k=0;k<8;k++)Append(new Bar());
   ShowBar(slots.Last());Check(barChoice.Text.Contains("9 / 9")&&barChoice.Right<=wheels.Width,"nine selector");
   Check(activeBar.box.Visible&&activeBar.preview.Bottom<activeBar.fields[0].Parent.Top,"narrow stacked");
   nextBar.PerformClick();Check(activeBar==slots[0],"cycle");
   previousBar.PerformClick();Check(activeBar==slots.Last(),"reverse cycle");
   for(int reopen=0;reopen<12;reopen++){BarMenu();Check(!barPopup.IsDisposed,"popup ownership");}Snapshot("nine-narrow");
   while(slots.Count>initialCount){var last=slots.Last();slots.Remove(last);last.box.Dispose();}
   Arrange();links[1].PerformClick();SelectSurface(1);ChooseTone(3);finishButtons[2].PerformClick();ClientSize=new Size(1040,760);Fit();Application.DoEvents();circles.Exercise();circles.Value=38;circles.UpdateDraft();panelFade.Exercise();panelFade.Value=12;panelFade.UpdateDraft();Check(circles.Value==38&&Opacity==1&&original.PanelFade==-1&&original.CircleFade==6,"draft isolation");Snapshot("glass");VerifyBackdrop();for(int p=1;p<=4;p++){SelectSurface(p);Application.DoEvents();Snapshot("theme-"+p);}ClientSize=new Size(790,560);Fit();Application.DoEvents();Snapshot("glass-small");links[0].PerformClick();Size=MinimumSize;Application.DoEvents();Snapshot("layout-glass");ChooseTone(4);
   Check(!original.Bars[0].Pins.Contains("demo.lnk"),"draft source");one.pins.Add("demo.lnk");Check(one.Parse().Pins.Contains("demo.lnk"),"draft pin");one.pins.RemoveAt(one.pins.Count-1);
   one.fields[1].Text="38";one.center.PerformClick();Check(one.Parse().Position==31,"even center");
   one.fields[1].Text="39";one.center.PerformClick();
   Check(one.Parse().Position==30.5&&one.Parse().Inset==savedInset&&original.Bars[0].Position==40,"odd center and draft");
   one.advancedButton.PerformClick();one.levels[3].PerformClick();one.auto.Checked=false;
   Check(original.Bars[0].Sensitivity==3&&original.Bars[0].AutoScroll,"scroll draft");
   add.PerformClick();Application.DoEvents();Check(slots.Count==2&&dirty&&body.Rail.Visible,"scroll");
   body.AutoScrollPosition=new Point(0,240);Application.DoEvents();
   Check(body.AutoScrollPosition.Y<0&&save.Visible,"viewport scroll");
   body.Rail.Value=0;
   SendMessage(body.Rail.Handle,513,(IntPtr)1,(IntPtr)((10<<16)|8));
   SendMessage(body.Rail.Handle,512,(IntPtr)1,(IntPtr)(((body.Rail.Height-10)<<16)|8));
   SendMessage(body.Rail.Handle,514,IntPtr.Zero,(IntPtr)(((body.Rail.Height-10)<<16)|8));
   Check(body.Rail.Value>0&&!body.Rail.Capture,"rail drag");
   body.Rail.Value=0;SendMessage(body.Rail.Handle,0x100,(IntPtr)(int)Keys.End,IntPtr.Zero);Application.DoEvents();Check(body.Rail.Value==body.Rail.Maximum,"rail keyboard");
   ShowBar(one);SelectSurface(4);one.modeButtons[1].PerformClick();Check(one.mode==1,"mode1");one.modeButtons[2].PerformClick();Check(one.mode==3,"mode3");one.preview.VerifyIndependent();
   var oldGroups=one.groups;var oldPins=one.pins.ToList();one.groups=new List<Pack>();one.pins.Clear();
   var mg=one.manager;mg.Rename(null,"常用");mg.Rename(null,"工具");mg.Insert(one.groups[0],new[]{"示例1.lnk","示例2.lnk","示例3.lnk","示例1.lnk"});var originalHeight=mg.Height;zoomWin.PerformClick();Application.DoEvents();Check(mg.Height>originalHeight,"group height "+mg.Height+" vs "+originalHeight);zoomWin.PerformClick();Application.DoEvents();
   Check(one.pins.Count==3,"group dedup");mg.Transfer(one.pins[0],one.groups[0],2);Check(one.groups[0].Paths[2]==one.pins[0],"sort");
   mg.Transfer(one.pins[0],one.groups[1],0);mg.Rename(one.groups[1],"收藏");Check(one.groups[1].Paths.Count==1&&one.groups[0].Paths.Count==2,"group move");
   Application.DoEvents();using(var shot=new Bitmap(mg.Width,mg.Height)){mg.DrawToBitmap(shot,mg.ClientRectangle);shot.Save(root+"test/groups-044.png",System.Drawing.Imaging.ImageFormat.Png);}
   mg.VerifyDrag();one.pins.Clear();one.pins.AddRange(oldPins);one.groups=oldGroups;mg.Rename(null,"空组测试");one.resetGrid.PerformClick();Check(one.Parse().GridX==4&&one.Parse().GridY==2,"fixed preset");one.resetGrid.PerformClick();Check(!one.Parse().CustomGrid(),"auto preset");GridEdit(one,1,0);GridEdit(one,0,1);Check(one.Parse().GridX==5&&one.Parse().GridY==3&&!slots[1].Parse().CustomGrid(),"grid settings");one.squircle.PerformClick();Check(one.Parse().Square&&!slots[1].Parse().Square&&!original.Bars[0].Square,"square isolated");one.circle.PerformClick();Check(!one.Parse().Square,"circle");one.squircle.PerformClick();one.lineMode.PerformClick();Check(one.Parse().Straight&&!slots[1].Parse().Straight&&!original.Bars[0].Straight,"shape isolation");
   one.arc.PerformClick();Check(!one.Parse().Straight,"arc toggle");one.lineMode.PerformClick();body.AutoScrollPosition=Point.Empty;Application.DoEvents();Snapshot("layout-straight");
   var r=slots[1];r.fields[0].Text="99";save.PerformClick();Check(Result==null&&Visible,"sum");
   r.fields[0].Text="15";r.fields[1].Text="30";r.fields[2].Text="49";save.PerformClick();Check(Result==null,"size");
   r.fields[2].Text="24";r.choices[0].PerformClick();r.fields[0].Text=slots[0].fields[0].Text;save.PerformClick();Check(Result==null&&status.Text.Contains("重叠"),"overlap");
   r.choices[2].PerformClick();r.fields[3].Text="72";r.center.PerformClick();Check(r.Parse().Position==35&&r.Parse().Inset==72&&one.Parse().Position==30.5,"isolation");
   r.remove.PerformClick();Check(slots.Count==1,"remove");add.PerformClick();slots[1].choices[2].PerformClick();
   links[1].PerformClick();SelectSurface(2);finish=finishChoice=1;PaintAppearance();
   ClientSize=new Size(1040,760);Fit();body.AutoScrollPosition=Point.Empty;Application.DoEvents();Snapshot("appearance-final");
   links[2].PerformClick();suggest.Checked=false;save.PerformClick();
   var check=Config.Read(root+"test/prefs.xml");
   var legacyPath=root+"test/legacy036.xml";File.WriteAllText(legacyPath,File.ReadAllText(root+"test/prefs.xml").Replace("<Mode>3</Mode>","<Mode>2</Mode>"));var legacyPanel=Config.Read(legacyPath).Bars[0];Check(legacyPanel.Mode==3&&legacyPanel.Groups.Count==check.Bars[0].Groups.Count&&legacyPanel.Pins.SequenceEqual(check.Bars[0].Pins),"migrate compact");
   Check(check.Bars[0].Groups.Any(v=>v.Name=="空组测试"&&v.Keep),"empty saved");Check(check.Bars[0].PopupCenter==one.anchor&&one.anchor>50,"save independent center");Check(check.Bars[0].GridX==5&&check.Bars[0].GridY==3,"grid save");Check(check.Bars[0].Mode==3&&check.Bars[1].Mode==0,"mode saved");Check(check.Bars[0].Square&&!check.Bars[1].Square,"square persisted");Check(check.Bars[0].Straight&&!check.Bars[1].Straight,"shape save");Check(check.SettingsTone==4&&check.SurfaceColor==2&&check.SurfaceFinish==1,"appearance save");
   using(var again=new Preferences(check,true)){Check(again.slots[0].Parse().GridX==5&&again.slots[0].Parse().GridY==3,"grid reopen");Check(again.slots[0].square&&!again.slots[1].square,"square reopen");Check(again.slots[0].straight&&!again.slots[1].straight,"shape reopen");Check(again.circles.Value==38&&again.panelFade.Value==12,"opacity reopen");Check(again.surfaceChoice==2&&again.finishChoice==1&&again.themeIndex==4,"reopen");}
   Check(check.Bars[0].Sensitivity==4&&!check.Bars[0].AutoScroll&&check.Bars.Length==2&&check.Bars[1].Edge==2&&!check.Suggest&&check.History.Count==original.History.Count&&check.Bars[0].Pins.SequenceEqual(original.Bars[0].Pins),"prefs");
  }

  public static void CheckGlassMotion(){
   var saved=wallpaper;
   try{
    var area=Screen.PrimaryScreen.Bounds;
    using(var strip=new Bitmap(400,200)){
     using(var g=Graphics.FromImage(strip)){
      g.Clear(Color.Blue);
      g.FillRectangle(Brushes.Red,210,0,190,200);
     }
     wallpaper=Frost.Make(strip,area,area,"2",false);
    }
    using(var prefs=new Preferences(Config.Fresh(),true))
    using(var testPixels=new Bitmap(180,120))
    using(var g=Graphics.FromImage(testPixels)){
     prefs.StartPosition=FormStartPosition.Manual;
     prefs.SelectSurface(1);
     var handle=prefs.Handle;
     prefs.Location=new Point(area.X+40,area.Y+40);
     prefs.panelFade.Value=0;prefs.Backdrop(g,180,120,false);var clear=testPixels.GetPixel(90,60);
     prefs.panelFade.Value=22;prefs.Backdrop(g,180,120,false);var middle=testPixels.GetPixel(90,60);
     prefs.panelFade.Value=45;prefs.Backdrop(g,180,120,false);var left=testPixels.GetPixel(90,60);
     Check(clear.A==255&&middle.A==255&&left.A==255&&clear.R>middle.R&&middle.R>left.R,"opaque content and gradual strength");
     prefs.Location=new Point(area.X+area.Width-280,area.Y+40);
     prefs.Backdrop(g,180,120,false);var right=testPixels.GetPixel(90,60);
     Check(right.R-left.R>45&&left.B-right.B>45,"sample follows screen position");
    }
   }finally{wallpaper=saved;}
  }
  void VerifyBackdrop(){
   var old=wallpaper;var power=panelFade.Value;
   try{
    var bounds=Screen.PrimaryScreen.Bounds;
    using(var sample=new Bitmap(400,240)){
     using(var g=Graphics.FromImage(sample))using(var b=new LinearGradientBrush(new Rectangle(0,0,400,240),Color.DarkGreen,Color.IndianRed,24f))g.FillRectangle(b,0,0,400,240);
     wallpaper=Frost.Make(sample,bounds,bounds,"10",false);
    }
    using(var bmp=new Bitmap(180,120))using(var g=Graphics.FromImage(bmp)){
     panelFade.Value=0;panelFade.UpdateDraft();Backdrop(g,180,120,false);var zero=bmp.GetPixel(90,60);
     panelFade.Value=45;panelFade.UpdateDraft();Backdrop(g,180,120,false);var full=bmp.GetPixel(90,60);
     Check(Opacity==1&&zero.R-full.R>20&&zero.A==255&&full.A==255,"independent wallpaper strength");
     PaintPendingBackdrop();Application.DoEvents();Snapshot("sample-glass");
     Check(FormBorderStyle==FormBorderStyle.None&&header.Visible&&closeWin.Right<header.Width,"frameless");resizeRect=Bounds;resizeFrom=Point.Empty;for(int edge=1;edge<=8;edge++){sizing=edge;Check(ResizeTo(new Point(14,14))!=Bounds,"resize edges");}sizing=0;Snapshot("borderless");zoomWin.PerformClick();Application.DoEvents();Check(WindowState==FormWindowState.Maximized,"maximize");zoomWin.PerformClick();Application.DoEvents();Check(WindowState==FormWindowState.Normal,"restore");minimizeWin.PerformClick();Application.DoEvents();Check(WindowState==FormWindowState.Minimized,"minimize");WindowState=FormWindowState.Normal;Application.DoEvents();Check(header.Visible&&foot.Visible&&closeWin.Visible&&zoomWin.Visible&&save.Visible&&header.Bottom==body.Top&&body.Bottom==foot.Top&&foot.Bottom==ClientSize.Height,"frame coverage");Snapshot("restored");var oldPosition=Location;
     probePaint=true;var colorsMoved=new HashSet<int>();
     PaintPendingBackdrop();Application.DoEvents();StartMove();Check(moving!=null,"move layer");var elapsed=Stopwatch.StartNew();
     for(int i=0;i<9;i++){
      Location=new Point(10+i*Math.Max(3,(bounds.Width-Width-30)/8),45);
      var stop=elapsed.ElapsedMilliseconds+420;
      do{Application.DoEvents();System.Threading.Thread.Sleep(1);}while((skyOrigin!=PointToScreen(Point.Empty)||skyPower!=45||skyDirty)&&elapsed.ElapsedMilliseconds<stop);
      Check(skyOrigin==PointToScreen(Point.Empty)&&skyPower==45&&!skyDirty,"glass move "+i);
      colorsMoved.Add(composite.GetPixel(230,140).ToArgb());
     }
     Check(lockedRepaints>=2,"locked redraw");var dragTime=elapsed.ElapsedMilliseconds;composite.Save(root+"test/move044.png",System.Drawing.Imaging.ImageFormat.Png);Check(colorsMoved.Count>=4&&moving!=null,"moving color");Check(composite.GetPixel(210,Height-60).A==255,"footer");StopMove();Application.DoEvents();Check(moving==null&&frozen==null,"release");
     var cache=tintMap;int prev=256;
     for(int i=0;i<=45;i++){
      panelFade.Value=i;panelFade.UpdateDraft();PaintPendingBackdrop();Application.DoEvents();
      int red=sky.GetPixel(100,100).R;
      Check(skyPower==i&&Opacity==1&&cache==tintMap&&red<=prev+1&&prev-red<=30,"slider ramp "+i+" "+red+" prev "+prev);prev=red;
     }
     File.WriteAllText(root+"test/glass044.txt","locked_repaints="+lockedRepaints+" drawing_ms="+cpuMove+" frames="+framesMoved+" drag_ms="+dragTime+" positions=9 distinct="+colorsMoved.Count+" levels=46 combined_ms="+elapsed.ElapsedMilliseconds);
     Location=oldPosition;PaintPendingBackdrop();Application.DoEvents();Check(skyOrigin==PointToScreen(Point.Empty),"return position");
     var colors=new HashSet<int>();
     for(int i=0;i<5;i++){SelectSurface(i);Backdrop(g,180,120,false);colors.Add(bmp.GetPixel(90,60).ToArgb());}
     Check(colors.Count==5,"five unique materials");
    }
   }finally{wallpaper=old;panelFade.Value=power;panelFade.UpdateDraft();SelectSurface(1);}
  }
  void Snapshot(string name){using(var bmp=new Bitmap(Width,Height)){DrawToBitmap(bmp,new Rectangle(0,0,Width,Height));var loc=PointToScreen(Point.Empty);using(var view=bmp.Clone(new Rectangle(loc.X-Left,loc.Y-Top,ClientSize.Width,ClientSize.Height),bmp.PixelFormat))view.Save(root+"test/"+name+"-044.png",System.Drawing.Imaging.ImageFormat.Png);}}
 }
 [StructLayout(LayoutKind.Sequential,CharSet=CharSet.Unicode)]struct Info{public IntPtr icon;public int index,attrs;[MarshalAs(UnmanagedType.ByValTStr,SizeConst=260)]public string name;[MarshalAs(UnmanagedType.ByValTStr,SizeConst=80)]public string type;}
 [DllImport("shell32.dll",CharSet=CharSet.Unicode)]static extern IntPtr SHGetFileInfo(string path,uint attr,out Info info,uint size,uint flags);
 [DllImport("user32.dll")]static extern bool DestroyIcon(IntPtr h);
 [DllImport("shell32.dll")] static extern int SHGetImageList(int size,ref Guid iid,out IntPtr images);
 [DllImport("comctl32.dll")] static extern IntPtr ImageList_GetIcon(IntPtr images,int index,uint flags);
 static Bitmap Picture(string path,bool small){
  try{path=Path.GetFullPath(path);}catch(ArgumentException){}
  Info info;
  IntPtr normal=SHGetFileInfo(path,0,out info,(uint)Marshal.SizeOf(typeof(Info)),0x4000);
  if(normal==IntPtr.Zero)return SystemIcons.Application.ToBitmap();
  Guid iid=new Guid("46EB5926-582E-4017-9FDF-E8998DAA0950");
  IntPtr images,icon=IntPtr.Zero;
  if(!small && SHGetImageList(2,ref iid,out images)==0){
   try{icon=ImageList_GetIcon(images,info.index,1);}finally{Marshal.Release(images);}
  }
  if(icon==IntPtr.Zero)icon=ImageList_GetIcon(normal,info.index,1);
  if(icon==IntPtr.Zero)return SystemIcons.Application.ToBitmap();
  try{return Icon.FromHandle(icon).ToBitmap();}finally{DestroyIcon(icon);}
 }
 ToolTip tips=new ToolTip();
 List<string> Items(){
  var list=bar.Pins.ToList();
  if(cfg.Suggest)list.AddRange(cfg.History.OrderByDescending(a=>a.Count).Select(a=>a.Path).Where(p=>!list.Contains(p)&&File.Exists(p)).Take(4));
  packs=bar.Mode==0?new List<Pack>():bar.CollectGroups();
  if(bar.Mode!=0){
   if(list.Count>bar.Pins.Count)packs.Add(new Pack{Name="常用推荐",Paths=list.Skip(bar.Pins.Count).ToList()});
   if(bar.Mode==3&&packs.Count==0)packs.Add(new Pack{Name="固定入口"});return packs.Select((v,i)=>GroupPrefix+i).ToList();
  }
  return list;
 }

 // A fixed track. Keep only the visible controls and the entering item alive.
 LayoutInfo track;
 List<string> queue=new List<string>();
 Dictionary<int,Panel> tiles=new Dictionary<int,Panel>();
 Dictionary<string,string> captions=new Dictionary<string,string>(StringComparer.OrdinalIgnoreCase);
 Dictionary<Panel,Bitmap> sprites=new Dictionary<Panel,Bitmap>();
 Panel plus;
 int shown,slide,drift;
 double nextDrift,manualUntil;
 bool arranging;
 int Limit{get{return Math.Max(0,queue.Count-track.slots);}}
 int Speed{get{return Clamp(bar.Sensitivity,1,5);}}

 Rectangle Lane{
  get{return bar.Edge<2?new Rectangle(0,0,track.slots*track.step,Height):new Rectangle(0,0,Width,track.slots*track.step);}
 }
 Rectangle AtSlot(double index){
  int d=bar.Size+28;
  bool horiz=bar.Edge<2;
  int u=(track.step-d)/2+(int)Math.Round(index*track.step);
  double t=Math.Max(0,Math.Min(1,index/track.slots));
  int v=bar.Straight?18:6+(int)Math.Round(96*t*(1-t));
  if(!horiz){u+=12;v+=(track.depth-RailSpace-d-36)/2;}
  if(bar.Edge%2==1)v=track.depth-d-v;
  if(bar.Edge==0)v+=26;
  return horiz?new Rectangle(u,v,d,d):new Rectangle(v,u,d,d);
 }
 void Place(Panel b,double index){
  b.Bounds=AtSlot(index);
  if(b.Name.Length!=0){
   int width=tags.ContainsKey(b)?tags[b].Width:Math.Min(86,Math.Max(49,TextRenderer.MeasureText(b.Name,Font).Width+10));
   tags[b]=new Rectangle(b.Left+(b.Width-width)/2,b.Top-26,width,22);
  }
 }
 string ShortName(string path){
  if(GroupKey(path))return packs[PackIndex(path)].Name;
  string value;
  if(!captions.TryGetValue(path,out value))captions[path]=value=Caption(path);
  return value;
 }
 Panel CreateTile(int i,double slot){
  string path=i<0?null:queue[i];
  var b=new Panel{Cursor=Cursors.Hand,TabStop=true,BackColor=Color.FromArgb(63,90,110)};
  var pic=path==null?null:GroupKey(path)?MiniPack(PackIndex(path)):LoadIcon(path,false,b,()=>UpdateSprite(b,path))??(Bitmap)placeholder.Clone();b.Tag=pic;
  if(path==null){b.Text="添加入口";b.AccessibleName="添加入口";b.AccessibleRole=AccessibleRole.PushButton;}
  var caption=path==null?null:ShortName(path);
  if(caption!=null){
   int count=queue.Take(i).Count(t=>ShortName(t)==caption);
   b.Name=count==0?caption:(count+1)+" · "+caption;
  }
  Place(b,slot);
  using(var shape=FramePath(b.ClientRectangle,bar.Square))b.Region=new Region(shape);
  var sprite=new Bitmap(b.Width+12,b.Height+12,System.Drawing.Imaging.PixelFormat.Format32bppPArgb);
  using(var g=Graphics.FromImage(sprite))Lens(g,new Rectangle(6,6,b.Width,b.Height),pic,false,cfg.CircleFade,bar.Square);
  sprites[b]=sprite;
  b.Disposed+=(s,e)=>{if(b.Tag is Bitmap)((Bitmap)b.Tag).Dispose();sprite.Dispose();sprites.Remove(b);tags.Remove(b);};
  if(i>=0){tiles.Add(i,b);return b;}
  b.MouseEnter+=(s,e)=>{hovered=b;if(!arranging&&slide==0&&folder==null&&phase==1&&bar!=null){PaintSheet();Frame(Now);}};
  b.MouseLeave+=(s,e)=>{if(hovered==b)hovered=null;if(!arranging&&slide==0&&folder==null&&phase==1&&bar!=null&&!b.IsDisposed){PaintSheet();Frame(Now);}};
  tips.SetToolTip(b,path==null?"添加入口":(caption==null?"":caption+"\n")+path+"\n右键管理");
  bool down=false;
  b.MouseDown+=(s,e)=>{down=slide==0||path==null;drift=0;manualUntil=Now+700;};
  b.MouseUp+=(s,e)=>{
   if(!down||!b.ClientRectangle.Contains(e.Location))return;
   down=false;if(path==null||e.Button==MouseButtons.Right)MenuAt(b,path);else Open(path);
  };

  Controls.Add(b);return b;
 }
 void Render(){
  CloseBoard();if(folder!=null)ClearCard();arranging=true;hovered=null;SuspendLayout();tips.RemoveAll();
  while(Controls.Count>0)Controls[0].Dispose();
  FreeTiles();tags.Clear();captions.Clear();queue=Items();track=LayoutFor(bar,queue.Count,true);
  Bounds=track.wheel;approach=track.bridge;offset=shown=Clamp(offset,0,Limit);
  position=goal=shown;slide=drift=0;wheelDeadline=driftSpeed=0;motionTime=Now;manualUntil=Now+350;
  int count=Math.Min(queue.Count,track.slots);
  double padding=(track.slots-count)*.5;
  for(int j=0;j<count;j++)CreateTile(shown+j,padding+j);
  InitPad();
  plus=CreateTile(-1,track.slots);
  ResumeLayout();Opacity=.012;arranging=false;PaintSheet();if(Visible){if(bar.Mode==3&&packs.Count>0)OpenBoard(-1);Frame(Now);}
 }

 sealed class WheelPad:Panel{
  public Action<int> Spin;
  protected override void WndProc(ref Message m){
   if((m.Msg==0x20A||m.Msg==0x20E)&&Spin!=null){
    int delta=(short)(m.WParam.ToInt64()>>16);
    Spin(m.Msg==0x20E?-delta:delta);m.Result=IntPtr.Zero;return;
   }
   base.WndProc(ref m);
  }
 }
 WheelPad pad;
 bool pressed,dragging,scrubbing;
 int pressedItem=-1;
 Point downPoint;
 double position,goal,motionTime,downPosition,wheelDeadline,driftSpeed;
 int RailSpace{get{return 17;}}
 int AxisOf(Point p){return bar.Edge<2?p.X:p.Y;}
 int AxisLength{get{return track.step*track.slots;}}
 Rectangle Rail{
  get{
   int len=Math.Min(202,AxisLength-28),start=(AxisLength-len)/2;
   int normal=bar.Edge%2==0?track.depth-15:2;
   return bar.Edge<2?new Rectangle(start,normal,len,13):new Rectangle(normal,start,13,len);
  }
 }
 int ThumbSize{get{return Math.Max(20,(int)Math.Round((bar.Edge<2?Rail.Width:Rail.Height)*track.slots/(double)Math.Max(track.slots,queue.Count)));}}
 int ThumbRun{get{return (bar.Edge<2?Rail.Width:Rail.Height)-ThumbSize;}}
 double Bound(double n){return Math.Max(0,Math.Min(Limit,n));}
 int ItemAt(Point p){
  if(!Lane.Contains(p))return -1;
  foreach(var pair in tiles){
   if(!OnTrack(pair.Key))continue;
   var b=pair.Value;int x=p.X-b.Left-b.Width/2,y=p.Y-b.Top-b.Height/2;
   Rectangle r;
   if((bar.Square?b.Region.IsVisible(p.X-b.Left,p.Y-b.Top):x*x+y*y<=b.Width*b.Width/4)||tags.TryGetValue(b,out r)&&r.Contains(p))return pair.Key;
  }
  return -1;
 }
 void Freeze(){
  goal=position;drift=0;driftSpeed=0;wheelDeadline=0;manualUntil=Now+1000;
 }
 void StartDrag(Point p){
  if(bar==null||busy||!Visible)return;
  Freeze();pressed=true;downPoint=p;downPosition=position;
  pressedItem=ItemAt(p);dragging=scrubbing=Limit>0&&Rail.Contains(p);
  pad.Capture=true;if(scrubbing)MoveDrag(p);
 }
 void MoveDrag(Point p){
  if(!pressed||bar==null)return;
  int d=AxisOf(p)-AxisOf(downPoint);
  if(!dragging&&Math.Abs(d)<5&&Math.Abs(p.X-downPoint.X)<6&&Math.Abs(p.Y-downPoint.Y)<6)return;
  dragging=true;if(Limit==0)return;pad.Cursor=Cursors.SizeAll;
  goal=scrubbing?Bound((AxisOf(p)-AxisOf(Rail.Location)-ThumbSize*.5)*Limit/Math.Max(1,ThumbRun)):Bound(downPosition-d/(double)track.step);
  if(goal!=position)PositionAt(goal,Now);
 }
 void ReleaseDrag(Point p,bool cancel){
  if(!pressed)return;
  if(!cancel)MoveDrag(p);
  bool click=!cancel&&!dragging&&pressedItem>=0&&pressedItem==ItemAt(p);
  int item=pressedItem;pressed=dragging=scrubbing=false;pressedItem=-1;
  pad.Capture=false;pad.Cursor=Cursors.Default;
  goal=Bound(Math.Round(position,MidpointRounding.AwayFromZero));manualUntil=Now+1150;motionTime=Now;
  if(click&&bar!=null&&Visible&&!busy)Open(queue[item]);
 }
 void InitPad(){
  pad=new WheelPad{Bounds=Lane,BackColor=Color.FromArgb(40,60,84),Text="滚动区域 "+shown,AccessibleName="滚动区域",Spin=Manual};
  pad.MouseDown+=(o,e)=>{if(e.Button==MouseButtons.Left)StartDrag(e.Location);};
  pad.MouseMove+=(o,e)=>{
   if(bar==null)return;
   if(pressed){MoveDrag(e.Location);return;}
   int i=ItemAt(e.Location);var hit=i<0?null:tiles[i];
   pad.Cursor=Limit>0&&Rail.Contains(e.Location)?(bar.Edge<2?Cursors.SizeWE:Cursors.SizeNS):i>=0?Cursors.Hand:Cursors.Default;
   if(hit==hovered)return;hovered=hit;
   tips.SetToolTip(pad,i<0?null:(GroupKey(queue[i])?ShortName(queue[i]):queue[i])+"\n按住拖动滚动 · 右键管理");
   if(phase==1&&slide==0){PaintSheet();Frame(Now);}
  };
  pad.MouseLeave+=(o,e)=>{if(!pressed&&hovered!=null&&hovered!=plus&&bar!=null){hovered=null;PaintSheet();Frame(Now);}};
  pad.MouseCaptureChanged+=(o,e)=>{if(!pad.Capture&&pressed)ReleaseDrag(downPoint,true);};
  pad.MouseUp+=(o,e)=>{
   if(e.Button==MouseButtons.Left)ReleaseDrag(e.Location,false);
   else if(e.Button==MouseButtons.Right&&bar!=null){int i=ItemAt(e.Location);if(i>=0){Freeze();MenuAt(pad,queue[i]);}}
  };
  Controls.Add(pad);
 }
 void Manual(int delta){
  if(bar==null||busy||!Visible||pressed)return;
  if(showBoard){BoardScroll(board.PointToClient(Cursor.Position),delta);return;}
  if(folder!=null){Wheel(delta);return;}
  if(Limit==0||delta==0)return;
  double now=Now;
  if((goal-position)*delta>0||drift!=0)goal=position;
  drift=0;driftSpeed=0;manualUntil=now+1200;wheelDeadline=now+175;
  goal=Bound(goal-delta/120.0*(Speed==5?3:Speed==4?2:1));
 }
 int Direction(Point p){
  if(!bar.AutoScroll||Limit==0||!Lane.Contains(p)||Rail.Contains(p))return 0;
  int normal=bar.Edge<2?p.Y:p.X;
  if(normal<4||normal>track.depth-5)return 0;
  double f=AxisOf(p)/(double)AxisLength,edge=.13+.031*Speed;
  return f<edge?-1:f>1-edge?1:0;
 }
 void FreeTiles(){
  foreach(var tile in tiles.Values.ToArray())tile.Dispose();
  tiles.Clear();
 }
 bool OnTrack(int i){return i>=Math.Floor(position)&&i<Math.Ceiling(position)+track.slots;}
 void PositionAt(double value,double now){
  double old=position;position=Bound(value);shown=offset=(int)Math.Round(position);if((int)Math.Round(old)!=shown)pad.Text="滚动区域 "+shown;
  int first=(int)Math.Floor(position),lastVisible=Math.Min(queue.Count-1,(int)Math.Ceiling(position)+track.slots-1);
  slide=Math.Abs(position-shown)<.0001?0:Math.Sign(position-old);
  if(hovered!=null&&hovered!=plus){hovered=null;tips.SetToolTip(pad,null);}
  for(int i=first;i<=lastVisible;i++){
   Panel b;
   if(!tiles.TryGetValue(i,out b))b=CreateTile(i,i-position);
   Place(b,i-position);
  }
  PaintSheet();Frame(now);
 }
 void Advance(Point screenPoint,double now){
  double dt=Math.Max(0,Math.Min(50,now-motionTime));motionTime=now;
  if(bar==null||busy||folder!=null||!Visible||Limit==0||!inward||phase<1||pressed||Control.MouseButtons!=MouseButtons.None){drift=0;driftSpeed=0;return;}
  var pt=new Point(screenPoint.X-Left,screenPoint.Y-Top);
  int dir=now<manualUntil?0:Direction(pt);
  if(dir!=drift){
   if(driftSpeed!=0)goal=Bound(Math.Round(position+driftSpeed*.085));
   drift=dir;nextDrift=now+630-Speed*70;driftSpeed=0;
  }
  if(dir!=0&&now>=nextDrift){
   double f=AxisOf(pt)/(double)AxisLength;
   double strength=Math.Max(0,1-Math.Min(f,1-f)/(.13+.031*Speed));
   double velocity=dir*(.65+.52*Speed)*(.65+.7*strength);
   driftSpeed+=(velocity-driftSpeed)*(1-Math.Exp(-dt/100));
   goal=Bound(position+driftSpeed*dt/1000);
   if(goal!=position)PositionAt(goal,now);
   return;
  }
  if(wheelDeadline!=0&&now>=wheelDeadline){wheelDeadline=0;goal=Bound(Math.Round(goal,MidpointRounding.AwayFromZero));}
  if(goal!=position){
   double val=position+(goal-position)*(1-Math.Exp(-dt/(94-Speed*10)));
   if(Math.Abs(val-goal)<.005)val=goal;
   PositionAt(val,now);
  }
 }
 void DrawRail(Graphics g){
  if(Limit<=0)return;
  var r=Rail;bool h=bar.Edge<2;
  int n=(int)Math.Round(position*ThumbRun/Limit);
  var thumb=h?new Rectangle(r.X+n+2,r.Y+4,ThumbSize-4,5):new Rectangle(r.X+4,r.Y+n+2,5,ThumbSize-4);
  g.SmoothingMode=SmoothingMode.AntiAlias;
  Pill(g,Rectangle.Inflate(r,h?0:-1,h?-1:0),5,Color.FromArgb(192,15,33,54),Color.FromArgb(115,173,215,245));
  Pill(g,thumb,2,dragging?Color.White:Color.FromArgb(248,144,231,255),Color.Transparent);
 }
 void DrawWheel(Graphics g){
  var save=g.Save();g.SetClip(Lane);
  for(int i=(int)Math.Floor(position);i<Math.Min(queue.Count,(int)Math.Ceiling(position)+track.slots);i++)DrawItem(g,tiles[i]);
  g.Restore(save);DrawItem(g,plus);
  if(Limit>0)DrawRail(g);
  if(Limit>0){
   for(int i=0;i<2;i++){
    if(i==0?position<=0:position>=Limit)continue;
    var slot=AtSlot(i==0?0:track.slots-1);
    int x=slot.Left+slot.Width/2,y=slot.Top+slot.Height/2;
    var state=g.Save();
    if(bar.Edge<2)x=i==0?5:Lane.Right-6;else y=i==0?6:Lane.Bottom-7;
    g.TranslateTransform(x,y);g.RotateTransform((bar.Edge<2?0:90)+(i==0?180:0));
    g.SmoothingMode=SmoothingMode.AntiAlias;
    foreach(int width in new[]{4,2})using(var p=new Pen(width==4?Color.FromArgb(160,19,37,65):Color.FromArgb(227,187,242,255),width)){
     p.LineJoin=LineJoin.Round;g.DrawLines(p,new[]{new Point(-2,-5),new Point(2,0),new Point(-2,5)});
    }
    g.Restore(state);
   }
  }
 }
 void DrawItem(Graphics g,Panel b){
  bool recommended=bar.Mode==0&&b!=plus && tiles.Any(pair=>pair.Value==b && pair.Key>=bar.Pins.Count);

  UnderGlass(g,b.Bounds);
  if(b==hovered&&slide==0)Lens(g,b.Bounds,b.Tag as Bitmap,true,cfg.CircleFade,bar.Square);
  else g.DrawImageUnscaled(sprites[b],b.Left-6,b.Top-6);
  if(recommended){
   var mark=new Rectangle(b.Left+(b.Width-40)/2,b.Bottom-8,40,17);
   Pill(g,mark,7,Preferences.OverlayBase,Preferences.OverlayEdge);
   LabelAt(g,"推荐",mark,10,Preferences.OverlayText,false,true);
  }
  Rectangle label;if(tags.TryGetValue(b,out label)){
   g.SmoothingMode=SmoothingMode.AntiAlias;g.TextRenderingHint=System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
   Pill(g,label,10,Color.FromArgb(214,21,35,55),Color.FromArgb(123,199,232,255));
   LabelAt(g,b.Name,Rectangle.Inflate(label,-4,0),12,Color.White,false,true);
  }
 }
 Surface addMenu=new Surface(true);
 Bitmap menuArt;
 Rectangle menuRect;
 int menuHot=-1,menuFocus=0;
 bool focusKeys;
 static Rectangle MenuRow(int i){return new Rectangle(15,15+i*51+(i==3?9:0),254,47);}
 static int MenuHit(Point p){for(int i=0;i<4;i++)if(MenuRow(i).Contains(p))return i;return -1;}
 void HideAdd(){
  if(!addMenu.Visible)return;
  addMenu.Hide();busy=false;leave=-1;
 }
 void AddCommand(int i){
  if(!addMenu.Visible||i<0||i>3)return;
  if(!testing&&!Safe()){Dismiss();return;}
  if(i==3){Edit();return;}
  HideAdd();if(!testing&&!Safe()){Dismiss();return;}
  if(i==0)SearchLinks();else Pick(i==2);
 }
 void SetupAdd(){
  addMenu.Text=Title+" · Add";addMenu.AccessibleName="添加入口菜单";
  addMenu.Deactivate+=(s,e)=>HideAdd();
  addMenu.FormClosing+=(s,e)=>{if(e.CloseReason==CloseReason.UserClosing){e.Cancel=true;HideAdd();}};
  addMenu.PreviewKeyDown+=(s,e)=>e.IsInputKey=true;
  addMenu.KeyDown+=(s,e)=>{
   var k=e.KeyCode;e.SuppressKeyPress=true;
   if(k==Keys.Escape){HideAdd();return;}
   if(k==Keys.Enter||k==Keys.Space){AddCommand(menuFocus);return;}
   if(k==Keys.Up||k==Keys.Down||k==Keys.Tab){
    int step=k==Keys.Up||(k==Keys.Tab&&e.Shift)?3:1;
    menuFocus=(menuFocus+step)%4;focusKeys=true;menuHot=-1;DrawAdd();
   }
  };
  addMenu.MouseMove+=(s,e)=>{
   int n=MenuHit(e.Location);if(n==menuHot)return;
   menuHot=n;addMenu.Cursor=n>=0?Cursors.Hand:Cursors.Default;
   if(n>=0){menuFocus=n;focusKeys=false;}DrawAdd();
  };
  addMenu.MouseLeave+=(s,e)=>{menuHot=-1;if(addMenu.Visible)DrawAdd();};
  addMenu.MouseClick+=(s,e)=>{if(e.Button==MouseButtons.Left)AddCommand(MenuHit(e.Location));};
 }
 void ShowAdd(Control owner){
  if(!testing&&!Safe()){Dismiss();return;}
  if(folder!=null)ClearCard();
  busy=true;menuFocus=0;menuHot=-1;focusKeys=true;
  var b=owner.RectangleToScreen(owner.ClientRectangle);var w=Screen.PrimaryScreen.WorkingArea;
  int width=284,height=239,edge=bar.Edge;
  int x=b.Left+(b.Width-width)/2,y=b.Top+(b.Height-height)/2;
  if(edge<2)y=edge==0?Bottom+1:Top-height-1;
  else x=edge==2?Right+1:Left-width-1;
  menuRect=new Rectangle(Clamp(x,w.Left,w.Right-width),Clamp(y,w.Top,w.Bottom-height),width,height);
  DrawAdd();addMenu.Show(this);addMenu.Activate();addMenu.Focus();
 }
 void DrawAdd(){
  if(menuArt!=null)menuArt.Dispose();
  menuArt=new Bitmap(menuRect.Width,menuRect.Height,System.Drawing.Imaging.PixelFormat.Format32bppPArgb);
  using(var g=Graphics.FromImage(menuArt)){
   g.SmoothingMode=SmoothingMode.AntiAlias;
   g.TextRenderingHint=System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
   var shell=new Rectangle(6,5,271,225);
   using(var shape=Rounded(shell,22))
   using(var fill=new LinearGradientBrush(shell,Color.FromArgb(241,46,72,99),Color.FromArgb(239,17,27,46),68f))
   using(var rim=new LinearGradientBrush(shell,Color.White,Color.Transparent,51f)){
    for(int n=1;n<=6;n++)using(var shadow=new Pen(Color.FromArgb(10,0,12,26),2*n))g.DrawPath(shadow,shape);
    fill.InterpolationColors=new ColorBlend{Positions=new[]{0f,.45f,1f},Colors=new[]{Color.FromArgb(253,250,249,245),Color.FromArgb(253,245,245,242),Color.FromArgb(253,239,241,243)}};
    rim.InterpolationColors=new ColorBlend{Positions=new[]{0f,1f},Colors=new[]{Color.FromArgb(170,214,211,205),Color.FromArgb(170,214,211,205)}};
    g.FillPath(fill,shape);using(var outline=new Pen(rim,1.5f))g.DrawPath(outline,shape);
   }
   using(var rule=new Pen(Color.FromArgb(55,112,109,99)))g.DrawLine(rule,24,170,259,170);
   var names=new[]{"搜索快捷方式","文件、程序或快捷方式","文件夹","设置"};
   for(int i=0;i<4;i++){
    var r=MenuRow(i);int cy=r.Top+23;
    var accent=Color.FromArgb(61,78,99);
    bool key=focusKeys&&i==menuFocus;
    if(i==menuHot||key)Pill(g,r,13,Color.FromArgb(225,230,236),key?Color.FromArgb(54,102,167):Color.Transparent);
    Pill(g,new Rectangle(25,cy-16,32,32),10,Color.FromArgb(28,accent),Color.Transparent);
    using(var p=new Pen(accent,1.65f)){
     p.LineJoin=LineJoin.Round;p.StartCap=p.EndCap=LineCap.Round;
     var state=g.Save();g.TranslateTransform(41,cy);
     if(i==0){g.DrawEllipse(p,-8,-8,12,12);g.DrawLine(p,3,3,8,8);}
     else if(i==1){
      g.DrawPolygon(p,new[]{new Point(-6,-8),new Point(2,-8),new Point(7,-3),new Point(7,8),new Point(-6,8)});
      g.DrawLines(p,new[]{new Point(2,-8),new Point(2,-3),new Point(7,-3)});g.DrawLine(p,-3,1,3,1);g.DrawLine(p,-3,4,1,4);
     }else if(i==2){
      g.DrawPolygon(p,new[]{new Point(-9,-6),new Point(-2,-6),new Point(1,-3),new Point(9,-3),new Point(9,7),new Point(-9,7)});g.DrawLine(p,-8,-1,8,-1);
     }else{
      g.DrawEllipse(p,-6,-6,12,12);g.DrawEllipse(p,-2,-2,4,4);
      for(int j=0;j<8;j++){g.DrawLine(p,0,-6,0,-8);g.RotateTransform(45);}
     }
     g.Restore(state);
    }
    LabelAt(g,names[i],new Rectangle(68,r.Top,193,r.Height),15,Color.FromArgb(35,37,42),false,false);
   }
  }
  addMenu.Cache(menuArt);addMenu.Present(menuRect.Location,255);
 }
 [DllImport("user32.dll")]static extern IntPtr SendMessage(IntPtr h,int msg,IntPtr w,IntPtr l);
 void ClickPlus(){
  var plus=this.plus;
  var p=(IntPtr)((plus.Height/2<<16)|plus.Width/2);
  SendMessage(plus.Handle,0x201,(IntPtr)1,p);SendMessage(plus.Handle,0x202,IntPtr.Zero,p);
  Application.DoEvents();Check(addMenu.Visible&&addMenu.ContainsFocus,"plus click");
 }
 void TestAdd(){
  for(int side=0;side<4;side++){
   bar.Edge=side;bar.Start=side%2==0?0:80;Render();ClickPlus();
   Rect rect;GetWindowRect(addMenu.Handle,out rect);
   Check(Rectangle.FromLTRB(rect.L,rect.T,rect.R,rect.B)==menuRect&&Screen.PrimaryScreen.WorkingArea.Contains(menuRect)&&!Bounds.IntersectsWith(menuRect),"menu placement");
   addMenu.TestMove(MenuRow(1));Check(menuHot==1,"menu hover");
   addMenu.TestKey(Keys.Down);Check(menuFocus==2&&focusKeys,"menu key");
   if(side%2==0)addMenu.TestKey(Keys.Escape);else{Activate();Application.DoEvents();}
   Check(!addMenu.Visible&&!busy,"menu dismiss "+side);
  }
  bar.Start=40;bar.Edge=0;Render();ClickPlus();addMenu.TestMove(MenuRow(0));
  var all=Rectangle.Union(Bounds,menuRect);
  using(var result=new Bitmap(all.Width,all.Height)){
   using(var g=Graphics.FromImage(result)){g.DrawImageUnscaled(sheet,Left-all.Left,Top-all.Top);g.DrawImageUnscaled(menuArt,menuRect.Left-all.Left,menuRect.Top-all.Top);}
   result.Save(root+"test/add-044.png",System.Drawing.Imaging.ImageFormat.Png);
  }
  addMenu.TestKey(Keys.Escape);
 }
 void MenuAt(Control owner,string path){
  if(showBoard)CloseBoard();
  if(GroupKey(path)){Edit();return;}
  if(path==null){ShowAdd(owner);return;}
  busy=true;var menu=new ContextMenuStrip();
  menu.Closed+=(s,e)=>{busy=false;leave=-1;};
  {
   bool pin=bar.Pins.Contains(path);
   menu.Items.Add(pin?"取消固定":"固定到末尾",null,(s,e)=>{if(pin)bar.Pins.Remove(path);else bar.Pins.Add(path);Save();Render();});
  }
  menu.Show(owner,owner.PointToClient(Cursor.Position));
 }

 bool searchTested;
 void SearchLinks(){
  busy=true;
  try{
   using(var w=new Preferences.Finder(bar,testing)){
    Exception fail=null;
    if(testing)w.Shown+=(s,e)=>w.BeginInvoke(new Action(()=>{try{w.Verify(root+"test/links");}catch(Exception ex){fail=ex;w.Close();}}));
    bool ok=w.ShowDialog(this)==DialogResult.OK;
    if(fail!=null)throw fail;
    if(!ok)return;
    var add=w.chosen.Where(path=>File.Exists(path)&&!bar.Pins.Contains(path,StringComparer.OrdinalIgnoreCase)).ToList();
    if(add.Count==0){if(!testing)MessageBox.Show("快捷方式已失效或已添加。",Title);return;}
    int old=bar.Pins.Count;
    bar.Pins.AddRange(add);
    try{cfg.Save(testing?root+"test/search.xml":file);}
    catch(Exception ex){bar.Pins.RemoveRange(old,add.Count);if(testing)throw;MessageBox.Show(ex.Message,Title);return;}
    if(testing){
     searchTested=Config.Read(root+"test/search.xml").Bars[0].Pins.Count==old+2;
     bar.Pins.RemoveRange(old,add.Count);
    }else{offset=bar.Pins.Count-1;ClearCard();Render();}
   }
  }finally{leave=-1;busy=false;}
 }
 void TestSearch(){
  string dir=Path.GetFullPath(root+"test/links");
  Directory.CreateDirectory(dir+"/媒体");
  foreach(var n in new[]{"Space 编辑器.lnk","音乐播放器.lnk","媒体/音乐播放器.lnk","地图收藏.url","画板.lnk","忽略.txt"}){
   var f=Path.Combine(dir,n);if(!File.Exists(f))File.WriteAllText(f,"");
  }
  var found=Preferences.Finder.Collect();Check(found.Count>0,"local shortcuts");
  File.WriteAllText(root+"test/count.txt",found.Count.ToString());
  bar.Pins.Add(Path.Combine(dir,"画板.lnk"));ClickPlus();addMenu.TestKey(Keys.Enter);if(threadError!=null)throw threadError;Check(searchTested&&!busy,"search saved");
  bar.Pins.RemoveAt(bar.Pins.Count-1);
 }

 void Pick(bool dir){
  busy=true;try{
   string path=null;
   if(dir){using(var d=new FolderBrowserDialog{ShowNewFolderButton=false})if(d.ShowDialog(this)==DialogResult.OK)path=d.SelectedPath;}
   else using(var d=new OpenFileDialog{DereferenceLinks=false})if(d.ShowDialog(this)==DialogResult.OK)path=d.FileName;
   if(path!=null&&!bar.Pins.Contains(path)){bar.Pins.Add(path);Save();offset=bar.Pins.Count-1;ClearCard();Render();}
  }finally{busy=false;}
 }
 const string GroupPrefix="::pack::";
 List<Pack> packs=new List<Pack>();
 Surface board=new Surface(true);
 Rectangle boardRect;Rectangle soloBounds;
 int single=-1,pageIndex,pageSize=4,holding=-1,holdSize,overCell=-1;
 Point holdPoint;
 double holdSince;
 bool resizing,showBoard,boardDirty;
 int solo=-1,soloFrom,arrowDown=-1;
 int hotArrow=-1;
 static Rectangle ArrowBox(Rectangle b){return new Rectangle(b.Right-38,b.Top+3,32,32);}
 void HoverExpand(int j){
  if(hotArrow==j)return;
  hotArrow=j;board.Cursor=j<0?Cursors.Default:Cursors.Hand;boardDirty=true;
 }
 Bitmap boardImage,zoomImage;
 Rectangle zoomCard;
 double zoomStart;
 bool openingGroup;
 void ToggleGroup(int index){
  if(index>=0){soloBounds=boardRect;zoomCard=cards[index-firstPack];solo=index;soloFrom=scrolls[index];scrolls[index]=0;}
  else{scrolls[solo]=soloFrom;solo=-1;}
  if(zoomImage!=null)zoomImage.Dispose();
  zoomImage=boardImage;boardImage=null;openingGroup=index>=0;overCell=-1;
  DrawBoard();zoomStart=Now;
  if(index>=0){board.Activate();board.Focus();}
 }
 void AnimateGroup(){
  double t=Math.Min(1,Math.Max(0,(Now-zoomStart)/100.0));
  if(t>=1){zoomImage.Dispose();zoomImage=null;board.Cache(boardImage);PresentBoard();return;}
  double f=openingGroup?1-Math.Pow(1-t,3):Math.Pow(1-t,3);
  var z=zoomCard;
  using(var frame=board.Buffer(boardRect.Size))
  using(var g=Graphics.FromImage(frame)){
   g.Clear(Color.Transparent);
   g.DrawImageUnscaled(openingGroup?zoomImage:boardImage,0,0);
   g.DrawImage(openingGroup?boardImage:zoomImage,new Rectangle((int)(z.X*(1-f)),(int)(z.Y*(1-f)),(int)(z.Width+(frame.Width-z.Width)*f),(int)(z.Height+(frame.Height-z.Height)*f)));
  }
  PresentBoard();
 }
 Dictionary<int,int> scrolls=new Dictionary<int,int>();
 List<Rectangle> cards=new List<Rectangle>();
 List<Rectangle> cells=new List<Rectangle>();
 List<string> targets=new List<string>();
 int firstPack;
 static bool GroupKey(string path){return path!=null&&path.StartsWith(GroupPrefix,StringComparison.Ordinal);}
 static int PackIndex(string path){return int.Parse(path.Substring(GroupPrefix.Length));}
 Bitmap MiniPack(int index){
  var art=new Bitmap(48,48);
  using(var g=Graphics.FromImage(art)){
   g.SmoothingMode=SmoothingMode.AntiAlias;
   for(int k=0;k<4;k++){
    var r=new Rectangle(2+k%2*24,2+k/2*24,19,19);
    Color[] colors={Color.FromArgb(85,151,249),Color.FromArgb(173,135,245),Color.FromArgb(252,170,86),Color.FromArgb(71,195,163)};
    Pill(g,r,5,colors[(index+k)%4],Color.FromArgb(84,255,255,255));
   }
  }
  return art;
 }
 void CloseBoard(){StopPulse();
  showBoard=false;holding=-1;resizing=false;board.Capture=false;board.Hide();board.Cursor=Cursors.Default;hotArrow=solo=arrowDown=-1;if(boardImage!=null)boardImage.Dispose();if(zoomImage!=null)zoomImage.Dispose();zoomImage=boardImage=null;
  cells.Clear();cards.Clear();targets.Clear();boardDirty=false;
 }
 void OpenBoard(int index){
  if(bar==null||packs.Count==0||(!testing&&!Safe()))return;
  if(folder!=null)ClearCard();
  Freeze();single=index;pageIndex=0;overCell=-1;showBoard=true;scrolls.Clear();leave=-1;inward=true;
  if(index<0)glass.Hide();
  DrawBoard();board.Show(this);
  if(index>=0){board.Activate();board.Focus();}
 }
 void DrawBoard(){
  if(!showBoard||bar==null)return;
  boardDirty=false;
  var work=Screen.PrimaryScreen.WorkingArea;
  bool all=single<0,h=bar.Edge<2,rev=bar.Edge%2==1;
  int gap=all?Math.Max(0,h?(rev?work.Bottom-Bottom:Top-work.Top):(rev?work.Right-Right:Left-work.Left)):0;
  int usableW=work.Width-16,usableH=work.Height-16;
  if(h)usableH=Math.Max(230,usableH-(all?gap:Height+gap));else usableW=Math.Max(240,usableW-(all?gap:Width+gap));
  bool large=all&&bar.Mode==3;
  if(large&&bar.CustomGrid()){
   usableW=Math.Max(usableW,Math.Min(work.Width-16,Math.Max(290,bar.GridX*60+54)));
   usableH=Math.Max(usableH,Math.Min(work.Height-16,bar.GridY*60+144));
  }
  int cols=all&&packs.Count>1&&usableW>=460?2:1;
  int lines=all&&usableH>=490?2:1;
  bool custom=large&&bar.CustomGrid();
  if(custom){if(usableW<2*(bar.GridX*60+30)+24)cols=1;if(usableH<2*(bar.GridY*60+60)+84)lines=1;}
  pageSize=cols*lines;pageIndex=Clamp(pageIndex,0,(packs.Count-1)/pageSize);
  firstPack=all?pageIndex*pageSize:single;
  int count=all?Math.Min(packs.Count-firstPack,pageSize):1;
  cols=Math.Min(cols,count);lines=(count+cols-1)/cols;
  int[] widths=new int[cols],heights=new int[lines];
  bool pager=all&&packs.Count>pageSize;int footer=pager?84:52;
  int maxW=(usableW-24)/cols-10,maxH=(usableH-footer)/lines-10;
  int[] steps=new int[count],cw=new int[count],ch=new int[count];
  for(int j=0;j<count;j++){
   int n=Clamp(packs[firstPack+j].Size,2,4);
   int step=Math.Max(25,Math.Min(79,Math.Min((maxW-20)/n,(maxH-49)/n)));
   steps[j]=step;cw[j]=Math.Max(155,step*n+20);ch[j]=step*n+49;
   widths[j%cols]=Math.Max(widths[j%cols],cw[j]);heights[j/cols]=Math.Max(heights[j/cols],ch[j]);
  }
  if(large){
   for(int i=0;i<cols;i++)widths[i]=custom?Math.Min(maxW,bar.PanelWidth()):Math.Max(widths[i],Math.Min(maxW,cols==1?668:324));
   for(int i=0;i<lines;i++)heights[i]=custom?Math.Min(maxH,bar.PanelHeight()):Math.Max(heights[i],Math.Min(maxH,lines==1?322:240));
   for(int j=0;j<count;j++){cw[j]=widths[j%cols];ch[j]=heights[j/cols];}
  }
  int w=Math.Max(244,24+widths.Sum()+10*cols),height=footer+heights.Sum()+10*lines;
  int x=Left+(Width-w)/2,y=Top+(Height-height)/2;
  if(all){var screen=Screen.PrimaryScreen.Bounds;
   if(h)x=screen.Left+(int)Math.Round(screen.Width*bar.Anchor()/100)-w/2;
   else y=screen.Top+(int)Math.Round(screen.Height*bar.Anchor()/100)-height/2;
  }
  if(h)y=rev?(all?Bottom:Top)-height-3:(all?Top:Bottom)+3;
  else x=rev?(all?Right:Left)-w-3:(all?Left:Right)+3;
  boardRect=new Rectangle(Clamp(x,work.Left,work.Right-w),Clamp(y,work.Top,work.Bottom-height),w,height);
  bool focus=solo>=0;
  if(focus){boardRect=soloBounds;w=boardRect.Width;height=boardRect.Height;firstPack=solo;count=cols=lines=1;widths=cw=new[]{w-34};heights=ch=new[]{height-65};}
  cells.Clear();cards.Clear();targets.Clear();
  using(var bmp=new Bitmap(w,height)){
   using(var g=Graphics.FromImage(bmp)){
    g.SmoothingMode=SmoothingMode.AntiAlias;
    g.TextRenderingHint=System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
    Color ink=Color.FromArgb(42,43,47),muted=Color.FromArgb(82,87,98),accent=Color.FromArgb(34,99,179);
    var pale=Color.FromArgb(253,249,248,244);
    using(var p=Rounded(new Rectangle(3,3,w-7,height-7),24))
    using(var b=new LinearGradientBrush(new Rectangle(0,0,w,height),pale,Color.FromArgb(252,234,232,223),52f))g.FillPath(b,p);
    LabelAt(g,focus?packs[solo].Name+"   "+packs[solo].Paths.Count:large?"应用面板":all?"我的分组":"快捷入口",new Rectangle(19,10,w-112,34),16,ink,true,false);
    if(focus)LabelAt(g,"返回全部",new Rectangle(w-132,10,78,34),14,accent,true,true);else if(large)LabelAt(g,"设置",new Rectangle(w-153,10,55,34),14,accent,true,true);
    if(!focus)    LabelAt(g,"＋",new Rectangle(w-91,9,37,35),20,accent,true,true);
    LabelAt(g,"×",new Rectangle(w-49,9,35,35),21,muted,false,true);
    for(int j=0;j<count;j++){
     int id=firstPack+j,n=Clamp(packs[id].Size,2,4),step=steps[j];var pack=packs[id];
     int left=17+widths.Take(j%cols).Sum()+10*(j%cols)+(widths[j%cols]-cw[j])/2+(w-24-widths.Sum()-10*cols)/2;
     int top=49+heights.Take(j/cols).Sum()+10*(j/cols);
     var box=new Rectangle(left,top,cw[j],ch[j]);cards.Add(box);
     bool active=holding==id&&resizing;
     if(!focus){     Pill(g,box,18,Color.FromArgb(177,255,255,255),active?accent:Color.FromArgb(80,188,199,213));
     LabelAt(g,pack.Name,new Rectangle(left+12,top+4,box.Width-69,32),14,active?accent:ink,true,false);
     if(active||!large)LabelAt(g,active?(custom?(68-(n-2)*9)+" px":large?"密度 "+(n-1):n+"×"+n):pack.Paths.Count.ToString(),new Rectangle(box.Right-57,top+5,53,30),12,muted,false,true);
     else{
      LabelAt(g,pack.Paths.Count.ToString(),new Rectangle(box.Right-66,top+4,28,30),12,muted,false,true);
      var ar=ArrowBox(box);bool hot=hotArrow==j,pressedArrow=hot&&arrowDown==j;
      Pill(g,ar,16,Color.FromArgb(pressedArrow?235:hot?49:12,accent),Color.Transparent);
      int cx=ar.Left+16,cy=ar.Top+16,d=hot?7:6;
      using(var pen=new Pen(pressedArrow?Color.White:hot?accent:muted,hot?2f:1.5f)){
       g.DrawLine(pen,cx-d,cy+d,cx+d,cy-d);
       foreach(int t in new[]{-1,1})g.DrawLines(pen,new[]{new Point(cx+t*d,cy-t*(d-5)),new Point(cx+t*d,cy-t*d),new Point(cx+t*(d-5),cy-t*d)});
      }
     }}
     int across=large?Math.Max(n,(box.Width-24)/Math.Max(42,124-n*14)):n;
     int down=large?Math.Max(1,(box.Height-56)/Math.Max(50,121-n*14)):n;
     if(custom){across=bar.GridX;down=bar.GridY;}if(focus&&!custom){across=Math.Max(1,Math.Min(4,box.Width/138));down=Math.Max(1,Math.Min(5,(box.Height-50)/130));}
     int pitch=large?(box.Width-20)/across:step,dy=large?(box.Height-50)/down:step;
     bool sparse=!focus&&!custom&&large&&count==1&&pack.Paths.Count<=across;
     if(sparse){pitch=Math.Min(pitch+32,(box.Width-20)/Math.Max(1,pack.Paths.Count));dy=Math.Min(116,box.Height-50);across=Math.Max(1,pack.Paths.Count);down=1;}

     int from;scrolls.TryGetValue(id,out from);int max=Math.Max(0,(pack.Paths.Count+across-1)/across-down);from=Clamp(from,0,max);scrolls[id]=from;
     for(int k=0;k<across*down&&k+from*across<pack.Paths.Count;k++){
      string path=pack.Paths[k+from*across];
      var r=new Rectangle(left+(box.Width-pitch*across)/2+k%across*pitch,top+38+(sparse?(box.Height-46-dy)/2:0)+k/across*dy,pitch,dy);
      if(large)step=Math.Min(pitch,dy);
      int side=Math.Max(8,Math.Min(focus?Math.Max(10,Math.Min(148,step-30)):custom?68-(n-2)*9:sparse?82:large?64:52,step-(step>=51?22:6)));
      var face=new Rectangle(r.X+(pitch-side)/2,r.Y+2,side,side);
      var color=wallpaper==null?Color.FromArgb(196,218,242):wallpaper.At(boardRect.X+face.X,boardRect.Y+face.Y);
      if(cells.Count==overCell)Pill(g,r,10,Color.FromArgb(40,accent),Color.Transparent);
      using(var fill=new SolidBrush(Color.FromArgb(Alpha(cfg.CircleFade),color)))FillFrame(g,fill,face,bar.Square);
      using(var icon=LoadIcon(path,false,board,()=>boardDirty=true)){
       int pad=Math.Max(2,side/7);g.DrawImage(icon??placeholder,Rectangle.Inflate(face,-pad,-pad));
      }
      if(step>=51)LabelAt(g,Path.GetFileNameWithoutExtension(path.TrimEnd('\\')),new Rectangle(r.X,r.Y+side+2,pitch,19),focus&&pitch>120?15:sparse?14:11,ink,false,true);
      cells.Add(r);targets.Add(path);
     }
     if(max>0){int len=box.Height-55;Pill(g,new Rectangle(box.Right-6,top+40+from*(len-20)/max,3,20),1,accent,Color.Transparent);}
    }
    bool pages=!focus&&all&&packs.Count>pageSize;
    if(pages)LabelAt(g,"‹    "+(pageIndex+1)+" / "+((packs.Count+pageSize-1)/pageSize)+"    ›",new Rectangle(w-118,height-37,108,30),14,accent,true,true);

   }
   if(testing)bmp.Save(root+"test/"+(large?"large":all?"board":"pack")+"-044.png",System.Drawing.Imaging.ImageFormat.Png);
   if(boardImage!=null)boardImage.Dispose();boardImage=(Bitmap)bmp.Clone();if(zoomImage==null)board.Cache(bmp);
  }
  PresentBoard();
 }
 Point BoardPosition(double progress){
  var p=boardRect.Location;
  if(single>=0||bar.Mode!=3)return p;
  var bounds=Screen.PrimaryScreen.Bounds;
  int start=bar.Edge==0?bounds.Top-boardRect.Height:bar.Edge==1?bounds.Bottom:bar.Edge==2?bounds.Left-boardRect.Width:bounds.Right;
  double remain=(1-progress)*(1-progress)*(1+1.45*progress);
  if(bar.Edge<2)p.Y+=(int)Math.Round((start-p.Y)*remain);
  else p.X+=(int)Math.Round((start-p.X)*remain);
  return p;
 }
 void PresentBoard(){
  double alpha=bar.Mode==3&&single<0?Ease(Math.Min(1,phase*1.85)):Ease(phase);
  board.Present(BoardPosition(phase),(byte)Math.Max(1,Math.Round(alpha*255)));
 }
 void BoardTick(){
  if(!showBoard)return;if(zoomImage!=null){AnimateGroup();return;}
  if(holding>=0&&!resizing&&Now-holdSince>=360){resizing=true;board.Cursor=Cursors.SizeNWSE;boardDirty=true;}
  if(boardDirty&&phase>=1)DrawBoard();
 }
 void BoardScroll(Point p,int delta){
  if(!showBoard||holding>=0||delta==0)return;
  int j=cards.FindIndex(r=>r.Contains(p));
  if(solo>=0)scrolls[solo]-=Math.Sign(delta);else   if(j>=0)scrolls[firstPack+j]-=Math.Sign(delta);
  else if(single<0)pageIndex-=Math.Sign(delta);
  overCell=-1;DrawBoard();
 }
 void MoveSize(Point screen){
  if(!resizing||holding<0)return;
  int dx=screen.X-holdPoint.X,dy=screen.Y-holdPoint.Y;
  int change=(int)Math.Round((Math.Abs(dx)>Math.Abs(dy)?dx:dy)/48.0);
  int size=Clamp(holdSize+change,2,4);
  if(packs[holding].Size!=size){packs[holding].Size=size;DrawBoard();}
 }
 void FinishSize(bool cancel){
  if(holding<0)return;
  int i=holding;holding=-1;board.Capture=false;board.Cursor=Cursors.Default;
  if(cancel)packs[i].Size=holdSize;
  else if(resizing&&packs[i].Size!=holdSize){
   bar.Groups=packs.Where(p=>p.Name!="常用推荐"||p.Paths.Any(bar.Pins.Contains)).Select(p=>p.Copy()).ToList();
   ForgetPrepared();if(!testing)Save();
  }
  resizing=false;boardDirty=true;
 }
 void ExitBoard(){if(solo>=0){ToggleGroup(-1);return;}
  bool all=single<0;CloseBoard();
  if(all)Dismiss();else leave=-1;
 }
 void InitBoard(){
  board.Text=Title+" · 分组";board.KeyPreview=true;
  board.MouseLeave+=(s,e)=>{if(showBoard){HoverExpand(-1);overCell=-1;boardDirty=true;}};
  board.MouseEnter+=(s,e)=>{if(showBoard){leave=-1;inward=true;}};
  board.MouseWheel+=(s,e)=>BoardScroll(e.Location,e.Delta);
  board.KeyDown+=(s,e)=>{if(e.KeyCode==Keys.Escape)ExitBoard();};
  board.MouseDown+=(s,e)=>{
   if(!showBoard||e.Button!=MouseButtons.Left)return;
   arrowDown=-1;if(solo>=0)return;   int j=cards.FindIndex(r=>r.Contains(e.Location)&&e.Y<r.Top+38);
   if(j<0)return;if(single<0&&bar.Mode==3&&ArrowBox(cards[j]).Contains(e.Location)){HoverExpand(j);arrowDown=j;boardDirty=true;return;}
   holding=firstPack+j;holdPoint=board.PointToScreen(e.Location);holdSince=Now;holdSize=packs[holding].Size;board.Capture=true;
  };
  board.MouseCaptureChanged+=(s,e)=>{if(!board.Capture&&holding>=0)FinishSize(true);};
  board.MouseMove+=(s,e)=>{
   if(!showBoard)return;
   if(holding>=0){MoveSize(board.PointToScreen(e.Location));return;}
   HoverExpand(solo<0&&single<0&&bar.Mode==3?cards.FindIndex(r=>ArrowBox(r).Contains(e.Location)):-1);   int i=cells.FindIndex(r=>r.Contains(e.Location));
   if(i!=overCell){overCell=i;boardDirty=true;}
  };
  board.MouseUp+=(s,e)=>{
   if(!showBoard||e.Button!=MouseButtons.Left)return;
   if(holding>=0){FinishSize(false);return;}
   int w=boardRect.Width;if(arrowDown>=0){int j=arrowDown;arrowDown=-1;HoverExpand(-1);boardDirty=true;if(j<cards.Count&&cards[j].Contains(e.Location)&&e.Y<cards[j].Top+38&&ArrowBox(cards[j]).Contains(e.Location))ToggleGroup(firstPack+j);return;}if(solo>=0&&e.Y<47){if(e.X>w-132)ExitBoard();return;}
   if(e.Y<47&&e.X>w-52){
    // MouseUp itself is a reliable sample even when the pointer reaches the edge before the next poll.
    var release=board.PointToScreen(e.Location);
    bool outside=single<0&&!cfg.Bars.Any(b=>b.Hit(release,Screen.PrimaryScreen.Bounds));
    ExitBoard();
    if(outside&&!Visible)armed=true;
    return;
   }
   if(bar.Mode==3&&e.Y<47&&e.X>=w-153&&e.X<=w-96){if(testing||Safe())Edit();return;}
   if(e.Y<47&&e.X>w-96){CloseBoard();Frame(Now);ShowAdd(plus);return;}
   if(solo<0&&packs.Count>pageSize&&e.Y>boardRect.Height-41&&single<0&&e.X>boardRect.Width-118){pageIndex+=e.X>w-64?1:-1;DrawBoard();return;}
   int i=cells.FindIndex(r=>r.Contains(e.Location));if(i<0)return;
   Open(targets[i]);
  };
  board.FormClosing+=(s,e)=>{if(e.CloseReason==CloseReason.UserClosing){e.Cancel=true;ExitBoard();}};
 }

 void Open(string path){
  if(GroupKey(path)){OpenBoard(PackIndex(path));return;}
  if(Directory.Exists(path)){Browse(path);return;}
  try{
   if(!File.Exists(path))throw new IOException("入口已失效");
   Process.Start(new ProcessStartInfo(path){UseShellExecute=true,WorkingDirectory=Path.GetDirectoryName(path)});
   if(cfg.Suggest){
    var a=cfg.History.FirstOrDefault(i=>i.Path==path);
    if(a==null){a=new Use{Path=path};cfg.History.Add(a);}a.Count++;Save();
   }
   leave=-1;inward=true;
  }catch(Exception e){MessageBox.Show(e.Message,Title);}
 }
 static IEnumerable<DirectoryInfo> Trail(string p){
  for(var a=new DirectoryInfo(p);a!=null;a=a.Parent)yield return a;
 }

 // A separate interactive layered window keeps the wheel stationary.
 Surface pane=new Surface(true);
 Bitmap card;
 Rectangle target;
 List<FileSystemInfo> entries=new List<FileSystemInfo>();
 Dictionary<int,Bitmap> icons=new Dictionary<int,Bitmap>();
 List<Rectangle> hits=new List<Rectangle>();
 List<Action> actions=new List<Action>();
 int first,chosen,hot=-1,rows,focusIndex=-1;
 int header;
 double progress,stamp;
 bool closing;
 string notice;
 const int Row=39,TopY=96;
 static GraphicsPath Rounded(Rectangle r,int radius){
  var g=new GraphicsPath();int d=2*radius;
  g.AddArc(r.Left,r.Top,d,d,180,90);g.AddArc(r.Right-d,r.Top,d,d,270,90);
  g.AddArc(r.Right-d,r.Bottom-d,d,d,0,90);g.AddArc(r.Left,r.Bottom-d,d,d,90,90);g.CloseFigure();return g;
 }
 static void Pill(Graphics g,Rectangle r,int radius,Color fill,Color edge){
  using(var shape=Rounded(r,radius))using(var brush=new SolidBrush(fill))using(var pen=new Pen(edge)){
   g.FillPath(brush,shape);if(edge.A>0)g.DrawPath(pen,shape);
  }
 }
 static void LabelAt(Graphics g,string text,Rectangle rect,int px,Color c,bool bold,bool center){
  using(var font=new Font("Microsoft YaHei UI",px,bold?FontStyle.Bold:FontStyle.Regular,GraphicsUnit.Pixel))
  using(var brush=new SolidBrush(c))using(var fmt=new StringFormat()){
   fmt.FormatFlags=StringFormatFlags.NoWrap;fmt.Trimming=StringTrimming.EllipsisCharacter;
   fmt.Alignment=center?StringAlignment.Center:StringAlignment.Near;fmt.LineAlignment=StringAlignment.Center;
   g.DrawString(text,font,brush,rect,fmt);
  }
 }
 Color aqua{get{return Preferences.OverlayAccent;}} Color soft{get{return Preferences.OverlayMuted;}}
 bool IsFocus(int n){return pane.ContainsFocus&&n==focusIndex;}
 void Chip(Graphics g,Rectangle rect,string label,Action click,bool strong){
  int n=hits.Count;hits.Add(rect);actions.Add(click);
  Pill(g,rect,rect.Height/2,n==hot||strong?Preferences.OverlaySelected:Color.Transparent,IsFocus(n)?aqua:Color.FromArgb(48,225,249,255));
  LabelAt(g,label,Rectangle.Inflate(rect,-6,0),13,strong?Preferences.OverlayText:soft,strong,true);
 }
 void PaintCard(){
  if(folder==null)return;
  hits.Clear();actions.Clear();
  int w=target.Width,h=target.Height;
  if(card!=null)card.Dispose();
  card=new Bitmap(w,h,System.Drawing.Imaging.PixelFormat.Format32bppPArgb);
  using(var g=Graphics.FromImage(card)){
   g.SmoothingMode=SmoothingMode.AntiAlias;
   g.TextRenderingHint=System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
   var outer=new Rectangle(6,5,w-13,h-14);
   for(int k=1;k<6;k++)using(var shadow=Rounded(new Rectangle(6,8,w-13,h-14),26))using(var pen=new Pen(Color.FromArgb(10,5,14,41),2*k))g.DrawPath(pen,shadow);
   using(var shell=Rounded(outer,26))
   using(var basecoat=new LinearGradientBrush(outer,Color.FromArgb(221,58,83,117),Color.FromArgb(214,21,31,55),64f))
   using(var line=new LinearGradientBrush(outer,Color.White,Color.Transparent,58f)){
    basecoat.InterpolationColors=new ColorBlend{Positions=new[]{0f,1f},Colors=new[]{Color.FromArgb(248,Preferences.OverlayBase),Color.FromArgb(248,Preferences.OverlayBase)}};
    line.InterpolationColors=new ColorBlend{Positions=new[]{0f,1f},Colors=new[]{Preferences.OverlayEdge,Preferences.OverlayEdge}};
    g.FillPath(basecoat,shell);
    var state=g.Save();g.SetClip(shell);
    using(var glint=new LinearGradientBrush(new Rectangle(0,0,w,100),Color.FromArgb(15,Preferences.OverlayAccent),Color.FromArgb(0,210,244,255),90f))g.FillRectangle(glint,0,0,w,99);
    g.Restore(state);
    using(var rim=new Pen(line,1.65f))g.DrawPath(rim,shell);
    using(var inner=Rounded(Rectangle.Inflate(outer,-3,-3),23))using(var pen=new Pen(Color.FromArgb(37,192,237,255)))g.DrawPath(pen,inner);
   }
   Chip(g,new Rectangle(23,19,34,30),"←",Up,false);
   LabelAt(g,new DirectoryInfo(folder).Name,new Rectangle(65,17,w-278,34),17,Preferences.OverlayText,true,false);
   Chip(g,new Rectangle(w-203,19,111,30),"资源管理器 ↗",Explorer,false);
   Chip(g,new Rectangle(w-84,19,61,30),"收起",Collapse,false);
   var trail=Trail(folder).Take(3).Reverse().ToArray();
   int x=23,cw=(w-46-(trail.Length-1)*19)/trail.Length;
   for(int n=0;n<trail.Length;n++){
    var part=trail[n];var r=new Rectangle(x,59,cw,26);
    Chip(g,r,part.Name,()=>Browse(part.FullName),n==trail.Length-1);
    x+=cw;if(n<trail.Length-1)LabelAt(g,"›",new Rectangle(x,56,19,30),19,soft,false,true);x+=19;
   }
   header=hits.Count;
   using(var sep=new Pen(Color.FromArgb(39,230,251,255))){
    g.DrawLine(sep,25,91,w-25,91);
    for(int j=0;j<rows&&first+j<entries.Count;j++){
     int index=first+j,y=TopY+j*Row,n=hits.Count;var item=entries[index];bool dir=item is DirectoryInfo;
     var rect=new Rectangle(18,y,w-43,Row-2);
     hits.Add(rect);actions.Add(()=>Open(item.FullName));
     if(index==chosen||n==hot)Pill(g,rect,11,Preferences.OverlaySelected,IsFocus(n)?aqua:Color.Transparent);
     if(index==chosen)Pill(g,new Rectangle(21,y+10,3,17),1,aqua,Color.Transparent);
     Bitmap icon;
     if(!icons.TryGetValue(index,out icon)){icon=LoadIcon(item.FullName,true,pane,()=>{if(folder!=null&&pane.Visible&&!closing&&Safe())PaintCard();});if(icon!=null)icons.Add(index,icon);else icon=placeholder;}
     g.DrawImage(icon,32,y+9,20,20);
     LabelAt(g,item.Name,new Rectangle(62,y,w-129,Row-2),14,Preferences.OverlayText,false,false);
     if(dir)LabelAt(g,"›",new Rectangle(w-57,y-1,25,Row),20,soft,false,true);
     if(j+1<rows&&index<entries.Count-1)g.DrawLine(sep,63,y+Row-1,w-42,y+Row-1);
    }
   }
   if(entries.Count==0)LabelAt(g,notice,new Rectangle(24,TopY,w-48,90),14,soft,false,true);
   if(entries.Count>rows){
    int height=rows*Row-6,thumb=Math.Max(20,height*rows/entries.Count);
    Pill(g,new Rectangle(w-19,TopY+2,4,height),2,Color.FromArgb(38,230,249,255),Color.Transparent);
    Pill(g,new Rectangle(w-19,TopY+2+(int)((long)(height-thumb)*first/(entries.Count-rows)),4,thumb),2,cardRailDragging?aqua:soft,Color.Transparent);
   }
   LabelAt(g,entries.Count+" 项",new Rectangle(25,h-42,92,27),12,soft,false,false);
   LabelAt(g,"↑ ↓ 选择     Enter 打开     Esc 收起",new Rectangle(w-274,h-42,255,27),12,soft,false,true);
  }
  pane.Cache(card);PresentCard();
 }
 void PresentCard(){
  double alpha=Ease(progress)*Ease(phase);int shift=(int)Math.Round((1-Ease(progress))*16)*(bar.Edge%2==0?-1:1);
  var point=target.Location;point.Offset(bar.Edge>=2?shift:0,bar.Edge<2?shift:0);
  pane.Present(point,(byte)Math.Max(1,Math.Round(255*alpha)));
 }
 void StepCard(double now){
  if(folder==null)return;
  double prev=progress;progress=Math.Min(1,Math.Max(0,progress+(now-stamp)/(closing?-135:175)));stamp=now;
  if(closing&&progress==0){ClearCard();return;}
  if(progress!=prev||phase!=1)PresentCard();
 }
 void ClearIcons(){foreach(var pic in icons.Values)pic.Dispose();icons.Clear();}
 void ClearCard(){
  cardRailDragging=false;pane.Capture=false;folder=null;pane.Hide();ClearIcons();entries.Clear();progress=0;closing=false;
  if(card!=null){card.Dispose();card=null;}
 }
 void Collapse(){closing=true;stamp=Now;}
 void Up(){var parent=Directory.GetParent(folder);if(parent!=null)Browse(parent.FullName);}
 void Explorer(){try{Process.Start(new ProcessStartInfo(folder){UseShellExecute=true});Dismiss();}catch(Exception ex){MessageBox.Show(ex.Message);}}
 void Browse(string path){
  bool fresh=folder==null;
  var screen=Screen.PrimaryScreen.WorkingArea;
  bool horizontal=bar.Edge<2;
  var anchor=showBoard?boardRect:Bounds;
  int width=Math.Min(498,screen.Width);
  int availableHeight=Math.Min(449,screen.Height);
  rows=Math.Max(1,(availableHeight-140)/Row);
  int height=Math.Min(availableHeight,140+rows*Row);
  int x=anchor.Left+(anchor.Width-width)/2;
  int y=anchor.Top+(anchor.Height-height)/2;
  if(horizontal)y=bar.Edge==0?anchor.Bottom:anchor.Top-height;
  else x=bar.Edge==2?anchor.Right:anchor.Left-width;
  target=new Rectangle(Clamp(x,screen.Left,screen.Right-width),Clamp(y,screen.Top,screen.Bottom-height),width,height);
  tips.SetToolTip(pane,null);ClearIcons();entries.Clear();notice="空文件夹";
  try{
   var dir=new DirectoryInfo(path);
   entries.AddRange(dir.EnumerateFileSystemInfos().OrderByDescending(a=>a is DirectoryInfo).ThenBy(a=>a.Name));
  }catch(Exception){notice="无法读取此目录";}
  folder=path;hot=-1;first=0;chosen=entries.Count==0?-1:0;focusIndex=chosen<0?0:3+Trail(folder).Take(3).Count();
  closing=false;inward=true;leave=-1;
  if(fresh)progress=0;
  if(!testing&&!Safe()){Dismiss();return;}
  PaintCard();if(!pane.Visible)pane.Show(this);
  pane.Activate();pane.Focus();stamp=Now;
 }
 int HitAt(Point p){return hits.FindIndex(a=>a.Contains(p));}
 void SelectRow(int index){
  if(entries.Count==0)return;
  tips.SetToolTip(pane,null);chosen=Math.Max(0,Math.Min(entries.Count-1,index));
  first=Math.Max(0,Math.Min(first,chosen));if(chosen>=first+rows)first=chosen-rows+1;
  focusIndex=header+chosen-first;hot=-1;PaintCard();
 }
 void Wheel(int delta){
  first=Math.Max(0,Math.Min(entries.Count-rows,first-Math.Sign(delta)*3));
  SelectRow(Math.Max(first,Math.Min(first+rows-1,chosen)));
 }
 void CardKey(object sender,KeyEventArgs e){
  if(folder==null)return;
  switch(e.KeyCode){
   case Keys.Escape:Collapse();break;
   case Keys.Back:Up();break;
   case Keys.Up:SelectRow(chosen-1);break;
   case Keys.Down:SelectRow(chosen+1);break;
   case Keys.PageDown:SelectRow(chosen+rows);break;
   case Keys.PageUp:SelectRow(chosen-rows);break;
   case Keys.Home:SelectRow(0);break;
   case Keys.End:SelectRow(entries.Count-1);break;
   case Keys.Tab:
    focusIndex=(focusIndex+(e.Shift?-1:1)+hits.Count)%hits.Count;
    if(focusIndex>=header)chosen=first+focusIndex-header;
    PaintCard();break;
   case Keys.Enter:if(focusIndex>=0&&focusIndex<actions.Count)actions[focusIndex]();break;
   default:return;
  }
  e.SuppressKeyPress=true;
 }
 int cardRailStart;
 bool cardRailDragging,cardRailReleased;
 bool CardRailHit(Point point){return entries.Count>rows&&point.X>=target.Width-29&&point.X<=target.Width-7&&point.Y>=TopY&&point.Y<TopY+rows*Row;}
 void MoveCardRail(int y){
  int height=rows*Row-6,thumb=Math.Max(20,height*rows/entries.Count);
  first=Clamp((int)Math.Round((y-TopY-2-cardRailStart)*(double)(entries.Count-rows)/Math.Max(1,height-thumb)),0,entries.Count-rows);
  chosen=Clamp(chosen,first,Math.Min(entries.Count-1,first+rows-1));hot=-1;PaintCard();
 }
 void InitCard(){
  pane.MouseDown+=(s,e)=>{
   cardRailReleased=false;
   if(e.Button!=MouseButtons.Left||!CardRailHit(e.Location))return;
   int height=rows*Row-6,thumb=Math.Max(20,height*rows/entries.Count);
   int top=TopY+2+(int)((long)(height-thumb)*first/(entries.Count-rows));
   cardRailStart=e.Y>=top&&e.Y<top+thumb?e.Y-top:thumb/2;
   cardRailDragging=true;pane.Capture=true;MoveCardRail(e.Y);
  };
  pane.MouseUp+=(s,e)=>{if(cardRailDragging){MoveCardRail(e.Y);cardRailDragging=false;cardRailReleased=true;pane.Capture=false;}};
  pane.MouseCaptureChanged+=(s,e)=>{if(!pane.Capture)cardRailDragging=false;};

  pane.PreviewKeyDown+=(s,e)=>e.IsInputKey=true;
  pane.KeyDown+=CardKey;
  pane.MouseWheel+=(s,e)=>Wheel(e.Delta);
  pane.MouseMove+=(s,e)=>{
   if(cardRailDragging){MoveCardRail(e.Y);return;}
   int n=HitAt(e.Location);if(hot==n)return;
   hot=n;pane.Cursor=n<0?Cursors.Default:Cursors.Hand;
   tips.SetToolTip(pane,n>=header?entries[first+n-header].Name:null);PaintCard();
  };
  pane.MouseLeave+=(s,e)=>{hot=-1;if(folder!=null)PaintCard();};
  pane.MouseClick+=(s,e)=>{
   if(cardRailReleased||CardRailHit(e.Location)){cardRailReleased=false;return;}
   int n=HitAt(e.Location);if(n<0||folder==null)return;
   focusIndex=n;if(n>=header)chosen=first+n-header;
   if(e.Button==MouseButtons.Left)actions[n]();else PaintCard();
  };
  pane.Activated+=(s,e)=>{if(folder!=null)PaintCard();};
  pane.Deactivate+=(s,e)=>{if(folder!=null)PaintCard();};
  pane.FormClosing+=(s,e)=>{if(e.CloseReason==CloseReason.UserClosing){e.Cancel=true;Collapse();}};
 }
 static void Check(bool ok,string name){if(!ok)throw new Exception(name);}


 static IntPtr PackPoint(Point p){return (IntPtr)((p.Y<<16)|(p.X&65535));}
 void DragTest(Point a,Point b){
  SendMessage(pad.Handle,0x201,(IntPtr)1,PackPoint(a));
  SendMessage(pad.Handle,0x200,(IntPtr)1,PackPoint(b));Check(pressed&&dragging,"drag capture");
  SendMessage(pad.Handle,0x202,IntPtr.Zero,PackPoint(b));Check(!pressed&&!pad.Capture,"release");
 }
 void VerifyBoard(Bar a){
  var keep=a.Pins;int edge=a.Edge;
  var labels=new[]{"应用","工具","游戏","收藏"};
  a.Pins=Enumerable.Range(0,24).Select(i=>root+"test/示例空间/示例 "+(i+1)+".lnk").ToList();
  a.Groups=a.CollectGroups();for(int j=0;j<4;j++)a.Groups[j].Name=labels[j];
  a.Mode=1;a.Square=true;phase=1;
  for(int k=0;k<4;k++){
   a.Edge=k;Render();Check(queue.Count==4&&GroupKey(queue[0]),"grouped bar");
   var hit=AtSlot(.5);var pt=new Point(hit.Left+20,hit.Top+20);StartDrag(pt);ReleaseDrag(pt,false);
   Check(showBoard&&single==0&&cards.Count==1&&Screen.PrimaryScreen.WorkingArea.Contains(boardRect),"click pack");
   BoardScroll(cards[0].Location,-120);Check(scrolls[0]==1,"group scroll");ExitBoard();
   a.Mode=3;Render();Check(showBoard&&single<0&&Screen.PrimaryScreen.WorkingArea.Contains(boardRect)&&cards.Count==4,"all packs "+k);
   var prior=boardRect;var arrow=new Point(cards[1].Right-18,cards[1].Top+18);
   SendMessage(board.Handle,513,(IntPtr)1,PackPoint(arrow));SendMessage(board.Handle,514,IntPtr.Zero,PackPoint(arrow));
   Check(solo==1&&cards.Count==1&&boardRect==prior,"solo bounds");AnimateGroup();zoomStart-=120;BoardTick();
   SendMessage(board.Handle,514,IntPtr.Zero,PackPoint(new Point(prior.Width-30,25)));
   Check(solo==-1&&cards.Count==4&&prior==boardRect,"back");zoomStart-=120;BoardTick();
   var headerPoint=new Point(cards[0].X+25,cards[0].Y+15);
   SendMessage(board.Handle,513,(IntPtr)1,PackPoint(headerPoint));
   Check(holding==0,"capture header");holdSince-=400;BoardTick();
   Check(resizing,"long press");
   SendMessage(board.Handle,512,(IntPtr)1,PackPoint(new Point(headerPoint.X+53,headerPoint.Y)));
   SendMessage(board.Handle,514,IntPtr.Zero,PackPoint(headerPoint));
   Check(a.Groups[0].Size==3&&!board.Capture,"resize release");
   Check(Screen.PrimaryScreen.WorkingArea.Contains(boardRect),"board clamp");
   a.Groups[0].Size=2;CloseBoard();a.Mode=3;Render();Check(showBoard&&cards.Count==4&&boardRect.Width>=650&&Screen.PrimaryScreen.WorkingArea.Contains(boardRect),"large all edges");
   var savedCenter=a.PopupCenter;var savedStart=a.Start;
   a.PopupCenter=35;Render();var low=boardRect;a.Start=0;Render();Check(low==boardRect,"runtime trigger isolation");a.PopupCenter=65;Render();Check(a.Edge<2?boardRect.Left>low.Left:boardRect.Top>low.Top,"runtime popup axis");a.Start=savedStart;a.PopupCenter=savedCenter;Render();
   var start=BoardPosition(0);var mid=BoardPosition(.35);
   Check(!new Rectangle(start,boardRect.Size).IntersectsWith(Screen.PrimaryScreen.Bounds)&&mid!=start&&mid!=boardRect.Location&&BoardPosition(1)==boardRect.Location,"edge motion");
   phase=0;inward=true;last=Now;Animate(last+34);Check(phase>0&&phase<1,"slide frame");Animate(last+58);Check(phase==1,"slide duration");CloseBoard();a.Mode=1;
  }
  a.Mode=3;a.GridX=2;a.GridY=4;
  var originalPins=a.Pins;
  a.Pins=Enumerable.Range(0,64).Select(i=>root+"test/示例空间/示例 "+(i+1)+".lnk").ToList();
  a.Groups=Enumerable.Range(0,8).Select(i=>new Pack{Name="分组"+i,Paths=a.Pins.Skip(i*8).Take(8).ToList()}).ToList();
  a.Groups[4].Paths.AddRange(a.Groups[5].Paths.Take(4));a.Groups[5].Paths.RemoveRange(0,4);
  Render();pageIndex=1;DrawBoard();BoardScroll(cells[0].Location,-120);
  var beforeSolo=boardRect;var expandAt=new Point(cards[0].Right-16,cards[0].Top+18);
   SendMessage(board.Handle,512,IntPtr.Zero,PackPoint(expandAt));BoardTick();
   Check(hotArrow==0&&board.Cursor==Cursors.Hand,"arrow hover");
   int sample=boardImage.GetPixel(expandAt.X-8,expandAt.Y).ToArgb();
   SendMessage(board.Handle,513,(IntPtr)1,PackPoint(expandAt));BoardTick();
   Check(arrowDown==0&&sample!=boardImage.GetPixel(expandAt.X-8,expandAt.Y).ToArgb(),"pressed color");
   SendMessage(board.Handle,514,IntPtr.Zero,PackPoint(expandAt));
  Check(solo==4&&cells.Count==8&&boardRect==beforeSolo,"page two solo");Check(cells.All(r=>cards[0].Contains(r))&&Math.Abs(cells[0].Left+cells[1].Right-boardRect.Width)<=1&&hotArrow==-1,"centered solo");boardImage.Save(root+"test/center044.png",System.Drawing.Imaging.ImageFormat.Png);
  BoardScroll(cells[0].Location,-120);BoardScroll(cells[0].Location,-120);Check(scrolls[4]==2,"solo wheel");
  board.TestKey(Keys.Escape);Check(solo<0&&pageIndex==1&&scrolls[4]==1&&boardRect==beforeSolo,"page two escape");
  CloseBoard();a.Pins=originalPins;a.GridX=a.GridY=0;
  a.Mode=3;var three=a.Pins.Take(3).ToList();a.Pins.Clear();a.Groups.Clear();Render();Check(showBoard&&cards.Count==1&&cells.Count==0,"empty board");CloseBoard();a.Pins=three;Render();Check(cards.Count==1&&cells.Count==3&&boardRect.Width>=650&&boardRect.Height>=380,"large single");CloseBoard();
  a.GridX=2;a.GridY=1;Render();Check(cells.Count==2,"grid capacity");BoardScroll(cells[0].Location,-120);Check(cells.Count==1&&targets[0]==three[2],"grid overflow");CloseBoard();
  a.GridX=8;a.GridY=6;Render();Check(cells.Count==3&&Screen.PrimaryScreen.WorkingArea.Contains(boardRect),"grid max");CloseBoard();
  a.GridX=4;a.GridY=2;a.Edge=3;Dismiss();var boundary=Screen.PrimaryScreen.Bounds;var side=new Point(boundary.Right-1,boundary.Height/2);
  TickAt(new Point(side.X-100,side.Y),true);double began=Now;TickAt(side,true);
  Check(showBoard&&board.Visible,"large trigger");
    var times=new List<double>();var report=new List<string>();var realPoll=framePoll;
  for(int run=0;run<4;run++){
   bool baseline=run==0;
   phase=0;last=began=Now;inward=true;times.Clear();
   framePoll=delegate{if(phase>=1)return;TickAt(side,true);times.Add(Now-began);};
   using(var oldTimer=new Timer{Interval=10}){
    oldTimer.Tick+=(sender,eventArgs)=>framePoll();
    if(baseline)oldTimer.Start();else{testing=false;StartPulse();testing=true;}
    while(phase<1&&Now-began<500){MsgWaitForMultipleObjectsEx(0,IntPtr.Zero,12,0x4ff,4);Application.DoEvents();}
    StopPulse();oldTimer.Stop();
   }
   Check(phase==1,"pulse settle");
   report.Add((baseline?"timer ":"pulse ")+string.Join(", ",times.Select(t=>t.ToString("F1"))));
  }
  framePoll=realPoll;File.WriteAllLines(root+"test/pulse044.txt",report);
  Rect settled;GetWindowRect(board.Handle,out settled);Check(phase==1&&settled.L==boardRect.X&&settled.T==boardRect.Y,"large settled "+phase+" "+settled.L+","+settled.T+" vs "+boardRect+" time "+(Now-began));File.WriteAllText(root+"test/grid-timing028.txt",string.Join(", ",times.Select(t=>t.ToString("F1"))));
  var away=new Point(boundary.Left+16,boundary.Height/2);
  for(int n=0;n<12;n++){
   phase=1;leave=Now-300;last=Now-40;TickAt(away,true);Check(phase>0&&phase<1,"board retreat");
   last=Now-36;TickAt(side,true);Check(showBoard&&inward&&phase==1,"board reverse");
   leave=Now-300;last=Now-110;TickAt(away,true);Check(!Visible&&!showBoard,"board auto hidden");
   TickAt(side,true);Check(Visible&&showBoard&&board.Visible,"first sample immediately retriggers");
  }
  for(int repeat=0;repeat<12;repeat++){
   phase=1;PresentBoard();
   var closePoint=new Point(boardRect.Width-32,25);
   SendMessage(board.Handle,513,(IntPtr)1,PackPoint(closePoint));
   SendMessage(board.Handle,514,IntPtr.Zero,PackPoint(closePoint));
   Check(!Visible&&!showBoard&&!board.Visible,"close via X");
   TickAt(side,true);
   Check(showBoard&&Visible&&board.Visible,"direct reentry after X "+repeat);
  }
  ExitBoard();TickAt(side,true);Check(!Visible,"no reopen on close");
  TickAt(away,true);TickAt(side,true);Check(Visible&&showBoard,"reenter after explicit close");
  TickAt(side,false);TickAt(side,true);Check(!showBoard&&!board.Visible,"grid guard");blockedRetry=Now-1;TickAt(side,true);Check(showBoard&&board.Visible,"edge recovers after safety clears");Dismiss();a.GridX=a.GridY=0;
  a.Mode=3;a.Edge=0;Dismiss();var point=new Point(Screen.PrimaryScreen.Bounds.Width/2,0);
  TickAt(new Point(point.X,90),true);TickAt(point,true);Check(showBoard&&board.Visible&&!glass.Visible,"edge entry");
  TickAt(point,false);Check(!Visible&&!board.Visible&&!showBoard,"board fullscreen suppression");
  a.Mode=0;TickAt(new Point(point.X,90),true);TickAt(point,true);phase=1;
  a.Pins=keep;a.Mode=0;a.Groups.Clear();a.Edge=edge;a.Square=false;Render();
 }

 void VerifyScroll(Bar a){
  phase=1;inward=true;
  for(int edge=0;edge<4;edge++){
   a.Edge=edge;offset=0;Render();var initial=Bounds;var anchor=plus.Bounds;
   for(int j=0;j<11;j++)a.Pins.Add(Application.ExecutablePath);
   Render();Check(initial==Bounds&&anchor==plus.Bounds&&Limit==7,"fixed viewport");
   if(a.Square){var box=AtSlot(0);Check(ItemAt(new Point(box.Left+7,box.Top+7))==0&&ItemAt(box.Location)==-1,"rounded hit");}
   if(a.Straight){
    for(double j=0;j<=track.slots;j+=.25)Check(edge<2?AtSlot(j).Y==anchor.Y:AtSlot(j).X==anchor.X,"straight at fractional slot");
    if(edge==0)sheet.Save(root+"test/straight-044.png",System.Drawing.Imaging.ImageFormat.Png);
   }
   var p=PointToScreen(new Point(AtSlot(4).X+29,AtSlot(4).Y+29));
   var center=PointToScreen(new Point(AtSlot(2).X+29,AtSlot(2).Y+29));
   var back=PointToScreen(new Point(AtSlot(0).X+29,AtSlot(0).Y+29));
   double t=Now+1300;
   Advance(p,t);Advance(p,t+200);Check(position==0,"dwell");
   double prev=0;int crossed=0;
   for(int j=0;j<85;j++){
    Advance(p,t+450+j*16);
    Check(position>prev&&position-prev<.08,"seamless "+j);if((int)position>(int)prev)crossed++;prev=position;
   }
   Check(crossed>=2&&plus.Bounds==anchor,"multiple");
   for(int j=0;j<45;j++)Advance(center,t+1900+j*16);
   Check(position==Math.Round(position),"center snap");double old=position;
   Advance(back,t+2700);Advance(back,t+3200);Check(position<old,"left");
   a.AutoScroll=false;Render();PositionAt(0,Now);goal=0;
   var c=PointToClient(center);var gap=c;gap.Offset(edge<2?track.step/2:0,edge<2?0:track.step/2);
   Check(ItemAt(gap)<0,"gap");
   SendMessage(pad.Handle,0x20A,(IntPtr)(-30<<16),PackPoint(PointToScreen(gap)));
   Check(goal==.25,"precision");
   for(int j=0;j<3;j++)SendMessage(pad.Handle,0x20A,(IntPtr)(-30<<16),PackPoint(PointToScreen(gap)));
   for(int j=0;j<45;j++)Advance(center,t+3300+j*16);
   Check(position==1,"wheel");
   SendMessage(pad.Handle,0x20E,(IntPtr)(120<<16),PackPoint(center));Check(goal==2,"horizontal");
   var dest=c;dest.Offset(edge<2?-track.step:0,edge<2?0:-track.step);
   DragTest(c,dest);Check(position==2&&goal==2,"direct");
   DragTest(dest,c);Check(position==1,"reverse drag");
   var rail=new Point(Rail.Left+6,Rail.Top+6);var far=new Point(Rail.Right-6,Rail.Bottom-6);
   DragTest(rail,far);Check(position==Limit,"rail end");DragTest(far,rail);Check(position==0,"rail start");
   a.Sensitivity=5;Manual(-120);Check(goal==3,"speed");
   a.Sensitivity=3;a.AutoScroll=true;a.Pins.RemoveRange(1,11);offset=0;Render();
  }
  a.Edge=0;
 }
 void Test(){
  File.WriteAllText(root+"test/first044.txt","");timer.Stop();Prepare();Check(prepared!=null&&!prepared.Visible,"hidden warm settings");
  var probeBar=cfg.Bars[0];probeBar.Pins.Add("probe.lnk");Check(!prepared.Matches(cfg),"stale settings");probeBar.Pins.RemoveAt(probeBar.Pins.Count-1);Check(prepared.Matches(cfg),"settings identity");ForgetPrepared();
  testing=true;var until=Stopwatch.StartNew();while(waiting.Count>0&&until.ElapsedMilliseconds<4000){Application.DoEvents();System.Threading.Thread.Sleep(2);}Check(readyIcons.Count>0,"async icon warmup");VerifyFrost();VerifyGeometry();
  var r=Screen.PrimaryScreen.Bounds;var p=new Point(r.Width/2,0);
  var a=cfg.Bars.Single();
  Check(!Visible&&a.Size==30&&a.Hit(p,r)&&!a.Hit(new Point(0,0),r)&&!a.Hit(new Point(p.X,3),r),"default");
  for(int i=0;i<4;i++){a.Edge=i;Check(a.Hit(new[]{p,new Point(p.X,r.Height-1),new Point(0,r.Height/2),new Point(r.Width-1,r.Height/2)}[i],r),"edge");}
  a.Edge=0;
  Check(!Permit(3,true,false)&&!Permit(5,false,false)&&!Permit(5,true,true)&&Permit(5,true,false),"fullscreen");
  cfg.Save(root+"test/config.xml");Check(Config.Read(root+"test/config.xml").Bars.Single().Pins.Single()==a.Pins.Single(),"xml");
  var legacy=File.ReadAllText(root+"test/config.xml").Replace("<Straight>false</Straight>","").Replace("<Inset>0</Inset>","");
  File.WriteAllText(root+"test/legacy.xml",legacy);Check(Config.Read(root+"test/legacy.xml").Bars.Single().Inset==0&&!Config.Read(root+"test/legacy.xml").Bars.Single().Straight&&!legacy.Contains("<Inset>"),"legacy xml");
  TickAt(p,false);Check(!Visible,"block");
  TickAt(new Point(p.X,40),true);TickAt(p,true);Application.DoEvents();Check(Visible,"show");
  for(int i=0;i<4;i++){
   a.Edge=i;Render();Application.DoEvents();Check(Screen.PrimaryScreen.WorkingArea.Contains(Bounds),"placement");
  }
  a.Edge=0;
  foreach(bool sq in new[]{false,true}){a.Square=sq; a.Straight=false;VerifyScroll(a);a.Straight=true;VerifyScroll(a);}a.Straight=false;
  string demo=root+@"test\示例空间\设计工作室\灵感收藏";
  Directory.CreateDirectory(demo);
  foreach(string name in new[]{"产品设计","动态壁纸","图标素材","旅行摄影","界面原型","配色方案","项目归档","音效素材","字体收藏","阅读清单","插画参考","品牌手册"})
   Directory.CreateDirectory(Path.Combine(demo,name));
  string longName="关于桌面轮盘交互设计与液态玻璃材质的完整实验记录以及后续可用性改进计划与版本说明.txt";
  string sample=Path.Combine(demo,longName);if(!File.Exists(sample))File.WriteAllText(sample,"");
  a.Pins.Clear();a.Pins.Add(demo);a.Pins.Add(Application.ExecutablePath);a.Pins.Add(root+"test");phase=1;
  a.Pins.AddRange(Directory.GetDirectories(demo).Take(5));a.Edge=0;a.Size=30;offset=0;Render();PositionAt(1,Now);sheet.Save(root+"test/scroll-044.png",System.Drawing.Imaging.ImageFormat.Png);a.Pins.RemoveRange(3,5);offset=0;Render();
  var tile=tiles[0];var cp=new Point(tile.Left+tile.Width/2-Lane.Left,tile.Top+tile.Height/2-Lane.Top);
  Check(ItemAt(new Point(cp.X+Lane.Left,cp.Y+Lane.Top))==0&&queue[0]==demo,"safe test");
  SendMessage(pad.Handle,513,(IntPtr)1,PackPoint(cp));SendMessage(pad.Handle,514,IntPtr.Zero,PackPoint(cp));Check(folder==demo,"click folder");ClearCard();
  string longDir=Path.Combine(root+"test","创意素材与灵感案例长期收藏夹");Directory.CreateDirectory(longDir);
  a.Pins[2]=longDir;
  foreach(bool straight in new[]{false,true})foreach(int size in new[]{20,30,48})for(int edge=0;edge<4;edge++){
   a.Straight=straight;a.Size=size;a.Edge=edge;Render();
   Check(tags.Count==2&&tags.Keys.Any(k=>k.Name.Length>9),"captions");
   foreach(var pair in tags)Check(ClientRectangle.Contains(pair.Value)&&pair.Value.Bottom<pair.Key.Top&&!tiles.Values.Any(k=>k.Bounds.IntersectsWith(pair.Value))&&tags.Values.Count(t=>t.IntersectsWith(pair.Value))==1,"label "+size+" "+edge);
  }
  a.Straight=false;a.Size=30;TestAdd();TestSearch();VerifyBoard(a);a.Square=false;
  for(int side=0;side<4;side++){
   a.Edge=side;a.Inset=90;Render();Check(approach.Contains(Bounds),"bridge");
   Rect rw;GetWindowRect(glass.Handle,out rw);
   Check(new[]{rw.T,r.Height-rw.B,rw.L,r.Width-rw.R}[side]==(int)Math.Round(90*ScaleFactor()),"live gap "+side);
   Open(demo);StepCard(Now+200);Application.DoEvents();
   Rect native;GetWindowRect(pane.Handle,out native);Check(pane.Visible&&Rectangle.FromLTRB(native.L,native.T,native.R,native.B)==target&&Screen.PrimaryScreen.WorkingArea.Contains(target)&&!target.IntersectsWith(Bounds),"geometry "+progress+" "+native.T+" "+side+" "+pane.Visible+" "+pane.Bounds+" "+target+" "+Bounds);
   ClearCard();
  }
  a.Edge=0;a.Inset=0;Render();Open(demo);StepCard(Now+200);Application.DoEvents();
  Check(entries[0] is DirectoryInfo&&entries.Last().Name==longName,"order and long");
  Check(pane.ContainsFocus,"focus");
  pane.TestKey(Keys.Tab);Check(chosen==1,"tab");
  pane.TestWheel(-120);Check(first==3,"wheel");
  int railX=target.Width-16;int railY=TopY+8;
  SendMessage(pane.Handle,513,(IntPtr)1,PackPoint(new Point(railX,railY)));
  SendMessage(pane.Handle,512,(IntPtr)1,PackPoint(new Point(railX,TopY+rows*Row-8)));
  SendMessage(pane.Handle,514,IntPtr.Zero,PackPoint(new Point(railX,TopY+rows*Row-8)));
  Check(first>0&&!cardRailDragging&&!pane.Capture,"folder rail drag");
  pane.TestKey(Keys.End);Check(chosen==entries.Count-1&&first==entries.Count-rows,"end");
  pane.TestKey(Keys.Home);pane.TestKey(Keys.Down);Check(chosen==1&&first==0,"keys");
  var h=pane.Handle;
  pane.TestClick(hits[header+1]);Check(Directory.GetParent(folder).FullName==demo,"child");
  pane.TestClick(hits[header-2]);Check(folder==demo&&pane.Handle==h,"crumb");
  pane.TestKey(Keys.Enter);Check(Directory.GetParent(folder).FullName==demo,"enter");pane.TestKey(Keys.Back);Check(folder==demo,"up");
  pane.TestKey(Keys.Down);pane.TestMove(hits[header+3]);Application.DoEvents();
  Check(pane.Visible&&hot==header+3&&chosen==1,"hover");
  var all=Rectangle.Union(Bounds,target);
  using(var result=new Bitmap(all.Width,all.Height)){
   using(var g=Graphics.FromImage(result)){g.DrawImageUnscaled(sheet,Left-all.Left,Top-all.Top);g.DrawImageUnscaled(card,target.Left-all.Left,target.Top-all.Top);}
   result.Save(root+"test/folder-044.png",System.Drawing.Imaging.ImageFormat.Png);
  }
  pane.TestKey(Keys.Escape);StepCard(Now+60);Check(progress>0&&progress<1,"collapse");StepCard(Now+180);Check(folder==null&&!pane.Visible,"collapsed");
  Open(demo);TickAt(p,false);Check(!Visible&&!pane.Visible,"blocked");TickAt(new Point(p.X,40),true);TickAt(p,true);phase=1;inward=true;
  var outside=new Point(r.Width/2,r.Height-1);
  for(int n=0;n<20;n++){
   leave=Now-260;last=Now-65;TickAt(outside,true);Check(phase>0&&phase<1,"fade out");
   double mid=phase;last=Now-22;TickAt(p,true);Check(Visible&&phase>mid,"reverse");
   last=Now-250;TickAt(new Point(p.X,55),true);Rect actual;GetWindowRect(glass.Handle,out actual);Check(phase==1&&glass.Visible&&Rectangle.FromLTRB(actual.L,actual.T,actual.R,actual.B)==Bounds,"stable "+actual.T+" "+Bounds);
  }
  leave=Now-260;last=Now-200;TickAt(outside,true);
  Check(!Visible,"hide");TickAt(p,true);Check(Visible,"wheel immediate return");Dismiss();
  bar=a;bar.Pins.Add(Application.ExecutablePath);Render();
  sheet.Save(root+"test/lens.png",System.Drawing.Imaging.ImageFormat.Png);
  cfg.History.Add(new Use{Path="sample",Count=5});

  using(var closed=new Preferences(cfg,true)){closed.Show();Application.DoEvents();closed.VerifyClose();Check(!closed.Visible&&closed.Result==null,"custom close");}
  using(var cancel=new Preferences(cfg,true)){cancel.Show();Application.DoEvents();cancel.VerifyCancel();Check(!cancel.Visible&&cancel.Result==null&&cfg.Bars[0].Position==40,"cancelled");}
  phase=1;Show();Frame(Now);ClickPlus();addMenu.TestKey(Keys.Up);Check(menuFocus==3,"settings selected");addMenu.TestKey(Keys.Enter);
  Check(!busy&&!Visible&&!addMenu.Visible,"settings closed");
  entryProbe=true;for(int k=0;k<3;k++){if(k>0){prepared=new Preferences(cfg,true);prepared.Prime();}OpenFromTray(tray,EventArgs.Empty);Check(!busy&&editing==null,"tray reopen");}entryProbe=false;
  tray.ContextMenuStrip.Items[1].PerformClick();
  Check(IsDisposed,"exit");
 }
 static Exception threadError;
 [STAThread] static int Main(string[] args){
  if(args.Contains("--test-glass-motion")){try{Application.EnableVisualStyles();Preferences.CheckGlassMotion();return 0;}catch(Exception ex){Console.Error.WriteLine(ex);return 30;}}
  review=args.Contains("--review");bool test=args.Contains("--test");
  try{
   if(test){Application.SetUnhandledExceptionMode(UnhandledExceptionMode.CatchException);Application.ThreadException+=(sender,error)=>{threadError=error.Exception;File.WriteAllText(root+"test/thread-error-028.txt",error.Exception.ToString());Application.ExitThread();};}
   Application.EnableVisualStyles();
   if(test)Directory.CreateDirectory(root+"test");
   var app=new Dock(!test&&File.Exists(file)?Config.Read(file):Config.Fresh());
   if(test){Exception error=null; EventHandler once=null;once=delegate{Application.Idle-=once;try{app.Test();}catch(Exception ex){error=ex;app.Quit();}};Application.Idle+=once;Application.Run();if(threadError!=null)throw threadError;if(error!=null)throw new Exception("test failed",error);File.WriteAllText(root+"test/result.txt","PASS "+Screen.PrimaryScreen.Bounds+" scale "+ScaleFactor()+" refresh44 close-X-reentry12 atomic-show opaque-frame mode-migration chrome group-manager independent-position drag-cache immediate-reentry12 manual-close-guard glass-drag slider-ramp brand-icon grid-save grid-reopen grid-overflow slide-edges4 wallpaper-glass large-panel settings-visible group-click board4 hold-resize group-scroll square4 straight4 arc4 async-icons fade frost glass three-pages nine-picker theme-persistence thinrail-drag-keyboard folder-rail-drag popup-reopen12 continuous4 drag4 rail4 precision-wheel gap horizontal fixed-arc native-wheel manual auto dwell center-stop speed4 edges shortcut-search multi-select filter save plus4 hover keyboard outside escape layout center odd even cancel save legacy-xml live-gap4 simulated80 drag4 handles distance cancel numeric overlap tray modal resize prefs navigation scroll validation history captions sizes config defaults edges decisions show panel geometry focus hover long-name keys wheel child breadcrumb collapse fullscreen reverse hide exit");}
   else {app.StartWall();app.Schedule();if(args.Contains("--settings"))app.BeginInvoke(new Action(()=>{if(app.Safe())app.Edit();}));Application.Run();}
   return 0;
  }catch(Exception e){if(test)File.WriteAllText(root+"test/result.txt",e.ToString());else MessageBox.Show(e.Message,Title);return 1;}
 }
}
































































































