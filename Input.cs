using System;
using System.Linq;
using System.Drawing;
using System.Threading;
using System.Threading.Tasks;
using System.Runtime.InteropServices;
using System.Windows.Automation;
using System.Text.RegularExpressions;

class Gesture {
 public string Verb,Arg;
 public int[] Coords;
 public static readonly string[] Keys={"left","right","up","down","home","end","pageup","pagedown","ctrl+a","ctrl+tab","ctrl+shift+tab","shift+left","shift+right"};
 public static Gesture Parse(string s){
  var fields=s.Trim().Split(new[]{' '},StringSplitOptions.RemoveEmptyEntries);
  var g=new Gesture{Verb=fields[0].ToLowerInvariant(),Arg=s.Substring(fields[0].Length).Trim()};
  if(g.Verb=="write"){
   if(g.Arg.Length==0||g.Arg.Length>250||Planner.Sensitive(g.Arg)||Regex.IsMatch(g.Arg,@"[\p{Cc}\p{Cf}]"))throw new FormatException();
  }else if(g.Verb=="key"){
   g.Arg=g.Arg.ToLowerInvariant();if(!Keys.Contains(g.Arg))throw new FormatException();
  }else{
   if(!new[]{"move","click","drag"}.Contains(g.Verb)||fields.Length!=(g.Verb=="drag"?5:3))throw new FormatException();
   g.Coords=fields.Skip(1).Select(x=>{if(!Regex.IsMatch(x,@"^[1-9][0-9]?$"))throw new FormatException();return int.Parse(x);}).ToArray();
  }
  return g;
 }
 public bool Allowed(string app){
  if(Verb=="write")return app=="notepad";
  if(Verb=="key")return app=="app"?new[]{"pageup","pagedown","up","down","left","right","home","end"}.Contains(Arg):app=="browser"?new[]{"ctrl+tab","ctrl+shift+tab","pageup","pagedown"}.Contains(Arg):app=="notepad"&&!Arg.Contains("tab");
  if(Verb=="move")return true;
  if(app=="calculator")return Verb=="click";
  return app=="paint"||app=="notepad";
 }
}
partial class Hands{
 [StructLayout(LayoutKind.Sequential)]struct Rect{public int left,top,right,bottom;}
 [StructLayout(LayoutKind.Sequential)]struct Mouse{public int x,y;public uint data,flags,time;public UIntPtr extra;}
 [StructLayout(LayoutKind.Sequential)]struct Key{public ushort code,scan;public uint flags,time;public UIntPtr extra;}
 [StructLayout(LayoutKind.Explicit)]struct Data{[FieldOffset(0)]public Mouse mouse;[FieldOffset(0)]public Key key;}
 [StructLayout(LayoutKind.Sequential)]struct Input{public uint type;public Data data;}
 [DllImport("user32.dll")]static extern uint SendInput(uint n,Input[] events,int size);
 [DllImport("user32.dll")]static extern bool GetClientRect(IntPtr h,out Rect r);
 [DllImport("user32.dll")]static extern bool ClientToScreen(IntPtr h,ref Point p);
 [DllImport("user32.dll")]static extern bool GetCursorPos(out Point p);
 [DllImport("user32.dll")]static extern bool SetCursorPos(int x,int y);
 [DllImport("user32.dll")]static extern IntPtr WindowFromPoint(Point p);
 [DllImport("user32.dll")]static extern IntPtr GetAncestor(IntPtr h,uint flag);
 [DllImport("user32.dll")]static extern short GetAsyncKeyState(int key);
 static readonly int size=Marshal.SizeOf(typeof(Input));
 static Input M(uint flags){return new Input{data=new Data{mouse=new Mouse{flags=flags}}};}
 static Input K(ushort code,bool up,bool unicode){
  return new Input{type=1,data=new Data{key=new Key{code=unicode?(ushort)0:code,scan=unicode?code:(ushort)0,flags=(up?2u:0u)|(unicode?4u:0u)}}};
 }
 static void Emit(params Input[] values){
  if(SendInput((uint)values.Length,values,size)!=values.Length)throw new InvalidOperationException("Input rejected");
 }
 static void SafeTarget(View v){
  if(!v.Current()||GetForegroundWindow()!=v.Window||IsIconic(v.Window))throw new UnauthorizedAccessException();
  foreach(int k in new[]{16,17,18,91,92,2})if(GetAsyncKeyState(k)<0)throw new UnauthorizedAccessException();
 }
 static Point Location(View v,int x,int y){
  Rect r;if(!GetClientRect(v.Window,out r))throw new InvalidOperationException();
  Point p=new Point(r.right*x/100,r.bottom*y/100);
  if(!ClientToScreen(v.Window,ref p)||GetAncestor(WindowFromPoint(p),2)!=v.Window)throw new UnauthorizedAccessException();
  return p;
 }
 static bool Editor(AutomationElement el){
  return (el.Current.ControlType==ControlType.Edit||el.Current.ControlType==ControlType.Document)&&(el.Current.ClassName=="Edit"||Regex.IsMatch(el.Current.ClassName,@"^(?:WindowsForms\d+\.)?RichEdit",RegexOptions.IgnoreCase));
 }
 static void CheckArea(View v,Point p){
  var el=AutomationElement.FromPoint(new System.Windows.Point(p.X,p.Y));
  if(el==null||el.Current.ProcessId!=v.Id||el.Current.IsPassword||!el.Current.IsEnabled)throw new UnauthorizedAccessException();
  if(v.Name=="calculator"&&el.Current.ControlType==ControlType.Button&&Regex.IsMatch(el.Current.AutomationId,@"^(num[0-9]|plus|minus|multiply|divide|equal|clear|decimalSeparator)Button$"))return;
  if(v.Name=="notepad"&&Editor(el))return;
  if(v.Name=="paint"&&(el.Current.ClassName=="MSPaintView"||el.Current.AutomationId=="Canvas"))return;
  throw new UnauthorizedAccessException("Unsupported editor or canvas");
 }
 static AutomationElement Focus(View v){
  var el=AutomationElement.FocusedElement;
  if(el==null||el.Current.IsPassword||!el.Current.IsEnabled||el.Current.ProcessId!=v.Id||v.Name=="notepad"&&!Editor(el))throw new UnauthorizedAccessException();
  return el;
 }
 static void Chord(string arg){
  bool ctrl=arg.Contains("ctrl+"),shift=arg.Contains("shift+");
  int index=Array.IndexOf(new[]{"left","right","up","down","home","end","pageup","pagedown","a","tab"},arg.Split('+').Last());
  ushort k=new ushort[]{37,39,38,40,36,35,33,34,65,9}[index];
  var seq=new System.Collections.Generic.List<Input>();
  if(ctrl)seq.Add(K(17,false,false));if(shift)seq.Add(K(16,false,false));
  seq.Add(K(k,false,false));seq.Add(K(k,true,false));
  if(shift)seq.Add(K(16,true,false));if(ctrl)seq.Add(K(17,true,false));
  try{Emit(seq.ToArray());}catch{SendInput(1,new[]{K(k,true,false)},size);if(ctrl)SendInput(1,new[]{K(17,true,false)},size);if(shift)SendInput(1,new[]{K(16,true,false)},size);throw;}
 }
 public string Interact(View v,Gesture g,Gate gate,CancellationToken t){
  if(v==null||Watched!=v||!g.Allowed(v.Name))throw new UnauthorizedAccessException();
  Action<Action> send=op=>gate.Run(Job.Input,t,()=>{if(v!=Watched)throw new UnauthorizedAccessException();SafeTarget(v);op();},DateTime.MinValue);
  t.ThrowIfCancellationRequested();SafeTarget(v);
  if(GetAsyncKeyState(1)<0)throw new UnauthorizedAccessException();
  if(g.Verb=="key"||g.Verb=="write"){
   var field=Focus(v);
   if(g.Verb=="key"){send(()=>Chord(g.Arg));return "Shortcut sent";}
   foreach(char c in g.Arg){
    t.ThrowIfCancellationRequested();
    if(GetAsyncKeyState(1)<0||!Automation.Compare(field,Focus(v)))throw new UnauthorizedAccessException();
    send(()=>Emit(K(c,false,true),K(c,true,true)));t.WaitHandle.WaitOne(18);
   }
   return "Text input sent";
  }
  int[] xy=g.Coords;Point start=Location(v,xy[0],xy[1]),end=start;
  if(g.Verb=="drag"){end=Location(v,xy[2],xy[3]);CheckArea(v,end);}
  if(g.Verb!="move")CheckArea(v,start);
  send(()=>{if(!SetCursorPos(start.X,start.Y))throw new InvalidOperationException();});
  if(g.Verb=="move")return "Pointer moved";
  bool held=false;
  try{
   CheckArea(v,start);
   send(()=>{
    Point at;if(!GetCursorPos(out at)||at!=start||GetAncestor(WindowFromPoint(start),2)!=v.Window)throw new UnauthorizedAccessException();
    held=true;Emit(M(2));
   });
   if(g.Verb=="drag"){
    Point last=start;
    for(int i=1;i<=24;i++){
     t.ThrowIfCancellationRequested();
     Point p=new Point(start.X+(end.X-start.X)*i/24,start.Y+(end.Y-start.Y)*i/24);
     send(()=>{
      Point at;if(!GetCursorPos(out at)||at!=last||GetAncestor(WindowFromPoint(p),2)!=v.Window)throw new UnauthorizedAccessException();
      if(!SetCursorPos(p.X,p.Y))throw new InvalidOperationException();
     });
     last=p;t.WaitHandle.WaitOne(14);
    }
   }
  }finally{if(held)Emit(M(4));}
  return g.Verb=="click"?"Click sent":"Drag sent";
 }
}
partial class App{
 async Task<string> ApplyInput(Step s,CancellationToken t){
  View v=hands.Watched;var g=Gesture.Parse(s.Value);
  if(v==null||!g.Allowed(v.Name)||!v.Current())throw new UnauthorizedAccessException();
  if(hands.Watched!=null&&GetForegroundForApp()!=v.Window){
   for(int i=4;i>0&&GetForegroundForApp()!=v.Window;i--){state.Text="Focus watched "+v.Name+" • "+i;await Task.Delay(1000,t);}
  }
  return await Task.Run(()=>hands.Interact(v,g,gate,t),t);
 }
 [DllImport("user32.dll",EntryPoint="GetForegroundWindow")]static extern IntPtr GetForegroundForApp();
}
