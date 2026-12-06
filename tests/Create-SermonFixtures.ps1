param([switch]$WithEmbeddedVideo)
$ErrorActionPreference='Stop'
$root=Split-Path -Parent $PSScriptRoot
$build=Join-Path $root 'build';[IO.Directory]::CreateDirectory($build)|Out-Null
Add-Type -AssemblyName System.Drawing
$bitmap=[Drawing.Bitmap]::new(1920,1080);$g=[Drawing.Graphics]::FromImage($bitmap);$font=[Drawing.Font]::new('Arial',70);$large=[Drawing.Font]::new('Arial',90)
try{$g.Clear([Drawing.Color]::Navy);$g.DrawString('John 3:16',$large,[Drawing.Brushes]::White,100,150);$g.DrawString('Original sermon artwork fixture',$font,[Drawing.Brushes]::Gold,100,400);$bitmap.Save((Join-Path $build 'sermon-ocr-fixture.png'),[Drawing.Imaging.ImageFormat]::Png)}finally{$g.Dispose();$font.Dispose();$large.Dispose();$bitmap.Dispose()}
$ppt=$null;$deck=$null;$before=0
try{
 $ppt=New-Object -ComObject PowerPoint.Application;$before=$ppt.Presentations.Count;$ppt.AutomationSecurity=3;$deck=$ppt.Presentations.Add(0);$deck.PageSetup.SlideWidth=960;$deck.PageSetup.SlideHeight=540
 $slide=$deck.Slides.Add(1,12);$shape=$slide.Shapes.AddTextbox(1,100,150,700,150);$shape.TextFrame.TextRange.Text='John 3:16';$shape.TextFrame.TextRange.Font.Size=70;$effect=$slide.TimeLine.MainSequence.AddEffect($shape,10,0,1);$effect.Timing.Duration=1.5
 $marker=$slide.Shapes.AddShape(1,20,20,40,40);$marker.Fill.ForeColor.RGB=255;$marker.Line.Visible=0
 $next=$deck.Slides.Add(2,12);$text=$next.Shapes.AddTextbox(1,100,150,700,150);$text.TextFrame.TextRange.Text='Original second slide';$text.TextFrame.TextRange.Font.Size=52;$next.SlideShowTransition.EntryEffect=1793;$next.SlideShowTransition.Duration=1.5
 $deck.SaveAs((Join-Path $build 'animated-sermon-fixture.pptx'),24)
 if($WithEmbeddedVideo){
  $clip=Join-Path $build ('original-sermon-clip-'+[Guid]::NewGuid().ToString('N')+'.mp4');$deck.CreateVideo($clip,$false,2,360,15,60);$clock=[Diagnostics.Stopwatch]::StartNew();do{Start-Sleep -Milliseconds 250;if($clock.Elapsed.TotalSeconds -gt 120){throw 'Original embedded-video fixture export timed out.'}}while([int]$deck.CreateVideoStatus -in @(1,2));if([int]$deck.CreateVideoStatus -ne 3){throw 'Original clip export failed.'}
  $videoSlide=$deck.Slides.Add(3,12);$video=$videoSlide.Shapes.AddMediaObject2($clip,0,-1,80,45,800,450);$video.AnimationSettings.PlaySettings.PlayOnEntry=-1;$video.AnimationSettings.PlaySettings.LoopUntilStopped=-1;$video.AnimationSettings.PlaySettings.HideWhileNotPlaying=0
  $deck.SaveAs((Join-Path $build 'embedded-video-sermon-fixture.pptx'),24)
 }
}finally{if($deck){$deck.Close()};if($ppt){if($before -eq 0 -and $ppt.Presentations.Count -eq 0){$ppt.Quit()};[void][Runtime.InteropServices.Marshal]::FinalReleaseComObject($ppt)}}
Write-Output 'Original image and click-animation/transition PowerPoint fixtures created in build/.'
