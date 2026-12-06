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
function State([string]$Message=''){try{$value=@{running=$true;message=$Message;slide=[int]$show.View.Slide.SlideIndex;click=[int]$show.View.GetClickIndex();clicks=[int]$show.View.GetClickCount()};$json=$value|ConvertTo-Json -Compress;[IO.File]::WriteAllText((Join-Path $SessionFolder 'status.json'),$json)}catch{}}
try{
 $ppt=New-Object -ComObject PowerPoint.Application;$before=$ppt.Presentations.Count;$ppt.AutomationSecurity=3;$ownedCopy=Join-Path $SessionFolder ('IOWO-native-'+([IO.Path]::GetFileName($SessionFolder)).Substring(0,18)+[IO.Path]::GetExtension($InputFile));Copy-Item -LiteralPath $InputFile -Destination $ownedCopy -Force;$deck=$ppt.Presentations.Open($ownedCopy,-1,0,0)
 $deck.SlideShowSettings.ShowType=2;$deck.SlideShowSettings.RangeType=1;$deck.SlideShowSettings.ShowPresenterView=0;$deck.SlideShowSettings.ShowWithAnimation=-1;$show=$deck.SlideShowSettings.Run()
 $window=[IntPtr]::Zero;for($i=0;$i -lt 60 -and $window -eq [IntPtr]::Zero;$i++){Start-Sleep -Milliseconds 100;$window=[IowoPptWindow]::Find([IO.Path]::GetFileNameWithoutExtension($ownedCopy))}
 if($window -eq [IntPtr]::Zero){throw 'Native PowerPoint slideshow window was not created.'};[IowoPptWindow]::Prepare($window);if($OperatorHandle){[void][IowoPptWindow]::SetForegroundWindow([IntPtr]$OperatorHandle)}
 $frame=Join-Path $SessionFolder 'native.frame';$capture=Start-Process -FilePath $CaptureExe -ArgumentList ('{0} "{1}" 0 {2}' -f $window.ToInt64(),$frame,([double]($deck.PageSetup.SlideWidth/$deck.PageSetup.SlideHeight)).ToString([Globalization.CultureInfo]::InvariantCulture)) -PassThru -WindowStyle Hidden -RedirectStandardError (Join-Path $SessionFolder 'capture-error.txt') -RedirectStandardOutput (Join-Path $SessionFolder 'capture-log.txt')
 $commands=Join-Path $SessionFolder 'commands';[IO.Directory]::CreateDirectory($commands)|Out-Null;State 'Native PowerPoint playback ready';$exitRequested=$false
 while(!$capture.HasExited -and !$exitRequested){
  foreach($file in @(Get-ChildItem -LiteralPath $commands -Filter '*.json' -File|Sort-Object Name)){
   try{$c=[IO.File]::ReadAllText($file.FullName)|ConvertFrom-Json;switch($c.action){'exit'{$exitRequested=$true};'next'{$show.View.Next()};'previous'{$show.View.Previous()};'slide'{if([int]$c.slide -ge 1 -and [int]$c.slide -le $deck.Slides.Count){$show.View.GotoSlide([int]$c.slide,0)}};'pause'{$show.View.State=2};'play'{$show.View.State=1};'restart'{$show.View.GotoSlide([int]$show.View.Slide.SlideIndex,-1)}};Remove-Item -LiteralPath $file.FullName;if($exitRequested){break}}catch{State $_.Exception.Message;break}
  }
  State;Start-Sleep -Milliseconds 50
 }
 if($capture.HasExited -and $capture.ExitCode -ne 0){throw ([IO.File]::ReadAllText((Join-Path $SessionFolder 'capture-error.txt')))}
}catch{[IO.File]::WriteAllText((Join-Path $SessionFolder 'error.txt'),$_.Exception.Message);exit 1}finally{if($capture -and !$capture.HasExited){$capture.Kill()};if($show){try{$show.View.Exit()}catch{}};if($deck){try{$deck.Close()}catch{}};if($ppt -and $before -eq 0){try{if($ppt.Presentations.Count -eq 0){$ppt.Quit()}}catch{}};if($ppt){[void][Runtime.InteropServices.Marshal]::FinalReleaseComObject($ppt)}}
