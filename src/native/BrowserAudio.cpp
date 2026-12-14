// Capture only the isolated Facebook WebView process tree. Never open a microphone,
// physical playback stream, mixer return or system-wide loopback endpoint.
#define INITGUID
#include <windows.h>
#include <mmdeviceapi.h>
#include <audioclient.h>
#include <propidl.h>
#include <atomic>
#include <vector>
#include <cstdio>
#include <cwchar>
#include <algorithm>

struct Activation { int type; DWORD pid; int mode; }; // process loopback, include tree
class Completion final : public IActivateAudioInterfaceCompletionHandler, public IAgileObject {
 std::atomic<ULONG> refs{1};
public:
 HANDLE done=CreateEventW(nullptr,TRUE,FALSE,nullptr); HRESULT result=E_PENDING; IAudioClient* client=nullptr;
 ~Completion(){if(client)client->Release();CloseHandle(done);}
 HRESULT STDMETHODCALLTYPE QueryInterface(REFIID id,void** out) override {
  if(!out)return E_POINTER;*out=nullptr;
  if(id==IID_IUnknown||id==__uuidof(IActivateAudioInterfaceCompletionHandler))*out=static_cast<IActivateAudioInterfaceCompletionHandler*>(this);
  else if(id==__uuidof(IAgileObject))*out=static_cast<IAgileObject*>(this);else return E_NOINTERFACE;
  AddRef();return S_OK;
 }
 ULONG STDMETHODCALLTYPE AddRef() override{return ++refs;}
 ULONG STDMETHODCALLTYPE Release() override{ULONG n=--refs;if(!n)delete this;return n;}
 HRESULT STDMETHODCALLTYPE ActivateCompleted(IActivateAudioInterfaceAsyncOperation* op) override{
  IUnknown* object=nullptr;HRESULT activation=E_FAIL;result=op->GetActivateResult(&activation,&object);
  if(SUCCEEDED(result))result=activation;if(SUCCEEDED(result)&&object)result=object->QueryInterface(__uuidof(IAudioClient),reinterpret_cast<void**>(&client));
  if(object)object->Release();SetEvent(done);return S_OK;
 }
};
static void u32(BYTE* b,unsigned n){for(int i=0;i<4;i++)b[i]=static_cast<BYTE>(n>>(8*i));}
static bool writeAll(const BYTE* bytes,DWORD count){while(count){DWORD sent=0;if(!WriteFile(GetStdHandle(STD_OUTPUT_HANDLE),bytes,count,&sent,nullptr)||!sent)return false;bytes+=sent;count-=sent;}return true;}
static int capture(DWORD pid,DWORD parent){
 HRESULT hr=CoInitializeEx(nullptr,COINIT_MULTITHREADED);if(FAILED(hr))return 2;
 auto completed=new Completion();IActivateAudioInterfaceAsyncOperation* operation=nullptr;
 Activation parameters{1,pid,0};PROPVARIANT prop{};prop.vt=VT_BLOB;prop.blob.cbSize=sizeof(parameters);prop.blob.pBlobData=reinterpret_cast<BYTE*>(&parameters);
 hr=ActivateAudioInterfaceAsync(L"VAD\\Process_Loopback",__uuidof(IAudioClient),&prop,completed,&operation);
 if(SUCCEEDED(hr)){if(WaitForSingleObject(completed->done,8000)!=WAIT_OBJECT_0)hr=HRESULT_FROM_WIN32(WAIT_TIMEOUT);else hr=completed->result;}
 if(operation)operation->Release();IAudioCaptureClient* input=nullptr;HANDLE event=CreateEventW(nullptr,FALSE,FALSE,nullptr),owner=OpenProcess(SYNCHRONIZE,FALSE,parent);
 if(SUCCEEDED(hr)&&!owner)hr=HRESULT_FROM_WIN32(ERROR_INVALID_PARAMETER);
 WAVEFORMATEX format{};format.wFormatTag=WAVE_FORMAT_PCM;format.nChannels=2;format.nSamplesPerSec=48000;format.wBitsPerSample=16;format.nBlockAlign=4;format.nAvgBytesPerSec=192000;
 if(SUCCEEDED(hr))hr=completed->client->Initialize(AUDCLNT_SHAREMODE_SHARED,AUDCLNT_STREAMFLAGS_LOOPBACK|AUDCLNT_STREAMFLAGS_EVENTCALLBACK|AUDCLNT_STREAMFLAGS_AUTOCONVERTPCM,0,0,&format,nullptr);
 if(SUCCEEDED(hr))hr=completed->client->SetEventHandle(event);
 if(SUCCEEDED(hr))hr=completed->client->GetService(__uuidof(IAudioCaptureClient),reinterpret_cast<void**>(&input));
 if(SUCCEEDED(hr))hr=completed->client->Start();
 if(FAILED(hr)){std::fprintf(stderr,"Facebook audio capture unavailable (0x%08lx). Windows build 20348 or newer is required.\n",static_cast<unsigned long>(hr));}
 BYTE packet[3856]{};u32(packet,0x41574f49);u32(packet+4,48000);u32(packet+12,960);unsigned sequence=0,filled=0;
 HANDLE waits[2]{event,owner};bool running=SUCCEEDED(hr);
 while(running){DWORD wait=WaitForMultipleObjects(2,waits,FALSE,500);if(wait==WAIT_OBJECT_0+1||wait==WAIT_FAILED)break;if(wait!=WAIT_OBJECT_0)continue;
  UINT32 available=0;hr=input->GetNextPacketSize(&available);if(FAILED(hr))break;
  while(available&&running){BYTE* data=nullptr;UINT32 frames=0;DWORD flags=0;hr=input->GetBuffer(&data,&frames,&flags,nullptr,nullptr);if(FAILED(hr)){running=false;break;}
   for(UINT32 offset=0;offset<frames&&running;){UINT32 count=std::min<UINT32>(960-filled,frames-offset);if(flags&AUDCLNT_BUFFERFLAGS_SILENT)ZeroMemory(packet+16+filled*4,count*4);else CopyMemory(packet+16+filled*4,data+offset*4,count*4);filled+=count;offset+=count;if(filled==960){u32(packet+8,++sequence);running=writeAll(packet,sizeof(packet));filled=0;}}
   input->ReleaseBuffer(frames);hr=input->GetNextPacketSize(&available);if(FAILED(hr)){running=false;break;}
  }
 }
 if(completed->client)completed->client->Stop();if(input)input->Release();if(owner)CloseHandle(owner);CloseHandle(event);completed->Release();CoUninitialize();return FAILED(hr)?3:0;
}
int wmain(int argc,wchar_t** argv){
 if(argc==2&&!wcscmp(argv[1],L"--self-test")){static_assert(sizeof(Activation)==12,"Activation ABI");BYTE b[4];u32(b,0x41574f49);return b[0]==73&&b[1]==79&&b[2]==87&&b[3]==65?0:1;}
 if(argc!=5||wcscmp(argv[1],L"--pid")||wcscmp(argv[3],L"--parent"))return 1;
 DWORD pid=wcstoul(argv[2],nullptr,10),parent=wcstoul(argv[4],nullptr,10);if(!pid||!parent||pid==parent)return 1;return capture(pid,parent);
}
