param([string]$Exe="out\WhaleBar.exe",[switch]$Fixture,[ValidateSet(-1,0,1)][int]$Edge=0,[switch]$DirectHover)
$ErrorActionPreference='Stop'
Set-Location (Split-Path $PSScriptRoot)
Add-Type -AssemblyName System.Drawing
Add-Type -TypeDefinition @'
using System;
using System.Runtime.InteropServices;
public static class WhaleTest {
 [DllImport("user32.dll")] public static extern bool SetProcessDPIAware();
 [DllImport("user32.dll")] public static extern IntPtr SendMessage(IntPtr h, int msg, IntPtr w, IntPtr l);
 [DllImport("user32.dll")] public static extern bool PrintWindow(IntPtr h, IntPtr dc, int flags);
 [DllImport("user32.dll")] public static extern bool GetWindowRect(IntPtr h, out Rect rect);
 [DllImport("user32.dll")] public static extern bool IsWindowVisible(IntPtr h);
 [DllImport("user32.dll")] public static extern bool GetCursorPos(out Point p);
 [DllImport("user32.dll")] public static extern IntPtr WindowFromPoint(Point p);
 [DllImport("user32.dll")] public static extern bool SetCursorPos(int x,int y);
 public struct Point {public int X,Y;}
 [DllImport("user32.dll",CharSet=CharSet.Unicode)] public static extern IntPtr FindWindow(IntPtr cls,string text);
 [DllImport("user32.dll")] public static extern int GetWindowThreadProcessId(IntPtr h,out int pid);
 public struct Rect {public int L,T,R,B;}
}
'@
[WhaleTest]::SetProcessDPIAware() | Out-Null
if(Get-Process -Name WhaleBar -ErrorAction SilentlyContinue){ throw 'Close the existing instance before UI tests' }
$root=Join-Path (Resolve-Path out) ("ui-"+[Guid]::NewGuid().ToString('N'))
if($Fixture) {
    New-Item -Path $root -ItemType Directory | Out-Null
    '{"Native":false,"Pin":true,"Interval":2,"Motion":true,"Snap":true,"X":45,"Y":360}' | Set-Content -Encoding ASCII (Join-Path $root 'preferences.json')
    if($Edge -ne 0) {
        $config=@{Native=$false;Pin=$true;Interval=2;Motion=$true;Snap=$true;Side=$Edge;Drawer=$true;IconStyle=2
            PlatformStyles=@{openai=0;google=1;anthropic=3;deepseek=0}}
        if($Edge -lt 0){
            $config.BaseColor=0xf6f9fd;$config.AccentColor=0x1c609c;$config.InputColor=0x007e75;$config.OutputColor=0xb24323
        }
        $config|ConvertTo-Json -Depth 4|Set-Content -Encoding ASCII (Join-Path $root 'preferences.json')
        $dir=New-Item -ItemType Directory -Path (Join-Path $root 'inbox')
        $now=[DateTimeOffset]::UtcNow
        foreach($i in 0..10){
            $source=@('deepseek','google','anthropic','openai')[$i%4]
            @{v=1;provider=$source;session=$source;id="r$i";at=$now.AddSeconds(-1-5*$i).ToString('o');
                input=(1000+769*($i%3));output=(200+260*($i%4));response_model="test";effort="high"} |
                ConvertTo-Json -Compress |Add-Content -LiteralPath (Join-Path $dir.FullName 'meter.jsonl') -Encoding ASCII
        }
    }
}
$old=$env:WHALEBAR_TEST_HOME
$env:WHALEBAR_TEST_HOME=$root
try { $proc=Start-Process -FilePath (Resolve-Path $Exe) -PassThru -WindowStyle Hidden } finally {$env:WHALEBAR_TEST_HOME=$old}
function Save-WhaleFrame([string]$name) {
    Start-Sleep -Milliseconds 530
    $r=New-Object WhaleTest+Rect
    if(![WhaleTest]::GetWindowRect($handle,[ref]$r)) { throw "No window $name" }
    $small=($r.R-$r.L) -gt 3*($r.B-$r.T)
    if ($Edge -eq 0 -and $small -ne ($name -in @('compact','restored','barFixture','lockedFixture','openaiFixture','changeFixture','peekFixture','waveFixture','totalFixture','safetyFixture'))) { throw "Unexpected window layout for $name $($r.R-$r.L)x$($r.B-$r.T)" }
    $bmp=New-Object Drawing.Bitmap ($r.R-$r.L),($r.B-$r.T)
    $g=[Drawing.Graphics]::FromImage($bmp)
    try {
        $dc=$g.GetHdc()
        try {if(![WhaleTest]::PrintWindow($handle,$dc,2)){throw 'PrintWindow failed'}} finally {$g.ReleaseHdc($dc)}
        $bmp.Save((Join-Path (Resolve-Path out) "$name.png"),[Drawing.Imaging.ImageFormat]::Png)
        Write-Output "$name $($bmp.Width)x$($bmp.Height)"
    } finally {$g.Dispose();$bmp.Dispose()}
}
function Send-WhaleKey([int]$key) {
    [WhaleTest]::SendMessage($handle,256,[IntPtr]$key,[IntPtr]1) | Out-Null
    [WhaleTest]::SendMessage($handle,257,[IntPtr]$key,[IntPtr]1) | Out-Null
}
function Send-WhaleClick([double]$x,[double]$y) {
    $bounds=New-Object WhaleTest+Rect
    [WhaleTest]::GetWindowRect($handle,[ref]$bounds) | Out-Null
    $point=[IntPtr]([int](($bounds.R-$bounds.L)*$x)+65536*[int](($bounds.B-$bounds.T)*$y))
    [WhaleTest]::SendMessage($handle,513,[IntPtr]1,$point) | Out-Null
    [WhaleTest]::SendMessage($handle,514,[IntPtr]0,$point) | Out-Null
}
function Send-WhaleMove([double]$x,[double]$y) {
    $bounds=New-Object WhaleTest+Rect
    [WhaleTest]::GetWindowRect($handle,[ref]$bounds) | Out-Null
    $scale=($bounds.B-$bounds.T)/46.0
    Send-WhaleHover ($bounds.L+[int]($x*$scale)) ($bounds.T+[int]($y*$scale))
}
function Send-WhaleHover([int]$x,[int]$y) {
    if(![WhaleTest]::SetCursorPos($x,$y)){throw 'Could not hover test window'}
    if($DirectHover) {
        $box=Get-WhaleRect
        $point=[IntPtr](($x-$box.L)+65536*($y-$box.T))
        [WhaleTest]::SendMessage($handle,512,[IntPtr]0,$point)|Out-Null
    }
}
function Get-WhaleRect {
    $box=New-Object WhaleTest+Rect
    if(![WhaleTest]::GetWindowRect($handle,[ref]$box)){throw 'Test window missing'}
    return $box
}
function Move-WhaleHandle([int]$y,[int]$dy){
    $box=Get-WhaleRect
    $x=[int](($box.R-$box.L)/2)
    if(![WhaleTest]::SetCursorPos($box.L+$x,$box.T+$y)){throw 'Cannot position pointer'}
    Start-Sleep -Milliseconds 60
    if($DirectHover){[WhaleTest]::SetCursorPos($box.L+$x,$box.T+$y)|Out-Null}
    [WhaleTest]::SendMessage($handle,513,[IntPtr]1,[IntPtr]($x+65536*$y))|Out-Null
    try {
        if(![WhaleTest]::SetCursorPos($box.L+$x,$box.T+$y+$dy)){throw 'Cannot move pointer'}
        if($DirectHover) {
            [WhaleTest]::SendMessage($handle,512,[IntPtr]1,[IntPtr]($x+65536*($y+$dy)))|Out-Null
        } else { Start-Sleep -Milliseconds 150 }
    } finally {
        $current=Get-WhaleRect
        [WhaleTest]::SendMessage($handle,514,[IntPtr]0,[IntPtr]($x+65536*($box.T+$y+$dy-$current.T)))|Out-Null
    }
    Start-Sleep -Milliseconds 220
}
function Test-CompactActivity {
    $scale=($beforeOpen.R-$beforeOpen.L)/214.0
    $width=$beforeOpen.R-$beforeOpen.L
    $height=$beforeOpen.B-$beforeOpen.T
    $bmp=New-Object Drawing.Bitmap $width,$height
    $g=[Drawing.Graphics]::FromImage($bmp)
    $heights=[Collections.Generic.HashSet[int]]::new()
    $numbers=[Collections.Generic.HashSet[int]]::new()
    $dest=(Resolve-Path out).Path
    $watch=[Diagnostics.Stopwatch]::StartNew()
    try {
        while($watch.ElapsedMilliseconds -lt 3500) {
            $dc=$g.GetHdc()
            try { if(![WhaleTest]::PrintWindow($handle,$dc,2)){throw 'Frame sampling failed'} } finally {$g.ReleaseHdc($dc)}
            $n=0
            for($y=[int](8*$scale);$y -lt 38*$scale;$y++) {
                $px=$bmp.GetPixel([int]($width-17.5*$scale),$y)
                if($px.G-$px.R -gt 25){$n++}
            }
            if($heights.Add($n)) {
                $bmp.Save((Join-Path $dest ("motion"+$heights.Count+".png")),[Drawing.Imaging.ImageFormat]::Png)
            }
            $pixels=0
            for($y=[int](11*$scale);$y -lt 35*$scale;$y+=2) {
                for($x=[int](50*$scale);$x -lt 75*$scale;$x+=2) {
                    $pixels+=$bmp.GetPixel($x,$y).R
                }
            }
            $numbers.Add($pixels)|Out-Null
            if($n -ge 21*$scale -and $heights.Count -ge 4){break}
            Start-Sleep -Milliseconds 24
        }
        if($heights.Count -lt 3){throw "No compact animation detected: $heights"}
        if($numbers.Count -lt 3){throw "No counter animation detected: $numbers"}
        Write-Output "Compact counter frames: $($numbers.Count)"
        Write-Output "Compact graph pixel heights: $heights"
    } finally {$g.Dispose();$bmp.Dispose()}
}
$handle=[IntPtr]::Zero
try {
    if($Fixture){Start-Sleep -Milliseconds 850}else{Start-Sleep -Seconds 9}
    $handle=[WhaleTest]::FindWindow([IntPtr]::Zero,('AI '+[char]0x7528+[char]0x91cf+[char]0x6d6e+[char]0x7a97))
    $owner=0
    [WhaleTest]::GetWindowThreadProcessId($handle,[ref]$owner) | Out-Null
    if ($owner -ne $proc.Id){$handle=[IntPtr]::Zero;throw 'New process did not open a WhaleBar window'}
    $beforeOpen=New-Object WhaleTest+Rect
    [WhaleTest]::GetWindowRect($handle,[ref]$beforeOpen) | Out-Null
    if($Fixture -and $Edge -ne 0){
        if($DirectHover){ Write-Output 'Direct WM_MOUSEMOVE hover test, bypassing other windows on the desktop' }
        $pointer=New-Object WhaleTest+Point
        if(![WhaleTest]::GetCursorPos([ref]$pointer)){throw 'No cursor'}
        try {
            $tag=if($Edge -eq 1){'Right'}else{'Left'}
            $awayX=if($Edge -eq 1){$beforeOpen.L-400}else{$beforeOpen.R+400}
            [WhaleTest]::SetCursorPos($awayX,$beforeOpen.T+20)|Out-Null
            Start-Sleep -Milliseconds 700
            Save-WhaleFrame "edge$($tag)Closed"
            [WhaleTest]::GetWindowRect($handle,[ref]$beforeOpen)|Out-Null
            if(($beforeOpen.R-$beforeOpen.L) -ge ($beforeOpen.B-$beforeOpen.T)){throw 'Grip did not close'}
            Send-WhaleHover ([int](($beforeOpen.R+$beforeOpen.L)/2)) ([int](($beforeOpen.B+$beforeOpen.T)/2))
            Start-Sleep -Milliseconds 450
            if(!(Get-WhaleRect).Equals($beforeOpen)){throw 'Hover opened the drawer without a click'}
            Send-WhaleClick .50 .22
            Save-WhaleFrame "edge$($tag)Open"
            $opened=New-Object WhaleTest+Rect
            [WhaleTest]::GetWindowRect($handle,[ref]$opened)|Out-Null
            if(($opened.R-$opened.L) -lt 6*($beforeOpen.R-$beforeOpen.L)){
                $position=New-Object WhaleTest+Point
                [WhaleTest]::GetCursorPos([ref]$position)|Out-Null
                $under=[WhaleTest]::WindowFromPoint($position)
                $underPID=0
                [WhaleTest]::GetWindowThreadProcessId($under,[ref]$underPID)|Out-Null
                $ownerName=(Get-Process -Id $underPID -ErrorAction SilentlyContinue).ProcessName
                throw "Drawer width $($opened.R-$opened.L), hit WhaleBar $($under -eq $handle), pointer owner $ownerName, cursor inside grip $($position.X -ge $beforeOpen.L -and $position.X -lt $beforeOpen.R -and $position.Y -ge $beforeOpen.T -and $position.Y -lt $beforeOpen.B)"
            }
            if(($Edge -eq 1 -and $opened.R -ne $beforeOpen.R) -or ($Edge -eq -1 -and $opened.L -ne $beforeOpen.L)){throw 'Anchor changed'}
            Send-WhaleClick .44 .45
            Save-WhaleFrame "edge$($tag)Details"
            $standard=Get-WhaleRect
            Send-WhaleClick (201/356.0) (130/390.0)
            Save-WhaleFrame "edge$($tag)Info"
            $wide=Get-WhaleRect
            if(($wide.R-$wide.L) -le ($standard.R-$standard.L)){throw 'Info did not open'}
            if(($Edge -eq 1 -and $wide.R -ne $standard.R) -or ($Edge -eq -1 -and $wide.L -ne $standard.L)){throw 'Side panel lost the edge'}
            Send-WhaleKey 27
            Start-Sleep -Milliseconds 280
            if(!(Get-WhaleRect).Equals($standard)){throw 'Esc should only close the side panel'}
            [WhaleTest]::SetCursorPos($awayX,$beforeOpen.T+20)|Out-Null
            Send-WhaleKey 27
            Start-Sleep -Milliseconds 720
            $endDock=New-Object WhaleTest+Rect
            [WhaleTest]::GetWindowRect($handle,[ref]$endDock)|Out-Null
            if(!$endDock.Equals($beforeOpen)){throw 'Drawer did not restore'}
            Write-Output "Drawer $tag quiet hover, preview, side panel and details return passed"
            Send-WhaleClick .50 .50
            Start-Sleep -Milliseconds 300
            $panel=Get-WhaleRect
            $factor=($panel.R-$panel.L)/356.0
            if([math]::Abs($panel.B-$panel.T-390*$factor) -gt 3){throw 'Expected details panel'}
            Move-WhaleHandle ([int](25*$factor)) 61
            $moved=Get-WhaleRect
            if($moved.T-$panel.T -ne 61){throw "Panel did not move 61px ($($panel.T) to $($moved.T), width $($moved.R-$moved.L))"}
            [WhaleTest]::SetCursorPos($awayX,$beforeOpen.T+20)|Out-Null
            Send-WhaleKey 27
            Start-Sleep -Milliseconds 600
            Send-WhaleClick .50 .50
            Start-Sleep -Milliseconds 300
            $reopen=Get-WhaleRect
            if(!$reopen.Equals($moved)){throw "Docked panel drifted by $($reopen.T-$moved.T)px when reopened"}
            Write-Output "Drawer $tag dragged and reopened at same anchor"
            Move-WhaleHandle ($reopen.B-$reopen.T-4) 112
            $tall=Get-WhaleRect
            if([math]::Abs($tall.B-$reopen.B-112) -gt 1 -or $tall.T -ne $reopen.T -or $tall.L -ne $reopen.L){throw 'Bottom resize lost anchor'}
            Move-WhaleHandle 3 55
            $trimmed=Get-WhaleRect
            if($trimmed.B -ne $tall.B -or [math]::Abs($trimmed.T-$tall.T-55) -gt 1){throw 'Top resize lost anchor'}
            [WhaleTest]::SetCursorPos($awayX,$beforeOpen.T+20)|Out-Null
            Send-WhaleKey 27
            Start-Sleep -Milliseconds 400
            $closed=Get-WhaleRect
            $gx=[int](($closed.R+$closed.L)/2)
            Send-WhaleHover $gx ($closed.T+20)
            Start-Sleep -Milliseconds 50
            Send-WhaleClick .50 .50
            Start-Sleep -Milliseconds 440
            $rapid=Get-WhaleRect
            if(!$rapid.Equals($trimmed)){throw 'Click on the bars failed to restore resized panel'}
            Send-WhaleKey 27
            Start-Sleep -Milliseconds 550
            if(!(Get-WhaleRect).Equals($closed)){throw 'Drawer reopened under stationary cursor'}
            [WhaleTest]::SetCursorPos($awayX,$beforeOpen.T+20)|Out-Null
            if($DirectHover){[WhaleTest]::SendMessage($handle,675,[IntPtr]0,[IntPtr]0)|Out-Null}
            Start-Sleep -Milliseconds 380
            Send-WhaleHover $gx ($closed.T+20)
            Start-Sleep -Milliseconds 450
            $again=Get-WhaleRect
            if(!$again.Equals($closed)){throw 'Pointer re-entry reopened the drawer'}
            Send-WhaleClick .50 .22
            Start-Sleep -Milliseconds 440
            $again=Get-WhaleRect
            if($again.R-$again.L -ne $opened.R-$opened.L){throw 'Click did not re-open the preview'}
            Send-WhaleKey 27
            Start-Sleep -Milliseconds 440
            if(!(Get-WhaleRect).Equals($closed)){throw 'Preview did not close'}
            Write-Output "Drawer $tag both resize handles, click, stationary close and quiet re-entry passed"
            $checkEdgePreferences=$true
        } finally {[WhaleTest]::SetCursorPos($pointer.X,$pointer.Y)|Out-Null}
        return
    }
    if($Fixture) {
        $prior=$env:LOCALAPPDATA
        $env:LOCALAPPDATA=(Split-Path $root)
        try {
            $env:WB_TEST_DIR=$root
            & python -B -c "import os,pathlib; from bridge.whalebar import record; record(dict(id='resp_test',model='gpt-6.3-astra',usage=dict(input_tokens=1000,output_tokens=100,input_tokens_details=dict(cached_tokens=500),output_tokens_details=dict(reasoning_tokens=45))), title='\u91cd\u6784\u767b\u5f55\u9875',provider='openai',session='ui-test',requested_model='alias',tier='standard',effort='high',cost_usd=.00902,inbox=pathlib.Path(os.environ['WB_TEST_DIR'])/'inbox')"
            if($LASTEXITCODE){throw 'Failed to inject receipt'}
        } finally {$env:LOCALAPPDATA=$prior}
        Test-CompactActivity
    }
    if($Fixture){ Save-WhaleFrame openaiFixture }else{ Save-WhaleFrame compact }
    Send-WhaleClick .5 .5
    if($Fixture){ Save-WhaleFrame sessionFixture }else{ Save-WhaleFrame sessions }
    if($Fixture) {
        $start=Get-WhaleRect
        Send-WhaleClick (201/356.0) (130/390.0)
        Save-WhaleFrame receiptInfoFixture
        $attached=Get-WhaleRect
        if($attached.R-$attached.L -le $start.R-$start.L){throw 'Missing receipt side panel'}
        $wide=$attached.R-$attached.L
        $panelWidth=$start.R-$start.L
        $sheetWidth=($wide-$panelWidth)*356.0/$panelWidth
        $sheetStart=if($attached.L -lt $start.L){0}else{356}
        $step=[Math]::Floor(($sheetWidth-49)/3)
        Send-WhaleClick (($sheetStart+7+2.5*$step)/(356+$sheetWidth)) (20/390.0)
        Save-WhaleFrame feedbackFixture
        $feedbackX=($sheetStart+$sheetWidth/2)/(356+$sheetWidth)
        Send-WhaleClick $feedbackX (130/390.0)
        $preferences=Join-Path $root 'preferences.json'
        $vote=(Get-Content -LiteralPath $preferences -Raw -Encoding UTF8|ConvertFrom-Json).Reviews
        if($vote.Count -ne 1 -or $vote[0].Choice -ne 2 -or $vote[0].Id.Length -ne 44){throw 'Feedback not saved'}
        Send-WhaleClick $feedbackX (130/390.0)
        if((Get-Content -LiteralPath $preferences -Raw -Encoding UTF8|ConvertFrom-Json).Reviews.Count -ne 0){throw 'Feedback undo failed'}
        Send-WhaleClick (($sheetStart+7+1.5*$step)/(356+$sheetWidth)) (20/390.0)
        Start-Sleep -Milliseconds 220
        Send-WhaleKey 34
        Save-WhaleFrame scrolledInfoFixture
        Send-WhaleKey 27
        Start-Sleep -Milliseconds 240
        if(!(Get-WhaleRect).Equals($start)){throw 'Side panel lost the original window bounds'}
    }
    if($Fixture) {
        Send-WhaleKey 39
        Save-WhaleFrame singleFixture
        Send-WhaleClick .68 .44
        Save-WhaleFrame fixture
        Send-WhaleKey 27
        $dir=Join-Path $root 'inbox'
        $outFile=Join-Path $dir 'more.jsonl'
        $now=[DateTimeOffset]::UtcNow
        $providers=@('anthropic','google','openai','deepseek')
        $models=@('claude-opus-5-6','gemini-4-carbon','gpt-6.3-astra','deepseek-flash')
        $titles=@('Design review','Travel map','Optimize startup','Fix animation')
        $modes=@('high','medium','ultra','low')
        $tokens=@(11200,5200,18900,7200,8200,21800,13000,12500,6200,16400,8300)
        foreach($index in 0..10){
            $source=$index%4
            $o=@{v=1;at=$now.AddSeconds(-($index*5+1)).ToString("o");id="s$index";session="mix$source";provider=$providers[$source];input=$tokens[$index];output=100;response_model=$models[$source];effort="high";cached=0;billing="api";tier="standard"}
            $o.title=$titles[$source];$o.effort=$modes[$source];$o.reasoning=60
            if($source -lt 2){$o.pid=$PID}
            if($index -eq 1){$o.at=$now.AddMilliseconds(-1500).ToString("o")}
            $o.task_signals="parallel,long,verify,budget"
            $o|ConvertTo-Json -Compress|Add-Content -LiteralPath $outFile -Encoding ASCII
        }
        Start-Sleep -Seconds 2
        Save-WhaleFrame barFixture
        $dock=New-Object WhaleTest+Rect
        [WhaleTest]::GetWindowRect($handle,[ref]$dock)|Out-Null
        $scale=($dock.B-$dock.T)/46.0
        if([math]::Abs(($dock.R-$dock.L)-277*$scale) -gt 4){throw 'Expected four collapsed platform badges'}
        $pointer=New-Object WhaleTest+Point
        if(![WhaleTest]::GetCursorPos([ref]$pointer)){throw 'No cursor'}
        try {
            Send-WhaleMove 46 23
            Save-WhaleFrame peekFixture
            Send-WhaleMove 230 23
            Save-WhaleFrame waveFixture
            Send-WhaleMove 130 23
        }finally{[WhaleTest]::SetCursorPos($pointer.X,$pointer.Y)|Out-Null}
        Save-WhaleFrame totalFixture
        $endDock=New-Object WhaleTest+Rect
        [WhaleTest]::GetWindowRect($handle,[ref]$endDock)|Out-Null
        if(!$endDock.Equals($dock)){throw 'Hover moved the window'}
        $images=@('peekFixture','waveFixture','totalFixture') | ForEach-Object {(Get-FileHash -LiteralPath "out\$_.png").Hash}
        if(($images|Select-Object -Unique).Count -ne 3){throw 'No hover change detected'}
        $o.id='new-model';$o.at=[DateTimeOffset]::UtcNow.ToString("o");$o.provider='anthropic';$o.session='mix0'
        $o.title=$titles[0];$o.effort='high';$o.response_model='claude-sonnet-5-6'
        $o.pid=$PID
        $o|ConvertTo-Json -Compress|Add-Content -LiteralPath $outFile -Encoding ASCII
        Start-Sleep -Seconds 2
        Save-WhaleFrame changeFixture
        $o.id='fallback';$o.at=[DateTimeOffset]::UtcNow.ToString("o");$o.claude_event='safety_fallback';$o.fallback_from='claude-opus-5-6'
        $o|ConvertTo-Json -Compress|Add-Content -LiteralPath $outFile -Encoding ASCII
        Start-Sleep -Seconds 2
        Save-WhaleFrame safetyFixture
        Send-WhaleClick .5 .5
        Send-WhaleKey 39
        Save-WhaleFrame adviceFixture
        Send-WhaleKey 39
        Send-WhaleKey 39
        Save-WhaleFrame resourceFixture
        Send-WhaleClick .39 .36
        Save-WhaleFrame sharedFixture
        Send-WhaleClick .49 .82
        Start-Sleep -Milliseconds 300
        Send-WhaleKey 39
        Save-WhaleFrame settingsFixture
        Send-WhaleClick .10 .93
        Save-WhaleFrame iconsFixture
        Send-WhaleClick .54 .40
        Start-Sleep -Milliseconds 260
        Send-WhaleKey 27
        Start-Sleep -Milliseconds 260
        Send-WhaleClick .26 .93
        Save-WhaleFrame colorsFixture
        Send-WhaleClick .5 .616
        Start-Sleep -Milliseconds 230
        $settings=Get-Content -LiteralPath (Join-Path $root 'preferences.json') -Raw -Encoding UTF8 | ConvertFrom-Json
        if($settings.IconStyle -ne 1 -or $settings.BaseColor -eq 0x1b1c20){throw 'Inline settings did not persist'}
        Send-WhaleClick .19 .94
        Start-Sleep -Milliseconds 180
        Send-WhaleKey 27
        foreach($i in 2..5) {
            Start-Sleep -Milliseconds 220
            Send-WhaleClick ((38+56*$i)/356.0) .93
            Save-WhaleFrame "settingsPane$i"
            Send-WhaleKey 27
        }
        Send-WhaleKey 39
        Save-WhaleFrame mixed
        Send-WhaleClick .08 .47
        Send-WhaleKey 27
        Save-WhaleFrame lockedFixture
        Send-WhaleClick .50 .50
        Start-Sleep -Milliseconds 200
        Send-WhaleClick .47 .37
        Save-WhaleFrame directAdviceFixture
        Send-WhaleKey 37
        $o.Remove('claude_event');$o.Remove('fallback_from')
        foreach($i in 0..2) {
            $o.id="cost$i";$o.effort=@('low','medium','high')[$i]
            $o.input=@(1500,4200,10700)[$i];$o.output=@(160,500,1600)[$i]
            $o.cost_usd=@(.0062,.0184,.0534)[$i];$o.reasoning=@(100,320,1200)[$i]
            $o.at=[DateTimeOffset]::UtcNow.AddMilliseconds($i*5-20).ToString("o")
            $o.session_total=120000+$i*20000
            $o|ConvertTo-Json -Compress|Add-Content -LiteralPath $outFile -Encoding ASCII
        }
        Start-Sleep -Milliseconds 2300
        Save-WhaleFrame compareFixture
        Send-WhaleClick .83 .56
        Save-WhaleFrame priceFixture
        Send-WhaleKey 37
        Save-WhaleFrame totalsFixture
        Send-WhaleClick .82 .33
        Save-WhaleFrame threadFixture
        Send-WhaleClick .15 .94
        Save-WhaleFrame longerWindowFixture
        $first=[Drawing.Bitmap]::new((Join-Path (Resolve-Path out) 'threadFixture.png'))
        $after=[Drawing.Bitmap]::new((Join-Path (Resolve-Path out) 'longerWindowFixture.png'))
        try {
            $scale=$first.Width/356.0
            $touched=0
            for($x=[int](23*$scale);$x -lt 210*$scale;$x+=2) {
                for($y=[int](178*$scale);$y -lt 203*$scale;$y+=2) {
                    $pixel=$first.GetPixel($x,$y)
                    if($pixel.G-$pixel.R -gt 30){$touched++}
                    if($pixel.ToArgb() -ne $after.GetPixel($x,$y).ToArgb()){throw 'Window changed cumulative counter'}
                }
            }
            if($touched -lt 20){throw 'Cumulative value missing'}
            Write-Output "Cumulative counter unchanged across period switch"
        } finally {$first.Dispose();$after.Dispose()}
        Send-WhaleKey 27
        Save-WhaleFrame threadBackFixture
        Send-WhaleClick .15 .14
        Start-Sleep -Milliseconds 320
        Send-WhaleClick .45 .94
        Save-WhaleFrame sortingFixture
        Send-WhaleClick .50 .69
        Save-WhaleFrame sortedFixture
        $settings=Get-Content -LiteralPath (Join-Path $root 'preferences.json') -Raw -Encoding UTF8|ConvertFrom-Json
        if($settings.SortIndex -ne 1 -or $settings.SortAscending){throw 'Sort by cumulative usage not persisted'}
        Send-WhaleClick .45 .94
        Start-Sleep -Milliseconds 290
        Send-WhaleClick .50 .69
        Start-Sleep -Milliseconds 260
        $settings=Get-Content -LiteralPath (Join-Path $root 'preferences.json') -Raw -Encoding UTF8|ConvertFrom-Json
        if(!$settings.SortAscending){throw 'Sort direction did not reverse'}
        $pointer=New-Object WhaleTest+Point
        [WhaleTest]::GetCursorPos([ref]$pointer)|Out-Null
        try {
            $initial=Get-WhaleRect
            # The mouse can move before a queued release is dispatched. Reproduce
            # this without moving the real pointer or sending a move in between.
            $x=[int](($initial.R-$initial.L)/2)
            $y=$initial.B-$initial.T-4
            [WhaleTest]::SendMessage($handle,513,[IntPtr]1,[IntPtr]($x+65536*$y))|Out-Null
            [WhaleTest]::SendMessage($handle,514,[IntPtr]0,[IntPtr]($x+65536*($y-24)))|Out-Null
            $queued=Get-WhaleRect
            if([math]::Abs($initial.B-$queued.B-24) -gt 1){throw 'Queued resize ignored the release coordinates'}
            $y=$queued.B-$queued.T-4
            [WhaleTest]::SendMessage($handle,513,[IntPtr]1,[IntPtr]($x+65536*$y))|Out-Null
            [WhaleTest]::SendMessage($handle,514,[IntPtr]0,[IntPtr]($x+65536*($y+$initial.B-$queued.B)))|Out-Null
            if(!(Get-WhaleRect).Equals($initial)){throw 'Queued resize failed to restore the panel'}
            Write-Output 'Queued resize with stationary cursor passed'
            $dy=if($initial.T -gt 125){-112}else{112}
            $handleY=if($dy -lt 0){3}else{$initial.B-$initial.T-4}
            Move-WhaleHandle $handleY $dy
            Save-WhaleFrame tallFixture
            $bigger=Get-WhaleRect
            if([Math]::Abs(($bigger.B-$bigger.T)-($initial.B-$initial.T)-112) -gt 1){throw 'Failed to lengthen session list'}
            Move-WhaleHandle ($bigger.B-$bigger.T-4) -245
            Save-WhaleFrame shortFixture
            $smaller=Get-WhaleRect
            if(($smaller.B-$smaller.T) -ge ($initial.B-$initial.T)){throw 'Failed to shorten session list'}
            Send-WhaleKey 39
            Start-Sleep -Milliseconds 260
            $fixed=Get-WhaleRect
            if($fixed.B-$fixed.T -lt $initial.B-$initial.T){throw 'Comparison clipped'}
            Send-WhaleKey 37
            Start-Sleep -Milliseconds 260
            $back=Get-WhaleRect
            if($back.B-$back.T -ne $smaller.B-$smaller.T){throw 'List preference lost'}
            Move-WhaleHandle ($back.B-$back.T-4) ($initial.B-$initial.T-($back.B-$back.T))
            Send-WhaleClick .73 .23
            Start-Sleep -Milliseconds 250
            @{v=1;method='session/resources';provider='anthropic';session='mix0';pid=$PID;
                at=[DateTimeOffset]::UtcNow.ToString('o');cpu_us=650000;elapsed_us=1400000;resident_bytes=3145728} |
                ConvertTo-Json -Compress|Add-Content -LiteralPath $outFile -Encoding ASCII
            Start-Sleep -Milliseconds 2350
            Send-WhaleClick .45 .94
            Start-Sleep -Milliseconds 280
            Send-WhaleClick .19 .79
            Save-WhaleFrame measuredFixture
            $stored=Get-Content -LiteralPath (Join-Path $root 'preferences.json') -Raw -Encoding UTF8 | ConvertFrom-Json
            if($stored.SortIndex -ne 3){throw 'CPU sort not selected'}
            @{v=1;method='session/resources';provider='google';session='early-worker';pid=$PID;
                at=[DateTimeOffset]::UtcNow.ToString('o');cpu_us=1250000;elapsed_us=1400000;
                scope='worker_thread';title='Live worker'} |
                ConvertTo-Json -Compress|Add-Content -LiteralPath $outFile -Encoding ASCII
            Start-Sleep -Milliseconds 2350
            Save-WhaleFrame workerFixture
            # Header, language selector and language cards have fixed logical Y offsets.
            $usagePanel=Get-WhaleRect
            $scale=($usagePanel.R-$usagePanel.L)/356.0
            Send-WhaleClick .89 (90*$scale/($usagePanel.B-$usagePanel.T))
            Start-Sleep -Milliseconds 320
            $settingsPanel=Get-WhaleRect
            $height=($settingsPanel.B-$settingsPanel.T)/$scale
            Send-WhaleClick .60 (249/$height)
            Start-Sleep -Milliseconds 320
            foreach($choice in @(@('en',.74,237),@('ja',.26,294),@('ko',.74,294),@('zh-TW',.26,237),@('auto',.26,180),@('zh-CN',.74,180))) {
                Send-WhaleClick $choice[1] ($choice[2]/$height)
                Start-Sleep -Milliseconds 300
                $stored=Get-Content -LiteralPath (Join-Path $root 'preferences.json') -Raw -Encoding UTF8|ConvertFrom-Json
                if($stored.Language -ne $choice[0] -or $stored.SortIndex -ne 3){throw "Preference mismatch on language $($choice[0])"}
            }
            Save-WhaleFrame languageFixture
            Write-Output 'All five languages and automatic selection persisted without changing sorting'
        } finally {[WhaleTest]::SetCursorPos($pointer.X,$pointer.Y)|Out-Null}
        Write-Output 'Sort direction, resizing, minimum height and scoped sample navigation passed'
        return
    }
    foreach($name in 'modes','advice','quota','processes','settings') {Send-WhaleKey 39;Save-WhaleFrame $name}
    Send-WhaleKey 27
    Save-WhaleFrame restored
    $r=New-Object WhaleTest+Rect
    [WhaleTest]::GetWindowRect($handle,[ref]$r) | Out-Null
    if(!$beforeOpen.Equals($r)){throw 'Window anchor moved after collapse'}
    Start-Sleep -Seconds 1
    $proc.Refresh()
    $before=$proc.TotalProcessorTime.TotalSeconds
    $timer=[Diagnostics.Stopwatch]::StartNew()
    Start-Sleep -Seconds 10
    $proc.Refresh()
    [pscustomobject]@{CpuPercent=[math]::Round(($proc.TotalProcessorTime.TotalSeconds-$before)*100/[Environment]::ProcessorCount/$timer.Elapsed.TotalSeconds,3); WorkingSetMB=[math]::Round($proc.WorkingSet64/1MB,2);PrivateMB=[math]::Round($proc.PrivateMemorySize64/1MB,2);Handles=$proc.HandleCount;Responding=$proc.Responding}
} finally {
    if($handle -ne [IntPtr]::Zero) {[WhaleTest]::SendMessage($handle,16,[IntPtr]0,[IntPtr]0) | Out-Null}
    if(!$proc.WaitForExit(5000)){throw "UI test process $($proc.Id) failed to close"}
    if($Fixture -and $Edge -ne 0 -and $checkEdgePreferences) {
        $stored=Get-Content -LiteralPath (Join-Path $root 'preferences.json') -Raw -Encoding UTF8|ConvertFrom-Json
        if($stored.Side -ne $Edge -or $stored.IconStyle -ne 2 -or $stored.PlatformStyles.deepseek -ne 0 -or
           $stored.PlatformStyles.google -ne 1 -or $stored.PlatformStyles.anthropic -ne 3 -or $stored.SavedBarWidth -lt 270 -or
           $stored.PanelHeight -le 390 -or
           ($Edge -lt 0 -and ($stored.BaseColor -ne 0xf6f9fd -or $stored.OutputColor -ne 0xb24323))) { throw 'Configuration failed to round-trip' }
        Write-Output 'Saved edge, colors and per-platform icon preferences verified'
    }
}
