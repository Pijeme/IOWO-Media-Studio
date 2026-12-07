// Copyright IOWO Media Studio contributors. MIT license (see LICENSE.IOWO).
#pragma once
// Fundamental fixed-width types keep the same buffer code usable in WDK and
// user-mode tests without pulling the user-mode CRT into a kernel compilation.
using IowoSample=short;
using IowoCount=unsigned int;
using IowoCounter=unsigned long long;
static_assert(sizeof(IowoSample)==2 && sizeof(IowoCount)==4 && sizeof(IowoCounter)==8,"Unsupported PCM integer widths");

// Caller serializes access. POD storage: no allocation, files, waits or runtime dependencies.
// Exactly 48 kHz, stereo, signed little-endian PCM16. 250 ms bounded history.
struct IowoCableCursor { IowoCounter frame, epoch; bool ready; };
struct IowoCableRing {
    static constexpr IowoCount Capacity=12000, Target=960;
    IowoSample samples[Capacity*2];
    IowoCounter written, epoch, dropped;
    void Reset(){written=0;dropped=0;++epoch;if(!epoch)epoch=1;}
    void Push(const IowoSample* input,IowoCount frames){
        if(frames>Capacity){input+=(frames-Capacity)*2;frames=Capacity;}
        for(IowoCount f=0;f<frames;++f){IowoCount at=static_cast<IowoCount>(written%Capacity)*2;samples[at]=input[f*2];samples[at+1]=input[f*2+1];++written;}
    }
    void Read(IowoCableCursor& cursor,IowoSample* output,IowoCount frames){
        for(IowoCount i=0;i<frames*2;++i)output[i]=0;
        if(frames>Capacity-Target){cursor.ready=false;cursor.frame=written;cursor.epoch=epoch;return;}
        if(cursor.epoch!=epoch){cursor.frame=written>Target?written-Target:0;cursor.epoch=epoch;cursor.ready=false;}
        if(cursor.frame>written||written-cursor.frame>Capacity){cursor.frame=written>Target+frames?written-Target-frames:0;cursor.ready=false;++dropped;}
        IowoCounter available=written-cursor.frame;
        if(!cursor.ready){if(available<Target+frames)return;cursor.ready=true;}
        if(available<frames){cursor.ready=false;cursor.frame=written;return;}
        // A delayed client cannot accumulate seconds of old service audio.
        if(available>Target+frames+2400){cursor.frame=written-Target-frames;++dropped;}
        for(IowoCount f=0;f<frames;++f){IowoCount at=static_cast<IowoCount>(cursor.frame%Capacity)*2;output[f*2]=samples[at];output[f*2+1]=samples[at+1];++cursor.frame;}
    }
};
