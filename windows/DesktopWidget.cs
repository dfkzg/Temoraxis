using System.Runtime.InteropServices;
using System.Text.Json;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.WinForms;

namespace Temoraxis;
sealed class WidgetPreferences {
 public bool Enabled {get;set;}
 public int X {get;set;}=int.MinValue;
 public int Y {get;set;}=int.MinValue;
 public int Width {get;set;}=360;
 public int Height {get;set;}=460;
}
static class DesktopLayer {
 delegate bool EnumProc(IntPtr window,IntPtr parameter);
 [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern IntPtr FindWindow(string className,string? title);
 [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern IntPtr FindWindowEx(IntPtr parent,IntPtr after,string className,string? title);
 [DllImport("user32.dll")] static extern bool EnumWindows(EnumProc callback,IntPtr parameter);
 [DllImport("user32.dll",SetLastError=true)] static extern IntPtr SetParent(IntPtr child,IntPtr parent);
 [DllImport("user32.dll")] internal static extern IntPtr GetParent(IntPtr window);
 [DllImport("user32.dll")] static extern bool IsWindow(IntPtr window);
 [DllImport("user32.dll")] static extern bool ScreenToClient(IntPtr window,ref Point point);
 [DllImport("user32.dll",SetLastError=true)] static extern bool SetWindowPos(IntPtr window,IntPtr after,int x,int y,int width,int height,uint flags);
 [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern IntPtr SendMessageTimeout(IntPtr window,uint message,IntPtr w,IntPtr l,uint flags,uint timeout,out IntPtr result);
 internal static IntPtr FindHost(){
  IntPtr host=IntPtr.Zero;
  EnumWindows((window,_)=>{var child=FindWindowEx(window,IntPtr.Zero,"SHELLDLL_DefView",null);if(child==IntPtr.Zero)return true;host=child;return false;},IntPtr.Zero);
  if(host!=IntPtr.Zero)return host;
  var progman=FindWindow("Progman",null);if(progman!=IntPtr.Zero)SendMessageTimeout(progman,0x052C,IntPtr.Zero,IntPtr.Zero,2,1000,out _);
  EnumWindows((window,_)=>{var child=FindWindowEx(window,IntPtr.Zero,"SHELLDLL_DefView",null);if(child==IntPtr.Zero)return true;host=child;return false;},IntPtr.Zero);
  return host;
 }
 internal static bool Attach(Form widget,Rectangle screenBounds,IntPtr testHost=default){
  var host=testHost!=IntPtr.Zero?testHost:FindHost();if(host==IntPtr.Zero||!IsWindow(host))return false;
  if(widget.TopLevel)widget.TopLevel=false;
  if(GetParent(widget.Handle)!=host){SetParent(widget.Handle,host);if(GetParent(widget.Handle)!=host)return false;}
  var point=screenBounds.Location;ScreenToClient(host,ref point);
  // HWND_TOP applies inside the desktop parent only, never above application windows.
  return SetWindowPos(widget.Handle,IntPtr.Zero,point.X,point.Y,screenBounds.Width,screenBounds.Height,0x0010|0x0040);
 }
}
sealed class DesktopWidget : Form {
 readonly WebView2 web=new(){Dock=DockStyle.Fill,DefaultBackgroundColor=Color.FromArgb(18,18,28)};
 readonly TaskCompletionSource<bool> ready=new();
 public Task<bool> Ready=>ready.Task;
 public Task<string> SmokeStorage()=>web.CoreWebView2.ExecuteScriptAsync("localStorage.getItem('windows_smoke')");
 readonly WidgetPreferences preferences;
 readonly Action save;
 Point dragStart,original;
 bool moving;
 public DesktopWidget(WidgetPreferences preferences,Action save,Action open,Action disable){
  this.preferences=preferences;this.save=save;Text="Temoraxis — рабочий стол";FormBorderStyle=FormBorderStyle.None;ShowInTaskbar=false;BackColor=Color.FromArgb(18,18,28);AutoScaleMode=AutoScaleMode.None;
  var header=new Panel{Dock=DockStyle.Top,Height=34,BackColor=Color.FromArgb(26,26,38)};
  var title=new Label{Text="⠿  Temoraxis · сегодня",Dock=DockStyle.Fill,TextAlign=ContentAlignment.MiddleLeft,ForeColor=Color.White,Cursor=Cursors.SizeAll};
  var close=new Button{Text="×",Dock=DockStyle.Right,Width=36,FlatStyle=FlatStyle.Flat,ForeColor=Color.White,AccessibleName="Убрать виджет"};close.Click+=(_,_)=>disable();
  var launch=new Button{Text="↗",Dock=DockStyle.Right,Width=36,FlatStyle=FlatStyle.Flat,ForeColor=Color.White,AccessibleName="Открыть планёр"};launch.Click+=(_,_)=>open();
  header.Controls.Add(title);header.Controls.Add(launch);header.Controls.Add(close);Controls.Add(web);Controls.Add(header);
  title.MouseDown+=(_,e)=>{if(e.Button!=MouseButtons.Left)return;moving=true;dragStart=Cursor.Position;original=new Point(preferences.X,preferences.Y);title.Capture=true;};
  title.MouseMove+=(_,_)=>{if(!moving)return;preferences.X=original.X+Cursor.Position.X-dragStart.X;preferences.Y=original.Y+Cursor.Position.Y-dragStart.Y;Attach();};
  title.MouseUp+=(_,_)=>{moving=false;title.Capture=false;Constrain();Attach();save();};
  var grip=new Label{Text="◢",Dock=DockStyle.Bottom,Height=18,TextAlign=ContentAlignment.MiddleRight,ForeColor=Color.Gray,Cursor=Cursors.SizeNWSE};Controls.Add(grip);grip.BringToFront();
  Point resizeStart=default;Size originalSize=default;bool resizing=false;
  grip.MouseDown+=(_,e)=>{if(e.Button!=MouseButtons.Left)return;resizing=true;resizeStart=Cursor.Position;originalSize=new Size(preferences.Width,preferences.Height);grip.Capture=true;};
  grip.MouseMove+=(_,_)=>{if(!resizing)return;preferences.Width=Math.Clamp(originalSize.Width+Cursor.Position.X-resizeStart.X,280,800);preferences.Height=Math.Clamp(originalSize.Height+Cursor.Position.Y-resizeStart.Y,260,1000);Attach();};
  grip.MouseUp+=(_,_)=>{resizing=false;grip.Capture=false;Constrain();Attach();save();};
  Constrain();
 }
 public void Constrain(){
  preferences.Width=Math.Clamp(preferences.Width,280,800);preferences.Height=Math.Clamp(preferences.Height,260,1000);
  var rect=new Rectangle(preferences.X,preferences.Y,preferences.Width,preferences.Height);
  var screen=Screen.AllScreens.FirstOrDefault(s=>Rectangle.Intersect(s.WorkingArea,rect).Width>=100&&Rectangle.Intersect(s.WorkingArea,rect).Height>=60)??Screen.PrimaryScreen!;
  var area=screen.WorkingArea;preferences.Width=Math.Min(preferences.Width,area.Width);preferences.Height=Math.Min(preferences.Height,area.Height);
  preferences.X=preferences.X==int.MinValue?area.Right-preferences.Width-24:Math.Clamp(preferences.X,area.Left,area.Right-preferences.Width);
  preferences.Y=preferences.Y==int.MinValue?area.Top+32:Math.Clamp(preferences.Y,area.Top,area.Bottom-preferences.Height);
 }
 public bool Attach(IntPtr testHost=default)=>DesktopLayer.Attach(this,new Rectangle(preferences.X,preferences.Y,preferences.Width,preferences.Height),testHost);
 public async Task Initialize(CoreWebView2Environment environment,string assets,Action<string,string?> openTask){
  await web.EnsureCoreWebView2Async(environment);var core=web.CoreWebView2;
  core.SetVirtualHostNameToFolderMapping("temoraxis.example",assets,CoreWebView2HostResourceAccessKind.DenyCors);
  core.Settings.AreHostObjectsAllowed=false;core.Settings.IsStatusBarEnabled=false;
  core.NavigationStarting+=(_,e)=>{if(e.Uri!="https://temoraxis.example/desktop-widget.html")e.Cancel=true;};
  core.NewWindowRequested+=(_,e)=>e.Handled=true;
  core.PermissionRequested+=(_,e)=>e.State=CoreWebView2PermissionState.Deny;
  core.WebMessageReceived+=(_,e)=>{if(e.Source!="https://temoraxis.example/desktop-widget.html")return;try{using var doc=JsonDocument.Parse(e.WebMessageAsJson);var root=doc.RootElement;if(root.GetProperty("type").GetString()=="widget.open"){var id=root.GetProperty("id").GetString();var date=root.GetProperty("date").GetString();if(id?.Length<=200&&date?.Length==10)openTask(id,date);}}catch(JsonException){}catch(KeyNotFoundException){}catch(InvalidOperationException){}};
  core.NavigationCompleted+=(_,e)=>ready.TrySetResult(e.IsSuccess);
  core.Navigate("https://temoraxis.example/desktop-widget.html");
 }
}
