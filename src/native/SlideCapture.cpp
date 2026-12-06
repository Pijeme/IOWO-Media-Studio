#define WIN32_LEAN_AND_MEAN
#include <windows.h>
#include <roapi.h>
#include <winstring.h>
#define ____FIReference_1_boolean_INTERFACE_DEFINED__
#include <d3d11.h>
#include <dxgi.h>
#include <windows.graphics.capture.h>
#include <windows.graphics.capture.interop.h>
#include <wrl/client.h>
#include <cstdio>
#include <string>
#include <algorithm>
#include <vector>
using Microsoft::WRL::ComPtr;
namespace C=ABI::Windows::Graphics::Capture;
namespace D=ABI::Windows::Graphics::DirectX::Direct3D11;
struct DxgiAccess:IUnknown {virtual HRESULT STDMETHODCALLTYPE GetInterface(REFIID,void**)=0;};
__CRT_UUID_DECL(DxgiAccess,0xa9b3d012,0x3df2,0x4ee3,0xb8,0xd1,0x86,0x95,0xf4,0x57,0xd3,0xc1)
static void check(HRESULT hr){if(FAILED(hr))throw hr;}
template<class T>ComPtr<T> factory(const wchar_t* name){HSTRING s=nullptr;check(WindowsCreateString(name,(UINT32)wcslen(name),&s));ComPtr<T> p;HRESULT hr=RoGetActivationFactory(s,__uuidof(T),(void**)p.GetAddressOf());WindowsDeleteString(s);check(hr);return p;}
static void closeObject(IUnknown* obj){ComPtr<ABI::Windows::Foundation::IClosable> c;if(SUCCEEDED(obj->QueryInterface(IID_PPV_ARGS(&c))))c->Close();}
struct SlideArea {RECT viewport{};std::vector<RECT> bars;};
static BOOL CALLBACK findSlideArea(HWND child,LPARAM data){if(!IsWindowVisible(child))return TRUE;auto area=(SlideArea*)data;wchar_t cls[128]{};GetClassNameW(child,cls,128);RECT r{};GetClientRect(child,&r);POINT p{0,0};ClientToScreen(child,&p);OffsetRect(&r,p.x,p.y);if(wcscmp(cls,L"MDIClient")==0&&(r.right-r.left)*(r.bottom-r.top)>(area->viewport.right-area->viewport.left)*(area->viewport.bottom-area->viewport.top))area->viewport=r;if(wcscmp(cls,L"NUIScrollbar")==0||wcscmp(cls,L"ScrollBar")==0)area->bars.push_back(r);return TRUE;}
int wmain(int argc,wchar_t** argv){if(argc<4)return 2;SetProcessDpiAwarenessContext(DPI_AWARENESS_CONTEXT_PER_MONITOR_AWARE_V2);HANDLE file=INVALID_HANDLE_VALUE,mapping=nullptr;BYTE* out=nullptr;try{
 check(RoInitialize(RO_INIT_MULTITHREADED));HWND hwnd=(HWND)(uintptr_t)_wcstoui64(argv[1],nullptr,10);int seconds=_wtoi(argv[3]);double aspect=argc>4?wcstod(argv[4],nullptr):16.0/9.0;if(aspect<.2||aspect>5)aspect=16.0/9.0;const int w=1280,h=720,bytes=w*h*4;
 ComPtr<ID3D11Device> device;ComPtr<ID3D11DeviceContext> context;check(D3D11CreateDevice(nullptr,D3D_DRIVER_TYPE_HARDWARE,nullptr,D3D11_CREATE_DEVICE_BGRA_SUPPORT,nullptr,0,D3D11_SDK_VERSION,&device,nullptr,&context));
 ComPtr<IDXGIDevice> dxgi;check(device.As(&dxgi));typedef HRESULT (WINAPI *CreateDevice)(IDXGIDevice*,IInspectable**);auto create=(CreateDevice)GetProcAddress(GetModuleHandleW(L"d3d11.dll"),"CreateDirect3D11DeviceFromDXGIDevice");if(!create)throw E_NOINTERFACE;ComPtr<IInspectable> inspect;check(create(dxgi.Get(),&inspect));ComPtr<D::IDirect3DDevice> winDevice;check(inspect.As(&winDevice));
 auto interop=factory<IGraphicsCaptureItemInterop>(L"Windows.Graphics.Capture.GraphicsCaptureItem");ComPtr<C::IGraphicsCaptureItem> item;check(interop->CreateForWindow(hwnd,__uuidof(C::IGraphicsCaptureItem),(void**)item.GetAddressOf()));ABI::Windows::Graphics::SizeInt32 size;check(item->get_Size(&size));
 auto statics=factory<C::IDirect3D11CaptureFramePoolStatics2>(L"Windows.Graphics.Capture.Direct3D11CaptureFramePool");ComPtr<C::IDirect3D11CaptureFramePool> pool;check(statics->CreateFreeThreaded(winDevice.Get(),ABI::Windows::Graphics::DirectX::DirectXPixelFormat_B8G8R8A8UIntNormalized,2,size,&pool));ComPtr<C::IGraphicsCaptureSession> session;check(pool->CreateCaptureSession(item.Get(),&session));check(session->StartCapture());
 file=CreateFileW(argv[2],GENERIC_READ|GENERIC_WRITE,FILE_SHARE_READ|FILE_SHARE_WRITE|FILE_SHARE_DELETE,nullptr,CREATE_ALWAYS,FILE_ATTRIBUTE_NORMAL,nullptr);if(file==INVALID_HANDLE_VALUE)throw HRESULT_FROM_WIN32(GetLastError());mapping=CreateFileMappingW(file,nullptr,PAGE_READWRITE,0,64+bytes,nullptr);if(!mapping)throw E_FAIL;out=(BYTE*)MapViewOfFile(mapping,FILE_MAP_ALL_ACCESS,0,0,64+bytes);if(!out)throw E_FAIL;ZeroMemory(out,64+bytes);((int*)out)[0]=w;((int*)out)[1]=h;
 ComPtr<ID3D11Texture2D> staging;UINT sw=0,sh=0;ULONGLONG start=GetTickCount64();int count=0;
 while(IsWindow(hwnd)&&(!seconds||GetTickCount64()-start<(ULONGLONG)seconds*1000)){
  ComPtr<C::IDirect3D11CaptureFrame> frame;check(pool->TryGetNextFrame(&frame));if(!frame){Sleep(8);continue;}ComPtr<D::IDirect3DSurface> surface;check(frame->get_Surface(&surface));ComPtr<DxgiAccess> access;check(surface.As(&access));ComPtr<ID3D11Texture2D> texture;check(access->GetInterface(__uuidof(ID3D11Texture2D),(void**)texture.GetAddressOf()));D3D11_TEXTURE2D_DESC desc;texture->GetDesc(&desc);if(desc.Width!=sw||desc.Height!=sh){sw=desc.Width;sh=desc.Height;desc.Usage=D3D11_USAGE_STAGING;desc.BindFlags=0;desc.CPUAccessFlags=D3D11_CPU_ACCESS_READ;desc.MiscFlags=0;staging.Reset();check(device->CreateTexture2D(&desc,nullptr,&staging));}context->CopyResource(staging.Get(),texture.Get());D3D11_MAPPED_SUBRESOURCE pixels;check(context->Map(staging.Get(),0,D3D11_MAP_READ,0,&pixels));InterlockedIncrement((volatile LONG*)(out+8));
  RECT root{};GetWindowRect(hwnd,&root);SlideArea area;EnumChildWindows(hwnd,findSlideArea,(LPARAM)&area);double rx=0,ry=0,rw=sw,rh=sh;
  if(area.viewport.right>area.viewport.left&&area.viewport.bottom>area.viewport.top){for(const auto& bar:area.bars)if(bar.right>=area.viewport.right-2&&bar.left>area.viewport.left+(area.viewport.right-area.viewport.left)/2&&bar.top<area.viewport.bottom)area.viewport.right=std::min(area.viewport.right,bar.left);rx=std::max(0L,area.viewport.left-root.left);ry=std::max(0L,area.viewport.top-root.top);rw=std::min<double>(sw-rx,area.viewport.right-area.viewport.left);rh=std::min<double>(sh-ry,area.viewport.bottom-area.viewport.top);double pictureW=std::min(rw,rh*aspect),pictureH=pictureW/aspect;rx+=(rw-pictureW)/2;ry+=(rh-pictureH)/2;rw=pictureW;rh=pictureH;}
  double dw=std::min<double>(w,h*aspect),dh=dw/aspect,dx=(w-dw)/2,dy=(h-dh)/2;
  for(int y=0;y<h;y++){auto target=out+64+(size_t)y*w*4;for(int x=0;x<w;x++){if(x<dx||x>=dx+dw||y<dy||y>=dy+dh){target[x*4]=target[x*4+1]=target[x*4+2]=0;target[x*4+3]=255;continue;}UINT sy=(UINT)std::min<double>(sh-1,std::max(0.0,ry+(y-dy)*rh/dh)),sx=(UINT)std::min<double>(sw-1,std::max(0.0,rx+(x-dx)*rw/dw));auto source=(BYTE*)pixels.pData+(size_t)sy*pixels.RowPitch+(size_t)sx*4;target[x*4]=source[2];target[x*4+1]=source[1];target[x*4+2]=source[0];target[x*4+3]=255;}}
  context->Unmap(staging.Get(),0);MemoryBarrier();InterlockedIncrement((volatile LONG*)(out+8));((ULONGLONG*)(out+16))[0]=GetTickCount64();count++;closeObject(frame.Get());Sleep(30);
 }
 closeObject(session.Get());closeObject(pool.Get());printf("Captured %d native frames\n",count);
 if(out)UnmapViewOfFile(out);if(mapping)CloseHandle(mapping);if(file!=INVALID_HANDLE_VALUE)CloseHandle(file);return count?0:3;
 }catch(HRESULT hr){fprintf(stderr,"Native slide capture failed: 0x%08lx\n",(unsigned long)hr);if(out)UnmapViewOfFile(out);if(mapping)CloseHandle(mapping);if(file!=INVALID_HANDLE_VALUE)CloseHandle(file);return 1;}}
