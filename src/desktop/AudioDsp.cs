using System;
using System.Threading;
#pragma warning disable 0649 // Configuration fields are populated by the JSON profile serializer.

namespace Iowo {
    internal sealed class AudioEq {
        public string presetName="",presetSignature="";
        public bool bypass=true,highPass;public double highPassHz=80,lowHz=120,lowDb,midHz=1200,midDb,midQ=1,mid2Hz=3500,mid2Db,mid2Q=1,highHz=8000,highDb;
    }
    internal sealed class AudioDynamics {
        public string presetName="",presetSignature="";
        public bool bypass=true;public double thresholdDb=-18,ratio=3,attackMs=10,releaseMs=150,makeupDb;
    }
    internal sealed class AudioGate {
        public string presetName="",presetSignature="";
        public bool bypass=true;public double thresholdDb=-55,attackMs=5,holdMs=150,releaseMs=180,rangeDb=-60;
    }
    internal sealed class AudioChannel {
        public string effectsPresetName="",effectsPresetSignature="";
        public string id,name,driverName,color="#3acbb0",group="Other Audio",icon="",role="input";
        public int input,order,link=-1;public bool enabled=true,hidden,mute,solo,polarity,favorite;
        public double trimDb,faderDb=-12,pan,reverbSendDb=-90,delaySendDb=-90;
        public AudioEq eq=new AudioEq();public AudioDynamics compressor=new AudioDynamics();public AudioGate gate=new AudioGate();
    }
    internal sealed class AudioMaster {
        public string effectsPresetName="",effectsPresetSignature="";
        public double faderDb=-6,delayMs,ceilingDb=-1,monitorDb=-30,reverbReturnDb=-90,delayReturnDb=-90,echoMs=350,echoFeedback=.25,reverbDecay=2.2,reverbDamping=.35,mediaDb=0;
        public bool mute=true,limiter=true,monitorMute=true,preFaderSolo=true,mediaMute;
        public AudioEq eq=new AudioEq();public AudioDynamics compressor=new AudioDynamics();
    }
    internal sealed class AudioGroup {
        public string id,name,color="#a994e5";public string[] members=new string[0];public double faderDb,reverbSendDb=-90,delaySendDb=-90;public bool mute;public AudioEq eq=new AudioEq();public AudioDynamics compressor=new AudioDynamics();public string effectsPresetName="",effectsPresetSignature="";
    }
    internal sealed class AudioMix {
        public AudioChannel[] channels=new AudioChannel[0];public AudioGroup[] groups=new AudioGroup[0];public AudioMaster master=new AudioMaster();
    }
    internal static class AudioMath {
        public static double Clamp(double v,double a,double b,double fallback=0){return Double.IsNaN(v)||Double.IsInfinity(v)?fallback:Math.Max(a,Math.Min(b,v));}
        public static double Gain(double db){return db<=-89?0:Math.Pow(10,db/20);}
        public static double Db(double value){return value<=0.0000316228?-90:20*Math.Log10(value);}
        public static double Coefficient(double ms,int rate){return Math.Exp(-1/(Math.Max(.1,ms)*.001*rate));}
    }
    internal struct AudioCoefficients {
        public double b0,b1,b2,a1,a2;
        public static AudioCoefficients Make(string kind,double hz,double db,double q,int rate){
            hz=AudioMath.Clamp(hz,20,rate*.45,1000);q=AudioMath.Clamp(q,.2,12,1);db=AudioMath.Clamp(db,-18,18);
            double w=2*Math.PI*hz/rate,cos=Math.Cos(w),sin=Math.Sin(w),alpha=sin/(2*q),a=Math.Pow(10,db/40),b0,b1,b2,a0,a1,a2;
            if(kind=="highpass"){b0=(1+cos)/2;b1=-(1+cos);b2=b0;a0=1+alpha;a1=-2*cos;a2=1-alpha;}
            else if(kind=="low"){double s=2*Math.Sqrt(a)*alpha;b0=a*((a+1)-(a-1)*cos+s);b1=2*a*((a-1)-(a+1)*cos);b2=a*((a+1)-(a-1)*cos-s);a0=(a+1)+(a-1)*cos+s;a1=-2*((a-1)+(a+1)*cos);a2=(a+1)+(a-1)*cos-s;}
            else if(kind=="high"){double s=2*Math.Sqrt(a)*alpha;b0=a*((a+1)+(a-1)*cos+s);b1=-2*a*((a-1)+(a+1)*cos);b2=a*((a+1)+(a-1)*cos-s);a0=(a+1)-(a-1)*cos+s;a1=2*((a-1)-(a+1)*cos);a2=(a+1)-(a-1)*cos-s;}
            else{b0=1+alpha*a;b1=-2*cos;b2=1-alpha*a;a0=1+alpha/a;a1=-2*cos;a2=1-alpha/a;}
            return new AudioCoefficients{b0=b0/a0,b1=b1/a0,b2=b2/a0,a1=a1/a0,a2=a2/a0};
        }
    }
    internal sealed class AudioFilter {
        private AudioCoefficients current=new AudioCoefficients{b0=1},target=new AudioCoefficients{b0=1};private int ramp;private double z1,z2;
        public void Set(AudioCoefficients value){if(value.b0==target.b0&&value.b1==target.b1&&value.b2==target.b2&&value.a1==target.a1&&value.a2==target.a2)return;target=value;ramp=128;}
        public double Process(double input){if(ramp>0){current.b0+=(target.b0-current.b0)/ramp;current.b1+=(target.b1-current.b1)/ramp;current.b2+=(target.b2-current.b2)/ramp;current.a1+=(target.a1-current.a1)/ramp;current.a2+=(target.a2-current.a2)/ramp;ramp--;}
            double result=current.b0*input+z1;z1=current.b1*input-current.a1*result+z2;z2=current.b2*input-current.a2*result;return result;
        }
    }
    internal sealed class AudioParameters {
        internal sealed class Channel {
            public bool enabled,solo;public int input;public double trim,left,right,polarity,eqWet,gateWet,compWet,compThreshold,ratio,attack,release,makeup,gateThreshold,gateAttack,gateRelease,gateRange,reverb,delay;public int gateHold;
            public AudioCoefficients[] filters;
        }
        internal sealed class Group {public string id;public Channel eq,comp;public double gain,reverb,delay;}
        public const int MaxGroups=32;public Group[] groups;public int[] channelGroup;public Channel[] channels;public Channel master,masterEq;public bool mute,limiter,monitorMute,preFaderSolo,mediaMute;public int delayFrames,echoFrames;public double ceiling,masterGain,monitorGain,reverbReturn,delayReturn,echoFeedback,reverbDecay,reverbDamping,mediaGain;
        public static Channel Build(AudioChannel c,int rate){var eq=c.eq??new AudioEq();var comp=c.compressor??new AudioDynamics();var gate=c.gate??new AudioGate();double fader=c.mute||!c.enabled?0:AudioMath.Gain(AudioMath.Clamp(c.faderDb,-90,10,-12)),pan=AudioMath.Clamp(c.pan,-1,1);
            return new Channel{enabled=c.enabled,input=c.input,solo=c.solo,trim=AudioMath.Gain(AudioMath.Clamp(c.trimDb,-24,24)),left=fader*Math.Cos((pan+1)*Math.PI/4),right=fader*Math.Sin((pan+1)*Math.PI/4),polarity=c.polarity?-1:1,eqWet=eq.bypass?0:1,compWet=comp.bypass?0:1,gateWet=gate.bypass?0:1,
                compThreshold=AudioMath.Gain(AudioMath.Clamp(comp.thresholdDb,-60,0,-18)),ratio=AudioMath.Clamp(comp.ratio,1,20,3),attack=AudioMath.Coefficient(AudioMath.Clamp(comp.attackMs,.1,200,10),rate),release=AudioMath.Coefficient(AudioMath.Clamp(comp.releaseMs,10,3000,150),rate),makeup=AudioMath.Gain(AudioMath.Clamp(comp.makeupDb,0,18)),
                gateThreshold=AudioMath.Gain(AudioMath.Clamp(gate.thresholdDb,-90,-5,-55)),gateAttack=AudioMath.Coefficient(AudioMath.Clamp(gate.attackMs,.1,100,5),rate),gateRelease=AudioMath.Coefficient(AudioMath.Clamp(gate.releaseMs,10,3000,180),rate),gateHold=(int)(rate*AudioMath.Clamp(gate.holdMs,0,2000,150)/1000),gateRange=AudioMath.Gain(AudioMath.Clamp(gate.rangeDb,-90,0,-60)),reverb=AudioMath.Gain(AudioMath.Clamp(c.reverbSendDb,-90,0,-90)),delay=AudioMath.Gain(AudioMath.Clamp(c.delaySendDb,-90,0,-90)),
                filters=new[]{eq.highPass?AudioCoefficients.Make("highpass",eq.highPassHz,0,.707,rate):new AudioCoefficients{b0=1},AudioCoefficients.Make("low",eq.lowHz,eq.lowDb,.707,rate),AudioCoefficients.Make("peak",eq.midHz,eq.midDb,eq.midQ,rate),AudioCoefficients.Make("peak",eq.mid2Hz,eq.mid2Db,eq.mid2Q,rate),AudioCoefficients.Make("high",eq.highHz,eq.highDb,.707,rate)}};
        }
        public static AudioParameters Build(AudioMix mix,int rate){var m=mix.master??new AudioMaster();var channels=new Channel[mix.channels.Length];for(int i=0;i<channels.Length;i++)channels[i]=Build(mix.channels[i],rate);
            var sourceGroups=mix.groups??new AudioGroup[0];var groups=new Group[Math.Min(MaxGroups,sourceGroups.Length)];var map=new int[channels.Length];for(int c=0;c<map.Length;c++)map[c]=-1;
            for(int i=0;i<groups.Length;i++){var g=sourceGroups[i]??new AudioGroup();groups[i]=new Group{id=g.id??"",eq=Build(new AudioChannel{faderDb=0,eq=g.eq},rate),comp=Build(new AudioChannel{faderDb=0,compressor=g.compressor},rate),gain=g.mute?0:AudioMath.Gain(AudioMath.Clamp(g.faderDb,-90,10)),reverb=AudioMath.Gain(AudioMath.Clamp(g.reverbSendDb,-90,0,-90)),delay=AudioMath.Gain(AudioMath.Clamp(g.delaySendDb,-90,0,-90))};for(int c=0;c<map.Length;c++)if(map[c]<0&&Array.IndexOf(g.members??new string[0],mix.channels[c].id)>=0)map[c]=i;}
            return new AudioParameters{groups=groups,channelGroup=map,channels=channels,masterEq=Build(new AudioChannel{faderDb=0,eq=m.eq},rate),master=Build(new AudioChannel{faderDb=0,eq=m.eq,compressor=m.compressor},rate),mute=m.mute,limiter=m.limiter,monitorMute=m.monitorMute,preFaderSolo=m.preFaderSolo,delayFrames=(int)(rate*AudioMath.Clamp(m.delayMs,0,3000)/1000),echoFrames=(int)(rate*AudioMath.Clamp(m.echoMs,40,1500,350)/1000),ceiling=AudioMath.Gain(AudioMath.Clamp(m.ceilingDb,-12,-.1,-1)),masterGain=AudioMath.Gain(AudioMath.Clamp(m.faderDb,-90,10,-6)),monitorGain=AudioMath.Gain(AudioMath.Clamp(m.monitorDb,-90,0,-30)),reverbReturn=AudioMath.Gain(AudioMath.Clamp(m.reverbReturnDb,-90,0,-90)),delayReturn=AudioMath.Gain(AudioMath.Clamp(m.delayReturnDb,-90,0,-90)),echoFeedback=AudioMath.Clamp(m.echoFeedback,0,.75,.25),reverbDecay=AudioMath.Clamp(m.reverbDecay,.3,5,2.2),reverbDamping=AudioMath.Clamp(m.reverbDamping,0,.85,.35),mediaGain=AudioMath.Gain(AudioMath.Clamp(m.mediaDb,-90,10,0)),mediaMute=m.mediaMute};
        }
    }
    internal sealed class AudioChannelDsp {
        private readonly AudioFilter[] filters={new AudioFilter(),new AudioFilter(),new AudioFilter(),new AudioFilter(),new AudioFilter()};
        private double trim=1,left,right,polarity=1,eqWet,gateWet,compWet,envelope,gateGain=1,lastGain=1,compressionGain=1;private int gateHold;
        public double RawPeak,PrePeak,PostPeak,Rms,Reduction,PeakHold;public long Clips;private long holdUntil;
        public void Configure(AudioParameters.Channel p){for(int i=0;i<filters.Length;i++)filters[i].Set(p.filters[i]);}
        public double Process(double value,AudioParameters.Channel p,double smooth,out double l,out double r){
            trim+=(p.trim-trim)*smooth;left+=(p.left-left)*smooth;right+=(p.right-right)*smooth;polarity+=(p.polarity-polarity)*smooth;eqWet+=(p.eqWet-eqWet)*smooth;gateWet+=(p.gateWet-gateWet)*smooth;compWet+=(p.compWet-compWet)*smooth;
            double dry=value*trim*polarity,wet=dry;for(int i=0;i<filters.Length;i++)wet=filters[i].Process(wet);value=dry+(wet-dry)*eqWet;
            double magnitude=Math.Abs(value),coefficient=magnitude>envelope?p.attack:p.release;envelope=coefficient*envelope+(1-coefficient)*magnitude;
            double gain=envelope>p.compThreshold?Math.Pow(envelope/p.compThreshold,1/p.ratio-1):1;compressionGain=1+(gain-1)*compWet;lastGain=1+(gain*p.makeup-1)*compWet;value*=lastGain;
            if(magnitude>=p.gateThreshold)gateHold=p.gateHold;else if(gateHold>0)gateHold--;double desired=gateHold>0||magnitude>=p.gateThreshold?1:p.gateRange,gateCoefficient=desired>gateGain?p.gateAttack:p.gateRelease;gateGain=gateCoefficient*gateGain+(1-gateCoefficient)*desired;value*=1+(gateGain-1)*gateWet;
            l=value*left;r=value*right;return value;
        }
        public double GainReduction {get{return Math.Max(0,-AudioMath.Db(Math.Max(.000001,compressionGain)));}}
        public void Meter(double peak,double pre,double post,double square,int frames,long clock,int rate){Reduction=GainReduction;RawPeak=peak;PrePeak=pre;PostPeak=post;Rms=Math.Sqrt(square/Math.Max(1,frames));if(peak>=.999999)Interlocked.Increment(ref Clips);if(peak>=PeakHold){PeakHold=peak;holdUntil=clock+rate*2;}else if(clock>holdUntil)PeakHold=Math.Max(peak,PeakHold*.95);}
    }
    // Dense stereo reverb: four damped combs and two allpass diffusers per side.
    // Allocate once outside the capture callback. Stable, bounded feedback.
    internal sealed class AudioRoomReverb {
        private sealed class Comb {
            public readonly float[] buffer;private int at;private double low;public double feedback;
            public Comb(int n){buffer=new float[Math.Max(1,n)];}
            public double Process(double input,double damping){double sample=buffer[at];low=sample*(1-damping)+low*damping;if(Math.Abs(low)<1e-20)low=0;buffer[at]=(float)(input+low*feedback);if(++at==buffer.Length)at=0;return sample;}
        }
        private sealed class Diffuser {
            private readonly float[] buffer;private int at;
            public Diffuser(int n){buffer=new float[Math.Max(1,n)];}
            public double Process(double input){double delayed=buffer[at],output=delayed-input*.55;buffer[at]=(float)(input+delayed*.55);if(++at==buffer.Length)at=0;return output;}
        }
        private readonly Comb[] left,right;private readonly Diffuser[] diffL,diffR;private readonly int rate;private double damping=.35;
        public AudioRoomReverb(int sampleRate){rate=sampleRate;left=Create(new[]{29.7,37.1,41.1,43.7});right=Create(new[]{31.1,35.9,39.7,45.1});diffL=new[]{new Diffuser((int)(rate*.0051)),new Diffuser((int)(rate*.0127))};diffR=new[]{new Diffuser((int)(rate*.0063)),new Diffuser((int)(rate*.0113))};Configure(2.2,.35);}
        private Comb[] Create(double[] ms){var lines=new Comb[ms.Length];for(int i=0;i<lines.Length;i++)lines[i]=new Comb((int)(rate*ms[i]/1000));return lines;}
        public void Configure(double decay,double damp){damping=AudioMath.Clamp(damp,0,.85,.35);decay=AudioMath.Clamp(decay,.3,5,2.2);foreach(var line in left)line.feedback=Math.Min(.97,Math.Pow(.001,line.buffer.Length/(rate*decay)));foreach(var line in right)line.feedback=Math.Min(.97,Math.Pow(.001,line.buffer.Length/(rate*decay)));}
        public void Process(double l,double r,out double wetL,out double wetR){double inputL=(l*.82+r*.18)*.5,inputR=(r*.82+l*.18)*.5,sumL=0,sumR=0;for(int i=0;i<left.Length;i++){sumL+=left[i].Process(inputL,damping);sumR+=right[i].Process(inputR,damping);}foreach(var stage in diffL)sumL=stage.Process(sumL);foreach(var stage in diffR)sumR=stage.Process(sumR);wetL=sumL*.5;wetR=sumR*.5;}
    }
    // A real summed stereo subgroup. The compressor uses a linked stereo envelope.
    internal sealed class AudioGroupDsp {
        private AudioChannelDsp eqL=new AudioChannelDsp(),eqR=new AudioChannelDsp();private string id;private double gain,envelope,wet;
        public string Id {get{return id;}}public double Left,Right,Reduction;
        public void Configure(AudioParameters.Group p){if(id!=p.id){id=p.id;eqL=new AudioChannelDsp();eqR=new AudioChannelDsp();gain=envelope=wet=Left=Right=Reduction=0;}eqL.Configure(p.eq);eqR.Configure(p.eq);}
        public double Gain {get{return gain;}}
        public void Process(double l,double r,AudioParameters.Group p,double smooth,out double outL,out double outR){double u,v;l=eqL.Process(l,p.eq,smooth,out u,out v);r=eqR.Process(r,p.eq,smooth,out u,out v);double magnitude=Math.Max(Math.Abs(l),Math.Abs(r)),coeff=magnitude>envelope?p.comp.attack:p.comp.release;envelope=coeff*envelope+(1-coeff)*magnitude;wet+=(p.comp.compWet-wet)*smooth;double comp=envelope>p.comp.compThreshold?Math.Pow(envelope/p.comp.compThreshold,1/p.comp.ratio-1):1;Reduction=Math.Max(0,-AudioMath.Db(Math.Max(.000001,1+(comp-1)*wet)));double makeup=1+(comp*p.comp.makeup-1)*wet;gain+=(p.gain-gain)*smooth;outL=l*makeup*gain;outR=r*makeup*gain;Left=Math.Max(Left,Math.Abs(outL));Right=Math.Max(Right,Math.Abs(outR));}
    }
    internal sealed class AudioDsp {
        private readonly int rate,inputs;private readonly AudioChannelDsp[] channels;private readonly AudioChannelDsp masterL=new AudioChannelDsp(),masterR=new AudioChannelDsp();
        private readonly AudioGroupDsp[] groupDsp=new AudioGroupDsp[AudioParameters.MaxGroups];private readonly double[] groupL=new double[AudioParameters.MaxGroups],groupR=new double[AudioParameters.MaxGroups],groupRevL=new double[AudioParameters.MaxGroups],groupRevR=new double[AudioParameters.MaxGroups],groupEchoL=new double[AudioParameters.MaxGroups],groupEchoR=new double[AudioParameters.MaxGroups];private volatile int groupCount;private readonly double[] peaks,prePeaks,postPeaks,squares;private readonly float[] delayed,echo;private readonly AudioRoomReverb room;private int delayAt,echoAt;private double masterGain,monitorGain,muting,monitoring,limiterGain=1,delayFade=1,reverbGain,echoGain,masterEnvelope,masterCompWet,masterCompGain=1,masterReductionGain=1,mediaGain=1;private int oldDelay,newDelay;private readonly double smooth,limiterRelease;
        private AudioParameters parameters,applied;public readonly float[] Broadcast,Monitor;public long Frames,InvalidSamples,Clips;public double MasterLeft,MasterRight,MasterRmsLeft,MasterRmsRight,LimiterReduction,MasterReduction,ProcessingMs,MediaLeft,MediaRight;
        public AudioDsp(int sampleRate,int inputChannels,int maximumFrames){rate=sampleRate;inputs=inputChannels;smooth=1-AudioMath.Coefficient(5,rate);limiterRelease=AudioMath.Coefficient(80,rate);channels=new AudioChannelDsp[inputs];for(int i=0;i<inputs;i++)channels[i]=new AudioChannelDsp();peaks=new double[inputs];prePeaks=new double[inputs];postPeaks=new double[inputs];squares=new double[inputs];Broadcast=new float[maximumFrames*2];Monitor=new float[maximumFrames*2];delayed=new float[(rate*3+2)*2];echo=new float[(rate*2+2)*2];room=new AudioRoomReverb(rate);for(int i=0;i<groupDsp.Length;i++)groupDsp[i]=new AudioGroupDsp();}
        public void Configure(AudioMix value){if(value.channels.Length!=inputs)throw new ArgumentException("The mixer profile does not match the selected input channel count.");Volatile.Write(ref parameters,AudioParameters.Build(value,rate));}
        public AudioChannelDsp[] Meters {get{return channels;}}
        public AudioGroupDsp[] GroupMeters {get{var n=groupCount;var result=new AudioGroupDsp[n];Array.Copy(groupDsp,result,n);return result;}}
        public void Process(float[] input,int frames){Process(input,frames,null);}
        public void Process(float[] input,int frames,float[] media){var started=System.Diagnostics.Stopwatch.GetTimestamp();var p=Volatile.Read(ref parameters);if(p==null)return;if(frames*2>Broadcast.Length||input.Length<frames*inputs)throw new ArgumentException("Audio block exceeds the prepared buffers.");
            if(!Object.ReferenceEquals(p,applied)){for(int c=0;c<inputs;c++)channels[c].Configure(p.channels[c]);for(int g=0;g<p.groups.Length;g++)groupDsp[g].Configure(p.groups[g]);groupCount=p.groups.Length;masterL.Configure(p.masterEq);masterR.Configure(p.masterEq);room.Configure(p.reverbDecay,p.reverbDamping);if(applied==null){oldDelay=newDelay=p.delayFrames;delayFade=1;}else if(p.delayFrames!=newDelay){oldDelay=newDelay;newDelay=p.delayFrames;delayFade=0;}applied=p;}
            Array.Clear(peaks,0,inputs);Array.Clear(prePeaks,0,inputs);Array.Clear(postPeaks,0,inputs);Array.Clear(squares,0,inputs);bool solo=false;for(int c=0;c<inputs;c++)solo|=p.channels[c].solo&&p.channels[c].enabled;
            for(int g=0;g<p.groups.Length;g++){groupDsp[g].Left=groupDsp[g].Right=0;}
            double masterPeakL=0,masterPeakR=0,masterSquareL=0,masterSquareR=0,mediaPeakL=0,mediaPeakR=0;
            for(int f=0;f<frames;f++){
                double left=0,right=0,listenL=0,listenR=0,revL=0,revR=0,echoL=0,echoR=0;for(int g=0;g<p.groups.Length;g++)groupL[g]=groupR[g]=groupRevL[g]=groupRevR[g]=groupEchoL[g]=groupEchoR[g]=0;
                for(int c=0;c<inputs;c++){var config=p.channels[c];int source=config.input;double raw=source>=0&&source<inputs?input[f*inputs+source]:0;if(Double.IsNaN(raw)||Double.IsInfinity(raw)){raw=0;Interlocked.Increment(ref InvalidSamples);}double l,r,pre=channels[c].Process(raw,config,smooth,out l,out r);peaks[c]=Math.Max(peaks[c],Math.Abs(raw));prePeaks[c]=Math.Max(prePeaks[c],Math.Abs(pre));postPeaks[c]=Math.Max(postPeaks[c],Math.Max(Math.Abs(l),Math.Abs(r)));squares[c]+=raw*raw;
                    int group=p.channelGroup[c];if(group<0){left+=l;right+=r;revL+=l*config.reverb;revR+=r*config.reverb;echoL+=l*config.delay;echoR+=r*config.delay;}else{groupL[group]+=l;groupR[group]+=r;groupRevL[group]+=l*config.reverb;groupRevR[group]+=r*config.reverb;groupEchoL[group]+=l*config.delay;groupEchoR[group]+=r*config.delay;}
                    if(config.solo&&config.enabled){if(p.preFaderSolo){listenL+=pre*.70710678;listenR+=pre*.70710678;}else{listenL+=l;listenR+=r;}}
                }
                for(int g=0;g<p.groups.Length;g++){var bus=groupDsp[g];var config=p.groups[g];double l,r;bus.Process(groupL[g],groupR[g],config,smooth,out l,out r);left+=l;right+=r;revL+=l*config.reverb+groupRevL[g]*bus.Gain;revR+=r*config.reverb+groupRevR[g]*bus.Gain;echoL+=l*config.delay+groupEchoL[g]*bus.Gain;echoR+=r*config.delay+groupEchoR[g]*bus.Gain;}
                int echoLength=echo.Length/2,echoRead=(echoAt-p.echoFrames+echoLength)%echoLength;double oldEchoL=echo[echoRead*2],oldEchoR=echo[echoRead*2+1];echo[echoAt*2]=(float)(echoL+oldEchoL*p.echoFeedback);echo[echoAt*2+1]=(float)(echoR+oldEchoR*p.echoFeedback);echoAt=(echoAt+1)%echoLength;
                double oldRevL,oldRevR;room.Process(revL,revR,out oldRevL,out oldRevR);echoGain+=(p.delayReturn-echoGain)*smooth;reverbGain+=(p.reverbReturn-reverbGain)*smooth;left+=oldEchoL*echoGain+oldRevL*reverbGain;right+=oldEchoR*echoGain+oldRevR*reverbGain;
                mediaGain+=((p.mediaMute?0:p.mediaGain)-mediaGain)*smooth;if(media!=null&&media.Length>=frames*2){double ml=media[f*2]*mediaGain,mr=media[f*2+1]*mediaGain;if(!Double.IsNaN(ml)&&!Double.IsInfinity(ml)){left+=ml;mediaPeakL=Math.Max(mediaPeakL,Math.Abs(ml));}if(!Double.IsNaN(mr)&&!Double.IsInfinity(mr)){right+=mr;mediaPeakR=Math.Max(mediaPeakR,Math.Abs(mr));}}double unused1,unused2;left=masterL.Process(left,p.masterEq,smooth,out unused1,out unused2);right=masterR.Process(right,p.masterEq,smooth,out unused1,out unused2);
                double masterMagnitude=Math.Max(Math.Abs(left),Math.Abs(right)),masterCoefficient=masterMagnitude>masterEnvelope?p.master.attack:p.master.release;masterEnvelope=masterCoefficient*masterEnvelope+(1-masterCoefficient)*masterMagnitude;masterCompWet+=(p.master.compWet-masterCompWet)*smooth;double compressed=masterEnvelope>p.master.compThreshold?Math.Pow(masterEnvelope/p.master.compThreshold,1/p.master.ratio-1):1;masterReductionGain=1+(compressed-1)*masterCompWet;masterCompGain=1+(compressed*p.master.makeup-1)*masterCompWet;left*=masterCompGain;right*=masterCompGain;
                masterGain+=(p.masterGain-masterGain)*smooth;muting+=((p.mute?0:1)-muting)*smooth;monitorGain+=(p.monitorGain-monitorGain)*smooth;monitoring+=((p.monitorMute?0:1)-monitoring)*smooth;left*=masterGain;right*=masterGain;
                double peak=Math.Max(Math.Abs(left),Math.Abs(right));if(peak>=1)Interlocked.Increment(ref Clips);double desired=p.limiter&&peak>p.ceiling?p.ceiling/peak:1;limiterGain=desired<limiterGain?desired:limiterRelease*limiterGain+(1-limiterRelease)*desired;if(p.limiter){left*=limiterGain;right*=limiterGain;}
                left=Math.Max(-1,Math.Min(1,left));right=Math.Max(-1,Math.Min(1,right));int delayLength=delayed.Length/2;delayed[delayAt*2]=(float)left;delayed[delayAt*2+1]=(float)right;delayFade=Math.Min(1,delayFade+1.0/(rate*.05));int a=(delayAt-oldDelay+delayLength)%delayLength,b=(delayAt-newDelay+delayLength)%delayLength;left=(delayed[a*2]*(1-delayFade)+delayed[b*2]*delayFade)*muting;right=(delayed[a*2+1]*(1-delayFade)+delayed[b*2+1]*delayFade)*muting;delayAt=(delayAt+1)%delayLength;
                Broadcast[f*2]=(float)left;Broadcast[f*2+1]=(float)right;Monitor[f*2]=(float)Math.Max(-1,Math.Min(1,(solo?listenL:left)*monitorGain*monitoring));Monitor[f*2+1]=(float)Math.Max(-1,Math.Min(1,(solo?listenR:right)*monitorGain*monitoring));masterPeakL=Math.Max(masterPeakL,Math.Abs(left));masterPeakR=Math.Max(masterPeakR,Math.Abs(right));masterSquareL+=left*left;masterSquareR+=right*right;
            }
            MediaLeft=mediaPeakL;MediaRight=mediaPeakR;MasterReduction=Math.Max(0,-AudioMath.Db(Math.Max(.000001,masterReductionGain)));LimiterReduction=p.limiter?Math.Max(0,-AudioMath.Db(Math.Max(.000001,limiterGain))):0;Interlocked.Add(ref Frames,frames);for(int c=0;c<inputs;c++)channels[c].Meter(peaks[c],prePeaks[c],postPeaks[c],squares[c],frames,Frames,rate);MasterLeft=masterPeakL;MasterRight=masterPeakR;MasterRmsLeft=Math.Sqrt(masterSquareL/Math.Max(1,frames));MasterRmsRight=Math.Sqrt(masterSquareR/Math.Max(1,frames));ProcessingMs=(System.Diagnostics.Stopwatch.GetTimestamp()-started)*1000.0/System.Diagnostics.Stopwatch.Frequency;
        }
    }
}
