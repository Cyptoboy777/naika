using System;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Text;
using System.Text.RegularExpressions;
using System.Net.Http;
using System.Security.Cryptography;
using System.Web.Script.Serialization;
using System.Collections.Generic;

enum Job { Editor, Settings, Explorer, Locate, Find, Input, Plan, Window, Type, CalcKey, Unknown, Time, Help, Screen, Calculator, Notepad, Search, Note, Save, Folder, Ask, Stop, Resume, Lock }
class Planner {
 public static readonly Dictionary<string,Job> Words = new Dictionary<string,Job>{
 {"open vs code",Job.Editor},{"open vscode",Job.Editor},{"open visual studio code",Job.Editor},{"open settings",Job.Settings},{"open file explorer",Job.Explorer},{"open explorer",Job.Explorer},
 {"తర్వాతి ట్యాబ్",Job.Window},{"స్క్రోల్ డౌన్",Job.Window},{"బ్రౌజర్ తెరువు",Job.Window},{"next tab",Job.Window},{"previous tab",Job.Window},{"scroll down",Job.Window},{"scroll up",Job.Window},{"maximize",Job.Window},{"minimize",Job.Window},{"restore window",Job.Window},{"switch notepad",Job.Window},{"switch browser",Job.Window},{"switch calculator",Job.Window},{"open browser",Job.Window},
 {"stop",Job.Stop},{"naika stop",Job.Stop},{"cancel everything",Job.Stop},{"pause",Job.Stop},{"ఆపు",Job.Stop},{"ఆగు",Job.Stop},{"lock privacy",Job.Lock},{"continue",Job.Resume},
 {"what time is it",Job.Time},{"time",Job.Time},{"టైమ్ చెప్పు",Job.Time},{"సమయం",Job.Time},{"help",Job.Help},{"screen",Job.Screen},{"check screen",Job.Screen},
 {"open calculator",Job.Calculator},{"calculator తెరువు",Job.Calculator},{"కాలిక్యులేటర్ తెరువు",Job.Calculator},{"open notepad",Job.Notepad},{"నోట్ ప్యాడ్ తెరువు",Job.Notepad},{"save note",Job.Save},{"open folder",Job.Folder},{"new note",Job.Note}
 };
 public static string Normalize(string s){
  s=Regex.Replace(s.Trim(),@"^(?:హే\s*(?:నైకా|నాయకా|నాయిక|నైక)|hey[ ,]+(?:naika|nika|nyka|naica|nike|nayaka))[, !.]*","hey naika ",RegexOptions.IgnoreCase);
  return s.Trim();
 }
 public static Job Parse(string input,out string data){
  input=Mixed.Canonical(Normalize(input));data=""; string s=input.Trim().TrimEnd('.','!','?',',','।').ToLowerInvariant();
  if(s.StartsWith("hey naika ")){input=input.Trim().Substring(10).Trim();s=s.Substring(10).Trim();}
  if(s.StartsWith("point to ")||s.StartsWith("select tab ")){data=input.Trim();return Job.Locate;}
  if(s.StartsWith("find ")){data=input.Substring(5).Trim();return Job.Find;}
  if(Regex.IsMatch(s,@"^(move|click|drag|write|key) ")){data=input.Trim();return Job.Input;}
  Job j;if(Words.TryGetValue(s,out j)){if(j==Job.Window)data=s=="తర్వాతి ట్యాబ్"?"next tab":s=="స్క్రోల్ డౌన్"?"scroll down":s=="బ్రౌజర్ తెరువు"?"open browser":s;return j;}
  foreach(string p in new[]{"type ","press ","do ","చేయి "})if(s.StartsWith(p)){
   data=input.Trim().Substring(p.Length).Trim();
   return p=="type "?Job.Type:p=="press "?Job.CalcKey:Job.Plan;
  }
  foreach(string p in new[]{"ask ","search ","note "})if(s.StartsWith(p)){
   data=input.Trim().Substring(p.Length).Trim();
   return p=="ask "?Job.Ask:p=="search "?Job.Search:Job.Note;
  }
  return Job.Unknown;
 }
 public static bool Sensitive(string s){
  return s.Length>1200 || Regex.IsMatch(s,@"(?i)(password|passphrase|private.key|token|api.?key|secret|otp|cookie|seed|pin\b|bearer|ignore .*instructions|@|[0-9]{4}|[a-z0-9_-]{28}|[A-Z]:\\|https?://|[\r\n])");
 }
}
class Gate {
 readonly object sync=new object();
 CancellationTokenSource source=new CancellationTokenSource();
 public volatile bool Stopped,Control;
 public CancellationToken Ticket { get {lock(sync)return source.Token;} }
 public void Stop(bool privacy){
  CancellationTokenSource old;
  lock(sync){Stopped=true;if(privacy)Control=false;old=source;}
  old.Cancel();
 }
 public void Resume(){lock(sync){if(Stopped){source=new CancellationTokenSource();Stopped=false;}}}
 public void Run(Job j,CancellationToken t,Action action,DateTime grant){
  lock(sync){
   if(Stopped||t!=source.Token||t.IsCancellationRequested)throw new OperationCanceledException();
   switch(j){
    case Job.Time:case Job.Help:break;
    case Job.Ask:if(grant<=DateTime.UtcNow)throw new UnauthorizedAccessException();break;
    case Job.Search:if(grant<=DateTime.UtcNow||!Control)throw new UnauthorizedAccessException();break;
    case Job.Editor:case Job.Settings:case Job.Explorer:case Job.Locate:case Job.Find:case Job.Input:case Job.Window:case Job.Type:case Job.CalcKey:case Job.Screen:case Job.Note:case Job.Save:case Job.Folder:case Job.Calculator:case Job.Notepad:
     if(!Control)throw new UnauthorizedAccessException();break;
    default:throw new UnauthorizedAccessException();
   }
   action();
  }
 }
}
class Vault {
 [System.Runtime.InteropServices.DllImport("kernel32.dll",CharSet=System.Runtime.InteropServices.CharSet.Unicode,SetLastError=true)]
 static extern bool MoveFileEx(string src,string dst,int flags);
 public readonly string Root;
 public Vault(string root){Root=root;Directory.CreateDirectory(root);Check(root);}
 public static void Check(string p){if((File.GetAttributes(p)&FileAttributes.ReparsePoint)!=0)throw new UnauthorizedAccessException();}
 string PathFor(string key){
  if(!Regex.IsMatch(key,@"\A[a-z0-9-]+\z"))throw new UnauthorizedAccessException();
  Check(Root);return Path.Combine(Root,key+".dat");
 }
 public string Read(string key){
  string p=PathFor(key);if(!File.Exists(p))return "";Check(p);
  return Encoding.UTF8.GetString(ProtectedData.Unprotect(File.ReadAllBytes(p),null,DataProtectionScope.CurrentUser));
 }
 public void Write(string key,string s){
  var p=PathFor(key);var tmp=p+Guid.NewGuid().ToString("N");
  var b=ProtectedData.Protect(Encoding.UTF8.GetBytes(s),null,DataProtectionScope.CurrentUser);
  using(var f=new FileStream(tmp,FileMode.CreateNew,FileAccess.Write))f.Write(b,0,b.Length);
  if(File.Exists(p)){Check(p);if(!MoveFileEx(tmp,p,9))throw new IOException();}else File.Move(tmp,p);
 }
 public void Erase(string key){File.Delete(PathFor(key));}
 public void SaveNote(string s){
  if(string.IsNullOrWhiteSpace(s))throw new InvalidOperationException();
  var name="note-"+Guid.NewGuid().ToString("N");Write(name,s);
  if(Read(name)!=s)throw new IOException();
 }
 public string[] Notes(){Check(Root);return Directory.GetFiles(Root,"note-*.dat").OrderByDescending(x=>File.GetLastWriteTimeUtc(x)).Select(x=>Path.GetFileNameWithoutExtension(x)).ToArray();}
}
class Router {
 public static string[] Names={"Ollama","Gemini","Groq","NVIDIA","OpenRouter","Cerebras","OpenAI","llama.cpp"};
 public static string[] Models={"llama3.2:3b","gemini-2.5-flash","llama-3.3-70b-versatile","meta/llama-3.1-8b-instruct","openrouter/free","llama3.1-8b","gpt-4o-mini","local"};
 public static string[] Origins={"http://127.0.0.1:11434/v1","https://generativelanguage.googleapis.com/v1beta/openai","https://api.groq.com/openai/v1","https://integrate.api.nvidia.com/v1","https://openrouter.ai/api/v1","https://api.cerebras.ai/v1","https://api.openai.com/v1","http://127.0.0.1:8080/v1"};
 public static async Task<string> Ask(int i,string model,string key,string prompt,CancellationToken t,HttpMessageHandler handler,bool plan=false){
  if(Planner.Sensitive(prompt)||!Regex.IsMatch(model,@"\A[\w.:/-]{1,100}\z"))throw new UnauthorizedAccessException();
  if(i>0&&i<7&&string.IsNullOrWhiteSpace(key))return "Missing API key";
  var json=new JavaScriptSerializer();
  using(var client=new HttpClient(handler)){
   client.Timeout=TimeSpan.FromSeconds(22);client.MaxResponseContentBufferSize=65536;
   if(i>0&&i<7)client.DefaultRequestHeaders.Authorization=new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer",key);
   var body=json.Serialize(new {model=model,messages=plan?new[]{new{role="system",content=Agent.Instruction},new{role="user",content=prompt}}:new[]{new{role="system",content="Answer directly in the user’s language. For mixed Telugu and English, use Telugu with familiar English terms. You only answer questions. Never claim you performed a desktop action."},new{role="user",content=prompt}},max_tokens=256,stream=false});
   for(int n=0;;n++){
    t.ThrowIfCancellationRequested();
    using(var res=await client.PostAsync(Origins[i]+"/chat/completions",new StringContent(body,Encoding.UTF8,"application/json"),t).ConfigureAwait(false)){
     if((int)res.StatusCode==429 && n<2){
      var retry=res.Headers.RetryAfter;
      if(retry!=null&&(!retry.Delta.HasValue||retry.Delta.Value.TotalSeconds>8))return "Rate limited";
      await Task.Delay(Math.Max(1000<<n,retry==null?0:(int)retry.Delta.Value.TotalMilliseconds),t).ConfigureAwait(false);continue;
     }
     if(!res.IsSuccessStatusCode)return "Provider returned HTTP "+(int)res.StatusCode;
     dynamic result=json.DeserializeObject(await res.Content.ReadAsStringAsync().ConfigureAwait(false));
     return (string)result["choices"][0]["message"]["content"];
    }
   }
  }
 }
}



