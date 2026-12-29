using System;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Windows.Forms;

namespace Iowo {
    internal sealed class SplashForm : Form {
        private readonly Image artwork;
        private readonly Timer tips=new Timer();
        private readonly Stopwatch elapsed=new Stopwatch();
        private readonly Button nextTip=new Button(),continueNow=new Button();
        private readonly int introSeconds;
        private static readonly string[] messages={
            "GETTING STARTED|Song, Sermon and Live are different workspaces in the same application.",
            "GETTING STARTED|Open Settings > General > First-time setup to review the setup guide again.",
            "GETTING STARTED|Connect your church account in Settings to access the authorized online song library.",
            "GETTING STARTED|Downloaded songs can be used offline; prepare them before the service.",
            "GETTING STARTED|The packaged Bible database works offline without a church login.",
            "GETTING STARTED|Use Presentation Only mode when you do not need phone cameras or virtual webcam broadcasting.",
            "GETTING STARTED|Switch back to Full Media Studio in General settings when you need live production.",
            "GETTING STARTED|Test your complete setup before the congregation arrives.",
            "GETTING STARTED|Keep a backup of your database before a major software update.",
            "GETTING STARTED|Use Continue now to enter Studio as soon as loading has completed.",
            "PHONE CAMERAS & NETWORK|LAN is recommended. All Wi-Fi testing is in Camera settings > Phone connection.",
            "PHONE CAMERAS & NETWORK|Connect camera phones to the same router's Wi-Fi; avoid guest Wi-Fi and mobile data.",
            "PHONE CAMERAS & NETWORK|Install and trust the local Studio certificate on each phone before pairing.",
            "PHONE CAMERAS & NETWORK|Settings > Camera settings > Share Wi-Fi can show a Wi-Fi QR code.",
            "PHONE CAMERAS & NETWORK|Use Pair phone in Camera settings, scan the QR code, then approve the phone on the laptop.",
            "PHONE CAMERAS & NETWORK|Give each paired phone a unique camera number and recognizable name.",
            "PHONE CAMERAS & NETWORK|Up to nine phone camera slots are available; test how many your laptop can handle.",
            "PHONE CAMERAS & NETWORK|Choose the rear camera when you need to film the platform.",
            "PHONE CAMERAS & NETWORK|Keep camera phones charged and use stable mounts.",
            "PHONE CAMERAS & NETWORK|Phone camera traffic is local; Facebook broadcasting still requires internet access.",
            "PHONE CAMERAS & NETWORK|Lower the phone resolution to 540p or 360p when the connection struggles.",
            "PHONE CAMERAS & NETWORK|Choose 15 or 20 FPS for phones when older hardware needs a lighter workload.",
            "PHONE CAMERAS & NETWORK|Lower the camera bitrate if Wi-Fi is congested, then check picture quality.",
            "PHONE CAMERAS & NETWORK|Prefer phone camera zoom when supported; Studio can fall back to digital zoom.",
            "PHONE CAMERAS & NETWORK|If your router or Ethernet address changes, rerun Network Setup before pairing again.",
            "PREVIEW & LIVE|Preview is your preparation area; Live is what the audience sees.",
            "PREVIEW & LIVE|Take Live publishes the prepared visual to the selected output.",
            "PREVIEW & LIVE|Click a background thumbnail to prepare it without immediately changing Live.",
            "PREVIEW & LIVE|Turn off instant camera switching if you prefer to preview cameras before Take Live.",
            "PREVIEW & LIVE|Choose Cut for an immediate transition or Crossfade for a smooth change.",
            "PREVIEW & LIVE|Adjust the transition duration using the controls in the footer.",
            "PREVIEW & LIVE|Use numpad 0 to show Standby on the selected output.",
            "PREVIEW & LIVE|Shortcut colors indicate sources that are actually live, not merely selected in Preview.",
            "PREVIEW & LIVE|Numpad 1–9 follows your current Cameras, Scenes or Backgrounds tab.",
            "PREVIEW & LIVE|Use the output target selector before switching a visual in Separate outputs mode.",
            "PREVIEW & LIVE|Check the Live monitor before assuming a visual change succeeded.",
            "SONGS & WORSHIP|Search the song library by title or artist.",
            "SONGS & WORSHIP|Use the language filter to find English, Cebuano or Tagalog worship songs.",
            "SONGS & WORSHIP|Prepare a worship setlist before the service to avoid searching between songs.",
            "SONGS & WORSHIP|Arrange setlist songs in the order you plan to sing them.",
            "SONGS & WORSHIP|Select a song section to display its lyrics live.",
            "SONGS & WORSHIP|Use Up and Down to navigate lyric sections.",
            "SONGS & WORSHIP|Use Left and Right to move through lyric pages.",
            "SONGS & WORSHIP|Next on the last page can continue to the next song in your setlist.",
            "SONGS & WORSHIP|Clear lyrics when the worship leader has finished the song.",
            "SONGS & WORSHIP|Use Lyrics settings to adjust font, outline, shadow and text position.",
            "SONGS & WORSHIP|Use readable font sizes and good contrast against moving backgrounds.",
            "SONGS & WORSHIP|Set different lyric styles for Facebook and Second Screen when using separate outputs.",
            "SONGS & WORSHIP|Choose a scene panel as the lyrics area to avoid covering a camera.",
            "SONGS & WORSHIP|Import a compatible JSON song library or add your own songs manually.",
            "SONGS & WORSHIP|Download online songs before a service; the current library is retained if a download fails.",
            "SERMON & SCRIPTURE|Open Sermon to browse the offline Bible by testament, book and chapter.",
            "SERMON & SCRIPTURE|Search for a reference such as John 3:16 or search for words in Scripture.",
            "SERMON & SCRIPTURE|Choose the Bible translation before displaying a passage.",
            "SERMON & SCRIPTURE|Click a verse to show Scripture live without pressing Take Live.",
            "SERMON & SCRIPTURE|Use From, To and Show range to display several verses.",
            "SERMON & SCRIPTURE|Use Previous or Next to navigate verses during preaching.",
            "SERMON & SCRIPTURE|Use the chapter controls to move between chapters quickly.",
            "SERMON & SCRIPTURE|Prepare a Verse List for your sermon before the service.",
            "SERMON & SCRIPTURE|Use Scripture settings to customize the reference artwork and text style.",
            "SERMON & SCRIPTURE|Choose a Scripture position that leaves important visual content unobstructed.",
            "SERMON & SCRIPTURE|Clear Scripture when the preacher has finished reading.",
            "SERMON & SCRIPTURE|Import your PowerPoint presentation before the sermon begins.",
            "SERMON & SCRIPTURE|Click a slide to display it live; a background change still needs Take Live.",
            "SERMON & SCRIPTURE|Native PowerPoint playback requires Microsoft PowerPoint installed on the laptop.",
            "SERMON & SCRIPTURE|Use native playback when you need original click-triggered slide builds.",
            "SERMON & SCRIPTURE|Test presentation transitions and embedded media before preaching.",
            "SERMON & SCRIPTURE|Import sermon videos in Sermon > Media and check their playback before the service.",
            "SERMON & SCRIPTURE|Preview sermon media silently and check live media audio through the mixer.",
            "SERMON & SCRIPTURE|Some media formats require a separately installed FFmpeg video decoder.",
            "SCENES & BACKGROUNDS|Save a scene to reuse your camera and media arrangement in another service.",
            "SCENES & BACKGROUNDS|Choose a scene layout, then assign a camera, image or video to each panel.",
            "SCENES & BACKGROUNDS|Use Edit layout to move and resize a prepared scene layer.",
            "SCENES & BACKGROUNDS|Lock layers you do not want to move accidentally.",
            "SCENES & BACKGROUNDS|Use crop controls to remove unwanted edges without moving the whole layer.",
            "SCENES & BACKGROUNDS|Reset framing to restore a layer's original crop, rotation and zoom.",
            "SCENES & BACKGROUNDS|Use Save as new to preserve an original scene while experimenting.",
            "SCENES & BACKGROUNDS|Temporary Preview edits do not overwrite a saved scene unless you save them.",
            "SCENES & BACKGROUNDS|Add a background folder to index images and videos, including subfolders.",
            "SCENES & BACKGROUNDS|Star backgrounds to add them to your Favorites.",
            "SCENES & BACKGROUNDS|Use Favorite order to assign your first nine favorite backgrounds to numpad keys.",
            "SCENES & BACKGROUNDS|With the Backgrounds tab active, numpad 1–9 sends favorite backgrounds live.",
            "SCENES & BACKGROUNDS|Choose Replace fullscreen visual to display a background across the output.",
            "SCENES & BACKGROUNDS|Choose Replace scene background only to keep the other scene layers.",
            "SCENES & BACKGROUNDS|Background videos start muted so they do not interfere with the service.",
            "SCENES & BACKGROUNDS|Use Standby settings to customize the title, colors or background design.",
            "SCENES & BACKGROUNDS|Use Preview design in Standby settings to reuse a prepared visual.",
            "SCENES & BACKGROUNDS|Prefer Fit when you want to preserve the entire picture without cropping.",
            "SECOND SCREEN|Use Windows display settings to extend, not duplicate, the desktop for Second Screen.",
            "SECOND SCREEN|Select the extended TV, projector or LED wall, then click Show screen.",
            "SECOND SCREEN|Use Stop screen when you want to end the Second Screen output.",
            "SECOND SCREEN|Same output mirrors the program; Separate outputs allow independent visuals.",
            "SECOND SCREEN|Select Facebook, Second Screen or Both before taking a scene live.",
            "SECOND SCREEN|Use a 720p Second Screen rendering limit to reduce load on an older laptop.",
            "SECOND SCREEN|Automatic display rendering balances moving content quality and performance.",
            "SECOND SCREEN|Native rendering can increase GPU load; test it before using a large LED wall.",
            "SECOND SCREEN|Facebook's virtual camera stays at 1280 x 720 landscape.",
            "SECOND SCREEN|Test the actual audience display from a distance to check text readability.",
            "ANNOUNCEMENTS|Open Announcements from beside Standby in any workspace.",
            "ANNOUNCEMENTS|Play sends the announcement directly to the selected live output.",
            "ANNOUNCEMENTS|Edit a running announcement to update its text immediately.",
            "ANNOUNCEMENTS|Pause freezes the scrolling message; Resume continues it.",
            "ANNOUNCEMENTS|Stop removes the selected announcement from the screen.",
            "ANNOUNCEMENTS|Closing the announcement popup does not stop a running message.",
            "ANNOUNCEMENTS|Watch the popup's Live monitor while the main program is covered.",
            "ANNOUNCEMENTS|Use announcement Settings to change font, position, colors and scrolling speed.",
            "ANNOUNCEMENTS|Use a lower third for a speaker's name or a short welcome message.",
            "ANNOUNCEMENTS|Save frequently used announcements for your next service.",
            "ANNOUNCEMENTS|Use Stop all announcements in Saved Announcements to clear every active message.",
            "AUDIO & MIXING|Open Live > Audio Mixer to configure your broadcast sound.",
            "AUDIO & MIXING|Select the correct hardware input before starting audio capture.",
            "AUDIO & MIXING|Inspect ASIO channels when using a compatible multitrack audio interface.",
            "AUDIO & MIXING|Use independent multitrack mixing when you need separate broadcast channel controls.",
            "AUDIO & MIXING|Name channels clearly so the operator knows which microphone or instrument is which.",
            "AUDIO & MIXING|Group related microphones or instruments to simplify the software mix.",
            "AUDIO & MIXING|Save a named mix for a familiar setup before changing its settings.",
            "AUDIO & MIXING|Use PFL to listen to a channel without changing the broadcast mix.",
            "AUDIO & MIXING|Use headphone volume to adjust local listening independently of broadcast level.",
            "AUDIO & MIXING|Use EQ presets as a starting point, then listen and adjust for your actual source.",
            "AUDIO & MIXING|Use compression carefully and check that speech remains clear.",
            "AUDIO & MIXING|Keep audio peaks below clipping and listen for distortion.",
            "AUDIO & MIXING|Check channel mute and master mute if the stream has no sound.",
            "AUDIO & MIXING|Select CABLE Input as the broadcast audio route when using VB-CABLE.",
            "AUDIO & MIXING|In Facebook, select CABLE Output as the microphone when using VB-CABLE.",
            "AUDIO & MIXING|Restart Windows after a new VB-CABLE installation if required.",
            "AUDIO & MIXING|Test sermon media volume with the shared mixer media fader.",
            "AUDIO & MIXING|Use the actual Facebook recording to verify the final broadcast audio.",
            "FACEBOOK & REMOTES|Live > Facebook Live & Monitoring offers the built-in browser and external Chrome.",
            "FACEBOOK & REMOTES|Chrome is a useful fallback if the built-in Facebook browser cannot sign in or access devices.",
            "FACEBOOK & REMOTES|Select IOWO Virtual Camera in Facebook Live Producer on a supported Windows 11 PC.",
            "FACEBOOK & REMOTES|Check the Facebook camera preview and microphone before starting a broadcast.",
            "FACEBOOK & REMOTES|Do not close or reload the browser while it is broadcasting.",
            "FACEBOOK & REMOTES|Verify the mobile replay stays in landscape after a test broadcast.",
            "FACEBOOK & REMOTES|The advanced Meta API connection requires an authorized token and Live Video ID.",
            "FACEBOOK & REMOTES|Never share an access token or church account password in a screenshot.",
            "FACEBOOK & REMOTES|Pair local remote controllers in Settings > Remote controllers.",
            "FACEBOOK & REMOTES|Approve only the remote devices and camera phones you recognize.",
            "FACEBOOK & REMOTES|Choose the correct remote role: Presentation, Streaming / Live or Second Screen.",
            "FACEBOOK & REMOTES|Local remotes and camera phones need the same trusted local certificate.",
            "PERFORMANCE & CARE|Settings > Performance shows detected hardware and optional recommendations.",
            "PERFORMANCE & CARE|Try Ultra Lite on a struggling laptop; it targets 8 FPS for rendering.",
            "PERFORMANCE & CARE|Reduce phone camera FPS separately from the main rendering FPS.",
            "PERFORMANCE & CARE|Start with one camera and add more only after checking performance.",
            "PERFORMANCE & CARE|Use a lower Second Screen rendering resolution on an older laptop.",
            "PERFORMANCE & CARE|Run the hardware benchmark before a service, not during it.",
            "PERFORMANCE & CARE|Export a hardware report when asking for help with performance.",
            "PERFORMANCE & CARE|Host process CPU usage does not include all browser and GPU processes.",
            "PERFORMANCE & CARE|Watch system memory usage before adding more cameras or large media files.",
            "PERFORMANCE & CARE|Close unnecessary applications before starting a live production.",
            "PERFORMANCE & CARE|Optional optimization reduces local preview workload under sustained load.",
            "PERFORMANCE & CARE|Windows 10 compatibility is beta; the native IOWO virtual webcam requires Windows 11.",
            "PERFORMANCE & CARE|Never delete the private .state folder when updating Studio.",
            "PERFORMANCE & CARE|Sync account setlists and download lyrics between services.",
            "PERFORMANCE & CARE|Keep an offline backup of important songs, setlists and sermon presentations.",
            "PERFORMANCE & CARE|Check camera, audio, Scripture and Second Screen before every service."
        };
        private readonly int[] order;
        private int stage,tip,lastRotation;
        private bool continued;
        private Action continuation;
        private string status="Starting Worship Media Studio…";
        public int Stage{get{return stage;}}
        internal static int TipCount{get{return messages.Length;}}
        internal string CurrentTip{get{return messages[order[tip]];}}
        public SplashForm(string root,int introSeconds=30){
            this.introSeconds=Math.Max(0,introSeconds);
            Text="Worship Media Studio";FormBorderStyle=FormBorderStyle.None;StartPosition=FormStartPosition.CenterScreen;ShowInTaskbar=true;DoubleBuffered=true;BackColor=Color.FromArgb(5,11,26);
            var area=Screen.PrimaryScreen.WorkingArea;int width=Math.Min(960,Math.Max(480,area.Width-60));int height=(int)(width*9.0/16);if(height>area.Height-50){height=area.Height-50;width=(int)(height*16.0/9);}ClientSize=new Size(width,height);
            string path=Path.Combine(root,"web","splash-reference.png");if(File.Exists(path))using(var file=Image.FromFile(path))artwork=new Bitmap(file);
            try{Icon=Icon.ExtractAssociatedIcon(Application.ExecutablePath);}catch{}
            order=new int[messages.Length];for(int i=0;i<order.Length;i++)order[i]=i;var random=new Random(Guid.NewGuid().GetHashCode());for(int i=order.Length-1;i>0;i--){int j=random.Next(i+1),old=order[i];order[i]=order[j];order[j]=old;}
            ConfigureButton(nextTip,"Next tip",width,height,.69f,.145f);
            ConfigureButton(continueNow,"Continue now",width,height,.845f,.145f);
            continueNow.Enabled=false;
            nextTip.Click+=(s,e)=>AdvanceTip();
            continueNow.Click+=(s,e)=>ContinueNow();
            Shown+=(s,e)=>{elapsed.Start();tips.Start();};
            tips.Interval=250;tips.Tick+=(s,e)=>{int second=(int)elapsed.Elapsed.TotalSeconds;if(second-lastRotation>=5)AdvanceTip();if(!TryContinue(false))Invalidate();};
        }
        private void ConfigureButton(Button button,string label,int w,int h,float x,float width){
            button.Text=label;button.FlatStyle=FlatStyle.Flat;button.FlatAppearance.BorderColor=Color.FromArgb(90,130,185);button.BackColor=Color.FromArgb(14,24,48);button.ForeColor=Color.White;button.Font=new Font("Segoe UI",Math.Max(8,w/110f),FontStyle.Regular);
            button.SetBounds((int)(w*x),(int)(h*.925f),(int)(w*width),Math.Max(21,(int)(h*.058f)));Controls.Add(button);
        }
        internal void AdvanceTip(){tip=(tip+1)%order.Length;lastRotation=(int)elapsed.Elapsed.TotalSeconds;Invalidate();}
        public void Report(int completed,string message){if(completed<stage)return;stage=Math.Min(6,completed);status=message;continueNow.Enabled=stage==6;Invalidate();Update();}
        public void ContinueWhenReady(Action action){if(action==null)throw new ArgumentNullException("action");if(continued)return;continuation=action;TryContinue(false);}
        internal bool ContinueNow(){return TryContinue(true);}
        private bool TryContinue(bool skip){
            if(continued||stage<6||continuation==null)return false;
            if(!skip&&elapsed.Elapsed.TotalSeconds<introSeconds)return false;
            continued=true;tips.Stop();var action=continuation;continuation=null;action();return true;
        }
        protected override void OnPaint(PaintEventArgs e){base.OnPaint(e);var g=e.Graphics;g.SmoothingMode=SmoothingMode.AntiAlias;int w=ClientSize.Width,h=ClientSize.Height;
            if(artwork!=null)g.DrawImage(artwork,new Rectangle(0,0,w,h));
            int fadeTop=(int)(h*.70),solidTop=(int)(h*.77);
            using(var fade=new LinearGradientBrush(new Rectangle(0,fadeTop,w,Math.Max(1,solidTop-fadeTop)+1),Color.FromArgb(0,5,11,26),Color.FromArgb(250,5,11,26),90f))g.FillRectangle(fade,0,fadeTop,w,Math.Max(1,solidTop-fadeTop)+1);
            using(var solid=new LinearGradientBrush(new Rectangle(0,solidTop,w,h-solidTop+1),Color.FromArgb(250,5,11,26),Color.FromArgb(255,4,8,20),90f))g.FillRectangle(solid,0,solidTop,w,h-solidTop+1);
            using(var title=new Font("Segoe UI",Math.Max(11,w/64f),FontStyle.Bold,GraphicsUnit.Pixel))using(var text=new Font("Segoe UI",Math.Max(10,w/78f),FontStyle.Regular,GraphicsUnit.Pixel))using(var white=new SolidBrush(Color.White))using(var muted=new SolidBrush(Color.FromArgb(192,216,238)))using(var accent=new SolidBrush(Color.FromArgb(103,228,255)))using(var center=new StringFormat{Alignment=StringAlignment.Center,LineAlignment=StringAlignment.Center})using(var left=new StringFormat{Alignment=StringAlignment.Near,LineAlignment=StringAlignment.Center,Trimming=StringTrimming.EllipsisWord}){
                string heading=stage==6?"Worship Media Studio is ready":(String.IsNullOrEmpty(status)?"Loading Worship Media Studio…":status);
                g.DrawString(heading,title,white,new RectangleF(0,h*.725f,w,h*.042f),center);
                float x=w*.20f,y=h*.772f,bw=w*.60f,bh=Math.Max(7,h*.018f);using(var outer=new SolidBrush(Color.FromArgb(30,44,72)))g.FillRectangle(outer,x,y,bw,bh);using(var progress=new LinearGradientBrush(new RectangleF(x,y,bw,bh),Color.FromArgb(0,224,255),Color.FromArgb(168,85,247),0f))g.FillRectangle(progress,x,y,bw*stage/6f,bh);
                string current=CurrentTip;int separator=current.IndexOf('|');string category=current.Substring(0,separator),message=current.Substring(separator+1);
                g.DrawString("TIP  •  "+category,text,accent,new RectangleF(w*.09f,h*.802f,w*.82f,h*.038f),left);
                g.DrawString(message,text,white,new RectangleF(w*.09f,h*.838f,w*.82f,h*.078f),left);
                string footer=stage==6?"Opening in "+Math.Max(0,(int)Math.Ceiling(introSeconds-elapsed.Elapsed.TotalSeconds))+"s  •  "+messages.Length+" tips":"Preparing Studio  •  "+messages.Length+" tips";
                g.DrawString(footer,text,muted,new RectangleF(w*.09f,h*.925f,w*.58f,h*.058f),left);
            }
        }
        protected override void Dispose(bool disposing){if(disposing){continuation=null;tips.Dispose();if(artwork!=null)artwork.Dispose();}base.Dispose(disposing);}
    }
}
