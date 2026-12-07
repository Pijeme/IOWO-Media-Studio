param([string]$InputFile,[string]$SessionFolder,[string]$CaptureExe,[long]$OperatorHandle=0)
$ErrorActionPreference='Stop'
Add-Type -TypeDefinition @"
using System;using System.Text;using System.Runtime.InteropServices;public static class IowoPptWindow{
 public delegate bool Callback(IntPtr h,IntPtr p);
 [DllImport("user32.dll")]public static extern bool EnumWindows(Callback c,IntPtr p);
 [DllImport("user32.dll")]public static extern uint GetWindowThreadProcessId(IntPtr h,out uint pid);
 [DllImport("user32.dll",CharSet=CharSet.Unicode)]public static extern int GetWindowText(IntPtr h,StringBuilder b,int n);
 [DllImport("user32.dll")]public static extern bool SetWindowPos(IntPtr h,IntPtr a,int x,int y,int w,int hh,uint flags);
 [DllImport("user32.dll")]public static extern int SetWindowLong(IntPtr h,int n,int value);
 [DllImport("user32.dll")]public static extern bool ShowScrollBar(IntPtr h,int bar,bool show);
 [DllImport("user32.dll")]public static extern bool SetForegroundWindow(IntPtr h);
 [DllImport("user32.dll")]public static extern IntPtr SetThreadDpiAwarenessContext(IntPtr context);
 [DllImport("user32.dll")]public static extern bool EnumChildWindows(IntPtr h,Callback c,IntPtr p);
 [DllImport("user32.dll")]public static extern bool IsWindowVisible(IntPtr h);
 public static IntPtr Find(string name){IntPtr found=IntPtr.Zero;EnumWindows((h,p)=>{var text=new StringBuilder(512);GetWindowText(h,text,512);if(IsWindowVisible(h)&&text.ToString().StartsWith("PowerPoint Slide Show")&&text.ToString().Contains(name)){found=h;return false;}return true;},IntPtr.Zero);return found;}
 public static void Prepare(IntPtr h){SetThreadDpiAwarenessContext(new IntPtr(-4));SetWindowLong(h,-16,unchecked((int)0x90000000));SetWindowPos(h,new IntPtr(1),32,32,1280,720,0x30);ShowScrollBar(h,3,false);EnumChildWindows(h,(c,p)=>{ShowScrollBar(c,3,false);return true;},IntPtr.Zero);}
}
"@
$ppt=$null;$deck=$null;$show=$null;$capture=$null;$before=0;$last=''
function State([string]$Message=''){try{$value=@{running=$true;message=$Message;slide=[int]$show.View.Slide.SlideIndex;click=[int]$show.View.GetClickIndex();clicks=[int]$show.View.GetClickCount();paused=($show.View.State -eq 2)};$json=$value|ConvertTo-Json -Compress;if($json -ne $script:last){$path=Join-Path $SessionFolder 'status.json';$temp=$path+'.tmp';[IO.File]::WriteAllText($temp,$json);if([IO.File]::Exists($path)){[IO.File]::Replace($temp,$path,$path+'.previous',$true)}else{[IO.File]::Move($temp,$path)};$script:last=$json}}catch{}}
try{
 $ppt=New-Object -ComObject PowerPoint.Application;$before=$ppt.Presentations.Count;$ppt.AutomationSecurity=3;$ownedCopy=Join-Path $SessionFolder ('IOWO-native-'+([IO.Path]::GetFileName($SessionFolder)).Substring(0,18)+[IO.Path]::GetExtension($InputFile));Copy-Item -LiteralPath $InputFile -Destination $ownedCopy -Force;$deck=$ppt.Presentations.Open($ownedCopy,-1,0,0)
 $slideWidth=0.;$slideHeight=0.;for($sizeAttempt=0;$sizeAttempt -lt 20;$sizeAttempt++){try{$slideWidth=[double]$deck.PageSetup.SlideWidth;$slideHeight=[double]$deck.PageSetup.SlideHeight;if($slideWidth -gt 0 -and $slideHeight -gt 0){break}}catch{};Start-Sleep -Milliseconds 100};if($slideWidth -le 0 -or $slideHeight -le 0){throw 'PowerPoint did not report valid slide dimensions. Close and reopen this presentation.'};$slideAspect=($slideWidth/$slideHeight).ToString([Globalization.CultureInfo]::InvariantCulture)
 $deck.SlideShowSettings.ShowType=2;$deck.SlideShowSettings.AdvanceMode=1;$deck.SlideShowSettings.RangeType=1;$deck.SlideShowSettings.ShowPresenterView=0;$deck.SlideShowSettings.ShowWithAnimation=-1;$show=$deck.SlideShowSettings.Run()
 $window=[IntPtr]::Zero;for($i=0;$i -lt 60 -and $window -eq [IntPtr]::Zero;$i++){Start-Sleep -Milliseconds 100;$window=[IowoPptWindow]::Find([IO.Path]::GetFileNameWithoutExtension($ownedCopy))}
 if($window -eq [IntPtr]::Zero){throw 'Native PowerPoint slideshow window was not created.'};[IowoPptWindow]::Prepare($window);if($OperatorHandle){[void][IowoPptWindow]::SetForegroundWindow([IntPtr]$OperatorHandle)}
 $frame=Join-Path $SessionFolder 'native.frame';$capture=Start-Process -FilePath $CaptureExe -ArgumentList ('{0} "{1}" 0 {2}' -f $window.ToInt64(),$frame,$slideAspect) -PassThru -WindowStyle Hidden -RedirectStandardError (Join-Path $SessionFolder 'capture-error.txt') -RedirectStandardOutput (Join-Path $SessionFolder 'capture-log.txt')
 $commands=Join-Path $SessionFolder 'commands';[IO.Directory]::CreateDirectory($commands)|Out-Null;State 'Native PowerPoint playback ready';$exitRequested=$false
 while(!$capture.HasExited -and !$exitRequested){
  $file=Get-ChildItem -LiteralPath $commands -Filter '*.json' -File|Sort-Object Name|Select-Object -First 1
  if($file){
   try{
    $c=[IO.File]::ReadAllText($file.FullName)|ConvertFrom-Json
    switch($c.action){
     'exit'{$exitRequested=$true}
     'next'{if($show.View.Slide.SlideIndex -lt $deck.Slides.Count -or $show.View.GetClickIndex() -lt $show.View.GetClickCount()){$show.View.Next()}}
     'previous'{$index=[int]$show.View.GetClickIndex();if($index -eq 1){$show.View.GotoSlide([int]$show.View.Slide.SlideIndex,-1)}elseif($index -gt 1){$show.View.GotoClick($index-1)}elseif($show.View.Slide.SlideIndex -gt 1){$show.View.Previous()}}
     'slide'{if([int]$c.slide -ge 1 -and [int]$c.slide -le $deck.Slides.Count){$show.View.GotoSlide([int]$c.slide,0)}}
     'pause'{$show.View.State=2}
     'play'{$show.View.State=1}
     'restart'{$show.View.GotoSlide([int]$show.View.Slide.SlideIndex,-1)}
    }
    Remove-Item -LiteralPath $file.FullName
   }catch{$errorCode=$_.Exception;while($errorCode.InnerException){$errorCode=$errorCode.InnerException};if($errorCode.HResult -notin @(-2147418111,-2147417846)){Remove-Item -LiteralPath $file.FullName -ErrorAction SilentlyContinue};State $_.Exception.Message}
  }
  State;Start-Sleep -Milliseconds 50
 }
 if($capture.HasExited -and $capture.ExitCode -ne 0){throw ([IO.File]::ReadAllText((Join-Path $SessionFolder 'capture-error.txt')))}
}catch{[IO.File]::WriteAllText((Join-Path $SessionFolder 'error.txt'),$_.Exception.Message);exit 1}finally{if($capture -and !$capture.HasExited){$capture.Kill()};for($attempt=0;$attempt -lt 10;$attempt++){try{if($show){$show.View.Exit();$show=$null};if($deck){$deck.Close();$deck=$null};break}catch{Start-Sleep -Milliseconds 100}};if($ppt -and $before -eq 0){try{if($ppt.Presentations.Count -eq 0){$ppt.Quit()}}catch{}};if($ppt){[void][Runtime.InteropServices.Marshal]::FinalReleaseComObject($ppt)}}
