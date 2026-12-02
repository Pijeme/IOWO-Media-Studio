using System;
using System.IO;
using System.Reflection;
using System.Threading.Tasks;
using System.Windows.Forms;
using Microsoft.Web.WebView2.WinForms;
using Iowo;
internal sealed class SongStudioIntegration : Form {
    private readonly string root=Path.GetFullPath(Path.Combine(AppDomain.CurrentDomain.BaseDirectory,".."));
    private string sandbox;
    private StudioForm app;
    private WebView2 web;
    [STAThread] private static int Main(){Application.EnableVisualStyles();Application.Run(new SongStudioIntegration());return Environment.ExitCode;}
    public SongStudioIntegration(){Opacity=0;ShowInTaskbar=false;Load+=async(s,e)=>await Run();}
    private async Task<bool> WaitFor(Func<Task<bool>> check){for(int i=0;i<60;i++){if(await check())return true;await Task.Delay(150);}return false;}
    private async Task Run(){try{
        using(var credentials=new AccountCredentialsDialog()){var pass=(TextBox)typeof(AccountCredentialsDialog).GetField("password",BindingFlags.NonPublic|BindingFlags.Instance).GetValue(credentials);CheckBox toggle=null;foreach(Control control in credentials.Controls)if(control is CheckBox)toggle=(CheckBox)control;if(toggle==null||!pass.UseSystemPasswordChar)throw new Exception("Password must start hidden.");toggle.Checked=true;if(pass.UseSystemPasswordChar)throw new Exception("Show password did not reveal the password.");toggle.Checked=false;if(!pass.UseSystemPasswordChar)throw new Exception("Password did not return to hidden.");}Console.WriteLine("Password visibility toggle: PASS");
        var pixels=new byte[FrameMailbox.Bytes];pixels[0]=255;pixels[3]=255;pixels[4+2]=255;pixels[4+3]=255;IntPtr ptr=System.Runtime.InteropServices.Marshal.AllocHGlobal(pixels.Length);
        try{System.Runtime.InteropServices.Marshal.Copy(pixels,0,ptr,pixels.Length);using(var led=new LedOutputForm(new System.Drawing.Rectangle(0,0,640,360))){led.UpdateFrame(ptr);var frame=(System.Drawing.Bitmap)typeof(LedOutputForm).GetField("frame",BindingFlags.NonPublic|BindingFlags.Instance).GetValue(led);var red=frame.GetPixel(0,0);var blue=frame.GetPixel(1,0);if(red.R!=255||red.B!=0||blue.R!=0||blue.B!=255)throw new Exception("LED frame color conversion failed.");}}
        finally{System.Runtime.InteropServices.Marshal.FreeHGlobal(ptr);}Console.WriteLine("LED program frame conversion: PASS");
        sandbox=Path.Combine(Path.GetTempPath(),"iowo-song-app-test-"+Guid.NewGuid().ToString("N"));Directory.CreateDirectory(Path.Combine(sandbox,"web"));Directory.CreateDirectory(Path.Combine(sandbox,".state"));
        foreach(var file in Directory.GetFiles(Path.Combine(root,"web")))File.Copy(file,Path.Combine(sandbox,"web",Path.GetFileName(file)));
        app=new StudioForm(sandbox);app.Opacity=0;app.ShowInTaskbar=false;app.Show();
        web=(WebView2)typeof(StudioForm).GetField("browser",BindingFlags.NonPublic|BindingFlags.Instance).GetValue(app);
        if(!await WaitFor(async()=>web.CoreWebView2!=null&&await web.CoreWebView2.ExecuteScriptAsync("typeof window.iowoSongWorkspace")=="\"object\""))throw new Exception("App did not initialize.");
        if(!await WaitFor(async()=>await web.CoreWebView2.ExecuteScriptAsync("iowoTest.outputBuffersReady()") == "true"))throw new Exception("Desktop host did not provide both output buffers.");Console.WriteLine("Desktop host delivers Facebook and LED frame buffers: PASS");
        if(!await WaitFor(async()=>await web.CoreWebView2.ExecuteScriptAsync("document.querySelector('.district-logo').naturalWidth>0&&!document.body.textContent.includes('NINE CAMERA STUDIO')")=="true"))throw new Exception("District 4 logo or header did not load.");
        await web.CoreWebView2.ExecuteScriptAsync("document.getElementById('settingsButton').click();document.getElementById('tab-account').click()");
        if(!await WaitFor(async()=>await web.CoreWebView2.ExecuteScriptAsync("document.getElementById('accountStatus').textContent.includes('No church account connected')&&!document.getElementById('connectAccount').disabled&&document.getElementById('checkAccount').disabled")=="true"))throw new Exception("Church account settings did not initialize.");
        await web.CoreWebView2.ExecuteScriptAsync("document.getElementById('settingsDialog').close()");Console.WriteLine("District 4 header and church account settings: PASS");
        await web.CoreWebView2.ExecuteScriptAsync("document.getElementById('songMode').click();document.getElementById('addSong').click();document.getElementById('editTitle').value='Integration test song';document.getElementById('editArtist').value='Integration artist';const a=document.querySelector('#editSections textarea');a.value='An original test line';a.dispatchEvent(new Event('input'));document.getElementById('saveSong').click()");
        string db=Path.Combine(sandbox,".state","songs.db");
        if(!await WaitFor(async()=>{await Task.Yield();return File.Exists(db)&&new SongLibrary(db).List("Integration test song","","").Length==1;}))throw new Exception("Song editor did not persist through the actual app bridge.");
        var song=new SongLibrary(db).List("Integration test song","","")[0];string id=Convert.ToString(song.GetType().GetProperty("id").GetValue(song,null));
        await web.CoreWebView2.ExecuteScriptAsync("chrome.webview.postMessage({type:'songSetlistSave',id:'integration-list',name:'Integration set',items:['"+id+"']})");
        if(!await WaitFor(async()=>{await Task.Yield();return new SongLibrary(db).Setlists().Length==1;}))throw new Exception("Setlist did not persist through the actual app bridge.");
        if(!await WaitFor(async()=>await web.CoreWebView2.ExecuteScriptAsync("document.getElementById('setlistSelect').textContent.includes('Integration set')")=="true"))throw new Exception("Saved setlist did not reach the user interface.");
        await web.CoreWebView2.ExecuteScriptAsync("document.getElementById('clearLyrics').click();document.querySelector('#setlistItems .setlist-song').click()");
        if(!await WaitFor(async()=>await web.CoreWebView2.ExecuteScriptAsync("document.getElementById('selectedSongTitle').textContent==='Integration test song'&&document.getElementById('lyricLiveStatus').textContent.includes('LYRICS LIVE')&&document.getElementById('previewLyric').textContent==='An original test line'")=="true"))throw new Exception("Selecting the setlist song did not load its live lyrics.");
        if(await web.CoreWebView2.ExecuteScriptAsync("(()=>{const d=document.getElementById('songDetails').textContent,a=document.getElementById('editSong').getBoundingClientRect(),b=document.getElementById('deleteSong').getBoundingClientRect();return d.includes('Integration artist')&&d.includes('Album: Not provided')&&Math.abs(a.width-b.width)<1})()")!="true")throw new Exception("Song details or button alignment is incorrect.");
        await web.CoreWebView2.ExecuteScriptAsync("document.getElementById('clearLyrics').click();document.querySelector('#setlistItems button[title=\"Remove from setlist\"]').click()");
        if(!await WaitFor(async()=>{await Task.Yield();var lists=new SongLibrary(db).Setlists();return lists.Length==1&&((string[])lists[0].GetType().GetProperty("items").GetValue(lists[0],null)).Length==0;}))throw new Exception("Remove from setlist did not save.");
        if(await web.CoreWebView2.ExecuteScriptAsync("document.getElementById('lyricLiveStatus').textContent==='LYRICS CLEAR'")!="true")throw new Exception("Removing an item unexpectedly put lyrics live.");
        var library=new SongLibrary(db);var second=(System.Collections.Generic.Dictionary<string,object>)library.Get(id);second["songId"]="second-integration-song";second["title"]="Second integration song";var sections=(System.Collections.IList)second["sections"];var first=(System.Collections.Generic.Dictionary<string,object>)sections[0];first["lyrics"]=new string[]{"Another original test line"};library.SaveSong(second);
        await web.CoreWebView2.ExecuteScriptAsync("chrome.webview.postMessage({type:'songList'});chrome.webview.postMessage({type:'songSetlistSave',id:'integration-list',name:'Integration set',items:['"+id+"','"+id+"','second-integration-song']})");
        if(!await WaitFor(async()=>await web.CoreWebView2.ExecuteScriptAsync("document.querySelectorAll('#setlistItems .setlist-song').length===3")=="true"))throw new Exception("Repeated-song setlist did not load.");
        await web.CoreWebView2.ExecuteScriptAsync("document.querySelector('#setlistItems .setlist-song').click()");
        if(!await WaitFor(async()=>await web.CoreWebView2.ExecuteScriptAsync("document.getElementById('previewLyric').textContent==='An original test line'&&!document.getElementById('nextSection').disabled")=="true"))throw new Exception("First occurrence did not load.");
        await web.CoreWebView2.ExecuteScriptAsync("document.getElementById('nextSection').click()");
        if(!await WaitFor(async()=>await web.CoreWebView2.ExecuteScriptAsync("document.querySelectorAll('#setlistItems .setlist-item')[1].classList.contains('selected')&&!document.getElementById('nextSection').disabled")=="true"))throw new Exception("Next did not select the repeated occurrence.");
        await web.CoreWebView2.ExecuteScriptAsync("document.body.dispatchEvent(new KeyboardEvent('keydown',{key:'ArrowRight',bubbles:true}))");
        if(!await WaitFor(async()=>await web.CoreWebView2.ExecuteScriptAsync("document.getElementById('selectedSongTitle').textContent==='Second integration song'&&document.getElementById('previewLyric').textContent==='Another original test line'&&document.getElementById('nextSection').disabled")=="true"))throw new Exception("Next shortcut did not advance to the final song and stop there.");
        if(await web.CoreWebView2.ExecuteScriptAsync("document.querySelector('#songWorkspace .song-column:first-child').contains(document.getElementById('editSong'))")!="true")throw new Exception("Edit song is not in the song library.");
        Console.WriteLine("Setlist progression including repeated songs and final song: PASS");
        await web.CoreWebView2.ExecuteScriptAsync("window.confirm=()=>false;document.getElementById('deleteSong').click()");await Task.Delay(200);
        if(library.List("Second integration song","","").Length!=1)throw new Exception("Cancelling deletion removed the song.");
        await web.CoreWebView2.ExecuteScriptAsync("window.confirm=()=>true;document.getElementById('deleteSong').click()");
        if(!await WaitFor(async()=>{await Task.Yield();return library.List("Second integration song","","").Length==0;}))throw new Exception("Confirmed song deletion did not persist.");
        if(!await WaitFor(async()=>await web.CoreWebView2.ExecuteScriptAsync("document.getElementById('lyricLiveStatus').textContent==='LYRICS CLEAR'&&document.getElementById('deleteSong').disabled")=="true"))throw new Exception("Deleting the live song did not clear its lyrics.");
        var savedList=library.Setlists()[0];var remaining=(string[])savedList.GetType().GetProperty("items").GetValue(savedList,null);if(remaining.Length!=2||remaining[0]!=id||remaining[1]!=id||library.List("Integration test song","","").Length!=1)throw new Exception("Song deletion damaged unrelated setlist entries.");Console.WriteLine("Song deletion confirmation, setlist cleanup and live clearing: PASS");
        await web.CoreWebView2.ExecuteScriptAsync("document.getElementById('backgroundsButton').click();document.getElementById('backgroundName').value='Test background';document.getElementById('backgroundColor').value='#123456';document.getElementById('backgroundColor').dispatchEvent(new Event('input'));document.getElementById('saveBackground').click()");
        if(!await WaitFor(async()=>{await Task.Yield();return library.ColorBackgrounds().Length==1;}))throw new Exception("Background was not saved to the local library.");
        if(!await WaitFor(async()=>await web.CoreWebView2.ExecuteScriptAsync("document.getElementById('backgroundSelect').options.length===2")=="true"))throw new Exception("Saved background did not reach the UI.");
        await web.CoreWebView2.ExecuteScriptAsync("document.getElementById('backgroundColor').value='#ffffff';document.getElementById('backgroundSelect').selectedIndex=1;document.getElementById('backgroundSelect').dispatchEvent(new Event('change'));document.getElementById('takeBackground').click()");
        if(!await WaitFor(async()=>await web.CoreWebView2.ExecuteScriptAsync("(()=>{const p=iowoTest.canvas.getContext('2d').getImageData(0,0,1,1).data;return p[0]===18&&p[1]===52&&p[2]===86})()")=="true"))throw new Exception("Saved color background did not reach the program.");
        Console.WriteLine("Saved color background preview and program output: PASS");
        await web.CoreWebView2.ExecuteScriptAsync("(()=>{document.getElementById('backgroundsButton').click();const kind=document.getElementById('backgroundKind');kind.value='image';kind.dispatchEvent(new Event('change'));const c=document.createElement('canvas');c.width=2;c.height=1;const x=c.getContext('2d');x.fillStyle='#ff0000';x.fillRect(0,0,2,1);c.toBlob(blob=>{const dt=new DataTransfer();dt.items.add(new File([blob],'sample.png',{type:'image/png'}));const input=document.getElementById('backgroundImage');input.files=dt.files;input.dispatchEvent(new Event('change'));},'image/png')})()");
        if(!await WaitFor(async()=>await web.CoreWebView2.ExecuteScriptAsync("!document.getElementById('takeBackground').disabled&&document.getElementById('backgroundStatus').textContent.includes('Image ready')")=="true"))throw new Exception("Image background did not load into preview: "+await web.CoreWebView2.ExecuteScriptAsync("document.getElementById(\u0027backgroundStatus\u0027).textContent"));
        await web.CoreWebView2.ExecuteScriptAsync("document.getElementById('takeBackground').click()");
        if(!await WaitFor(async()=>await web.CoreWebView2.ExecuteScriptAsync("(()=>{const c=iowoTest.canvas.getContext('2d'),p=c.getImageData(640,360,1,1).data,q=c.getImageData(0,0,1,1).data;return p[0]===255&&p[1]===0&&q[0]===0&&q[1]===0})()")=="true"))throw new Exception("Image background did not fit the program with bars.");
        Console.WriteLine("Image background preview, Take Live and fit with bars: PASS");
        Console.WriteLine("Actual app setlist selection, live lyrics and remove control: PASS");
        Console.WriteLine("Actual app setlist bridge and UI refresh: PASS");
        Console.WriteLine("Actual app song editor persisted to private SQLite: PASS");
        Close();Environment.ExitCode=0;
    }catch(Exception error){Console.Error.WriteLine("FAIL "+error);Environment.ExitCode=1;Close();}}
    protected override void OnFormClosed(FormClosedEventArgs e){if(app!=null)app.Close();base.OnFormClosed(e);try{if(!String.IsNullOrEmpty(sandbox)&&Path.GetFileName(sandbox).StartsWith("iowo-song-app-test-",StringComparison.Ordinal)&&Path.GetFullPath(sandbox).StartsWith(Path.GetFullPath(Path.GetTempPath()),StringComparison.OrdinalIgnoreCase))Directory.Delete(sandbox,true);}catch(IOException){}}
}
