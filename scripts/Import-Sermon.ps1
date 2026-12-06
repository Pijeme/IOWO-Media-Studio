param([Parameter(Mandatory=$true)][string]$InputFile,[Parameter(Mandatory=$true)][string]$OutputFolder,[Parameter(Mandatory=$true)][string]$CancelFile,[int]$OnlySlide=0)
$ErrorActionPreference='Stop'
$OutputFolder=[IO.Path]::GetFullPath($OutputFolder)
[Console]::OutputEncoding=[Text.UTF8Encoding]::new($false)
Add-Type -AssemblyName System.Runtime.WindowsRuntime,System.Drawing,System.IO.Compression.FileSystem
$null=[Windows.Storage.StorageFile,Windows.Storage,ContentType=WindowsRuntime]
$null=[Windows.Graphics.Imaging.BitmapDecoder,Windows.Graphics.Imaging,ContentType=WindowsRuntime]
$null=[Windows.Media.Ocr.OcrEngine,Windows.Foundation,ContentType=WindowsRuntime]
$null=[Windows.Data.Pdf.PdfDocument,Windows.Data.Pdf,ContentType=WindowsRuntime]
$awaiter=([System.WindowsRuntimeSystemExtensions].GetMethods() | Where-Object {$_.Name -eq 'AsTask' -and $_.IsGenericMethod -and $_.GetParameters().Count -eq 1 -and $_.GetParameters()[0].ParameterType.Name -eq 'IAsyncOperation`1'})[0]
function Await($Operation,[Type]$ResultType){$task=$awaiter.MakeGenericMethod($ResultType).Invoke($null,@($Operation));$task.GetAwaiter().GetResult()}
function Check-Cancel {if(Test-Path -LiteralPath $CancelFile){throw 'Scan cancelled.'}}
function Progress-Line([string]$Message,[int]$Current,[int]$Total){[Console]::WriteLine((@{message=$Message;current=$Current;total=$Total}|ConvertTo-Json -Compress));Check-Cancel}
function Read-Xml($Zip,[string]$Name){$entry=$Zip.GetEntry($Name);if(!$entry){return $null};if($entry.Length -gt 16MB){throw 'Slide XML exceeds the safe import size.'};$stream=$entry.Open();$reader=[IO.StreamReader]::new($stream);try{$doc=[Xml.XmlDocument]::new();$doc.XmlResolver=$null;$doc.LoadXml($reader.ReadToEnd());return ,$doc}finally{$reader.Dispose()}}
function Related-Part($Zip,[string]$SourcePart,[string]$RelationshipId,[string]$TypeSuffix=''){
 $directory=$SourcePart.Substring(0,$SourcePart.LastIndexOf('/')+1);$name=$SourcePart.Substring($SourcePart.LastIndexOf('/')+1)
 $relationships=Read-Xml $Zip ($directory+'_rels/'+$name+'.rels');if(!$relationships){return $null}
 foreach($relationship in $relationships.DocumentElement.ChildNodes){if($relationship.TargetMode -eq 'External'){continue};if(($RelationshipId -and $relationship.Id -eq $RelationshipId) -or (!$RelationshipId -and ([string]$relationship.Type).EndsWith($TypeSuffix))){return ([Uri]::new([Uri]::new('https://package.invalid/'+$SourcePart),[string]$relationship.Target)).AbsolutePath.TrimStart('/')}}
 return $null
}
function Text-Blocks($Zip,[int]$Number,[double]$SlideWidth,[double]$SlideHeight){
 $presentation=Read-Xml $Zip 'ppt/presentation.xml';$ids=$presentation.SelectNodes('//*[local-name()="sldIdLst"]/*[local-name()="sldId"]');if($Number -gt $ids.Count){return @()}
 $id=$ids[$Number-1].SelectSingleNode('@*[local-name()="id" and namespace-uri()!=""]');if(!$id){return @()}
 $part=Related-Part $Zip 'ppt/presentation.xml' $id.Value;$xml=if($part){Read-Xml $Zip $part}else{$null};if(!$xml){return @()};$result=@()
 foreach($shape in $xml.SelectNodes('//*[local-name()="sp" or local-name()="graphicFrame"]')){
  $texts=@($shape.SelectNodes('.//*[local-name()="p"]')|ForEach-Object {(@($_.SelectNodes('.//*[local-name()="t"]')|ForEach-Object {$_.InnerText}) -join '')});if(!$texts.Count){continue}
  $off=$shape.SelectSingleNode('.//*[local-name()="xfrm"]/*[local-name()="off"]');$ext=$shape.SelectSingleNode('.//*[local-name()="xfrm"]/*[local-name()="ext"]');$x=0.;$y=0.;$w=1.;$h=1.;if($off -and $ext){$x=[double]$off.GetAttribute('x')/$SlideWidth;$y=[double]$off.GetAttribute('y')/$SlideHeight;$w=[double]$ext.GetAttribute('cx')/$SlideWidth;$h=[double]$ext.GetAttribute('cy')/$SlideHeight}
  $result+=@{text=$texts -join "`n";x=$x;y=$y;w=$w;h=$h;method='text';precision=if($shape.SelectSingleNode('ancestor::*[local-name()="grpSp"]')){'group-review'}else{'shape'}}
 }
 $notesPart=Related-Part $Zip $part '' '/notesSlide';$notes=if($notesPart){Read-Xml $Zip $notesPart}else{$null};if($notes){$text=(@($notes.SelectNodes('//*[local-name()="t"]')|ForEach-Object {$_.InnerText}) -join ' ');if($text){$result+=@{text=$text;method='notes';x=0;y=0;w=0;h=0;precision='notes'}}};return $result
}
$engine=[Windows.Media.Ocr.OcrEngine]::TryCreateFromUserProfileLanguages()
function Shape-Text($Shape,[double]$Width,[double]$Height){
 $items=@()
 if($Shape.Type -eq 6){for($j=1;$j -le $Shape.GroupItems.Count;$j++){$items+=@(Shape-Text $Shape.GroupItems.Item($j) $Width $Height)};return $items}
 if($Shape.HasTextFrame -eq -1 -and $Shape.TextFrame.HasText -eq -1){$range=$Shape.TextFrame.TextRange;for($j=1;$j -le [Math]::Min(5000,$range.Paragraphs().Count);$j++){$paragraph=$range.Paragraphs($j,1);$text=$paragraph.Text.Trim();if($text){$items+=@{text=$text;x=[double]$paragraph.BoundLeft/$Width;y=[double]$paragraph.BoundTop/$Height;w=[double]$paragraph.BoundWidth/$Width;h=[double]$paragraph.BoundHeight/$Height;method='text';precision='paragraph'}}}}
 if($Shape.HasTable -eq -1){for($r=1;$r -le $Shape.Table.Rows.Count;$r++){for($c=1;$c -le $Shape.Table.Columns.Count;$c++){$items+=@(Shape-Text $Shape.Table.Cell($r,$c).Shape $Width $Height)}}};return $items
}
function Read-Ocr([string]$Path){
 if(!$engine){return @()};Check-Cancel
 $file=Await ([Windows.Storage.StorageFile]::GetFileFromPathAsync($Path)) ([Windows.Storage.StorageFile]);$stream=Await ($file.OpenAsync([Windows.Storage.FileAccessMode]::Read)) ([Windows.Storage.Streams.IRandomAccessStream])
 try{$decoder=Await ([Windows.Graphics.Imaging.BitmapDecoder]::CreateAsync($stream)) ([Windows.Graphics.Imaging.BitmapDecoder]);$transform=[Windows.Graphics.Imaging.BitmapTransform]::new();$factor=[Math]::Min(1.,2048./[Math]::Max($decoder.PixelWidth,$decoder.PixelHeight));$transform.ScaledWidth=[uint32]($decoder.PixelWidth*$factor);$transform.ScaledHeight=[uint32]($decoder.PixelHeight*$factor);$bitmap=Await ($decoder.GetSoftwareBitmapAsync([Windows.Graphics.Imaging.BitmapPixelFormat]::Bgra8,[Windows.Graphics.Imaging.BitmapAlphaMode]::Premultiplied,$transform,[Windows.Graphics.Imaging.ExifOrientationMode]::IgnoreExifOrientation,[Windows.Graphics.Imaging.ColorManagementMode]::DoNotColorManage)) ([Windows.Graphics.Imaging.SoftwareBitmap]);try{$result=Await ($engine.RecognizeAsync($bitmap)) ([Windows.Media.Ocr.OcrResult]);$lines=@();foreach($line in $result.Lines){$left=1e9;$top=1e9;$right=0.;$bottom=0.;foreach($word in $line.Words){$r=$word.BoundingRect;$left=[Math]::Min($left,$r.X);$top=[Math]::Min($top,$r.Y);$right=[Math]::Max($right,$r.X+$r.Width);$bottom=[Math]::Max($bottom,$r.Y+$r.Height)};if($right -gt $left){$lines+=@{text=$line.Text;x=$left/$bitmap.PixelWidth;y=$top/$bitmap.PixelHeight;w=($right-$left)/$bitmap.PixelWidth;h=($bottom-$top)/$bitmap.PixelHeight;method='ocr';precision='line-review'}}};return $lines}finally{$bitmap.Dispose()}}finally{$stream.Dispose()}
}
$ppt=$null;$deck=$null;$zip=$null;$pdf=$null;$before=0
try{
 Check-Cancel;$inputPath=[IO.Path]::GetFullPath($InputFile);$ext=[IO.Path]::GetExtension($inputPath).ToLowerInvariant();if($ext -notin @('.pptx','.ppt','.pdf','.png','.jpg','.jpeg')){throw 'Unsupported sermon file.'}
 if((Get-Item -LiteralPath $inputPath).Length -gt 512MB){throw 'Presentation exceeds 512 MB.'}
 $generation=[Guid]::NewGuid().ToString('N');$work=Join-Path $OutputFolder $generation;[IO.Directory]::CreateDirectory($work)|Out-Null
 $copy=Join-Path $OutputFolder ('source'+$ext);if($inputPath -ne $copy){Copy-Item -LiteralPath $inputPath -Destination $copy -Force}
 $title=[IO.Path]::GetFileNameWithoutExtension($inputPath);$old=$null;$manifestPath=Join-Path $OutputFolder 'manifest.json';if(Test-Path -LiteralPath $manifestPath){$old=[IO.File]::ReadAllText($manifestPath)|ConvertFrom-Json;if($title -eq 'source'){$title=$old.name}}
 $blocks=@{};$count=1;$ratio=16./9.;$backend='Image';$warnings=@();$nativeMedia=$false
 if($ext -in @('.pptx','.ppt')){
  if($ext -eq '.pptx'){$zip=[IO.Compression.ZipFile]::OpenRead($copy);if($zip.Entries.Count -gt 20000 -or (@($zip.Entries|Measure-Object Length -Sum)[0].Sum -gt 2GB)){throw 'The presentation archive is too large.'};$meta=Read-Xml $zip 'ppt/presentation.xml';$size=$meta.SelectSingleNode('//*[local-name()="sldSz"]');$sx=[double]$size.GetAttribute('cx');$sy=[double]$size.GetAttribute('cy');$ratio=$sx/$sy;$nativeMedia=@($zip.Entries|Where-Object {$_.FullName -match '^ppt/media/.*\.(mp4|wmv|mp3|wav|m4a)$'}).Count -gt 0}
  Progress-Line 'Opening PowerPoint in static-slide mode' 0 1
  try{$ppt=New-Object -ComObject PowerPoint.Application;$before=$ppt.Presentations.Count;$ppt.AutomationSecurity=3;$deck=$ppt.Presentations.Open($copy,-1,0,0)}catch{throw 'PowerPoint could not render this file. Open it in PowerPoint once to finish setup, or export it as PDF and import the PDF.'}
  $count=$deck.Slides.Count;$ratio=$deck.PageSetup.SlideWidth/$deck.PageSetup.SlideHeight;$backend='PowerPoint static export';$warnings+= 'Static mode: animations, transitions, builds and embedded audio/video are not played.'
 }elseif($ext -eq '.pdf'){$file=Await ([Windows.Storage.StorageFile]::GetFileFromPathAsync($copy)) ([Windows.Storage.StorageFile]);$pdf=Await ([Windows.Data.Pdf.PdfDocument]::LoadFromFileAsync($file)) ([Windows.Data.Pdf.PdfDocument]);$count=$pdf.PageCount;$backend='Windows PDF static rendering'}
 if($count -gt 500){throw 'Import at most 500 slides per presentation.'};$slides=@();$folderId=[IO.Path]::GetFileName($OutputFolder)
 for($i=1;$i -le $count;$i++){
  Check-Cancel;if($OnlySlide -gt 0 -and $old -and $i -ne $OnlySlide){$slides+=@($old.slides|Where-Object {$_.number -eq $i});continue}
  Progress-Line ('Rendering and scanning slide '+$i+' of '+$count) $i $count;$png=Join-Path $work ('slide-'+$i+'.png');$native=@()
  if($deck){$nativeSlide=$deck.Slides.Item($i);$nativeSlide.Export($png,'PNG',1920,[int](1920/$ratio));if($zip){$native=@(Text-Blocks $zip $i $sx $sy)};try{$accurate=@();foreach($shape in $nativeSlide.Shapes){$accurate+=@(Shape-Text $shape $deck.PageSetup.SlideWidth $deck.PageSetup.SlideHeight)};if($accurate.Count){$native=@($accurate|Sort-Object y,x)+@($native|Where-Object {$_.method -eq 'notes'})}}catch{$warnings+='Slide '+$i+' uses approximate native text bounds; review detected reference positions.'}}
  elseif($pdf){$page=$pdf.GetPage($i-1);try{$ratio=$page.Size.Width/$page.Size.Height;$mem=[Windows.Storage.Streams.InMemoryRandomAccessStream]::new();try{$options=[Windows.Data.Pdf.PdfPageRenderOptions]::new();$options.DestinationWidth=1920;$action=$page.RenderToStreamAsync($mem,$options);$task=[System.WindowsRuntimeSystemExtensions]::AsTask($action);$task.GetAwaiter().GetResult();$read=[System.IO.WindowsRuntimeStreamExtensions]::AsStreamForRead($mem);$target=[IO.File]::Create($png);try{$read.CopyTo($target)}finally{$target.Dispose()}}finally{$mem.Dispose()}}finally{$page.Dispose()}}

  if(!$deck -and !$pdf){$image=[Drawing.Image]::FromFile($copy);try{$ratio=$image.Width/$image.Height;$scale=[Math]::Min(1.,1920./[Math]::Max($image.Width,$image.Height));$bitmap=[Drawing.Bitmap]::new([int]($image.Width*$scale),[int]($image.Height*$scale));try{$g=[Drawing.Graphics]::FromImage($bitmap);try{$g.DrawImage($image,0,0,$bitmap.Width,$bitmap.Height)}finally{$g.Dispose()};$bitmap.Save($png,[Drawing.Imaging.ImageFormat]::Png)}finally{$bitmap.Dispose()}}finally{$image.Dispose()}}
  $thumbnail=Join-Path $work ('thumb-'+$i+'.jpg');$image=[Drawing.Image]::FromFile($png);try{$bitmap=[Drawing.Bitmap]::new(256,144);try{$g=[Drawing.Graphics]::FromImage($bitmap);try{$g.Clear([Drawing.Color]::Black);$g.InterpolationMode=[Drawing.Drawing2D.InterpolationMode]::HighQualityBicubic;$factor=[Math]::Min(256./$image.Width,144./$image.Height);$tw=[int]($image.Width*$factor);$th=[int]($image.Height*$factor);$g.DrawImage($image,[int]((256-$tw)/2),[int]((144-$th)/2),$tw,$th)}finally{$g.Dispose()};$bitmap.Save($thumbnail,[Drawing.Imaging.ImageFormat]::Jpeg)}finally{$bitmap.Dispose()}}finally{$image.Dispose()}
  $ocr=@();try{$ocr=@(Read-Ocr $png)}catch{$warnings+='OCR slide '+$i+': '+$_.Exception.Message};$slides+=@{number=$i;url='https://studio.iowo.local/sermons/'+$folderId+'/'+$generation+'/slide-'+$i+'.png';thumbnail='https://studio.iowo.local/sermons/'+$folderId+'/'+$generation+'/thumb-'+$i+'.jpg';ratio=$ratio;blocks=@($native)+@($ocr);ocrAvailable=($null -ne $engine)}
 }
 $animated=$null
 if($deck -and $OnlySlide -eq 0){
  Progress-Line 'PowerPoint is rendering animations and transitions to Full HD video' 0 $count
  try{$video=Join-Path $work 'animated.mp4';$deck.CreateVideo($video,$true,8,1080,30,90);$watch=[Diagnostics.Stopwatch]::StartNew();do{Start-Sleep -Milliseconds 400;Check-Cancel;$videoStatus=[int]$deck.CreateVideoStatus;if($watch.Elapsed.TotalSeconds -gt 600){throw 'Animated export exceeded ten minutes.'}}while($videoStatus -in @(1,2));if($videoStatus -ne 3 -or !(Test-Path -LiteralPath $video)){throw 'PowerPoint did not finish the animated export.'};$animated=@{url='https://studio.iowo.local/sermons/'+$folderId+'/'+$generation+'/animated.mp4';kind='video';name=$title+' · Animated playback';loop=$false;muted=$true};$warnings+='Animated playback uses PowerPoint video export and recorded timings. Unrecorded slides use 8 seconds. Click-by-click animation builds are not available in rendered-video playback.'}catch{if(Test-Path -LiteralPath $CancelFile){throw};$warnings+='Animated export unavailable: '+$_.Exception.Message}
 }elseif($old){$animated=$old.animated}
 if(!$engine){$warnings+='No Windows OCR language is installed. Native slide text remains available.'}
 $manifest=@{schemaVersion=1;name=$title;source=$copy;format=$ext;backend=$backend;nativeMedia=$nativeMedia;animated=$animated;warnings=@($warnings|Select-Object -Unique);slides=$slides;imported=[DateTime]::UtcNow.ToString('o');generation=$generation}
 Check-Cancel;$stage=Join-Path $OutputFolder ('manifest-'+$generation+'.tmp');[IO.File]::WriteAllText($stage,($manifest|ConvertTo-Json -Depth 14),[Text.UTF8Encoding]::new($false));if(Test-Path -LiteralPath $manifestPath){[IO.File]::Replace($stage,$manifestPath,(Join-Path $OutputFolder 'manifest.previous.json'))}else{[IO.File]::Move($stage,$manifestPath)};Progress-Line 'Import complete' $count $count
}catch{[Console]::Error.WriteLine($_.Exception.Message);exit 1}finally{if($deck){try{$deck.Close()}catch{};[void][Runtime.InteropServices.Marshal]::FinalReleaseComObject($deck)};if($ppt){if($before -eq 0){try{if($ppt.Presentations.Count -eq 0){$ppt.Quit()}}catch{}};[void][Runtime.InteropServices.Marshal]::FinalReleaseComObject($ppt)};if($zip){$zip.Dispose()}}
