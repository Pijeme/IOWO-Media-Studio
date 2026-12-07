#include "../src/virtual-audio/IowoCableBridge.h"
#include <assert.h>
#include <stdio.h>
#include <thread>

static bool silent(const int16_t* data){for(unsigned i=0;i<1920;++i)if(data[i])return false;return true;}
int main(){
    int producer=0,other=0;int16_t in[1920],out[1920];for(unsigned f=0;f<960;++f){in[f*2]=1200;in[f*2+1]=-2400;}
    IowoCableInitialize();assert(IowoCableClaim(&producer));assert(!IowoCableClaim(&other));puts("Only one render producer can own the cable: PASS");
    IowoCableCursor cursor={};IowoCableRead(cursor,reinterpret_cast<BYTE*>(out),sizeof(out));assert(silent(out));
    IowoCableRunning(&other,true);IowoCableWrite(&other,reinterpret_cast<const BYTE*>(in),sizeof(in));IowoCableRead(cursor,reinterpret_cast<BYTE*>(out),sizeof(out));assert(silent(out));puts("A non-owner cannot feed or enable the microphone: PASS");
    IowoCableRunning(&producer,true);IowoCableRead(cursor,reinterpret_cast<BYTE*>(out),sizeof(out));for(unsigned b=0;b<3;++b)IowoCableWrite(&producer,reinterpret_cast<const BYTE*>(in),sizeof(in));IowoCableRead(cursor,reinterpret_cast<BYTE*>(out),sizeof(out));for(unsigned f=0;f<960;++f){assert(out[f*2]==1200);assert(out[f*2+1]==-2400);}puts("Actual bridge wrapper transfers stereo PCM values: PASS");
    IowoTestTicks.fetch_add(251);IowoCableRead(cursor,reinterpret_cast<BYTE*>(out),sizeof(out));assert(silent(out));puts("A stalled producer becomes silent after the freshness deadline: PASS");
    IowoCableRunning(&producer,false);IowoCableRead(cursor,reinterpret_cast<BYTE*>(out),sizeof(out));assert(silent(out));IowoCableRunning(&producer,true);IowoCableRead(cursor,reinterpret_cast<BYTE*>(out),sizeof(out));assert(silent(out));puts("Pause and restart discard old broadcast audio: PASS");
    // Exercise the exact wrapper's lock ordering without running kernel code or opening devices.
    std::thread writer([&](){for(int i=0;i<5000;++i)IowoCableWrite(&producer,reinterpret_cast<const BYTE*>(in),sizeof(in));});
    std::thread readers[4];for(auto& reader:readers)reader=std::thread([](){IowoCableCursor c={};int16_t block[1920];for(int i=0;i<5000;++i){IowoCableRead(c,reinterpret_cast<BYTE*>(block),sizeof(block));for(unsigned f=0;f<960;++f){assert(block[f*2]==0||block[f*2]==1200);assert(block[f*2+1]==0||block[f*2+1]==-2400);}}});writer.join();for(auto& reader:readers)reader.join();puts("Concurrent wrapper writers and readers preserve stereo boundaries: PASS");
    IowoCableRelease(&other);assert(!IowoCableClaim(&other));IowoCableRelease(&producer);IowoCableRead(cursor,reinterpret_cast<BYTE*>(out),sizeof(out));assert(silent(out));assert(IowoCableClaim(&other));IowoCableRelease(&other);puts("Producer release yields silence and permits a clean reconnect: PASS");
}
