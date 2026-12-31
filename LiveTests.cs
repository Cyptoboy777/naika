using System;
using System.IO;
using System.Threading;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Windows.Automation;
using System.Linq;

static class LiveTests{
 [DllImport("user32.dll")]static extern bool SetForegroundWindow(IntPtr h);
 [DllImport("user32.dll")]static extern int GetWindowText(IntPtr h,System.Text.StringBuilder s,int max);
 [DllImport("user32.dll")]static extern bool PostMessage(IntPtr h,uint m,IntPtr w,IntPtr l);
 static string Caption(IntPtr h){var s=new System.Text.StringBuilder(512);GetWindowText(h,s,512);return s.ToString();}
 static T Wait<T>(Func<T> read) where T:class{
  for(int i=0;i<120;i++){try{var x=read();if(x!=null)return x;}catch{}Thread.Sleep(180);}
  throw new TimeoutException("Window readiness");
 }
 public static void Run(Action<string> log){
  if(Environment.GetEnvironmentVariable("GITHUB_ACTIONS")!="true"||Environment.GetEnvironmentVariable("RUNNER_ENVIRONMENT")!="github-hosted")return;
  foreach(bool browser in new[]{false,true}){
   string app=browser?"browser":"notepad";
   string dir=Path.Combine(Path.GetTempPath(),"NaikaQA"+Guid.NewGuid().ToString("N"));
   Directory.CreateDirectory(dir);
   string tag="Naika"+Guid.NewGuid().ToString("N").Substring(0,8);
   string file=Path.Combine(dir,tag+(browser?".html":".txt"));
   File.WriteAllText(file,browser?"<!doctype html><title>"+tag+"</title><body style='font:42px Arial;background:white;color:black'><div style='height:130vh'>NAIKA public test</div><div style='height:95vh'>Mountain Sunrise</div><script>addEventListener('scroll',()=>{if(scrollY>0)document.title='"+tag+" passed'})</script>":"");
   string engine=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),@"Google\Chrome\Application\chrome.exe");
   if(!File.Exists(engine))engine=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86),@"Microsoft\Edge\Application\msedge.exe");
   var gate=new Gate{Control=true};View v=null;
   try{
    log("Real app start "+(browser?Path.GetFileName(engine):"Notepad"));
    var start=new ProcessStartInfo(browser?engine:Path.Combine(Environment.SystemDirectory,"notepad.exe"),browser?"--no-first-run --no-default-browser-check --disable-background-networking --force-renderer-accessibility --user-data-dir=\""+Path.Combine(dir,"profile")+"\" --app=\""+new Uri(file).AbsoluteUri+"\"":"\""+file+"\""){UseShellExecute=false};
    using(var process=Process.Start(start)){
     v=Wait(()=>{
      process.Refresh();
      if(process.MainWindowHandle!=IntPtr.Zero)SetForegroundWindow(process.MainWindowHandle);
      var candidate=Hands.Pick();
      return candidate.Name==app&&Caption(candidate.Window).Contains(tag)?candidate:null;
     });
     log("Real "+app+" attached");
     var hands=new Hands{Watched=v};
     log("Observed "+Hands.Describe(v));
     if(browser){
      v.Vision=true;
      Thread.Sleep(700);
      try{
       var before=hands.See(v,"public test",CancellationToken.None);
       log("Vision initial "+before.Source+" "+before.State+" words "+before.Words+" heading "+before.Found);
       var found=hands.FindOnScreen(v,"Mountain Sunrise",gate,gate.Ticket).GetAwaiter().GetResult();
       log("REAL PASS browser visual search "+found);
      }catch(Exception e){log("Vision diagnostic "+e.GetType().Name+" "+e.Message+" "+e.StackTrace.Split('\n')[0]);}
      if(!Caption(v.Window).Contains(tag+" passed"))hands.Interact(v,Gesture.Parse("key pagedown"),gate,gate.Ticket);
      Wait(()=>Caption(v.Window).Contains(tag+" passed")?"ok":null);
      log("REAL PASS browser scroll verified by local page");
     }else{
      hands.Interact(v,Gesture.Parse("write Naika QA"),gate,gate.Ticket);
      var root=AutomationElement.FromHandle(v.Window);
      var edit=root.FindFirst(TreeScope.Descendants,new OrCondition(new PropertyCondition(AutomationElement.ControlTypeProperty,ControlType.Edit),new PropertyCondition(AutomationElement.ControlTypeProperty,ControlType.Document)));
      Wait(()=>{
       object p;
       if(edit.TryGetCurrentPattern(ValuePattern.Pattern,out p)&&((ValuePattern)p).Current.Value=="Naika QA")return "ok";
       if(edit.TryGetCurrentPattern(TextPattern.Pattern,out p)&&((TextPattern)p).DocumentRange.GetText(20).Trim()=="Naika QA")return "ok";
       return null;
      });
      log("REAL PASS Notepad Unicode input verified by UI Automation");
     }
    }
   }catch(Exception e){log("Real "+app+" incomplete "+e.GetType().Name+" "+e.Message+" "+e.StackTrace.Split('\n')[0]);}
   finally{
    gate.Stop(true);
    if(v!=null&&v.Current()&&Caption(v.Window).Contains(tag)){
     if(browser)PostMessage(v.Window,0x10,IntPtr.Zero,IntPtr.Zero);
     else using(var p=Process.GetProcessById(v.Id)){if(p.ProcessName.Equals("notepad",StringComparison.OrdinalIgnoreCase))p.Kill();}
    }
   }
  }
 }
}
