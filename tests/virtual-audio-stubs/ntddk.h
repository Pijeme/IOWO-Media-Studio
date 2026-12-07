// User-mode test doubles only. Never included in the Windows driver build.
#pragma once
#include <stdint.h>
#include <string.h>
#include <mutex>
#include <atomic>
using BYTE=unsigned char;
using ULONG=uint32_t;
using LONGLONG=int64_t;
using KIRQL=unsigned char;
using KSPIN_LOCK=std::mutex;
struct LARGE_INTEGER { LONGLONG QuadPart; };
inline std::atomic<LONGLONG> IowoTestTicks{1000};
inline void KeInitializeSpinLock(KSPIN_LOCK*){}
inline void KeAcquireSpinLock(KSPIN_LOCK* lock,KIRQL* irql){*irql=0;lock->lock();}
inline void KeReleaseSpinLock(KSPIN_LOCK* lock,KIRQL){lock->unlock();}
inline LARGE_INTEGER KeQueryPerformanceCounter(LARGE_INTEGER* frequency){if(frequency)frequency->QuadPart=1000;return {IowoTestTicks.load()};}
inline void RtlZeroMemory(void* output,ULONG bytes){memset(output,0,bytes);}
