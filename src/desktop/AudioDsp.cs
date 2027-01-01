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
        public int input,order,link=-1;public bool enabled=true,hidden,mute,solo,polarity,favorite,effectsBypass;
        public double trimDb,faderDb=-12,pan,reverbSendDb=-90,delaySendDb=-90;
        public AudioEq eq=new AudioEq();public AudioDynamics compressor=new AudioDynamics();public AudioGate gate=new AudioGate();
    }
    internal sealed class AudioMaster {
        public string effectsPresetName="",effectsPresetSignature="";
        public double faderDb=-6,delayMs,ceilingDb=-1,monitorDb=-30,reverbReturnDb=0,delayReturnDb=0,echoMs=350,echoFeedback=.25,reverbDecay=2.2,reverbDamping=.35,mediaDb=0;
        public bool mute=true,limiter=true,monitorMute=true,preFaderSolo=true,mediaMute,effectsBypass;
        public AudioEq eq=new AudioEq();public AudioDynamics compressor=new AudioDynamics();
    }
    internal sealed class AudioGroup {
        public string id,name,color="#a994e5";public string[] members=new string[0];public double faderDb,reverbSendDb=-90,delaySendDb=-90;public bool mute,effectsBypass;public AudioEq eq=new AudioEq();public AudioDynamics compressor=new AudioDynamics();public string effectsPresetName="",effectsPresetSignature="";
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
            double result=current.b0*input+z1;z1=current.b1*input-current.a1*result+z2;z2=current.b2*input-current.a2*result;if(Math.Abs(z1)<1e-20)z1=0;if(Math.Abs(z2)<1e-20)z2=0;return result;
        }
    }
    internal static class AudioDynamicsMath {
        // Pro-C style 6 dB soft-knee gain computer in log/dB domain for smooth, non-pumping compression.
        public static double SoftKneeGain(double level,double thresholdDb,double ratio){
            if(ratio<=1.001||level<=1e-9)return 1;
            double levelDb=20*Math.Log10(level),knee=6.0,half=knee*.5,diff=levelDb-thresholdDb,reductionDb;
            if(diff<=-half)return 1;
            if(diff<half){double x=diff+half;reductionDb=(1/ratio-1)*x*x/(2*knee);}
            else reductionDb=(1/ratio-1)*diff;
            return Math.Pow(10,reductionDb/20);
        }
    }
    internal sealed class AudioParameters {
        internal sealed class Channel {
            public bool enabled,solo;public int input;public double trim,left,right,polarity,eqWet,gateWet,compWet,compThresholdDb,ratio,attack,release,slowRelease,makeup,gateThreshold,gateAttack,gateRelease,gateRange,reverb,delay;public int gateHold;
            public AudioCoefficients[] filters;
        }
        internal sealed class Group {public string id;public Channel eq,comp;public double gain,reverb,delay;}
        public const int MaxGroups=32;public Group[] groups;public int[] channelGroup;public Channel[] channels;public Channel master,masterEq;public bool mute,limiter,monitorMute,preFaderSolo,mediaMute;public int delayFrames,echoFrames;public double ceiling,masterGain,monitorGain,reverbReturn,delayReturn,echoFeedback,reverbDecay,reverbDamping,mediaGain;
        public static Channel Build(AudioChannel c,int rate){var eq=c.eq??new AudioEq();var comp=c.compressor??new AudioDynamics();var gate=c.gate??new AudioGate();double fader=c.mute||!c.enabled?0:AudioMath.Gain(AudioMath.Clamp(c.faderDb,-90,10,-12)),pan=AudioMath.Clamp(c.pan,-1,1);
            var hp=eq.highPass?AudioCoefficients.Make("highpass",eq.highPassHz,0,.7071,rate):new AudioCoefficients{b0=1};
            double relMs=AudioMath.Clamp(comp.releaseMs,10,3000,150);
            return new Channel{enabled=c.enabled,input=c.input,solo=c.solo,trim=AudioMath.Gain(AudioMath.Clamp(c.trimDb,-24,24)),left=fader*Math.Cos((pan+1)*Math.PI/4),right=fader*Math.Sin((pan+1)*Math.PI/4),polarity=c.polarity?-1:1,eqWet=eq.bypass?0:1,compWet=comp.bypass?0:1,gateWet=gate.bypass?0:1,
                compThresholdDb=AudioMath.Clamp(comp.thresholdDb,-60,0,-18),ratio=AudioMath.Clamp(comp.ratio,1,20,3),attack=AudioMath.Coefficient(AudioMath.Clamp(comp.attackMs,.1,200,10),rate),release=AudioMath.Coefficient(relMs,rate),slowRelease=AudioMath.Coefficient(Math.Min(3500,relMs*2.8+120),rate),makeup=AudioMath.Gain(AudioMath.Clamp(comp.makeupDb,0,18)),
                gateThreshold=AudioMath.Gain(AudioMath.Clamp(gate.thresholdDb,-90,-5,-55)),gateAttack=AudioMath.Coefficient(AudioMath.Clamp(gate.attackMs,.1,100,5),rate),gateRelease=AudioMath.Coefficient(AudioMath.Clamp(gate.releaseMs,10,3000,180),rate),gateHold=(int)(rate*AudioMath.Clamp(gate.holdMs,0,2000,150)/1000),gateRange=AudioMath.Gain(AudioMath.Clamp(gate.rangeDb,-90,0,-60)),reverb=c.effectsBypass?0:AudioMath.Gain(AudioMath.Clamp(c.reverbSendDb,-90,0,-90)),delay=c.effectsBypass?0:AudioMath.Gain(AudioMath.Clamp(c.delaySendDb,-90,0,-90)),
                filters=new[]{hp,hp,AudioCoefficients.Make("low",eq.lowHz,eq.lowDb,.7071,rate),AudioCoefficients.Make("peak",eq.midHz,eq.midDb,eq.midQ,rate),AudioCoefficients.Make("peak",eq.mid2Hz,eq.mid2Db,eq.mid2Q,rate),AudioCoefficients.Make("high",eq.highHz,eq.highDb,.7071,rate)}};
        }
        public static AudioParameters Build(AudioMix mix,int rate){var m=mix.master??new AudioMaster();var channels=new Channel[mix.channels.Length];for(int i=0;i<channels.Length;i++)channels[i]=Build(mix.channels[i],rate);
            var sourceGroups=mix.groups??new AudioGroup[0];var groups=new Group[Math.Min(MaxGroups,sourceGroups.Length)];var map=new int[channels.Length];for(int c=0;c<map.Length;c++)map[c]=-1;
            for(int i=0;i<groups.Length;i++){var g=sourceGroups[i]??new AudioGroup();groups[i]=new Group{id=g.id??"",eq=Build(new AudioChannel{faderDb=0,eq=g.eq},rate),comp=Build(new AudioChannel{faderDb=0,compressor=g.compressor},rate),gain=g.mute?0:AudioMath.Gain(AudioMath.Clamp(g.faderDb,-90,10)),reverb=g.effectsBypass?0:AudioMath.Gain(AudioMath.Clamp(g.reverbSendDb,-90,0,-90)),delay=g.effectsBypass?0:AudioMath.Gain(AudioMath.Clamp(g.delaySendDb,-90,0,-90))};for(int c=0;c<map.Length;c++)if(map[c]<0&&Array.IndexOf(g.members??new string[0],mix.channels[c].id)>=0)map[c]=i;}
            return new AudioParameters{groups=groups,channelGroup=map,channels=channels,masterEq=Build(new AudioChannel{faderDb=0,eq=m.eq},rate),master=Build(new AudioChannel{faderDb=0,eq=m.eq,compressor=m.compressor},rate),mute=m.mute,limiter=m.limiter,monitorMute=m.monitorMute,preFaderSolo=m.preFaderSolo,delayFrames=(int)(rate*AudioMath.Clamp(m.delayMs,0,3000)/1000),echoFrames=(int)(rate*AudioMath.Clamp(m.echoMs,40,1500,350)/1000),ceiling=AudioMath.Gain(AudioMath.Clamp(m.ceilingDb,-12,-.1,-1)),masterGain=AudioMath.Gain(AudioMath.Clamp(m.faderDb,-90,10,-6)),monitorGain=AudioMath.Gain(AudioMath.Clamp(m.monitorDb,-90,0,-30)),reverbReturn=m.effectsBypass?0:AudioMath.Gain(AudioMath.Clamp(m.reverbReturnDb,-90,0,0)),delayReturn=m.effectsBypass?0:AudioMath.Gain(AudioMath.Clamp(m.delayReturnDb,-90,0,0)),echoFeedback=AudioMath.Clamp(m.echoFeedback,0,.75,.25),reverbDecay=AudioMath.Clamp(m.reverbDecay,.3,8,2.2),reverbDamping=AudioMath.Clamp(m.reverbDamping,0,.85,.35),mediaGain=AudioMath.Gain(AudioMath.Clamp(m.mediaDb,-90,10,0)),mediaMute=m.mediaMute};
        }
    }
    internal sealed class AudioChannelDsp {
        private readonly AudioFilter[] filters={new AudioFilter(),new AudioFilter(),new AudioFilter(),new AudioFilter(),new AudioFilter(),new AudioFilter()};
        private double trim=1,left,right,polarity=1,eqWet,gateWet,compWet,envelope,slowEnvelope,gateGain=1,lastGain=1,compressionGain=1;private int gateHold;
        public double RawPeak,PrePeak,PostPeak,Rms,Reduction,PeakHold;public long Clips;private long holdUntil;
        public void Configure(AudioParameters.Channel p){for(int i=0;i<filters.Length;i++)filters[i].Set(p.filters[i]);}
        public double Process(double value,AudioParameters.Channel p,double smooth,out double l,out double r){
            trim+=(p.trim-trim)*smooth;left+=(p.left-left)*smooth;right+=(p.right-right)*smooth;polarity+=(p.polarity-polarity)*smooth;eqWet+=(p.eqWet-eqWet)*smooth;gateWet+=(p.gateWet-gateWet)*smooth;compWet+=(p.compWet-compWet)*smooth;
            double dry=value*trim*polarity,wet=dry;for(int i=0;i<filters.Length;i++)wet=filters[i].Process(wet);value=dry+(wet-dry)*eqWet;
            double magnitude=Math.Abs(value),fastCoeff=magnitude>envelope?p.attack:p.release,slowCoeff=magnitude>slowEnvelope?p.attack:p.slowRelease;
            envelope=fastCoeff*envelope+(1-fastCoeff)*magnitude;slowEnvelope=slowCoeff*slowEnvelope+(1-slowCoeff)*magnitude;
            double detector=Math.Max(envelope,slowEnvelope*0.85);
            double gain=AudioDynamicsMath.SoftKneeGain(detector,p.compThresholdDb,p.ratio);
            compressionGain=1+(gain-1)*compWet;lastGain=1+(gain*p.makeup-1)*compWet;value*=lastGain;
            if(magnitude>=p.gateThreshold)gateHold=p.gateHold;else if(gateHold>0)gateHold--;double desired=gateHold>0||magnitude>=p.gateThreshold?1:p.gateRange,gateCoefficient=desired>gateGain?p.gateAttack:p.gateRelease;gateGain=gateCoefficient*gateGain+(1-gateCoefficient)*desired;value*=1+(gateGain-1)*gateWet;
            l=value*left;r=value*right;return value;
        }
        public double GainReduction {get{return Math.Max(0,-AudioMath.Db(Math.Max(.000001,compressionGain)));}}
        public void Meter(double peak,double pre,double post,double square,int frames,long clock,int rate){Reduction=GainReduction;RawPeak=peak;PrePeak=pre;PostPeak=post;Rms=Math.Sqrt(square/Math.Max(1,frames));if(peak>=.999999)Interlocked.Increment(ref Clips);if(peak>=PeakHold){PeakHold=peak;holdUntil=clock+rate*2;}else if(clock>holdUntil)PeakHold=Math.Max(peak,PeakHold*.95);}
    }
    // Lush modulated Figure-8 hall reverb (Dattorro / Lexicon / Valhalla-style):
    // input HPF/LPF + pre-delay + 4-stage input diffusion + quadrature-modulated cross-coupled stereo tank + 7-tap stereo readout.
    // Preallocated once outside the capture callback; bounded feedback and denormal-safe.
    internal sealed class AudioRoomReverb {
        private sealed class Ring {
            private readonly float[] buf;private readonly int mask;private int w;
            public Ring(int minSamples){int n=1;while(n<minSamples+8)n<<=1;buf=new float[n];mask=n-1;}
            public void Write(double v){buf[w]=(float)v;w=(w+1)&mask;}
            public double Read(int delay){return buf[(w-delay)&mask];}
            public double ReadFrac(double delay){int i=(int)delay;double f=delay-i;int a=(w-i)&mask,b=(a-1)&mask;return buf[a]*(1-f)+buf[b]*f;}
        }
        private sealed class Allpass {
            private readonly Ring ring;private readonly int delay;private readonly double coeff;
            public Allpass(int delaySamples,double gain){ring=new Ring(delaySamples+2);delay=Math.Max(1,delaySamples);coeff=gain;}
            public double Process(double input){double d=ring.Read(delay),v=input-d*coeff;if(Math.Abs(v)<1e-20)v=0;ring.Write(v);return d+v*coeff;}
        }
        private sealed class ModAllpass {
            private readonly Ring ring;private readonly double baseDelay,depth,coeff;
            public ModAllpass(double delaySamples,double modDepth,double gain){ring=new Ring((int)Math.Ceiling(delaySamples+modDepth)+4);baseDelay=Math.Max(2,delaySamples);depth=modDepth;coeff=gain;}
            public double Process(double input,double lfo){double d=ring.ReadFrac(baseDelay+lfo*depth),v=input+d*coeff;if(Math.Abs(v)<1e-20)v=0;ring.Write(v);return d-v*coeff;}
        }
        private readonly int rate,preDelaySamples;
        private readonly Ring preL,preR,del1L,del2L,del1R,del2R;
        private readonly Allpass[] inDiffL,inDiffR;
        private readonly ModAllpass tankAp1L,tankAp2L,tankAp1R,tankAp2R;
        private readonly int d1L,d2L,d1R,d2R;
        private readonly int[] tapL,tapR;
        private readonly double inHpCoeff,inLpCoeff,tankHpCoeff,lfoStep1,lfoStep2;
        private double inHpL,inHpR,inLpL,inLpR,dampL,dampR,tankHpL,tankHpR,tankOutL,tankOutR;
        private double phase1,phase2,decayGain=.72,damping=.35;
        private int Ms(double ms){return Math.Max(1,(int)Math.Round(rate*ms/1000.0));}
        public AudioRoomReverb(int sampleRate){
            rate=sampleRate;preDelaySamples=Ms(18.0);
            preL=new Ring(preDelaySamples+4);preR=new Ring(preDelaySamples+4);
            // 4-stage mutually prime input diffusers per channel for silky transient smearing
            inDiffL=new[]{new Allpass(Ms(4.77),.75),new Allpass(Ms(3.59),.75),new Allpass(Ms(12.73),.625),new Allpass(Ms(9.31),.625)};
            inDiffR=new[]{new Allpass(Ms(5.03),.75),new Allpass(Ms(3.83),.75),new Allpass(Ms(13.19),.625),new Allpass(Ms(9.77),.625)};
            // Modulated Figure-8 tank allpasses (excursion ~1.1 ms eliminates metallic comb modes)
            double mod1=rate*0.0011,mod2=rate*0.0007;
            tankAp1L=new ModAllpass(rate*0.0226,mod1,.70);tankAp1R=new ModAllpass(rate*0.0305,mod1,.70);
            tankAp2L=new ModAllpass(rate*0.0605,mod2,-.50);tankAp2R=new ModAllpass(rate*0.0892,mod2,-.50);
            // Long prime tank delay lines (~149ms / ~125ms / ~141ms / ~106ms)
            d1L=Ms(149.6);d2L=Ms(124.9);d1R=Ms(141.7);d2R=Ms(106.3);
            del1L=new Ring(d1L+4);del2L=new Ring(d2L+4);del1R=new Ring(d1R+4);del2R=new Ring(d2R+4);
            // 7 decorrelated multi-taps per channel across both tank halves
            tapL=new[]{Ms(8.9),Ms(99.8),Ms(64.2),Ms(67.0),Ms(66.8),Ms(6.2),Ms(35.8)};
            tapR=new[]{Ms(11.8),Ms(121.7),Ms(41.2),Ms(89.7),Ms(70.9),Ms(11.2),Ms(4.1)};
            // Input HPF (~140 Hz) & LPF (~9.5 kHz) + gentle tank DC/sub-bass blocker (~75 Hz)
            inHpCoeff=Math.Exp(-2*Math.PI*140.0/rate);inLpCoeff=Math.Exp(-2*Math.PI*9500.0/rate);tankHpCoeff=Math.Exp(-2*Math.PI*75.0/rate);
            // Smooth dual quadrature LFOs (0.53 Hz and 0.71 Hz) for lush chorus motion without pitch wobble
            lfoStep1=2*Math.PI*0.53/rate;lfoStep2=2*Math.PI*0.71/rate;
            Configure(2.2,.35);
        }
        public void Configure(double decay,double damp){
            damping=AudioMath.Clamp(damp,0,.85,.35);
            decay=AudioMath.Clamp(decay,.3,8.0,2.2);
            // Average half-loop time is ~0.27s; compute exact RT60 (-60 dB) loop gain
            double loopSeconds=(d1L+d2L+d1R+d2R)/(2.0*rate);
            decayGain=Math.Min(.965,Math.Max(.15,Math.Pow(.001,loopSeconds/decay)));
        }
        public void Process(double l,double r,out double wetL,out double wetR){
            // Clean input conditioning: HPF removes low mud, LPF tames harsh sibilance
            inHpL=inHpCoeff*inHpL+(1-inHpCoeff)*l;double xL=l-inHpL;
            inHpR=inHpCoeff*inHpR+(1-inHpCoeff)*r;double xR=r-inHpR;
            inLpL=inLpCoeff*inLpL+(1-inLpCoeff)*xL;xL=inLpL;
            inLpR=inLpCoeff*inLpR+(1-inLpCoeff)*xR;xR=inLpR;
            // Pre-delay keeps vocal transients clear before reverb blooms
            preL.Write(xL);preR.Write(xR);
            double sL=preL.Read(preDelaySamples),sR=preR.Read(preDelaySamples);
            // 4-stage series input diffusion
            for(int i=0;i<4;i++){sL=inDiffL[i].Process(sL);sR=inDiffR[i].Process(sR);}
            // Advance quadrature LFOs
            phase1+=lfoStep1;if(phase1>6.283185307179586)phase1-=6.283185307179586;
            phase2+=lfoStep2;if(phase2>6.283185307179586)phase2-=6.283185307179586;
            double lfo1=Math.Sin(phase1),lfo1q=Math.Cos(phase1),lfo2=Math.Sin(phase2),lfo2q=Math.Cos(phase2);
            // Cross-coupled Figure-8 tank: left half feeds right half and vice versa
            double inTankL=sL*0.5+tankOutR*decayGain;
            double inTankR=sR*0.5+tankOutL*decayGain;
            // Tank Left half
            double tL=tankAp1L.Process(inTankL,lfo1);
            del1L.Write(tL);double d1OutL=del1L.Read(d1L);
            dampL=d1OutL*(1-damping)+dampL*damping;if(Math.Abs(dampL)<1e-20)dampL=0;
            tankHpL=tankHpCoeff*tankHpL+(1-tankHpCoeff)*dampL;double hpOutL=dampL-tankHpL;
            double ap2OutL=tankAp2L.Process(hpOutL,lfo2);
            del2L.Write(ap2OutL);tankOutL=del2L.Read(d2L);
            // Tank Right half
            double tR=tankAp1R.Process(inTankR,lfo1q);
            del1R.Write(tR);double d1OutR=del1R.Read(d1R);
            dampR=d1OutR*(1-damping)+dampR*damping;if(Math.Abs(dampR)<1e-20)dampR=0;
            tankHpR=tankHpCoeff*tankHpR+(1-tankHpCoeff)*dampR;double hpOutR=dampR-tankHpR;
            double ap2OutR=tankAp2R.Process(hpOutR,lfo2q);
            del2R.Write(ap2OutR);tankOutR=del2R.Read(d2R);
            // Multi-tap decorrelated stereo readout (alternating polarity for wide hall image)
            double outL=del1R.Read(tapL[0])+del1R.Read(tapL[1])-del2R.Read(tapL[2])+del2R.Read(tapL[3])-del1L.Read(tapL[4])-del2L.Read(tapL[5])-del1L.Read(tapL[6]);
            double outR=del1L.Read(tapR[0])+del1L.Read(tapR[1])-del2L.Read(tapR[2])+del2L.Read(tapR[3])-del1R.Read(tapR[4])-del2R.Read(tapR[5])-del1R.Read(tapR[6]);
            wetL=outL*0.38;wetR=outR*0.38;
        }
    }
    // A real summed stereo subgroup. The compressor uses a linked stereo soft-knee envelope.
    internal sealed class AudioGroupDsp {
        private AudioChannelDsp eqL=new AudioChannelDsp(),eqR=new AudioChannelDsp();private string id;private double gain,envelope,slowEnvelope,wet;
        public string Id {get{return id;}}public double Left,Right,Reduction;
        public void Configure(AudioParameters.Group p){if(id!=p.id){id=p.id;eqL=new AudioChannelDsp();eqR=new AudioChannelDsp();gain=envelope=slowEnvelope=wet=Left=Right=Reduction=0;}eqL.Configure(p.eq);eqR.Configure(p.eq);}
        public double Gain {get{return gain;}}
        public void Process(double l,double r,AudioParameters.Group p,double smooth,out double outL,out double outR){double u,v;l=eqL.Process(l,p.eq,smooth,out u,out v);r=eqR.Process(r,p.eq,smooth,out u,out v);double magnitude=Math.Max(Math.Abs(l),Math.Abs(r)),fastCoeff=magnitude>envelope?p.comp.attack:p.comp.release,slowCoeff=magnitude>slowEnvelope?p.comp.attack:p.comp.slowRelease;envelope=fastCoeff*envelope+(1-fastCoeff)*magnitude;slowEnvelope=slowCoeff*slowEnvelope+(1-slowCoeff)*magnitude;wet+=(p.comp.compWet-wet)*smooth;double comp=AudioDynamicsMath.SoftKneeGain(Math.Max(envelope,slowEnvelope*0.85),p.comp.compThresholdDb,p.comp.ratio);Reduction=Math.Max(0,-AudioMath.Db(Math.Max(.000001,1+(comp-1)*wet)));double makeup=1+(comp*p.comp.makeup-1)*wet;gain+=(p.gain-gain)*smooth;outL=l*makeup*gain;outR=r*makeup*gain;Left=Math.Max(Left,Math.Abs(outL));Right=Math.Max(Right,Math.Abs(outR));}
    }
    // Pro-L style transparent 2 ms lookahead brickwall limiter with dual-stage release.
    internal sealed class AudioLookaheadLimiter {
        private readonly float[] bufL,bufR;private readonly double[] peakRing;private readonly int size;private int at;
        private readonly double attackCoeff,fastRel,slowRel;private double envFast=1,envSlow=1;
        public AudioLookaheadLimiter(int sampleRate){
            size=Math.Max(8,(int)Math.Round(sampleRate*0.002));
            bufL=new float[size];bufR=new float[size];peakRing=new double[size];
            attackCoeff=Math.Exp(-1.0/(size*0.35));fastRel=AudioMath.Coefficient(35,sampleRate);slowRel=AudioMath.Coefficient(180,sampleRate);
        }
        public double Process(ref double left,ref double right,double ceiling){
            double inPeak=Math.Max(Math.Abs(left),Math.Abs(right));
            double outL=bufL[at],outR=bufR[at];
            bufL[at]=(float)left;bufR[at]=(float)right;peakRing[at]=inPeak;
            if(++at==size)at=0;
            double maxPeak=0;for(int i=0;i<size;i++)if(peakRing[i]>maxPeak)maxPeak=peakRing[i];
            double target=maxPeak>ceiling?ceiling/maxPeak:1;
            envFast=target<envFast?attackCoeff*envFast+(1-attackCoeff)*target:fastRel*envFast+(1-fastRel)*target;
            envSlow=target<envSlow?attackCoeff*envSlow+(1-attackCoeff)*target:slowRel*envSlow+(1-slowRel)*target;
            double gain=Math.Min(envFast,envSlow);
            double l=outL*gain,r=outR*gain,postPeak=Math.Max(Math.Abs(l),Math.Abs(r));
            if(postPeak>ceiling){double trim=ceiling/postPeak;l*=trim;r*=trim;gain*=trim;}
            left=l;right=r;return gain;
        }
    }
    internal sealed class AudioDsp {
        private readonly int rate,inputs;private readonly AudioChannelDsp[] channels;private readonly AudioChannelDsp masterL=new AudioChannelDsp(),masterR=new AudioChannelDsp();
        private readonly AudioGroupDsp[] groupDsp=new AudioGroupDsp[AudioParameters.MaxGroups];private readonly double[] groupL=new double[AudioParameters.MaxGroups],groupR=new double[AudioParameters.MaxGroups],groupRevL=new double[AudioParameters.MaxGroups],groupRevR=new double[AudioParameters.MaxGroups],groupEchoL=new double[AudioParameters.MaxGroups],groupEchoR=new double[AudioParameters.MaxGroups];private volatile int groupCount;private readonly double[] peaks,prePeaks,postPeaks,squares;private readonly float[] delayed,echo;private readonly AudioRoomReverb room;private readonly AudioLookaheadLimiter lookaheadLimiter;private int delayAt,echoAt;private double masterGain,monitorGain,muting,monitoring,limiterGain=1,delayFade=1,reverbGain,echoGain,masterEnvelope,masterSlowEnvelope,masterCompWet,masterCompGain=1,masterReductionGain=1,mediaGain=1;private int oldDelay,newDelay;private readonly double smooth;
        private AudioParameters parameters,applied;public readonly float[] Broadcast,Monitor,SoloBus;public volatile bool HasSolo;public long Frames,InvalidSamples,Clips;public double MasterLeft,MasterRight,MasterRmsLeft,MasterRmsRight,LimiterReduction,MasterReduction,ProcessingMs,MediaLeft,MediaRight;
        public AudioDsp(int sampleRate,int inputChannels,int maximumFrames){rate=sampleRate;inputs=inputChannels;smooth=1-AudioMath.Coefficient(5,rate);channels=new AudioChannelDsp[inputs];for(int i=0;i<inputs;i++)channels[i]=new AudioChannelDsp();peaks=new double[inputs];prePeaks=new double[inputs];postPeaks=new double[inputs];squares=new double[inputs];Broadcast=new float[maximumFrames*2];Monitor=new float[maximumFrames*2];SoloBus=new float[maximumFrames*2];delayed=new float[(rate*3+2)*2];echo=new float[(rate*2+2)*2];room=new AudioRoomReverb(rate);lookaheadLimiter=new AudioLookaheadLimiter(rate);for(int i=0;i<groupDsp.Length;i++)groupDsp[i]=new AudioGroupDsp();}
        public void Configure(AudioMix value){if(value.channels.Length!=inputs)throw new ArgumentException("The mixer profile does not match the selected input channel count.");Volatile.Write(ref parameters,AudioParameters.Build(value,rate));}
        public AudioChannelDsp[] Meters {get{return channels;}}
        public AudioGroupDsp[] GroupMeters {get{var n=groupCount;var result=new AudioGroupDsp[n];Array.Copy(groupDsp,result,n);return result;}}
        public void Process(float[] input,int frames){Process(input,frames,null);}
        public void Process(float[] input,int frames,float[] media){var started=System.Diagnostics.Stopwatch.GetTimestamp();var p=Volatile.Read(ref parameters);if(p==null)return;if(frames*2>Broadcast.Length||input.Length<frames*inputs)throw new ArgumentException("Audio block exceeds the prepared buffers.");
            if(!Object.ReferenceEquals(p,applied)){for(int c=0;c<inputs;c++)channels[c].Configure(p.channels[c]);for(int g=0;g<p.groups.Length;g++)groupDsp[g].Configure(p.groups[g]);groupCount=p.groups.Length;masterL.Configure(p.masterEq);masterR.Configure(p.masterEq);room.Configure(p.reverbDecay,p.reverbDamping);if(applied==null){oldDelay=newDelay=p.delayFrames;delayFade=1;}else if(p.delayFrames!=newDelay){oldDelay=newDelay;newDelay=p.delayFrames;delayFade=0;}applied=p;}
            Array.Clear(peaks,0,inputs);Array.Clear(prePeaks,0,inputs);Array.Clear(postPeaks,0,inputs);Array.Clear(squares,0,inputs);bool solo=false;for(int c=0;c<inputs;c++)solo|=p.channels[c].solo&&p.channels[c].enabled;HasSolo=solo;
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
                double masterMagnitude=Math.Max(Math.Abs(left),Math.Abs(right)),masterFast=masterMagnitude>masterEnvelope?p.master.attack:p.master.release,masterSlow=masterMagnitude>masterSlowEnvelope?p.master.attack:p.master.slowRelease;masterEnvelope=masterFast*masterEnvelope+(1-masterFast)*masterMagnitude;masterSlowEnvelope=masterSlow*masterSlowEnvelope+(1-masterSlow)*masterMagnitude;masterCompWet+=(p.master.compWet-masterCompWet)*smooth;double compressed=AudioDynamicsMath.SoftKneeGain(Math.Max(masterEnvelope,masterSlowEnvelope*0.85),p.master.compThresholdDb,p.master.ratio);masterReductionGain=1+(compressed-1)*masterCompWet;masterCompGain=1+(compressed*p.master.makeup-1)*masterCompWet;left*=masterCompGain;right*=masterCompGain;
                masterGain+=(p.masterGain-masterGain)*smooth;muting+=((p.mute?0:1)-muting)*smooth;monitorGain+=(p.monitorGain-monitorGain)*smooth;monitoring+=((p.monitorMute?0:1)-monitoring)*smooth;left*=masterGain;right*=masterGain;
                double peak=Math.Max(Math.Abs(left),Math.Abs(right));if(peak>=1)Interlocked.Increment(ref Clips);if(p.limiter){limiterGain=lookaheadLimiter.Process(ref left,ref right,p.ceiling);}else limiterGain=1;
                left=Math.Max(-1,Math.Min(1,left));right=Math.Max(-1,Math.Min(1,right));int delayLength=delayed.Length/2;delayed[delayAt*2]=(float)left;delayed[delayAt*2+1]=(float)right;delayFade=Math.Min(1,delayFade+1.0/(rate*.05));int a=(delayAt-oldDelay+delayLength)%delayLength,b=(delayAt-newDelay+delayLength)%delayLength;left=(delayed[a*2]*(1-delayFade)+delayed[b*2]*delayFade)*muting;right=(delayed[a*2+1]*(1-delayFade)+delayed[b*2+1]*delayFade)*muting;delayAt=(delayAt+1)%delayLength;
                Broadcast[f*2]=(float)left;Broadcast[f*2+1]=(float)right;double sL=Math.Max(-1,Math.Min(1,solo?listenL:left)),sR=Math.Max(-1,Math.Min(1,solo?listenR:right));SoloBus[f*2]=(float)sL;SoloBus[f*2+1]=(float)sR;Monitor[f*2]=(float)(sL*monitorGain*monitoring);Monitor[f*2+1]=(float)(sR*monitorGain*monitoring);masterPeakL=Math.Max(masterPeakL,Math.Abs(left));masterPeakR=Math.Max(masterPeakR,Math.Abs(right));masterSquareL+=left*left;masterSquareR+=right*right;
            }
            MediaLeft=mediaPeakL;MediaRight=mediaPeakR;MasterReduction=Math.Max(0,-AudioMath.Db(Math.Max(.000001,masterReductionGain)));LimiterReduction=p.limiter?Math.Max(0,-AudioMath.Db(Math.Max(.000001,limiterGain))):0;Interlocked.Add(ref Frames,frames);for(int c=0;c<inputs;c++)channels[c].Meter(peaks[c],prePeaks[c],postPeaks[c],squares[c],frames,Frames,rate);MasterLeft=masterPeakL;MasterRight=masterPeakR;MasterRmsLeft=Math.Sqrt(masterSquareL/Math.Max(1,frames));MasterRmsRight=Math.Sqrt(masterSquareR/Math.Max(1,frames));ProcessingMs=(System.Diagnostics.Stopwatch.GetTimestamp()-started)*1000.0/System.Diagnostics.Stopwatch.Frequency;
        }
    }
}
