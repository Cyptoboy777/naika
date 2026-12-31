#include "whisper.h"
#include <fcntl.h>
#include <io.h>
#include <cstdio>
#include <vector>
#include <string>
int main(int argc,char** argv){
 if(argc!=2)return 2;
 std::string lang=argv[1];
 bool mixed=lang=="mixed";
 if(!mixed&&lang!="en"&&lang!="te"&&lang!="auto")return 3;
 _setmode(_fileno(stdin),_O_BINARY);
 std::vector<float> pcm;
 short s;
 while(fread(&s,sizeof s,1,stdin)==1&&pcm.size()<384000)pcm.push_back(s/32768.f);
 if(pcm.size()<2400)return 4;
 pcm.resize(pcm.size()+4800,0);
 auto c=whisper_context_default_params();c.use_gpu=false;
 auto ctx=whisper_init_from_file_with_params("voice.bin",c);
 if(!ctx)return 5;
 auto p=whisper_full_default_params(mixed?WHISPER_SAMPLING_BEAM_SEARCH:WHISPER_SAMPLING_GREEDY);
 p.language=mixed?"te":argv[1];p.translate=false;p.no_context=true;p.no_timestamps=true;
 p.n_threads=4;p.print_progress=false;p.print_realtime=false;p.print_timestamps=false;
 p.single_segment=true;p.temperature_inc=0;p.max_tokens=220;
 if(mixed){
  // Retain the full encoder window. Shortened contexts can distort speech.
  p.beam_search.beam_size=4;
  p.max_tokens=40+int(pcm.size()/1200);
  p.initial_prompt=u8"ఇది తెలుగు సంభాషణ. మాట్లాడినది తెలుగులోనే రాయండి.";
 }
 int result=whisper_full(ctx,p,pcm.data(),(int)pcm.size());
 if(!result)for(int i=0;i<whisper_full_n_segments(ctx);i++){
  if(whisper_full_get_segment_no_speech_prob(ctx,i)<0.65f)fputs(whisper_full_get_segment_text(ctx,i),stdout);
 }
 whisper_free(ctx);return result;
}
