using System;
using System.IO;
using System.IO.MemoryMappedFiles;
using System.Runtime.InteropServices;
using System.Threading;

namespace Iowo {
    internal sealed class FrameMailbox : IDisposable {
        public const int Width=1280, Height=720, Bytes=Width*Height*4, Header=64;
        private readonly MemoryMappedFile mapping;
        private readonly MemoryMappedViewAccessor view;
        private readonly byte[] pixels=new byte[Bytes];
        private int sequence;
        private long count;
        [DllImport("kernel32.dll")] private static extern ulong GetTickCount64();
        public readonly string Path;
        public FrameMailbox(string path) {
            Path=path;
            Directory.CreateDirectory(System.IO.Path.GetDirectoryName(path));
            var file=new FileStream(path,FileMode.OpenOrCreate,FileAccess.ReadWrite,FileShare.ReadWrite|FileShare.Delete);
            file.SetLength(Header+Bytes);
            mapping=MemoryMappedFile.CreateFromFile(file,null,Header+Bytes,MemoryMappedFileAccess.ReadWrite,HandleInheritability.None,false);
            view=mapping.CreateViewAccessor();
            view.Write(0,0x4f574f49);view.Write(4,1);view.Write(8,Width);view.Write(12,Height);
            view.Write(16,Width*4);view.Write(20,Bytes);view.Write(24,0);view.Write(32,0L);
        }
        public void Publish(IntPtr buffer) {
            // Called only on the UI thread. Renderer waits for acknowledgement
            // before writing its shared buffer again.
            Marshal.Copy(buffer,pixels,0,Bytes);
            view.Write(24,++sequence);Thread.MemoryBarrier();
            view.WriteArray(Header,pixels,0,Bytes);view.Write(32,GetTickCount64());view.Write(40,++count);
            Thread.MemoryBarrier();view.Write(24,++sequence);
        }
        public void Dispose(){view.Write(32,0L);view.Dispose();mapping.Dispose();}
    }
}
