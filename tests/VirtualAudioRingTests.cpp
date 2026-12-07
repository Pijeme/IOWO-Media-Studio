#include "../src/virtual-audio/IowoCableRing.h"
#include <stdint.h>
#include <assert.h>
#include <stdio.h>
#include <thread>
#include <mutex>

int main(){
    static IowoCableRing ring={};ring.Reset();IowoCableCursor a={},b={};int16_t input[3840],out[1920],second[1920];
    for(int i=0;i<1920;++i){input[i*2]=1234;input[i*2+1]=-2345;}
    ring.Read(a,out,960);for(auto v:out)assert(v==0);puts("No producer yields silence: PASS");
    ring.Push(input,1920);ring.Read(a,out,960); // reader attaches at the current tail, then primes
    ring.Push(input,960);ring.Read(a,out,960);for(int i=0;i<960;++i){assert(out[i*2]==1234);assert(out[i*2+1]==-2345);}puts("Stereo channels and PCM values preserved: PASS");
    ring.Read(b,second,960);ring.Push(input,960);ring.Read(a,out,960);ring.Read(b,second,960);for(int i=0;i<1920;++i)assert(out[i]==second[i]);puts("Independent microphone clients do not consume each other's audio: PASS");
    for(int i=0;i<100;++i)ring.Push(input,960);ring.Read(a,out,960);assert(ring.written-a.frame<=IowoCableRing::Target+960);assert(ring.dropped>0);puts("Stalled clients discard stale audio with bounded latency: PASS");
    ring.Reset();ring.Read(a,out,960);for(auto v:out)assert(v==0);puts("Producer restart cannot replay old worship audio: PASS");
    static int16_t large[IowoCableRing::Capacity*2];ring.Read(a,large,IowoCableRing::Capacity);for(auto v:large)assert(v==0);puts("Oversized requests are silent without reading out of bounds: PASS");
    // Exercise six readers against irregular render/capture callback sizes under the caller lock.
    std::mutex gate;std::thread producer([&](){for(int i=0;i<10000;++i){std::lock_guard<std::mutex> guard(gate);ring.Push(input,480);}});
    std::thread readers[6];for(auto& reader:readers)reader=std::thread([&](){IowoCableCursor c={};int16_t result[960];for(int i=0;i<10000;++i){std::lock_guard<std::mutex> guard(gate);ring.Read(c,result,480);for(int f=0;f<480;++f){assert(result[f*2]==0||result[f*2]==1234);assert(result[f*2+1]==0||result[f*2+1]==-2345);}}});producer.join();for(auto& reader:readers)reader.join();puts("Concurrent producer and six serialized readers preserve frame boundaries: PASS");
    return 0;
}
