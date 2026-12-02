using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Windows.Forms;

namespace Iowo {
    internal sealed class SplashForm : Form {
        private readonly Image artwork;
        private readonly Timer tips=new Timer();
        private readonly string[] messages={"Numpad 1–9 switches cameras; 0 shows standby.","Use Left and Right to move through lyrics.","Keep the laptop on Ethernet and phones on the same router.","Select a setlist song to show its lyrics live."};
        private int stage,tip;
        private string status="Starting IOWO Media Studio…";
        public int Stage{get{return stage;}}
        public SplashForm(string root){
            Text="IOWO Media Studio";FormBorderStyle=FormBorderStyle.None;StartPosition=FormStartPosition.CenterScreen;ShowInTaskbar=true;DoubleBuffered=true;BackColor=Color.FromArgb(2,18,42);
            var area=Screen.PrimaryScreen.WorkingArea;int width=Math.Min(960,Math.Max(480,area.Width-60));int height=(int)(width*9.0/16);if(height>area.Height-50){height=area.Height-50;width=(int)(height*16.0/9);}ClientSize=new Size(width,height);
            string path=Path.Combine(root,"web","splash-reference.png");if(File.Exists(path))using(var file=Image.FromFile(path))artwork=new Bitmap(file);
            try{Icon=Icon.ExtractAssociatedIcon(Application.ExecutablePath);}catch{}
            tips.Interval=5000;tips.Tick+=(s,e)=>{tip=(tip+1)%messages.Length;Invalidate();};tips.Start();
        }
        public void Report(int completed,string message){if(completed<stage)return;stage=Math.Min(6,completed);status=message;Invalidate();Update();}
        protected override void OnPaint(PaintEventArgs e){base.OnPaint(e);var g=e.Graphics;g.SmoothingMode=SmoothingMode.AntiAlias;int w=ClientSize.Width,h=ClientSize.Height;
            if(artwork!=null)g.DrawImage(artwork,new Rectangle(0,0,w,h));
            using(var shade=new LinearGradientBrush(new Rectangle(0,(int)(h*.59),w,(int)(h*.41)+1),Color.FromArgb(255,2,20,45),Color.FromArgb(255,1,12,31),90f))g.FillRectangle(shade,0,(int)(h*.59),w,(int)(h*.41)+1);
            using(var title=new Font("Segoe UI",Math.Max(12,w/49f),FontStyle.Bold,GraphicsUnit.Pixel))using(var text=new Font("Segoe UI",Math.Max(11,w/76f),FontStyle.Regular,GraphicsUnit.Pixel))using(var white=new SolidBrush(Color.White))using(var muted=new SolidBrush(Color.FromArgb(192,216,238)))using(var gold=new SolidBrush(Color.FromArgb(255,210,48)))using(var center=new StringFormat{Alignment=StringAlignment.Center,LineAlignment=StringAlignment.Center}){
                g.DrawString("Loading IOWO Media Studio",title,white,new RectangleF(0,h*.62f,w,h*.065f),center);g.DrawString(status,text,muted,new RectangleF(0,h*.685f,w,h*.05f),center);
                float x=w*.20f,y=h*.75f,bw=w*.60f,bh=Math.Max(10,h*.027f);using(var outer=new SolidBrush(Color.FromArgb(38,71,106)))g.FillRectangle(outer,x,y,bw,bh);using(var progress=new LinearGradientBrush(new RectangleF(x,y,bw,bh),Color.FromArgb(0,100,220),Color.FromArgb(0,236,255),0f))g.FillRectangle(progress,x,y,bw*stage/6f,bh);
                g.DrawString("TIP",text,gold,new RectangleF(w*.1f,h*.84f,w*.10f,h*.08f),center);using(var left=new StringFormat{Alignment=StringAlignment.Near,LineAlignment=StringAlignment.Center})g.DrawString(messages[tip],text,white,new RectangleF(w*.21f,h*.83f,w*.67f,h*.1f),left);
            }
        }
        protected override void Dispose(bool disposing){if(disposing){tips.Dispose();if(artwork!=null)artwork.Dispose();}base.Dispose(disposing);}
    }
}
