using System;
using System.Text.RegularExpressions;
using System.Collections.Generic;

static class Mixed {
 public static string Canonical(string text){
  string s=Regex.Replace(text.Trim().ToLowerInvariant(),@"[\s,!?।.]+"," ").Trim();
  if(s.Length>160)return text;
  string wake="";
  if(s.StartsWith("hey naika ")){wake="hey naika ";s=s.Substring(10);}
  if(Regex.IsMatch(s,@"^(?:type|write|ask|note|do|search|press|find|choose|click|key|drag|move) "))return text;
  s=Regex.Replace(s,@"^(?:(?:please|plz|naika|నైకా|నాకు|నాకోసం|ఒకసారి|oka sari|okasari|naku|naaku|konchem|కొంచెం) +)+","");
  s=Regex.Replace(s,@" +(?:please|plz|ఒకసారి|ప్లీజ్|కాస్త|రా|andi|అండి)$","");
  s=Regex.Replace(s,@"(?:\s+|^)(?:చెయ్యి|చేయి|చెయ్|చేయండి|చెయ్యండి|chey|cheyi|cheyyi|cheyandi|cheyyandi|chaiye|cheye|chayi|cheyya|chei|cheyee|chay|chesey|cheyseyi|చేసేయ్|చేసి పెట్టు|చేసేయండి|chesi pettu|cheseyandi|chesei|చేయ్)$","").Trim();
  s=Regex.Replace(s,@"\b(?:open|ఓపెన్|ఓపెను|తెరువు|తెరవండి|theruvu|teruvu|teravandi|start|launch)\b","open");
  s=Regex.Replace(s,@"(?:నోట్\s*ప్యాడ్|నోట్ప్యాడ్|నోట్ పాడ్|note\s*pad|notepad)","notepad");
  s=Regex.Replace(s,@"(?:కాలిక్యులేటర్|క్యాలిక్యులేటర్|కాల్క్యులేటర్|క్యాల్కులేటర్|క్యాల్క్యులేటర్|calculator)","calculator");
  s=Regex.Replace(s,@"(?:google chrome|chrome|క్రోమ్|బ్రౌజర్|browser)","browser");
  s=Regex.Replace(s,@"(?:ట్యాబ్|టాబ్)","tab");
  s=Regex.Replace(s,@"(?:స్క్రోల్|స్క్రాల్)","scroll");
  s=Regex.Replace(s,@"(?:డౌన్|కిందకి|కిందకు|kindaki|down)","down");
  s=Regex.Replace(s,@"(?:పైకి|paiki|అప్)","up");
  s=Regex.Replace(s,@"(?:నెక్స్ట్|తర్వాతి|తరువాతి)","next");
  s=Regex.Replace(s,@"(?:ప్రీవియస్|ముందు)","previous");
  s=Regex.Replace(s,@"\s+(?:ki|కు|కి|లోకి)?\s*(?:వెళ్ళు|వెళ్లు|వెళ్లండి|vellu|vellandi|go)$","");
  s=Regex.Replace(s,@"\s+(?:ని|ను|ni|nu|app|యాప్)\s+"," ");
  s=Regex.Replace(s,@"\s+"," ").Trim();
  s=Regex.Replace(s,@"(?:ఫైల్ ఎక్స్‌ప్లోరర్|ఫైల్ ఎక్స్ప్లోరర్|file explorer|explorer)","file explorer");
  s=Regex.Replace(s,@"(?:సెట్టింగ్స్|windows settings)","settings");
  s=Regex.Replace(s,@"^(notepad|calculator|browser|settings|file explorer|vs code|vscode|visual studio code)(?:ని|ను|ni|nu) ","$1 ");
  if(Regex.IsMatch(s,@"^(?:ఇప్పుడు |ippudu |ippudu entha |current |ఇప్పటి )?(?:time|టైం|టైమ్|సమయం)(?: ఎంత| entha| enti| ఎంతైంది)?(?: చెప్పు| చెప్పండి| cheppu| chepu)?$"))return wake+"time";
  if(Regex.IsMatch(s,@"^(?:what time is it now|what is the time|ఇప్పుడు ఎన్ని గంటలు|ippudu enni gantalu)$"))return wake+"time";
  var open=Regex.Match(s,@"^(notepad|calculator|browser|folder|settings|file explorer|vs code|vscode|visual studio code) open$");
  if(open.Success)return wake+"open "+open.Groups[1].Value;
  if(Regex.IsMatch(s,@"^open (notepad|calculator|browser|folder|settings|file explorer|vs code|vscode|visual studio code)$"))return wake+s;
  if(Regex.IsMatch(s,@"^(?:scroll (?:down|up)|(?:next|previous) tab|maximize|minimize|save note|check screen|new note|lock privacy)$"))return wake+s;
  if(s=="down scroll"||s=="up scroll")return wake+"scroll "+s.Split(' ')[0];
  if(Regex.IsMatch(s,@"^(?:time|టైమ్|టైం|సమయం|samayam)(?: (?:cheppu|chepu|చెప్పు|చెప్పండి|entha|ఎంత))?$"))return wake+"time";
  if(Regex.IsMatch(s,@"^(?:stop|స్టాప్|ఆపు|ఆగు|aapu|aagu|cancel everything|naika stop)$"))return "stop";
  return text;
 }
}
