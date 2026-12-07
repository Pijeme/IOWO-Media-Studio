// Copyright IOWO Media Studio contributors. MIT license (see LICENSE.IOWO).
#include <sysvad.h>
#include "IowoCableBridge.h"

// Static driver data is nonpaged. Existing PortCls stream position lock -> bridge lock;
// no path takes those locks in the reverse order. No allocations on the audio callback.
static KSPIN_LOCK gate;
static IowoCableRing ring;
static void* writer;
static bool running;
static LONGLONG lastWrite, frequency;
void IowoCableInitialize(){KeInitializeSpinLock(&gate);ring.Reset();LARGE_INTEGER hz;KeQueryPerformanceCounter(&hz);frequency=hz.QuadPart;}
bool IowoCableClaim(void* owner){KIRQL irql;KeAcquireSpinLock(&gate,&irql);bool granted=writer==nullptr||writer==owner;if(granted){writer=owner;running=false;ring.Reset();}KeReleaseSpinLock(&gate,irql);return granted;}
void IowoCableRelease(void* owner){KIRQL irql;KeAcquireSpinLock(&gate,&irql);if(writer==owner){writer=nullptr;running=false;ring.Reset();}KeReleaseSpinLock(&gate,irql);}
void IowoCableRunning(void* owner,bool value){KIRQL irql;KeAcquireSpinLock(&gate,&irql);if(writer==owner&&running!=value){running=value;lastWrite=0;ring.Reset();}KeReleaseSpinLock(&gate,irql);}
void IowoCableWrite(void* owner,const BYTE* input,ULONG bytes){if(!bytes||bytes%4)return;KIRQL irql;KeAcquireSpinLock(&gate,&irql);if(writer==owner&&running){ring.Push(reinterpret_cast<const IowoSample*>(input),bytes/4);lastWrite=KeQueryPerformanceCounter(nullptr).QuadPart;}KeReleaseSpinLock(&gate,irql);}
void IowoCableRead(IowoCableCursor& cursor,BYTE* output,ULONG bytes){RtlZeroMemory(output,bytes);if(!bytes||bytes%4)return;KIRQL irql;KeAcquireSpinLock(&gate,&irql);LONGLONG now=KeQueryPerformanceCounter(nullptr).QuadPart;if(running&&lastWrite>0&&now-lastWrite<frequency/4)ring.Read(cursor,reinterpret_cast<IowoSample*>(output),bytes/4);else{cursor.ready=false;cursor.frame=ring.written;cursor.epoch=ring.epoch;}KeReleaseSpinLock(&gate,irql);}
