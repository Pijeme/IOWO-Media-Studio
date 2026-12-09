using System;
using System.Collections.Generic;
using System.Drawing;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace Iowo {
    internal sealed partial class StudioForm {
        private FacebookLive facebookLive;
        private Timer facebookTimer;
        private bool facebookBusy;
        private int facebookGeneration,facebookFailures;
        private FacebookLive Facebook(){if(facebookLive==null){facebookLive=new FacebookLive(System.IO.Path.Combine(root,".state"));facebookTimer=new Timer{Interval=15000};facebookTimer.Tick+=async(s,e)=>await RefreshFacebook();FormClosed+=(s,e)=>facebookTimer.Dispose();}return facebookLive;}
        private async Task RefreshFacebook(){var client=Facebook();if(facebookBusy||closing)return;if(!client.Connected){Post(new{type="facebookState",state=new{connected=false,id=client.VideoId,message="Connect an authorized Meta account to read live information."}});return;}facebookBusy=true;int generation=facebookGeneration;object result=null;string error=null;bool expired=false;try{result=await Task.Run(()=>client.Read());}catch(UnauthorizedAccessException e){error=e.Message;expired=true;}catch(Exception e){error=e is System.IO.IOException||e is InvalidOperationException?e.Message:"Could not read Facebook information. Check the connection and reconnect.";}finally{facebookBusy=false;}if(closing||generation!=facebookGeneration)return;if(error==null){facebookFailures=0;facebookTimer.Interval=15000;Post(new{type="facebookState",state=result});}else{facebookFailures=Math.Min(3,facebookFailures+1);facebookTimer.Interval=15000*(1<<facebookFailures);Post(new{type="facebookError",id=client.VideoId,connected=client.Connected,message=error,authorizationRequired=expired,retrySeconds=expired?0:facebookTimer.Interval/1000});if(expired)facebookTimer.Stop();}}
        private bool ConfigureFacebook(){var client=Facebook();using(var dialog=new Form{Text="Facebook Live information",Size=new Size(570,365),StartPosition=FormStartPosition.CenterParent,FormBorderStyle=FormBorderStyle.FixedDialog,MaximizeBox=false,MinimizeBox=false}){
            var hint=new Label{Left=18,Top=15,Width=520,Height=70,Text="Advanced Meta API connection\r\nUse an access token authorized for your own live video. A Facebook password is never needed. Some personal-profile broadcasts may not expose these statistics."};
            var idLabel=new Label{Left=18,Top=91,Width=510,Text="Numeric Live Video ID (from Live Producer)"};var video=new TextBox{Left=18,Top=114,Width=515,Text=client.VideoId};
            var tokenLabel=new Label{Left=18,Top=149,Width=510,Text="Meta access token"};var tokenBox=new TextBox{Left=18,Top=172,Width=515,UseSystemPasswordChar=true,MaxLength=8192};
            var remember=new CheckBox{Left=18,Top=207,Width=515,Text="Remember securely for this Windows user (Windows encryption)"};
            var note=new Label{Left=18,Top=236,Width=515,Height=35,Text="This connection only reads statistics. Start and stop your broadcast in Facebook Live Producer."};
            var connect=new Button{Left=341,Top=283,Width=92,Text="Connect",DialogResult=DialogResult.OK};var cancel=new Button{Left=441,Top=283,Width=92,Text="Cancel",DialogResult=DialogResult.Cancel};dialog.Controls.AddRange(new Control[]{hint,idLabel,video,tokenLabel,tokenBox,remember,note,connect,cancel});dialog.AcceptButton=connect;dialog.CancelButton=cancel;
            if(dialog.ShowDialog(this)!=DialogResult.OK)return false;try{client.Configure(video.Text,tokenBox.Text,remember.Checked);}catch(ArgumentException error){Post(new{type="facebookError",id=client.VideoId,connected=client.Connected,message=error.Message,authorizationRequired=false,retrySeconds=0});return false;}finally{tokenBox.Clear();}facebookGeneration++;facebookFailures=0;facebookTimer.Interval=15000;facebookTimer.Start();Post(new{type="facebookState",state=new{connected=true,id=client.VideoId,message="Checking authorization and loading live statistics..."}});return true;}}
        private async Task<bool> HandleFacebookMessage(Dictionary<string,object> message){string type=Json.Text(message,"type");if(!type.StartsWith("facebook",StringComparison.Ordinal)||type=="facebookProducer")return false;var client=Facebook();if(type=="facebookInit"){if(client.Connected)facebookTimer.Start();await RefreshFacebook();}else if(type=="facebookConnect"){if(facebookBusy){Post(new{type="facebookError",message="An update is in progress. Please wait a moment."});return true;}if(ConfigureFacebook())await RefreshFacebook();}else if(type=="facebookRefresh"){if(facebookBusy)return true;if(client.Connected)facebookTimer.Start();await RefreshFacebook();}else if(type=="facebookDisconnect"){if(facebookBusy){Post(new{type="facebookError",message="An update is in progress. Please wait a moment."});return true;}facebookGeneration++;facebookTimer.Stop();client.Disconnect();await RefreshFacebook();}else return false;return true;}
    }
}
