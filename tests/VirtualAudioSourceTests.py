"""Cross-check generated endpoint/INF configuration. Not a kernel execution test."""
from pathlib import Path
import json,re,hashlib
root=Path(__file__).resolve().parents[1]/'build/virtual-audio/source'
def read(name):return (root/name).read_text(encoding='utf-8-sig')
def check(value,label):
 if not value:raise AssertionError(label)
 print(label+': PASS')
manifest=json.loads(read('source-manifest.json'))
check(manifest['revision']=='bc620750290b6bd463a8168ade5e54255ab9cac7','Pinned Microsoft source revision')
for name,digest in manifest['files'].items():
 check_digest=hashlib.sha256((root/name).read_bytes()).hexdigest()
 if check_digest!=digest:raise AssertionError('Source manifest mismatch: '+name)
print('Generated source manifest: PASS')
pairs=read('TabletAudioSample/minipairs.h');wave=read('EndpointsCommon/speakerwavtable.h');stream=read('EndpointsCommon/minwavertstream.cpp');inf=read('TabletAudioSample/IOWOVirtualAudio.inf')
for array,endpoint in [('g_RenderEndpoints','SpeakerMiniports'),('g_CaptureEndpoints','MicInMiniports')]:
 values=re.search(array+r'\[\]\s*=\s*\{(.*?)\};',pairs,re.S).group(1)
 check(re.findall(r'&(\w+)',values)==[endpoint],'Exactly one '+array+' endpoint')
check('KSPIN_TOPO_WAVEOUT_SOURCE, KSPIN_WAVE_RENDER3_SOURCE, CONNECTIONTYPE_WAVE_OUTPUT' in pairs and 'KSPIN_WAVE_RENDER3_SINK_SYSTEM, PCFILTER_NODE, KSPIN_WAVE_RENDER3_SOURCE' in wave,'Playback physical bridge agrees with the two-pin software topology')
check(re.search(r'\b0,\s*// NodeCount\s*NULL,\s*// Nodes',wave) is not None,'No unsupported hardware audio-engine node is advertised')
for name in ['EndpointsCommon/speakerwavtable.h','TabletAudioSample/micinwavtable.h']:
 formats=re.findall(r'WAVE_FORMAT_EXTENSIBLE,\s*(\d+),\s*(\d+),\s*(\d+),\s*(\d+),\s*(\d+),',read(name))
 check(bool(formats) and all(f==('2','48000','192000','4','16') for f in formats),'Matching fixed stereo PCM format: '+Path(name).name)
check('m_ToneGenerator.GenerateSine' not in stream and 'm_SaveData.WriteData' not in stream and 'g_DoNotCreateDataFiles = 1;\n    IowoCableInitialize();' in read('adapter.cpp'),'Microphone uses the bridge and does not generate a test tone or save audio')
check('Root\\IOWO_VirtualAudio' in inf and 'IOWO Virtual Microphone' in inf and 'IOWO Virtual Cable' in inf,'Distinct IOWO device and endpoint names')
for identifier,header in [('4157eec8','TabletAudioSample/micintoptable.h'),('39b10de6','EndpointsCommon/speakertoptable.h')]:
 check(identifier in inf and identifier in read(header),'Endpoint name GUID matches the INF: '+identifier)
check((root/'LICENSE.Microsoft').is_file() and (root/'LICENSE.IOWO').is_file(),'Both upstream and original-code licenses accompany the source')
print('Source configuration checks passed. No kernel driver was loaded.')
