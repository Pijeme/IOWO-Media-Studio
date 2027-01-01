#include "CameraApi.h"
#include <cstdio>
int wmain(int argc,wchar_t** argv) {
    if(argc!=2){fwprintf(stderr,L"Usage: IOWOCamera.exe start|stop|remove|probe\n");return 2;}
    HRESULT hr=CoInitializeEx(nullptr,COINIT_MULTITHREADED); if(FAILED(hr))return 1;
    hr=MFStartup(MF_VERSION);
    {
        if(SUCCEEDED(hr) && std::wstring(argv[1])==L"probe"){
            Ptr<IMFActivate> activation;Ptr<IMFMediaSource> source;
            hr=CoCreateInstance(CLSID_IOWOSource,nullptr,CLSCTX_INPROC_SERVER,IID_IMFActivate,reinterpret_cast<void**>(activation.put()));
            if(SUCCEEDED(hr))hr=activation->ActivateObject(IID_IMFMediaSource,reinterpret_cast<void**>(source.put()));
            if(source)source->Shutdown();
            if(activation)activation->ShutdownObject();
        } else if(SUCCEEDED(hr) && std::wstring(argv[1])==L"remove-legacy"){
            Ptr<IOWOVirtualCamera> legacy;hr=OpenVirtualCameraByName(L"IOWO Virtual Camera",legacy.put());
            if(SUCCEEDED(hr)){legacy->Stop();hr=legacy->Remove();}
        } else if(SUCCEEDED(hr)){
            Ptr<IOWOVirtualCamera> camera;hr=OpenVirtualCamera(camera.put());
            if(FAILED(hr))fprintf(stderr,"MFCreateVirtualCamera failed before the requested operation (0x%08lx).\n",static_cast<unsigned long>(hr));
            if(SUCCEEDED(hr)){
                if(std::wstring(argv[1])==L"start")hr=camera->Start(nullptr);
                else if(std::wstring(argv[1])==L"stop")hr=camera->Stop();
                else if(std::wstring(argv[1])==L"remove")hr=camera->Remove();
                else hr=E_INVALIDARG;
            }
        }
    }
    printf("WMS Virtual Camera: %ls %s (0x%08lx)\n",argv[1],SUCCEEDED(hr)?"OK":"FAILED",static_cast<unsigned long>(hr));
    if(hr==E_ACCESSDENIED)fprintf(stderr,"Check Windows camera privacy settings and the installed media-source file permissions.\n");
    MFShutdown();CoUninitialize();return SUCCEEDED(hr)?0:1;
}
