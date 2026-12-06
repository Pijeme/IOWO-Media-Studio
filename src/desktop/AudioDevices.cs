using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using Microsoft.Win32;
using NAudio.CoreAudioApi;
using NAudio.Wave;
using NAudio.Wave.Asio;

namespace Iowo {
    // Discovery never initializes ASIO, starts a stream, changes a format or opens an output.
    internal static class AudioDevices {
        public static object Scan() {
            var endpoints=new List<object>();var errors=new List<string>();
            try {using(var devices=new MMDeviceEnumerator()) foreach(var device in devices.EnumerateAudioEndPoints(DataFlow.All,DeviceState.All)) {
                try {string error=null;object format=null;double? period=null,minimum=null;
                    if(device.State==DeviceState.Active)try {var client=device.AudioClient;var wave=client.MixFormat;var extended=wave as WaveFormatExtensible;
                        format=new{channels=wave.Channels,sampleRate=wave.SampleRate,bits=wave.BitsPerSample,encoding=wave.Encoding.ToString(),subFormat=extended==null?"":extended.SubFormat.ToString(),description=wave.ToString()};
                        period=client.DefaultDevicePeriod/10000.0;minimum=client.MinimumDevicePeriod/10000.0;
                    }catch(Exception ex){error=ex.Message;}
                    endpoints.Add(new{id=device.ID,name=device.FriendlyName,direction=device.DataFlow==DataFlow.Capture?"input":"output",state=device.State.ToString(),mixFormat=format,defaultPeriodMs=period,minimumPeriodMs=minimum,error});
                }catch(Exception ex){errors.Add(ex.Message);}finally{device.Dispose();}
            }}catch(Exception ex){errors.Add(ex.Message);}
            var asio=new List<object>();
            foreach(var view in new[]{RegistryView.Registry64,RegistryView.Registry32})try {using(var machine=RegistryKey.OpenBaseKey(RegistryHive.LocalMachine,view))using(var root=machine.OpenSubKey("SOFTWARE\\ASIO"))if(root!=null)foreach(string name in root.GetSubKeyNames())using(var key=root.OpenSubKey(name)) {
                string clsid=Convert.ToString(key.GetValue("CLSID")),path="";using(var registration=machine.OpenSubKey("SOFTWARE\\Classes\\CLSID\\"+clsid+"\\InprocServer32"))if(registration!=null)path=Convert.ToString(registration.GetValue(null));
                var version=File.Exists(path)?FileVersionInfo.GetVersionInfo(path):null;
                asio.Add(new{name,description=Convert.ToString(key.GetValue("Description")),clsid,architecture=view==RegistryView.Registry64?"x64":"x86",library=path,libraryPresent=File.Exists(path),version=version==null?null:version.FileVersion,manufacturer=version==null?null:version.CompanyName,capabilitiesProbed=false});
            }}catch(Exception ex){errors.Add(ex.Message);}
            return new{schemaVersion=1,capturedUtc=DateTime.UtcNow.ToString("o"),mode="read-only-discovery",captureStarted=false,playbackStarted=false,endpoints,asio,errors};
        }

        public static void DriverPanel(string name,IntPtr owner){AsioDriver driver=null;try{driver=AsioDriver.GetAsioDriverByName(name);if(!driver.Init(owner))throw new InvalidOperationException("The ASIO driver could not initialize.");driver.ControlPanel();}finally{if(driver!=null)driver.ReleaseComAsioDriver();}}

        // Explicit diagnostic operation: the caller must obtain approval before initializing hardware.
        // No buffers, start(), setSampleRate(), controlPanel(), future(), or USB control writes occur here.
        public static object ProbeAsio(string name,IntPtr owner) {
            AsioDriver driver=null;
            try {
                driver=AsioDriver.GetAsioDriverByName(name);if(!driver.Init(owner))throw new InvalidOperationException("The ASIO driver could not initialize. Another application may be using it.");
                int inputs,outputs,min,max,preferred,granularity,inputLatency,outputLatency;driver.GetChannels(out inputs,out outputs);driver.GetBufferSize(out min,out max,out preferred,out granularity);
                var latencyResult=driver.GetLatencies(out inputLatency,out outputLatency);double rate=driver.GetSampleRate();
                var channels=new List<object>();for(int direction=0;direction<2;direction++)for(int i=0;i<(direction==0?inputs:outputs);i++) {
                    var channel=driver.GetChannelInfo(i,direction==0);channels.Add(new{index=i,number=i+1,direction=direction==0?"input":"output",driverName=channel.name,group=channel.channelGroup,sampleType=channel.type.ToString(),active=channel.isActive,customMixerName=(string)null});
                }
                var rates=new List<int>();foreach(int candidate in new[]{22050,32000,44100,48000,88200,96000,176400,192000})if(driver.CanSampleRate(candidate))rates.Add(candidate);
                return new{schemaVersion=1,capturedUtc=DateTime.UtcNow.ToString("o"),name=driver.GetDriverName(),driverVersion=driver.GetDriverVersion(),inputs,outputs,currentSampleRate=rate,supportedSampleRates=rates,buffer=new{minimum=min,maximum=max,preferred,granularity},latency=new{result=latencyResult.ToString(),inputSamples=inputLatency,outputSamples=outputLatency,inputMs=rate>0?inputLatency*1000.0/rate:0,outputMs=rate>0?outputLatency*1000.0/rate:0},channels,captureStarted=false,playbackStarted=false,sampleRateChanged=false,physicalControlsWritten=false};
            }finally{if(driver!=null)driver.ReleaseComAsioDriver();}
        }
    }
}
