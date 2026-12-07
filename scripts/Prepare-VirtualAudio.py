"""Create a reproducible IOWO driver source tree from the pinned, unmodified Microsoft sample.
No compiler, elevation, driver installation, security changes or audio playback occurs here.
"""
from pathlib import Path
import hashlib,json,re,shutil,subprocess

ROOT=Path(__file__).resolve().parents[1]
UPSTREAM=ROOT/'.tools/sysvad-upstream'
REVISION='bc620750290b6bd463a8168ade5e54255ab9cac7'
DEST=ROOT/'build/virtual-audio/source'
def git(*args):
 return subprocess.check_output(['git','-c','safe.directory='+UPSTREAM.as_posix(),'-C',str(UPSTREAM),*args],text=True).strip()
assert git('rev-parse','HEAD')==REVISION,'Unexpected upstream revision'
assert not git('status','--porcelain','--','audio/sysvad','LICENSE'),'Upstream source has local modifications'
assert (ROOT/'build').resolve() in DEST.resolve().parents,'Driver output must stay under build'
shutil.copytree(UPSTREAM/'audio/sysvad',DEST,dirs_exist_ok=True)
shutil.copyfile(UPSTREAM/'LICENSE',DEST/'LICENSE.Microsoft')
OWN=ROOT/'src/virtual-audio'
for file in OWN.glob('IowoCable*'):shutil.copyfile(file,DEST/'EndpointsCommon'/file.name)
for name in ['LICENSE.IOWO','IOWOVirtualAudio.inf']:shutil.copyfile(OWN/name,DEST/('TabletAudioSample' if name.endswith('.inf') else '.')/name)
def patch(relative,old,new):
 file=DEST/relative;text=file.read_text(encoding='utf-8-sig');assert old in text,(relative,old[:80]);file.write_text(text.replace(old,new),encoding='utf-8')
STREAM='EndpointsCommon/minwavertstream.cpp'
patch(STREAM,'#include <sysvad.h>','#include <sysvad.h>\n#include "IowoCableBridge.h"')
patch('EndpointsCommon/minwavertstream.h','    BYTE*                       m_pDmaBuffer;', '    IowoCableCursor             m_IowoCursor = {};\n    bool                        m_IowoWriter = false;\n    BYTE*                       m_pDmaBuffer;')
# Include the bridge before the class definition (this header also declares the cursor).
file=DEST/'EndpointsCommon/minwavertstream.h';file.write_text('#include "IowoCableBridge.h"\n'+file.read_text(encoding='utf-8'),encoding='utf-8')
patch(STREAM,'    m_pMiniport = NULL;\n    m_ulPin = 0;', '    m_IowoCursor = {};\n    m_IowoWriter = false;\n    m_pMiniport = NULL;\n    m_ulPin = 0;')
patch(STREAM,'    PAGED_CODE();\n    if (NULL != m_pMiniport)', '    PAGED_CODE();\n    if (m_IowoWriter) IowoCableRelease(this);\n    if (NULL != m_pMiniport)')
patch(STREAM,'    m_ulDmaMovementRate = pWfEx->nAvgBytesPerSec;', '''    if (pWfEx->nChannels != 2 || pWfEx->nSamplesPerSec != 48000 || pWfEx->wBitsPerSample != 16 || pWfEx->nBlockAlign != 4 || pWfEx->nAvgBytesPerSec != 192000)
        return STATUS_NOT_SUPPORTED;
    if (pWfEx->wFormatTag != WAVE_FORMAT_PCM && pWfEx->wFormatTag != WAVE_FORMAT_EXTENSIBLE)
        return STATUS_NOT_SUPPORTED;
    if (pWfEx->wFormatTag == WAVE_FORMAT_EXTENSIBLE && (pWfEx->cbSize < sizeof(WAVEFORMATEXTENSIBLE)-sizeof(WAVEFORMATEX) || !IsEqualGUID(reinterpret_cast<PWAVEFORMATEXTENSIBLE>(pWfEx)->SubFormat,KSDATAFORMAT_SUBTYPE_PCM)))
        return STATUS_NOT_SUPPORTED;
    m_ulDmaMovementRate = pWfEx->nAvgBytesPerSec;''')
patch(STREAM,'    ntStatus = m_pMiniport->StreamCreated(m_ulPin, this);', '''    if (!m_bCapture) {
        if (m_pMiniport->IsOffloadPin(m_ulPin)) return STATUS_NOT_SUPPORTED;
        if (!IowoCableClaim(this)) return STATUS_DEVICE_BUSY;
        m_IowoWriter = true;
    }
    ntStatus = m_pMiniport->StreamCreated(m_ulPin, this);''')
patch(STREAM,'    switch (State_)','    if (m_IowoWriter) IowoCableRunning(this,State_ == KSSTATE_RUN);\n    switch (State_)')
patch(STREAM,'''        if (!g_DoNotCreateDataFiles)
        {
            // Read from buffer and write to a file.
            ReadBytes(ByteDisplacement);
        }''','''        // Transfer the render DMA data into the IOWO virtual microphone history.
        ReadBytes(ByteDisplacement);''')
patch(STREAM,'m_ToneGenerator.GenerateSine(m_pDmaBuffer + bufferOffset, runWrite);','IowoCableRead(m_IowoCursor,m_pDmaBuffer + bufferOffset,runWrite);')
patch(STREAM,'m_SaveData.WriteData(m_pDmaBuffer + bufferOffset, runWrite);','IowoCableWrite(this,m_pDmaBuffer + bufferOffset,runWrite);')
# Data-file generation is permanently disabled, including if a registry value asks for it.
patch('adapter.cpp','#include <sysvad.h>','#include <sysvad.h>\n#include "EndpointsCommon/IowoCableBridge.h"')
patch('adapter.cpp','ntStatus =  PcInitializeAdapterDriver(DriverObject,','g_DoNotCreateDataFiles = 1;\n    IowoCableInitialize();\n    ntStatus =  PcInitializeAdapterDriver(DriverObject,')

# Only one playback endpoint and one microphone endpoint; no hardware sideband devices/APOs.
file=DEST/'TabletAudioSample/minipairs.h';s=file.read_text(encoding='utf-8')
for name,body in [('g_RenderEndpoints','&SpeakerMiniports,'),('g_CaptureEndpoints','&MicInMiniports,')]:
 s,count=re.subn(r'('+name+r'\[\]\s*=\s*\{).*?(\};)',r'\1\n    '+body+r'\n\2',s,flags=re.S);assert count==1
s=s.replace('ENDPOINT_OFFLOAD_SUPPORTED,','ENDPOINT_NO_FLAGS,')
s=s.replace('    SpeakerModulesWaveFilter, \n    SIZEOF_ARRAY(SpeakerModulesWaveFilter),\n    &SpeakerModuleNotificationDeviceId,','    NULL, 0, NULL, // IOWO performs processing in the user-mode mixer.')
file.write_text(s,encoding='utf-8')
patch('TabletAudioSample/micintoptable.h','0xd48deb08, 0xfd1c, 0x4d1e, 0xb8, 0x21, 0x90, 0x64, 0xd4, 0x9a, 0xe9, 0x6e','0x4157eec8, 0x4317, 0x4bf5, 0x8c, 0x40, 0x4d, 0x87, 0xaa, 0x09, 0xe0, 0xc3')
patch('EndpointsCommon/speakertoptable.h','#define _SYSVAD_SPEAKERTOPTABLE_H_', '#define _SYSVAD_SPEAKERTOPTABLE_H_\nDEFINE_GUID(IOWO_CABLE_CUSTOM_NAME,0x39b10de6,0x448f,0x4c37,0x93,0xf1,0x96,0x77,0xa3,0x05,0x8d,0x9b);')
patch('EndpointsCommon/speakertoptable.h','&KSNODETYPE_SPEAKER,                              // Category\n      NULL,                                             // Name','&KSNODETYPE_SPEAKER,                              // Category\n      &IOWO_CABLE_CUSTOM_NAME,                          // Name')

# Keep table indices used by the sample but make every advertised device/host format identical.
for name,prefix in [('EndpointsCommon/speakerwavtable.h','SPEAKER'),('TabletAudioSample/micinwavtable.h','MICIN')]:
 file=DEST/name;s=file.read_text(encoding='utf-8')
 s,count=re.subn(r'WAVE_FORMAT_EXTENSIBLE,\s*\d+,\s*\d+,\s*\d+,\s*\d+,\s*16,', 'WAVE_FORMAT_EXTENSIBLE,\n                2,\n                48000,\n                192000,\n                4,\n                16,',s);assert count>0
 s=s.replace('KSAUDIO_SPEAKER_MONO','KSAUDIO_SPEAKER_STEREO')
 s=re.sub(r'(#define\s+'+prefix+r'\w*(?:MIN|MAX)_SAMPLE_RATE\s+)\d+',r'\g<1>48000',s)
 if prefix=='MICIN':s=re.sub(r'(#define\s+MICIN_DEVICE_MAX_CHANNELS\s+)1',r'\g<1>2',s)
 if prefix=='SPEAKER':s=re.sub(r'(#define\s+SPEAKER_MAX_INPUT_SYSTEM_STREAMS\s+)6',r'\g<1>1',s)
 file.write_text(s,encoding='utf-8')

# A software cable has no hardware audio engine. Advertising the sample's offload
# engine node while withholding its interface would make PortCls initialization fail.
file=DEST/'EndpointsCommon/speakerwavtable.h';s=file.read_text(encoding='utf-8')
def keep_table_entries(text,name,indices):
 match=re.search(r'\b'+name+r'\[\]\s*=\s*\{',text);assert match,name
 begin=match.end();at=begin;depth=0;entry=None;entries=[]
 while at<len(text):
  if text.startswith('//',at):
   at=text.find('\n',at);assert at>=0;continue
  if text.startswith('/*',at):
   at=text.index('*/',at)+2;continue
  ch=text[at]
  if ch=='{':
   if depth==0:entry=at
   depth+=1
  elif ch=='}':
   if depth==0:break
   depth-=1
   if depth==0:entries.append(text[entry:at+1])
  at+=1
 assert at<len(text) and entries,name
 return text[:begin]+'\n    '+',\n    '.join(entries[i] for i in indices)+'\n'+text[at:]
s=keep_table_entries(s,'SpeakerWaveMiniportPins',[0,3])
s=keep_table_entries(s,'SpeakerPinDeviceFormatsAndModes',[0,3])
s=s.replace('SIZEOF_ARRAY(SpeakerWaveMiniportNodes),         // NodeCount','0,                                             // NodeCount')
s=s.replace('SpeakerWaveMiniportNodes,                       // Nodes','NULL,                                          // Nodes')
s,count=re.subn(r'(SpeakerWaveMiniportConnections\[\]\s*=\s*\{).*?(\};)',r'\1\n    { PCFILTER_NODE, KSPIN_WAVE_RENDER3_SINK_SYSTEM, PCFILTER_NODE, KSPIN_WAVE_RENDER3_SOURCE },\n\2',s,flags=re.S);assert count==1
for macro in ['SPEAKER_MAX_INPUT_OFFLOAD_STREAMS','SPEAKER_MAX_OUTPUT_LOOPBACK_STREAMS']:
 s,count=re.subn(r'(#define\s+'+macro+r'\s+)\w+',r'\g<1>0',s);assert count==1
file.write_text(s,encoding='utf-8')
file=DEST/'TabletAudioSample/minipairs.h';s=file.read_text(encoding='utf-8')
s,count=re.subn(r'(SpeakerTopologyPhysicalConnections\[\]\s*=\s*\{).*?(\};)',r'\1\n    { KSPIN_TOPO_WAVEOUT_SOURCE, KSPIN_WAVE_RENDER3_SOURCE, CONNECTIONTYPE_WAVE_OUTPUT },\n\2',s,flags=re.S);assert count==1
file.write_text(s,encoding='utf-8')

for project in ['EndpointsCommon/EndpointsCommon.vcxproj','TabletAudioSample/TabletAudioSample.vcxproj']:
 file=DEST/project;s=file.read_text(encoding='utf-8-sig').replace(';SYSVAD_BTH_BYPASS','').replace(';SYSVAD_USB_SIDEBAND','')
 if project.startswith('EndpointsCommon'):
  s=s.replace('<ClCompile Include="minwavertstream.cpp" />','<ClCompile Include="minwavertstream.cpp" />\n    <ClCompile Include="IowoCableBridge.cpp" />')
 else:
  s=s.replace('<RequiresPackageProject>true</RequiresPackageProject>','<RequiresPackageProject>false</RequiresPackageProject>')
  s=s.replace('<TargetName>TabletAudioSample</TargetName>','<TargetName>IOWOVirtualAudio</TargetName>')
  s=s.replace('<Inf Exclude="@(Inx)" Include="*.inx" />','<Inf Include="IOWOVirtualAudio.inf"><SpecifyDriverVerDirectiveDate>false</SpecifyDriverVerDirectiveDate><SpecifyDriverVerDirectiveVersion>false</SpecifyDriverVerDirectiveVersion></Inf>')
 file.write_text(s,encoding='utf-8')

# The pinned sample has eight unguarded hardware-sideband volume/mute branches.
# Keep their software-only alternatives; this driver never controls USB/Bluetooth hardware.
file=DEST/'EndpointsCommon/MiniportAudioEngineNode.cpp';s=file.read_text(encoding='utf-8');removed=0
pattern=r'    if \(IsSidebandDevice\(\) && m_pSidebandDevice->Is(?:Volume|Mute)Supported\(m_DeviceType\)\)\s*\{'
while True:
 match=re.search(pattern,s)
 if not match:break
 at=match.end();depth=1
 while depth:
  if s[at]=='{':depth+=1
  elif s[at]=='}':depth-=1
  at+=1
 end=at
 while end<len(s) and s[end].isspace():end+=1
 if s.startswith('else',end):end+=4
 else:end=at
 s=s[:match.start()]+s[end:];removed+=1
assert removed==8,('Unexpected sideband branches',removed)
file.write_text(s,encoding='utf-8')
shutil.copyfile(OWN/'IOWOVirtualAudio.rc',DEST/'TabletAudioSample/TabletAudioSample.rc')
source_names={f.relative_to(UPSTREAM/'audio/sysvad').as_posix() for f in (UPSTREAM/'audio/sysvad').rglob('*') if f.is_file()}
source_names.update('EndpointsCommon/'+f.name for f in OWN.glob('IowoCable*'))
source_names.update(['LICENSE.Microsoft','LICENSE.IOWO','TabletAudioSample/IOWOVirtualAudio.inf'])
manifest={'upstream':'https://github.com/microsoft/Windows-driver-samples','revision':REVISION,'status':'source-prepared','sampleLicense':'LICENSE.Microsoft','iowoLicense':'LICENSE.IOWO','format':'48000 Hz stereo PCM16','files':{name:hashlib.sha256((DEST/name).read_bytes()).hexdigest() for name in sorted(source_names)}}
(DEST/'source-manifest.json').write_text(json.dumps(manifest,indent=2),encoding='utf-8')
print('IOWO Virtual Audio source prepared:',DEST)
print('One render endpoint -> bounded stereo bridge -> independently readable microphone. No device installed.')
