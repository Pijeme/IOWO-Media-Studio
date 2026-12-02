#include "CameraApi.h"
#include <algorithm>
#include <cstdio>

namespace {
std::atomic<long> objects{0};
HMODULE thisModule=nullptr;

// Latest-frame mailbox: writer publishes odd/even sequence numbers. Readers
// never block the compositor and never use a partially written frame.
class FrameReader {
    HANDLE file=INVALID_HANDLE_VALUE, mapping=nullptr;
    const BYTE* view=nullptr;
    ULONGLONG nextOpen=0;
    ULONGLONG lastGood=0;
    std::vector<BYTE> staging=std::vector<BYTE>(FRAME_BYTES);
public:
    ~FrameReader(){ if(view) UnmapViewOfFile(view); if(mapping) CloseHandle(mapping); if(file!=INVALID_HANDLE_VALUE) CloseHandle(file); }
    bool read(std::vector<BYTE>& rgba) {
        ULONGLONG now=GetTickCount64();
        if(!view && now>=nextOpen) {
            nextOpen=now+1000;
            file=CreateFileW(FramePath().c_str(),GENERIC_READ,FILE_SHARE_READ|FILE_SHARE_WRITE|FILE_SHARE_DELETE,nullptr,OPEN_EXISTING,FILE_ATTRIBUTE_NORMAL,nullptr);
            if(file==INVALID_HANDLE_VALUE) return false;
            LARGE_INTEGER length{};
            if(!GetFileSizeEx(file,&length) || length.QuadPart<HEADER_BYTES+FRAME_BYTES){ CloseHandle(file); file=INVALID_HANDLE_VALUE; return false; }
            mapping=CreateFileMappingW(file,nullptr,PAGE_READONLY,0,0,nullptr);
            if(mapping) view=static_cast<const BYTE*>(MapViewOfFile(mapping,FILE_MAP_READ,0,0,HEADER_BYTES+FRAME_BYTES));
            if(!view){ if(mapping) CloseHandle(mapping); mapping=nullptr; CloseHandle(file); file=INVALID_HANDLE_VALUE; return false; }
        }
        if(!view) return false;
        auto header=reinterpret_cast<const UINT*>(view);
        if(header[0]!=FRAME_MAGIC || header[1]!=1 || header[2]!=WIDTH || header[3]!=HEIGHT || header[4]!=WIDTH*4 || header[5]!=FRAME_BYTES) return false;
        auto sequence=reinterpret_cast<const volatile LONG*>(view+24);
        for(int attempt=0;attempt<3;++attempt) {
            LONG before=*sequence; if(before&1) continue;
            MemoryBarrier();
            ULONGLONG heartbeat; memcpy(&heartbeat,view+32,sizeof(heartbeat));
            if(!heartbeat) return false;
            memcpy(staging.data(),view+HEADER_BYTES,FRAME_BYTES); MemoryBarrier();
            if(before==*sequence){
                ULONGLONG checked=GetTickCount64();
                if(heartbeat>checked || checked-heartbeat>2000)return false;
                rgba.swap(staging);lastGood=checked;return true;
            }
        }
        // A writer may be mid-copy when a capture request arrives. Reuse the
        // last complete frame briefly instead of flashing the standby image.
        return lastGood && GetTickCount64()-lastGood<2000;
    }
};
BYTE clamp(int v){ return static_cast<BYTE>(std::clamp(v,0,255)); }
void Standby(std::vector<BYTE>& pixels) {
    for(UINT y=0;y<HEIGHT;++y) for(UINT x=0;x<WIDTH;++x) {
        UINT i=(y*WIDTH+x)*4; bool stripe=(x/160)%2;
        pixels[i]=stripe?18:12; pixels[i+1]=stripe?30:20; pixels[i+2]=stripe?46:32; pixels[i+3]=255;
        if(y>HEIGHT-28){ pixels[i]=22; pixels[i+1]=150; pixels[i+2]=170; }
    }
}
void ToNV12(const std::vector<BYTE>& rgba,BYTE* out) {
    // BT.601 limited-range NV12. Average each 2x2 block before chroma conversion.
    BYTE* uv=out+WIDTH*HEIGHT;
    for(UINT y=0;y<HEIGHT;y+=2) for(UINT x=0;x<WIDTH;x+=2) {
        int r=0,g=0,b=0;
        for(UINT dy=0;dy<2;++dy) for(UINT dx=0;dx<2;++dx) {
            const BYTE* p=&rgba[((y+dy)*WIDTH+x+dx)*4];
            out[(y+dy)*WIDTH+x+dx]=clamp(((66*p[0]+129*p[1]+25*p[2]+128)>>8)+16);
            r+=p[0];g+=p[1];b+=p[2];
        }
        r=(r+2)/4;g=(g+2)/4;b=(b+2)/4;
        uv[(y/2)*WIDTH+x]=clamp(((-38*r-74*g+112*b+128)>>8)+128);
        uv[(y/2)*WIDTH+x+1]=clamp(((112*r-94*g-18*b+128)>>8)+128);
    }
}
class Source;
class Stream final : public IOWOMediaStream2 {
    std::atomic<ULONG> refs{1}; std::recursive_mutex guard;
    Ptr<IMFMediaEventQueue> events; Ptr<IMFStreamDescriptor> descriptor;
    Source* owner; bool shutdown=false; MF_STREAM_STATE state=MF_STREAM_STATE_STOPPED;
    FrameReader frames; std::vector<BYTE> rgba=std::vector<BYTE>(FRAME_BYTES);
    LONGLONG lastTime=0; bool first=true;
public:
    explicit Stream(Source* source):owner(source){ ++objects; }
    ~Stream(){ --objects; }
    HRESULT init() {
        CHECK_HR(MFCreateEventQueue(events.put()));
        Ptr<IMFMediaType> type; CHECK_HR(MFCreateMediaType(type.put()));
        CHECK_HR(type->SetGUID(MF_MT_MAJOR_TYPE,MFMediaType_Video));
        CHECK_HR(type->SetGUID(MF_MT_SUBTYPE,MFVideoFormat_NV12));
        CHECK_HR(MFSetAttributeSize(type.get(),MF_MT_FRAME_SIZE,WIDTH,HEIGHT));
        CHECK_HR(MFSetAttributeRatio(type.get(),MF_MT_FRAME_RATE,30,1));
        CHECK_HR(MFSetAttributeRatio(type.get(),MF_MT_PIXEL_ASPECT_RATIO,1,1));
        CHECK_HR(type->SetUINT32(MF_MT_INTERLACE_MODE,MFVideoInterlace_Progressive));
        CHECK_HR(type->SetUINT32(MF_MT_ALL_SAMPLES_INDEPENDENT,TRUE));
        CHECK_HR(type->SetUINT32(MF_MT_FIXED_SIZE_SAMPLES,TRUE));
        CHECK_HR(type->SetUINT32(MF_MT_SAMPLE_SIZE,WIDTH*HEIGHT*3/2));
        CHECK_HR(type->SetUINT32(MF_MT_DEFAULT_STRIDE,WIDTH));
        CHECK_HR(type->SetUINT32(MF_MT_YUV_MATRIX,MFVideoTransferMatrix_BT601));
        CHECK_HR(type->SetUINT32(MF_MT_VIDEO_NOMINAL_RANGE,MFNominalRange_16_235));
        IMFMediaType* list[]={type.get()};
        CHECK_HR(MFCreateStreamDescriptor(0,1,list,descriptor.put()));
        Ptr<IMFMediaTypeHandler> handler; CHECK_HR(descriptor->GetMediaTypeHandler(handler.put()));
        CHECK_HR(handler->SetCurrentMediaType(type.get()));
        CHECK_HR(descriptor->SetGUID(STREAM_CATEGORY,PINNAME_VIDEO_CAPTURE));
        CHECK_HR(descriptor->SetUINT32(STREAM_ID,0));
        CHECK_HR(descriptor->SetUINT32(STREAM_SHARED,1));
        CHECK_HR(descriptor->SetUINT32(STREAM_COLOR,1));
        return S_OK;
    }
    HRESULT STDMETHODCALLTYPE QueryInterface(REFIID id,void** out) override {
        if(!out) return E_POINTER; *out=nullptr;
        if(id==IID_IUnknown || id==IID_IMFMediaEventGenerator || id==IID_IMFMediaStream || id==IID_IOWOStream2) *out=static_cast<IOWOMediaStream2*>(this);
        if(!*out) return E_NOINTERFACE; AddRef(); return S_OK;
    }
    ULONG STDMETHODCALLTYPE AddRef() override { return ++refs; }
    ULONG STDMETHODCALLTYPE Release() override { ULONG n=--refs; if(!n) delete this; return n; }
    HRESULT STDMETHODCALLTYPE GetEvent(DWORD f,IMFMediaEvent** e) override { return events->GetEvent(f,e); }
    HRESULT STDMETHODCALLTYPE BeginGetEvent(IMFAsyncCallback* c,IUnknown* s) override { return events->BeginGetEvent(c,s); }
    HRESULT STDMETHODCALLTYPE EndGetEvent(IMFAsyncResult* r,IMFMediaEvent** e) override { return events->EndGetEvent(r,e); }
    HRESULT STDMETHODCALLTYPE QueueEvent(MediaEventType t,REFGUID g,HRESULT h,const PROPVARIANT* v) override { return events->QueueEventParamVar(t,g,h,v); }
    HRESULT STDMETHODCALLTYPE GetMediaSource(IMFMediaSource** out) override;
    HRESULT STDMETHODCALLTYPE GetStreamDescriptor(IMFStreamDescriptor** out) override {
        std::lock_guard<std::recursive_mutex> lock(guard); if(!out) return E_POINTER; *out=nullptr;
        if(shutdown) return MF_E_SHUTDOWN; *out=descriptor.get(); (*out)->AddRef(); return S_OK;
    }
    HRESULT STDMETHODCALLTYPE RequestSample(IUnknown* token) override {
        std::lock_guard<std::recursive_mutex> lock(guard);
        if(shutdown) return MF_E_SHUTDOWN; if(state!=MF_STREAM_STATE_RUNNING) return MF_E_INVALIDREQUEST;
        // Pace requests without accumulating frames. Stop/shutdown waits at most one frame.
        LONGLONG now=MFGetSystemTime(), target=lastTime+333333;
        if(lastTime && now<target) { Sleep(static_cast<DWORD>((target-now+9999)/10000)); now=MFGetSystemTime(); }
        now=std::max(now,lastTime+1); lastTime=now;
        if(!frames.read(rgba)) Standby(rgba);
        Ptr<IMFMediaBuffer> buffer; CHECK_HR(MFCreateMemoryBuffer(WIDTH*HEIGHT*3/2,buffer.put()));
        BYTE* dest=nullptr; CHECK_HR(buffer->Lock(&dest,nullptr,nullptr));
        ToNV12(rgba,dest); CHECK_HR(buffer->Unlock()); CHECK_HR(buffer->SetCurrentLength(WIDTH*HEIGHT*3/2));
        Ptr<IMFSample> sample; CHECK_HR(MFCreateSample(sample.put())); CHECK_HR(sample->AddBuffer(buffer.get()));
        CHECK_HR(sample->SetSampleTime(now)); CHECK_HR(sample->SetSampleDuration(333333));
        if(first){ CHECK_HR(sample->SetUINT32(MFSampleExtension_Discontinuity,TRUE)); first=false; }
        if(token) CHECK_HR(sample->SetUnknown(MFSampleExtension_Token,token));
        return events->QueueEventParamUnk(MEMediaSample,GUID_NULL,S_OK,sample.get());
    }
    HRESULT STDMETHODCALLTYPE SetStreamState(MF_STREAM_STATE value) override {
        std::lock_guard<std::recursive_mutex> lock(guard); if(shutdown) return MF_E_SHUTDOWN;
        if(value<MF_STREAM_STATE_STOPPED || value>MF_STREAM_STATE_RUNNING) return E_INVALIDARG;
        if(state!=value && value==MF_STREAM_STATE_RUNNING){lastTime=0;first=true;} state=value; return S_OK;
    }
    HRESULT STDMETHODCALLTYPE GetStreamState(MF_STREAM_STATE* out) override {
        std::lock_guard<std::recursive_mutex> lock(guard); if(!out) return E_POINTER; if(shutdown) return MF_E_SHUTDOWN; *out=state; return S_OK;
    }
    HRESULT start(const PROPVARIANT* position) { CHECK_HR(SetStreamState(MF_STREAM_STATE_RUNNING)); return QueueEvent(MEStreamStarted,GUID_NULL,S_OK,position); }
    HRESULT stop() { CHECK_HR(SetStreamState(MF_STREAM_STATE_STOPPED)); return QueueEvent(MEStreamStopped,GUID_NULL,S_OK,nullptr); }
    void close(){ std::lock_guard<std::recursive_mutex> lock(guard); shutdown=true;owner=nullptr; if(events) events->Shutdown(); }
};

class Source final : public IMFMediaSourceEx, public IMFGetService, public IKsControl, public IOWOAllocatorControl {
    std::atomic<ULONG> refs{1}; std::recursive_mutex guard;
    Ptr<IMFMediaEventQueue> events; Ptr<IMFAttributes> attributes;
    Ptr<IMFPresentationDescriptor> presentation; Ptr<Stream> stream;
    bool shutdown=false, announced=false;
public:
    Source(){ ++objects; }
    ~Source(){ Shutdown(); --objects; }
    HRESULT init(IMFAttributes* activation=nullptr) {
        CameraTrace("Source init");
        CHECK_HR(MFCreateEventQueue(events.put())); CHECK_HR(MFCreateAttributes(attributes.put(),4));
        if(activation) CHECK_HR(activation->CopyAllItems(attributes.get()));
        CHECK_HR(attributes->SetGUID(MF_DEVSOURCE_ATTRIBUTE_SOURCE_TYPE,MF_DEVSOURCE_ATTRIBUTE_SOURCE_TYPE_VIDCAP_GUID));
        CHECK_HR(SetLegacyProfile(attributes.get()));
        *stream.put()=new(std::nothrow) Stream(this); if(!stream) return E_OUTOFMEMORY;
        CHECK_HR(stream->init()); Ptr<IMFStreamDescriptor> desc; CHECK_HR(stream->GetStreamDescriptor(desc.put()));
        IMFStreamDescriptor* list[]={desc.get()}; CHECK_HR(MFCreatePresentationDescriptor(1,list,presentation.put()));
        HRESULT selected=presentation->SelectStream(0);CameraTrace("Source init done");return selected;
    }
    HRESULT STDMETHODCALLTYPE QueryInterface(REFIID id,void** out) override {
        if(!out) return E_POINTER; *out=nullptr;
        if(id==IID_IUnknown || id==IID_IMFMediaSource || id==IID_IMFMediaSourceEx || id==IID_IMFMediaEventGenerator) *out=static_cast<IMFMediaSourceEx*>(this);
        else if(id==IID_IMFGetService) *out=static_cast<IMFGetService*>(this);
        else if(id==IID_IOWOKsControl) *out=static_cast<IKsControl*>(this);
        else if(id==IID_IOWOAllocator) *out=static_cast<IOWOAllocatorControl*>(this);
        if(!*out){static std::atomic<unsigned> misses{0};if(misses.fetch_add(1)<32)CameraTraceId("Source QI unsupported",id);return E_NOINTERFACE;} AddRef(); return S_OK;
    }
    ULONG STDMETHODCALLTYPE AddRef() override { return ++refs; }
    ULONG STDMETHODCALLTYPE Release() override { ULONG n=--refs; if(!n) delete this; return n; }
    HRESULT STDMETHODCALLTYPE GetEvent(DWORD f,IMFMediaEvent** e) override { return events->GetEvent(f,e); }
    HRESULT STDMETHODCALLTYPE BeginGetEvent(IMFAsyncCallback* c,IUnknown* s) override { return events->BeginGetEvent(c,s); }
    HRESULT STDMETHODCALLTYPE EndGetEvent(IMFAsyncResult* r,IMFMediaEvent** e) override { return events->EndGetEvent(r,e); }
    HRESULT STDMETHODCALLTYPE QueueEvent(MediaEventType t,REFGUID g,HRESULT h,const PROPVARIANT* v) override { return events->QueueEventParamVar(t,g,h,v); }
    HRESULT STDMETHODCALLTYPE GetCharacteristics(DWORD* out) override { if(!out) return E_POINTER; if(shutdown) return MF_E_SHUTDOWN; *out=MFMEDIASOURCE_IS_LIVE; return S_OK; }
    HRESULT STDMETHODCALLTYPE CreatePresentationDescriptor(IMFPresentationDescriptor** out) override {
        CameraTrace("Source presentation descriptor");
        std::lock_guard<std::recursive_mutex> lock(guard); if(shutdown) return MF_E_SHUTDOWN; return presentation->Clone(out);
    }
    HRESULT STDMETHODCALLTYPE Start(IMFPresentationDescriptor* pd,const GUID* format,const PROPVARIANT* position) override {
        std::lock_guard<std::recursive_mutex> lock(guard); if(shutdown) return MF_E_SHUTDOWN;
        if(!pd || !position) return E_INVALIDARG; if(format && *format!=GUID_NULL) return MF_E_UNSUPPORTED_TIME_FORMAT;
        if(position->vt!=VT_EMPTY && position->vt!=VT_I8) return MF_E_UNSUPPORTED_TIME_FORMAT;
        if(position->vt==VT_I8 && position->hVal.QuadPart!=0) return MF_E_INVALIDREQUEST;
        DWORD count=0; CHECK_HR(pd->GetStreamDescriptorCount(&count)); if(count!=1) return E_INVALIDARG;
        BOOL selected=FALSE; Ptr<IMFStreamDescriptor> sd; CHECK_HR(pd->GetStreamDescriptorByIndex(0,&selected,sd.put()));
        DWORD streamId=99; CHECK_HR(sd->GetStreamIdentifier(&streamId)); if(!selected || streamId!=0) return E_INVALIDARG;
        Ptr<IMFMediaTypeHandler> handler; Ptr<IMFMediaType> type; CHECK_HR(sd->GetMediaTypeHandler(handler.put())); CHECK_HR(handler->GetCurrentMediaType(type.put()));
        GUID subtype{}; UINT w=0,h=0,fn=0,fd=0;
        CHECK_HR(type->GetGUID(MF_MT_SUBTYPE,&subtype)); CHECK_HR(MFGetAttributeSize(type.get(),MF_MT_FRAME_SIZE,&w,&h));
        CHECK_HR(MFGetAttributeRatio(type.get(),MF_MT_FRAME_RATE,&fn,&fd));
        if(subtype!=MFVideoFormat_NV12 || w!=WIDTH || h!=HEIGHT || fn!=30 || fd!=1) return MF_E_INVALIDMEDIATYPE;
        CHECK_HR(events->QueueEventParamUnk(announced?MEUpdatedStream:MENewStream,GUID_NULL,S_OK,stream.get())); announced=true;
        CHECK_HR(stream->start(position)); return QueueEvent(MESourceStarted,GUID_NULL,S_OK,position);
    }
    HRESULT STDMETHODCALLTYPE Stop() override { std::lock_guard<std::recursive_mutex> lock(guard); if(shutdown) return MF_E_SHUTDOWN; CHECK_HR(stream->stop()); return QueueEvent(MESourceStopped,GUID_NULL,S_OK,nullptr); }
    HRESULT STDMETHODCALLTYPE Pause() override { return MF_E_INVALID_STATE_TRANSITION; }
    HRESULT STDMETHODCALLTYPE Shutdown() override {
        CameraTrace("Source Shutdown");
        std::lock_guard<std::recursive_mutex> lock(guard); if(shutdown) return S_OK; shutdown=true;
        if(stream) stream->close(); if(events) events->Shutdown(); return S_OK;
    }
    HRESULT STDMETHODCALLTYPE GetSourceAttributes(IMFAttributes** out) override {
        CameraTrace("Source attributes");
        std::lock_guard<std::recursive_mutex> lock(guard); if(!out) return E_POINTER; *out=nullptr; if(shutdown) return MF_E_SHUTDOWN;
        *out=attributes.get(); (*out)->AddRef(); return S_OK;
    }
    HRESULT STDMETHODCALLTYPE GetStreamAttributes(DWORD id,IMFAttributes** out) override {
        CameraTrace("Source stream attributes");
        std::lock_guard<std::recursive_mutex> lock(guard); if(!out) return E_POINTER; *out=nullptr; if(shutdown) return MF_E_SHUTDOWN; if(id) return MF_E_INVALIDSTREAMNUMBER;
        Ptr<IMFStreamDescriptor> desc; CHECK_HR(stream->GetStreamDescriptor(desc.put())); return desc->QueryInterface(IID_IMFAttributes,reinterpret_cast<void**>(out));
    }
    HRESULT STDMETHODCALLTYPE SetD3DManager(IUnknown*) override { return S_OK; }
    HRESULT STDMETHODCALLTYPE GetService(REFGUID,REFIID,void** out) override { if(out) *out=nullptr; return MF_E_UNSUPPORTED_SERVICE; }
    HRESULT STDMETHODCALLTYPE KsProperty(PKSPROPERTY,ULONG,LPVOID,ULONG,ULONG* size) noexcept override { if(size) *size=0; return HRESULT_FROM_WIN32(ERROR_SET_NOT_FOUND); }
    HRESULT STDMETHODCALLTYPE KsMethod(PKSMETHOD,ULONG,LPVOID,ULONG,ULONG* size) noexcept override { if(size) *size=0; return HRESULT_FROM_WIN32(ERROR_SET_NOT_FOUND); }
    HRESULT STDMETHODCALLTYPE KsEvent(PKSEVENT,ULONG,LPVOID,ULONG,ULONG* size) noexcept override { if(size) *size=0; return HRESULT_FROM_WIN32(ERROR_SET_NOT_FOUND); }
    HRESULT STDMETHODCALLTYPE SetDefaultAllocator(DWORD id,IUnknown*) override { return id?MF_E_INVALIDSTREAMNUMBER:S_OK; }
    HRESULT STDMETHODCALLTYPE GetAllocatorUsage(DWORD id,DWORD* input,MFSampleAllocatorUsage* usage) override {
        if(!input || !usage) return E_POINTER; if(id) return MF_E_INVALIDSTREAMNUMBER; *input=0; *usage=UsesCustomAllocator; return S_OK;
    }
};
HRESULT Stream::GetMediaSource(IMFMediaSource** out) {
    std::lock_guard<std::recursive_mutex> lock(guard); if(!out) return E_POINTER; *out=nullptr;
    if(shutdown || !owner) return MF_E_SHUTDOWN; *out=owner; owner->AddRef(); return S_OK;
}
// Frame Server creates an IMFActivate first. It supplies activation attributes,
// then calls ActivateObject to obtain the actual media source. Returning a media
// source directly from the class factory fails this contract with E_NOINTERFACE.
class Activation final : public IMFActivate {
    std::atomic<ULONG> refs{1}; std::recursive_mutex guard;
    Ptr<IMFAttributes> store;
public:
    Activation(){++objects;}
    // Releasing the activation wrapper must not shut down a source which its
    // caller still owns. ShutdownObject is an explicit lifecycle operation.
    ~Activation(){--objects;}
    HRESULT init(){return MFCreateAttributes(store.put(),8);}
    HRESULT STDMETHODCALLTYPE QueryInterface(REFIID id,void** out) override {
        if(!out)return E_POINTER;*out=nullptr;
        if(id!=IID_IUnknown && id!=IID_IMFActivate && id!=IID_IMFAttributes)return E_NOINTERFACE;
        *out=static_cast<IMFActivate*>(this);AddRef();return S_OK;
    }
    ULONG STDMETHODCALLTYPE AddRef() override{return ++refs;}
    ULONG STDMETHODCALLTYPE Release() override{ULONG n=--refs;if(!n)delete this;return n;}
    HRESULT STDMETHODCALLTYPE ActivateObject(REFIID id,void** out) override {
        CameraTraceId("Activation ActivateObject",id);
        if(!out)return E_POINTER;*out=nullptr;std::lock_guard<std::recursive_mutex> lock(guard);
        // Frame Server activates for discovery, shuts that source down, then
        // activates again for capture. Each call needs a fresh source, as in
        // Microsoft's VirtualCameraMediaSourceActivate implementation.
        Ptr<Source> fresh;*fresh.put()=new(std::nothrow) Source;if(!fresh)return E_OUTOFMEMORY;
        CHECK_HR(fresh->init(store.get()));return fresh->QueryInterface(id,out);
    }
    // Unlike a generic MF activation object, Frame Server explicitly requires
    // these methods to return E_NOTIMPL. Source shutdown belongs to its caller.
    HRESULT STDMETHODCALLTYPE ShutdownObject() override {return E_NOTIMPL;}
    HRESULT STDMETHODCALLTYPE DetachObject() override {return E_NOTIMPL;}
    HRESULT STDMETHODCALLTYPE GetItem(REFGUID k,PROPVARIANT* v) override{return store->GetItem(k,v);}
    HRESULT STDMETHODCALLTYPE GetItemType(REFGUID k,MF_ATTRIBUTE_TYPE* t) override{return store->GetItemType(k,t);}
    HRESULT STDMETHODCALLTYPE CompareItem(REFGUID k,REFPROPVARIANT v,BOOL* r) override{return store->CompareItem(k,v,r);}
    HRESULT STDMETHODCALLTYPE Compare(IMFAttributes* a,MF_ATTRIBUTES_MATCH_TYPE t,BOOL* r) override{return store->Compare(a,t,r);}
    HRESULT STDMETHODCALLTYPE GetUINT32(REFGUID k,UINT32* v) override{return store->GetUINT32(k,v);}
    HRESULT STDMETHODCALLTYPE GetUINT64(REFGUID k,UINT64* v) override{return store->GetUINT64(k,v);}
    HRESULT STDMETHODCALLTYPE GetDouble(REFGUID k,double* v) override{return store->GetDouble(k,v);}
    HRESULT STDMETHODCALLTYPE GetGUID(REFGUID k,GUID* v) override{return store->GetGUID(k,v);}
    HRESULT STDMETHODCALLTYPE GetStringLength(REFGUID k,UINT32* n) override{return store->GetStringLength(k,n);}
    HRESULT STDMETHODCALLTYPE GetString(REFGUID k,LPWSTR v,UINT32 n,UINT32* written) override{return store->GetString(k,v,n,written);}
    HRESULT STDMETHODCALLTYPE GetAllocatedString(REFGUID k,LPWSTR* v,UINT32* n) override{return store->GetAllocatedString(k,v,n);}
    HRESULT STDMETHODCALLTYPE GetBlobSize(REFGUID k,UINT32* n) override{return store->GetBlobSize(k,n);}
    HRESULT STDMETHODCALLTYPE GetBlob(REFGUID k,UINT8* v,UINT32 n,UINT32* written) override{return store->GetBlob(k,v,n,written);}
    HRESULT STDMETHODCALLTYPE GetAllocatedBlob(REFGUID k,UINT8** v,UINT32* n) override{return store->GetAllocatedBlob(k,v,n);}
    HRESULT STDMETHODCALLTYPE GetUnknown(REFGUID k,REFIID id,LPVOID* v) override{return store->GetUnknown(k,id,v);}
    HRESULT STDMETHODCALLTYPE SetItem(REFGUID k,REFPROPVARIANT v) override{return store->SetItem(k,v);}
    HRESULT STDMETHODCALLTYPE DeleteItem(REFGUID k) override{return store->DeleteItem(k);}
    HRESULT STDMETHODCALLTYPE DeleteAllItems() override{return store->DeleteAllItems();}
    HRESULT STDMETHODCALLTYPE SetUINT32(REFGUID k,UINT32 v) override{return store->SetUINT32(k,v);}
    HRESULT STDMETHODCALLTYPE SetUINT64(REFGUID k,UINT64 v) override{return store->SetUINT64(k,v);}
    HRESULT STDMETHODCALLTYPE SetDouble(REFGUID k,double v) override{return store->SetDouble(k,v);}
    HRESULT STDMETHODCALLTYPE SetGUID(REFGUID k,REFGUID v) override{return store->SetGUID(k,v);}
    HRESULT STDMETHODCALLTYPE SetString(REFGUID k,LPCWSTR v) override{return store->SetString(k,v);}
    HRESULT STDMETHODCALLTYPE SetBlob(REFGUID k,const UINT8* v,UINT32 n) override{return store->SetBlob(k,v,n);}
    HRESULT STDMETHODCALLTYPE SetUnknown(REFGUID k,IUnknown* v) override{return store->SetUnknown(k,v);}
    HRESULT STDMETHODCALLTYPE LockStore() override{return store->LockStore();}
    HRESULT STDMETHODCALLTYPE UnlockStore() override{return store->UnlockStore();}
    HRESULT STDMETHODCALLTYPE GetCount(UINT32* n) override{return store->GetCount(n);}
    HRESULT STDMETHODCALLTYPE GetItemByIndex(UINT32 i,GUID* k,PROPVARIANT* v) override{return store->GetItemByIndex(i,k,v);}
    HRESULT STDMETHODCALLTYPE CopyAllItems(IMFAttributes* v) override{return store->CopyAllItems(v);}
};
class Factory final : public IClassFactory {
    std::atomic<ULONG> refs{1};
public:
    Factory(){++objects;} ~Factory(){--objects;}
    HRESULT STDMETHODCALLTYPE QueryInterface(REFIID id,void** out) override { if(!out) return E_POINTER; *out=nullptr; if(id!=IID_IUnknown && id!=IID_IClassFactory) return E_NOINTERFACE; *out=this; AddRef(); return S_OK; }
    ULONG STDMETHODCALLTYPE AddRef() override {return ++refs;}
    ULONG STDMETHODCALLTYPE Release() override {ULONG n=--refs;if(!n)delete this;return n;}
    HRESULT STDMETHODCALLTYPE CreateInstance(IUnknown* outer,REFIID id,void** out) override {
        CameraTraceId("Factory CreateInstance",id);
        if(!out) return E_POINTER; *out=nullptr; if(outer) return CLASS_E_NOAGGREGATION;
        auto activation=new(std::nothrow) Activation; if(!activation) return E_OUTOFMEMORY;
        HRESULT hr=activation->init(); if(SUCCEEDED(hr)) hr=activation->QueryInterface(id,out); activation->Release(); return hr;
    }
    HRESULT STDMETHODCALLTYPE LockServer(BOOL lock) override { if(lock)++objects;else --objects;return S_OK; }
};
}
extern "C" __declspec(dllexport) HRESULT WINAPI DllGetClassObject(REFCLSID clsid,REFIID id,void** out) {
    if(!out) return E_POINTER; *out=nullptr; if(clsid!=CLSID_IOWOSource) return CLASS_E_CLASSNOTAVAILABLE;
    auto factory=new(std::nothrow) Factory; if(!factory)return E_OUTOFMEMORY; HRESULT hr=factory->QueryInterface(id,out);factory->Release();return hr;
}
extern "C" __declspec(dllexport) HRESULT WINAPI DllCanUnloadNow(){return objects==0?S_OK:S_FALSE;}
BOOL WINAPI DllMain(HINSTANCE module,DWORD reason,LPVOID){if(reason==DLL_PROCESS_ATTACH){thisModule=module;DisableThreadLibraryCalls(module);}return TRUE;}

#ifdef IOWO_NATIVE_TEST
int wmain(){
    CoInitializeEx(nullptr,COINIT_MULTITHREADED); HRESULT hr=MFStartup(MF_VERSION);
    if(FAILED(hr))return 1;
    {
        Ptr<IMFMediaSource> source;
        Ptr<IMFActivate> activation;
        // Test COM factory as Windows does, rather than constructing a test double.
        Ptr<IClassFactory> factory; hr=DllGetClassObject(CLSID_IOWOSource,IID_IClassFactory,reinterpret_cast<void**>(factory.put()));
        if(SUCCEEDED(hr)) hr=factory->CreateInstance(nullptr,IID_IMFActivate,reinterpret_cast<void**>(activation.put()));
        // Exercise attributes on the activation wrapper, including propagation.
        if(SUCCEEDED(hr)) hr=activation->SetUINT32(MF_DEVSOURCE_ATTRIBUTE_SOURCE_TYPE_VIDCAP_HW_SOURCE,0);
        if(SUCCEEDED(hr)){
            Ptr<IMFMediaSource> discovery;
            hr=activation->ActivateObject(IID_IMFMediaSource,reinterpret_cast<void**>(discovery.put()));
            if(SUCCEEDED(hr))hr=discovery->Shutdown();
        }
        if(SUCCEEDED(hr)) hr=activation->ActivateObject(IID_IMFMediaSource,reinterpret_cast<void**>(source.put()));
        if(SUCCEEDED(hr)) {
            Ptr<IMFMediaSourceEx> extended;Ptr<IMFAttributes> attrs;UINT32 value=99;
            hr=source->QueryInterface(IID_IMFMediaSourceEx,reinterpret_cast<void**>(extended.put()));
            if(SUCCEEDED(hr))hr=extended->GetSourceAttributes(attrs.put());
            if(SUCCEEDED(hr))hr=attrs->GetUINT32(MF_DEVSOURCE_ATTRIBUTE_SOURCE_TYPE_VIDCAP_HW_SOURCE,&value);
            if(SUCCEEDED(hr) && value!=0)hr=E_FAIL;
        }
        // Frame Server may release the activation object before it consumes
        // the source. The returned source must stay operational in that case.
        activation.reset();
        Ptr<IMFPresentationDescriptor> pd; if(SUCCEEDED(hr))hr=source->CreatePresentationDescriptor(pd.put());
        PROPVARIANT pos;PropVariantInit(&pos); if(SUCCEEDED(hr))hr=source->Start(pd.get(),&GUID_NULL,&pos);
        Ptr<IMFMediaEvent> event; Ptr<IUnknown> object; Ptr<IMFMediaStream> stream;
        if(SUCCEEDED(hr))hr=source->GetEvent(0,event.put());
        PROPVARIANT value;PropVariantInit(&value);
        if(SUCCEEDED(hr))hr=event->GetValue(&value);
        if(SUCCEEDED(hr) && value.vt==VT_UNKNOWN)hr=value.punkVal->QueryInterface(IID_IMFMediaStream,reinterpret_cast<void**>(stream.put()));
        PropVariantClear(&value);
        if(SUCCEEDED(hr) && !stream)hr=E_UNEXPECTED;
        if(SUCCEEDED(hr))hr=stream->GetEvent(0,event.put()); // MEStreamStarted
        LONGLONG previous=0;
        for(int i=0;i<8 && SUCCEEDED(hr);++i){
            hr=stream->RequestSample(nullptr);if(FAILED(hr))break;
            hr=stream->GetEvent(0,event.put());PropVariantInit(&value);
            if(SUCCEEDED(hr))hr=event->GetValue(&value);
            Ptr<IMFSample> sample;
            if(SUCCEEDED(hr) && value.vt==VT_UNKNOWN)hr=value.punkVal->QueryInterface(IID_IMFSample,reinterpret_cast<void**>(sample.put()));
            PropVariantClear(&value);
            DWORD bytes=0;LONGLONG time=0,duration=0;
            if(SUCCEEDED(hr) && sample){hr=sample->GetTotalLength(&bytes);sample->GetSampleTime(&time);sample->GetSampleDuration(&duration);}
            else if(SUCCEEDED(hr))hr=E_UNEXPECTED;
            if(SUCCEEDED(hr) && (bytes!=WIDTH*HEIGHT*3/2 || time<=previous || duration!=333333))hr=E_FAIL;
            previous=time;
        }
        if(source){source->Stop();source->Shutdown();}
        if(activation)activation->ShutdownObject();
        if(SUCCEEDED(hr) && stream->RequestSample(nullptr)!=MF_E_SHUTDOWN)hr=E_FAIL;
    }
    if(objects!=0 && SUCCEEDED(hr))hr=E_FAIL;
    printf("Native media-source lifecycle, 8 NV12 frames, timestamps, shutdown, COM lifetime: %s (0x%08lx)\n",SUCCEEDED(hr)?"PASS":"FAIL",static_cast<unsigned long>(hr));
    MFShutdown();CoUninitialize();return SUCCEEDED(hr)?0:1;
}
#endif
