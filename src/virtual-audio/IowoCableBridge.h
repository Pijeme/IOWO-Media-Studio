// Copyright IOWO Media Studio contributors. MIT license (see LICENSE.IOWO).
#pragma once
#include <ntddk.h>
#include "IowoCableRing.h"
void IowoCableInitialize();
bool IowoCableClaim(void* owner);
void IowoCableRelease(void* owner);
void IowoCableRunning(void* owner,bool running);
void IowoCableWrite(void* owner,const BYTE* input,ULONG bytes);
void IowoCableRead(IowoCableCursor& cursor,BYTE* output,ULONG bytes);
