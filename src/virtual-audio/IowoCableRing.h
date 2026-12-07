// Copyright IOWO Media Studio contributors. MIT license (see LICENSE.IOWO).
#pragma once
#include <stdint.h>

// Caller serializes access. POD storage: no allocation, files, waits or runtime dependencies.
// Exactly 48 kHz, stereo, signed little-endian PCM16. 250 ms bounded history.
struct IowoCableCursor { uint64_t frame, epoch; bool ready; };
struct IowoCableRing {
    static constexpr uint32_t Capacity=12000, Target=960;
    int16_t samples[Capacity*2];
    uint64_t written, epoch, dropped;
    void Reset(){written=0;dropped=0;++epoch;if(!epoch)epoch=1;}
    void Push(const int16_t* input,uint32_t frames){
        if(frames>Capacity){input+=(frames-Capacity)*2;frames=Capacity;}
        for(uint32_t f=0;f<frames;++f){uint32_t at=static_cast<uint32_t>(written%Capacity)*2;samples[at]=input[f*2];samples[at+1]=input[f*2+1];++written;}
    }
    void Read(IowoCableCursor& cursor,int16_t* output,uint32_t frames){
        for(uint32_t i=0;i<frames*2;++i)output[i]=0;
        if(frames>Capacity-Target){cursor.ready=false;cursor.frame=written;cursor.epoch=epoch;return;}
        if(cursor.epoch!=epoch){cursor.frame=written>Target?written-Target:0;cursor.epoch=epoch;cursor.ready=false;}
        if(cursor.frame>written||written-cursor.frame>Capacity){cursor.frame=written>Target+frames?written-Target-frames:0;cursor.ready=false;++dropped;}
        uint64_t available=written-cursor.frame;
        if(!cursor.ready){if(available<Target+frames)return;cursor.ready=true;}
        if(available<frames){cursor.ready=false;cursor.frame=written;return;}
        // A delayed client cannot accumulate seconds of old service audio.
        if(available>Target+frames+2400){cursor.frame=written-Target-frames;++dropped;}
        for(uint32_t f=0;f<frames;++f){uint32_t at=static_cast<uint32_t>(cursor.frame%Capacity)*2;output[f*2]=samples[at];output[f*2+1]=samples[at+1];++cursor.frame;}
    }
};
