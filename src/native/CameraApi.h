#pragma once
#define WIN32_LEAN_AND_MEAN
#include <windows.h>
#include <mfapi.h>
#include <mfidl.h>
#include <mferror.h>
#include <devpropdef.h>
#include <ks.h>
#include <ksmedia.h>
#include <ksproxy.h>
#include <atomic>
#include <mutex>
#include <vector>
#include <string>
#include <cstring>
#include <cstdio>
#include <algorithm>

// ABI declarations missing from the portable MinGW headers. Checked against
// Microsoft's win32metadata SDK headers (see vendor/mfvirtualcamera.h).
MIDL_INTERFACE("C5BC37D6-75C7-46A1-A132-81B5F723C20F") IOWOMediaStream2 : IMFMediaStream {
    virtual HRESULT STDMETHODCALLTYPE SetStreamState(MF_STREAM_STATE) = 0;
    virtual HRESULT STDMETHODCALLTYPE GetStreamState(MF_STREAM_STATE*) = 0;
};
enum MFSampleAllocatorUsage { UsesProvidedAllocator, UsesCustomAllocator, DoesNotAllocate };
MIDL_INTERFACE("DA62B958-3A38-4A97-BD27-149C640C0771") IOWOAllocatorControl : IUnknown {
    virtual HRESULT STDMETHODCALLTYPE SetDefaultAllocator(DWORD, IUnknown*) = 0;
    virtual HRESULT STDMETHODCALLTYPE GetAllocatorUsage(DWORD, DWORD*, MFSampleAllocatorUsage*) = 0;
};
// Only the initial methods are used. Their order must match IMFVirtualCamera.
MIDL_INTERFACE("1C08A864-EF6C-4C75-AF59-5F2D68DA9563") IOWOVirtualCamera : IMFAttributes {
    virtual HRESULT STDMETHODCALLTYPE AddDeviceSourceInfo(LPCWSTR) = 0;
    virtual HRESULT STDMETHODCALLTYPE AddProperty(const DEVPROPKEY*, DEVPROPTYPE, const BYTE*, ULONG) = 0;
    virtual HRESULT STDMETHODCALLTYPE AddRegistryEntry(LPCWSTR, LPCWSTR, DWORD, const BYTE*, ULONG) = 0;
    virtual HRESULT STDMETHODCALLTYPE Start(IMFAsyncCallback*) = 0;
    virtual HRESULT STDMETHODCALLTYPE Stop() = 0;
    virtual HRESULT STDMETHODCALLTYPE Remove() = 0;
};
inline const GUID CLSID_IOWOSource = {0xb3f62fe1,0x8641,0x4c64,{0xa9,0x13,0x80,0xb4,0x8e,0x14,0x5a,0x72}};
inline const GUID IID_IOWOStream2 = {0xc5bc37d6,0x75c7,0x46a1,{0xa1,0x32,0x81,0xb5,0xf7,0x23,0xc2,0x0f}};
inline const GUID IID_IOWOAllocator = {0xda62b958,0x3a38,0x4a97,{0xbd,0x27,0x14,0x9c,0x64,0x0c,0x07,0x71}};
inline const GUID IID_IOWOKsControl = {0x28f54685,0x06fd,0x11d2,{0xb2,0x7a,0x00,0xa0,0xc9,0x22,0x31,0x96}};
inline constexpr wchar_t SOURCE_ID[] = L"{B3F62FE1-8641-4C64-A913-80B48E145A72}";
inline const GUID STREAM_CATEGORY = {0x2939e7b8,0xa62e,0x4579,{0xb6,0x74,0xd4,0x07,0x3d,0xfa,0xbb,0xba}};
inline const GUID STREAM_ID = {0x11bd5120,0xd124,0x446b,{0x88,0xe6,0x17,0x06,0x02,0x57,0xff,0xf9}};
inline const GUID STREAM_SHARED = {0x1cb378e9,0xb279,0x41d4,{0xaf,0x97,0x34,0xa2,0x43,0xe6,0x83,0x20}};
inline const GUID STREAM_COLOR = {0x17145fd1,0x1b2b,0x423c,{0x80,0x01,0x2b,0x68,0x33,0xed,0x35,0x88}};
inline constexpr UINT WIDTH=1280, HEIGHT=720, FRAME_BYTES=WIDTH*HEIGHT*4, HEADER_BYTES=64;
inline constexpr UINT FRAME_MAGIC=0x4f574f49;

template<class T> class Ptr {
    T* p=nullptr;
public:
    Ptr()=default; ~Ptr(){ if(p) p->Release(); }
    Ptr(const Ptr&)=delete; Ptr& operator=(const Ptr&)=delete;
    T* get() const { return p; } T* operator->() const { return p; }
    T** put(){ if(p) p->Release(); p=nullptr; return &p; }
    void reset(){ if(p) p->Release(); p=nullptr; }
    T* detach(){ T* q=p; p=nullptr; return q; }
    explicit operator bool() const { return p!=nullptr; }
};
#define CHECK_HR(expr) do { HRESULT result_=(expr); if(FAILED(result_)) return result_; } while(0)

// Initial methods from IMFSensorProfile/IMFSensorProfileCollection, with the
// SDK's exact vtable ordering. Unused trailing methods are not declared here.
struct IOWOSensorProfile : IUnknown {
    virtual HRESULT STDMETHODCALLTYPE GetProfileId(void*)=0;
    virtual HRESULT STDMETHODCALLTYPE AddProfileFilter(UINT32,LPCWSTR)=0;
};
struct IOWOProfileCollection : IUnknown {
    virtual DWORD STDMETHODCALLTYPE GetProfileCount()=0;
    virtual HRESULT STDMETHODCALLTYPE GetProfile(DWORD,IOWOSensorProfile**)=0;
    virtual HRESULT STDMETHODCALLTYPE AddProfile(IOWOSensorProfile*)=0;
};
inline HRESULT SetLegacyProfile(IMFAttributes* attributes) {
    const GUID legacy={0xb4894d81,0x62b7,0x4eec,{0x87,0x40,0x80,0x65,0x8c,0x4a,0x9d,0x3e}};
    const GUID collectionKey={0x36ebdc44,0xb12c,0x441b,{0x89,0xf4,0x08,0xb2,0xf4,0x1a,0x9c,0xfc}};
    HMODULE module=GetModuleHandleW(L"mfsensorgroup.dll");
    if(!module)module=LoadLibraryExW(L"mfsensorgroup.dll",nullptr,LOAD_LIBRARY_SEARCH_SYSTEM32);
    if(!module)return HRESULT_FROM_WIN32(GetLastError());
    using MakeProfile=HRESULT(WINAPI*)(REFGUID,UINT32,LPCWSTR,IOWOSensorProfile**);
    using MakeCollection=HRESULT(WINAPI*)(IOWOProfileCollection**);
    auto makeProfile=reinterpret_cast<MakeProfile>(GetProcAddress(module,"MFCreateSensorProfile"));
    auto makeCollection=reinterpret_cast<MakeCollection>(GetProcAddress(module,"MFCreateSensorProfileCollection"));
    if(!makeProfile || !makeCollection)return HRESULT_FROM_WIN32(ERROR_PROC_NOT_FOUND);
    Ptr<IOWOSensorProfile> profile;Ptr<IOWOProfileCollection> collection;
    CHECK_HR(makeCollection(collection.put()));CHECK_HR(makeProfile(legacy,0,nullptr,profile.put()));
    CHECK_HR(profile->AddProfileFilter(0,L"((RES==;FRT<=30,1;SUT==))"));
    CHECK_HR(collection->AddProfile(profile.get()));return attributes->SetUnknown(collectionKey,collection.get());
}

inline std::wstring FramePath() {
    wchar_t folder[MAX_PATH]{}; GetEnvironmentVariableW(L"ProgramData",folder,MAX_PATH);
    return std::wstring(folder)+L"\\IOWO Live Studio\\program.frame";
}
inline void CameraTrace(const char* text) {
    std::wstring path=FramePath();path.resize(path.find_last_of(L'\\'));path+=L"\\camera-trace.log";
    HANDLE file=CreateFileW(path.c_str(),FILE_APPEND_DATA,FILE_SHARE_READ|FILE_SHARE_WRITE,nullptr,OPEN_EXISTING,FILE_ATTRIBUTE_NORMAL,nullptr);
    if(file==INVALID_HANDLE_VALUE)return;
    char line[800];int n=snprintf(line,sizeof(line),"%llu pid=%lu %s\r\n",GetTickCount64(),GetCurrentProcessId(),text);
    DWORD written=0;if(n>0)WriteFile(file,line,static_cast<DWORD>(std::min(n,799)),&written,nullptr);CloseHandle(file);
}
inline void CameraTraceId(const char* text,REFIID id) {
    wchar_t wide[40];StringFromGUID2(id,wide,40);char line[250];snprintf(line,sizeof(line),"%s %ls",text,wide);CameraTrace(line);
}
inline HRESULT OpenVirtualCameraByName(LPCWSTR friendlyName,IOWOVirtualCamera** camera) {
    HMODULE module=LoadLibraryExW(L"mfsensorgroup.dll",nullptr,LOAD_LIBRARY_SEARCH_SYSTEM32);
    if(!module) return HRESULT_FROM_WIN32(GetLastError());
    using CreateFn=HRESULT(WINAPI*)(int,int,int,LPCWSTR,LPCWSTR,const GUID*,ULONG,IOWOVirtualCamera**);
    auto create=reinterpret_cast<CreateFn>(GetProcAddress(module,"MFCreateVirtualCamera"));
    // Keep this system module loaded while the returned COM interface is alive.
    if(!create) return HRESULT_FROM_WIN32(ERROR_PROC_NOT_FOUND);
    return create(0,1,0,friendlyName,SOURCE_ID,nullptr,0,camera);
}
inline HRESULT OpenVirtualCamera(IOWOVirtualCamera** camera) {
    return OpenVirtualCameraByName(L"WMS Virtual Camera",camera);
}
