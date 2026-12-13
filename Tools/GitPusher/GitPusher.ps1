# GitPusher - 게임 파일을 골라서 커밋하고 GitHub에 push하는 간단한 GUI 도구
# 실행: 저장소 루트의 GitPush.bat 을 더블클릭하세요.

Add-Type -AssemblyName System.Windows.Forms
Add-Type -AssemblyName System.Drawing
[System.Windows.Forms.Application]::EnableVisualStyles()

$Utf8NoBom = New-Object System.Text.UTF8Encoding($false)
$GitHubFileLimit = 100MB   # GitHub는 100MB 넘는 파일을 거부합니다

# ---------------------------------------------------------------- git 실행 도우미
function Invoke-Git {
    param([string[]]$GitArgs)
    $psi = New-Object System.Diagnostics.ProcessStartInfo
    $psi.FileName = 'git'
    $quoted = $GitArgs | ForEach-Object {
        if ($_ -match '[\s"]') { '"' + ($_ -replace '"', '\"') + '"' } else { $_ }
    }
    $psi.Arguments = '-c core.quotepath=false -c i18n.logOutputEncoding=utf-8 ' + ($quoted -join ' ')
    $psi.WorkingDirectory = $script:RepoRoot
    $psi.UseShellExecute = $false
    $psi.RedirectStandardOutput = $true
    $psi.RedirectStandardError = $true
    $psi.CreateNoWindow = $true
    $psi.StandardOutputEncoding = [System.Text.Encoding]::UTF8
    $psi.StandardErrorEncoding = [System.Text.Encoding]::UTF8
    # 터미널 입력을 기다리며 멈추지 않도록 (로그인은 Git Credential Manager 창으로 처리)
    $psi.EnvironmentVariables['GIT_TERMINAL_PROMPT'] = '0'
    $p = [System.Diagnostics.Process]::Start($psi)
    $errTask = $p.StandardError.ReadToEndAsync()
    $out = $p.StandardOutput.ReadToEnd()
    while (-not $p.WaitForExit(100)) { [System.Windows.Forms.Application]::DoEvents() }
    $p.WaitForExit()
    [pscustomobject]@{ Code = $p.ExitCode; Out = $out; Err = $errTask.Result }
}

function Write-Log([string]$text) {
    if ([string]::IsNullOrWhiteSpace($text)) { return }
    $stamp = (Get-Date).ToString('HH:mm:ss')
    foreach ($line in ($text.TrimEnd() -split "`r?`n")) {
        $logBox.AppendText("[$stamp] $line`r`n")
    }
}

function Write-TempFile([string[]]$lines, [string]$sep) {
    $f = [System.IO.Path]::GetTempFileName()
    [System.IO.File]::WriteAllText($f, ($lines -join $sep), $Utf8NoBom)
    $f
}

# ---------------------------------------------------------------- 저장소 찾기
$startDir = Split-Path -Parent $PSScriptRoot
$script:RepoRoot = $startDir
$top = Invoke-Git @('rev-parse', '--show-toplevel')
if ($top.Code -ne 0) {
    [System.Windows.Forms.MessageBox]::Show(
        "git 저장소를 찾을 수 없습니다.`n`nGit for Windows가 설치되어 있는지, 이 도구가 프로젝트 폴더 안에 있는지 확인하세요.`n`n$($top.Err)",
        'GitPusher', 'OK', 'Error') | Out-Null
    exit 1
}
$script:RepoRoot = $top.Out.Trim() -replace '/', '\'

# ---------------------------------------------------------------- 화면 구성
$form = New-Object System.Windows.Forms.Form
$form.Text = 'GitPusher - 게임 파일 Push 도구'
$form.Size = New-Object System.Drawing.Size(900, 720)
$form.StartPosition = 'CenterScreen'
$form.Font = New-Object System.Drawing.Font('Malgun Gothic', 9)
$form.MinimumSize = New-Object System.Drawing.Size(700, 550)

$infoLabel = New-Object System.Windows.Forms.Label
$infoLabel.Location = '12,10'; $infoLabel.Size = '860,20'; $infoLabel.Anchor = 'Top,Left,Right'
$form.Controls.Add($infoLabel)

$filterBox = New-Object System.Windows.Forms.TextBox
$filterBox.Location = '12,36'; $filterBox.Size = '300,24'
$form.Controls.Add($filterBox)
$filterHint = New-Object System.Windows.Forms.Label
$filterHint.Text = '← 파일 이름 검색'; $filterHint.Location = '318,40'; $filterHint.AutoSize = $true
$form.Controls.Add($filterHint)

$selectAll = New-Object System.Windows.Forms.CheckBox
$selectAll.Text = '전체 선택'; $selectAll.Location = '450,37'; $selectAll.AutoSize = $true
$form.Controls.Add($selectAll)

$metaAuto = New-Object System.Windows.Forms.CheckBox
$metaAuto.Text = '.meta 파일 자동 포함'; $metaAuto.Location = '540,37'; $metaAuto.AutoSize = $true
$metaAuto.Checked = $true
$form.Controls.Add($metaAuto)

$refreshBtn = New-Object System.Windows.Forms.Button
$refreshBtn.Text = '새로고침'; $refreshBtn.Location = '782,34'; $refreshBtn.Size = '90,26'
$refreshBtn.Anchor = 'Top,Right'
$form.Controls.Add($refreshBtn)

$list = New-Object System.Windows.Forms.ListView
$list.Location = '12,66'; $list.Size = '860,330'; $list.Anchor = 'Top,Left,Right,Bottom'
$list.View = 'Details'; $list.CheckBoxes = $true; $list.FullRowSelect = $true
[void]$list.Columns.Add('상태', 90)
[void]$list.Columns.Add('파일', 640)
[void]$list.Columns.Add('크기', 100)
$form.Controls.Add($list)

$msgLabel = New-Object System.Windows.Forms.Label
$msgLabel.Text = '커밋 메시지 (무엇을 바꿨는지 적어주세요)'
$msgLabel.Location = '12,404'; $msgLabel.AutoSize = $true; $msgLabel.Anchor = 'Bottom,Left'
$form.Controls.Add($msgLabel)

$msgBox = New-Object System.Windows.Forms.TextBox
$msgBox.Location = '12,424'; $msgBox.Size = '860,60'; $msgBox.Multiline = $true
$msgBox.Anchor = 'Bottom,Left,Right'; $msgBox.ScrollBars = 'Vertical'
$form.Controls.Add($msgBox)

$pullBtn = New-Object System.Windows.Forms.Button
$pullBtn.Text = '⬇ 최신 받기 (Pull)'; $pullBtn.Location = '12,492'; $pullBtn.Size = '160,34'
$pullBtn.Anchor = 'Bottom,Left'
$form.Controls.Add($pullBtn)

$commitBtn = New-Object System.Windows.Forms.Button
$commitBtn.Text = '커밋만 하기'; $commitBtn.Location = '552,492'; $commitBtn.Size = '140,34'
$commitBtn.Anchor = 'Bottom,Right'
$form.Controls.Add($commitBtn)

$pushBtn = New-Object System.Windows.Forms.Button
$pushBtn.Text = '⬆ 커밋 + Push'; $pushBtn.Location = '702,492'; $pushBtn.Size = '170,34'
$pushBtn.Anchor = 'Bottom,Right'
$pushBtn.Font = New-Object System.Drawing.Font('Malgun Gothic', 9, [System.Drawing.FontStyle]::Bold)
$form.Controls.Add($pushBtn)

$logBox = New-Object System.Windows.Forms.TextBox
$logBox.Location = '12,534'; $logBox.Size = '860,136'; $logBox.Multiline = $true
$logBox.ReadOnly = $true; $logBox.ScrollBars = 'Vertical'; $logBox.Anchor = 'Bottom,Left,Right'
$logBox.Font = New-Object System.Drawing.Font('Consolas', 9)
$form.Controls.Add($logBox)

# ---------------------------------------------------------------- 상태 읽기
$script:AllEntries = @()

function Get-StatusText([string]$xy) {
    switch -Regex ($xy) {
        '^\?\?' { return '새 파일' }
        'D'     { return '삭제됨' }
        'R'     { return '이름 변경' }
        'A'     { return '추가됨' }
        'U'     { return '충돌!' }
        default { return '수정됨' }
    }
}

function Format-Size([long]$b) {
    if ($b -lt 0) { return '' }
    if ($b -ge 1MB) { return ('{0:N1} MB' -f ($b / 1MB)) }
    if ($b -ge 1KB) { return ('{0:N0} KB' -f ($b / 1KB)) }
    return "$b B"
}

function Get-CurrentBranch {
    $r = Invoke-Git @('rev-parse', '--abbrev-ref', 'HEAD')
    $r.Out.Trim()
}

function Update-Info {
    $branch = Get-CurrentBranch
    $remote = (Invoke-Git @('remote', 'get-url', 'origin')).Out.Trim()
    $ahead = ''
    $ab = Invoke-Git @('rev-list', '--left-right', '--count', '@{upstream}...HEAD')
    if ($ab.Code -eq 0) {
        $n = $ab.Out.Trim() -split '\s+'
        $ahead = "   |   받을 커밋 $($n[0])개 / 올릴 커밋 $($n[1])개"
    }
    $infoLabel.Text = "폴더: $script:RepoRoot   |   브랜치: $branch   |   원격: $remote$ahead"
}

function Load-Status {
    $r = Invoke-Git @('status', '--porcelain=v1', '-z', '-uall')
    if ($r.Code -ne 0) { Write-Log $r.Err; return }
    $parts = $r.Out -split "`0"
    $entries = New-Object System.Collections.ArrayList
    for ($i = 0; $i -lt $parts.Count; $i++) {
        $p = $parts[$i]
        if ($p.Length -lt 4) { continue }
        $xy = $p.Substring(0, 2)
        $path = $p.Substring(3)
        $old = $null
        if ($xy -match 'R|C') { $i++; $old = $parts[$i] }
        $full = Join-Path $script:RepoRoot ($path -replace '/', '\')
        $size = -1
        if (Test-Path -LiteralPath $full -PathType Leaf) { $size = (Get-Item -LiteralPath $full).Length }
        [void]$entries.Add([pscustomobject]@{ XY = $xy; Path = $path; Old = $old; Size = $size })
    }
    $script:AllEntries = $entries
    Fill-List
    Update-Info
    Write-Log "변경된 파일 $($entries.Count)개를 찾았습니다."
}

function Fill-List {
    $checked = @{}
    foreach ($it in $list.Items) { if ($it.Checked) { $checked[$it.Tag.Path] = $true } }
    $filter = $filterBox.Text.Trim()
    $list.BeginUpdate()
    $list.Items.Clear()
    foreach ($e in $script:AllEntries) {
        if ($filter -and ($e.Path -notlike "*$filter*")) { continue }
        $label = $e.Path
        if ($e.Old) { $label = "$($e.Old)  →  $($e.Path)" }
        $item = New-Object System.Windows.Forms.ListViewItem((Get-StatusText $e.XY))
        [void]$item.SubItems.Add($label)
        [void]$item.SubItems.Add((Format-Size $e.Size))
        $item.Tag = $e
        if ($e.Size -ge $GitHubFileLimit) { $item.ForeColor = 'Red' }
        $item.Checked = $checked.ContainsKey($e.Path)
        [void]$list.Items.Add($item)
    }
    $list.EndUpdate()
}

# ---------------------------------------------------------------- 커밋 / push
function Get-SelectedPaths {
    $sel = @{}
    foreach ($it in $list.Items) { if ($it.Checked) { $sel[$it.Tag.Path] = $it.Tag } }
    if ($metaAuto.Checked -and $sel.Count -gt 0) {
        # Unity: 파일과 짝이 되는 .meta 파일도 같이 올려야 참조가 깨지지 않습니다
        foreach ($e in $script:AllEntries) {
            if ($sel.ContainsKey($e.Path)) { continue }
            $partner = if ($e.Path.EndsWith('.meta')) { $e.Path.Substring(0, $e.Path.Length - 5) } else { "$($e.Path).meta" }
            if ($sel.ContainsKey($partner)) {
                $sel[$e.Path] = $e
                Write-Log "  + 짝 파일 자동 포함: $($e.Path)"
            }
        }
    }
    $paths = New-Object System.Collections.ArrayList
    foreach ($e in $sel.Values) {
        [void]$paths.Add($e.Path)
        if ($e.Old) { [void]$paths.Add($e.Old) }
    }
    [pscustomobject]@{ Entries = @($sel.Values); Paths = @($paths) }
}

function Set-Busy([bool]$busy) {
    foreach ($c in @($pushBtn, $commitBtn, $pullBtn, $refreshBtn)) { $c.Enabled = -not $busy }
    $form.Cursor = if ($busy) { 'WaitCursor' } else { 'Default' }
}

function Do-Commit {
    $sel = Get-SelectedPaths
    if ($sel.Paths.Count -eq 0) {
        [System.Windows.Forms.MessageBox]::Show('올릴 파일을 하나 이상 체크하세요.', 'GitPusher') | Out-Null
        return $false
    }
    $msg = $msgBox.Text.Trim()
    if (-not $msg) {
        [System.Windows.Forms.MessageBox]::Show('커밋 메시지를 입력하세요.', 'GitPusher') | Out-Null
        return $false
    }
    $big = $sel.Entries | Where-Object { $_.Size -ge $GitHubFileLimit }
    if ($big) {
        $names = ($big | ForEach-Object { "  $($_.Path) ($(Format-Size $_.Size))" }) -join "`n"
        [System.Windows.Forms.MessageBox]::Show(
            "GitHub는 100MB가 넘는 파일을 받지 않습니다. 체크를 해제하거나 Git LFS를 사용하세요.`n`n$names",
            'GitPusher', 'OK', 'Warning') | Out-Null
        return $false
    }

    $specFile = Write-TempFile $sel.Paths "`0"
    $msgFile = Write-TempFile @($msg) ''
    try {
        Write-Log "파일 $($sel.Paths.Count)개를 커밋합니다..."
        $r = Invoke-Git @('add', '-A', "--pathspec-from-file=$specFile", '--pathspec-file-nul')
        if ($r.Code -ne 0) { Write-Log $r.Err; return $false }
        # pathspec을 주면 체크한 파일만 커밋됩니다 (다른 스테이징 내용은 그대로 둠)
        $r = Invoke-Git @('commit', '-F', $msgFile, "--pathspec-from-file=$specFile", '--pathspec-file-nul')
        Write-Log $r.Out; Write-Log $r.Err
        if ($r.Code -ne 0) {
            if ($r.Err -match 'user.email|user.name|tell me who you are') {
                Write-Log '※ git 사용자 정보가 없습니다. 명령 프롬프트에서 아래를 실행하세요:'
                Write-Log '   git config --global user.name "내 이름"'
                Write-Log '   git config --global user.email "내 이메일"'
            }
            return $false
        }
        $msgBox.Clear()
        return $true
    } finally {
        Remove-Item -LiteralPath $specFile, $msgFile -ErrorAction SilentlyContinue
    }
}

function Do-Push {
    $branch = Get-CurrentBranch
    Write-Log "origin/$branch 로 push 중... (처음이면 GitHub 로그인 창이 뜰 수 있어요)"
    $r = Invoke-Git @('push', '-u', 'origin', $branch)
    Write-Log $r.Out; Write-Log $r.Err
    if ($r.Code -eq 0) {
        Write-Log '✔ Push 완료!'
        return
    }
    if ($r.Err -match 'rejected|fetch first|non-fast-forward') {
        Write-Log '※ GitHub에 내 컴퓨터에 없는 커밋이 있습니다. [최신 받기 (Pull)]를 누른 뒤 다시 Push 하세요.'
    } else {
        Write-Log '✖ Push 실패. 위 메시지를 확인하세요.'
    }
}

function Do-Pull {
    $branch = Get-CurrentBranch
    Write-Log "origin/$branch 에서 최신 내용을 받는 중..."
    $r = Invoke-Git @('pull', '--no-rebase', '--autostash', 'origin', $branch)
    Write-Log $r.Out; Write-Log $r.Err
    if ($r.Code -eq 0) { Write-Log '✔ Pull 완료' }
    elseif ($r.Out -match 'CONFLICT' -or $r.Err -match 'CONFLICT') {
        Write-Log '✖ 충돌이 났습니다. 목록에서 "충돌!" 표시된 파일을 직접 고친 뒤 다시 커밋하세요.'
    }
}

# ---------------------------------------------------------------- 이벤트
$refreshBtn.Add_Click({ Load-Status })
$filterBox.Add_TextChanged({ Fill-List })
$selectAll.Add_CheckedChanged({
    foreach ($it in $list.Items) { $it.Checked = $selectAll.Checked }
})
$commitBtn.Add_Click({
    Set-Busy $true
    try { [void](Do-Commit); Load-Status } finally { Set-Busy $false }
})
$pushBtn.Add_Click({
    Set-Busy $true
    try {
        $anyChecked = @($list.Items | Where-Object { $_.Checked }).Count -gt 0
        $ok = $true
        if ($anyChecked -or $msgBox.Text.Trim()) { $ok = Do-Commit }
        if ($ok) { Do-Push }
        Load-Status
    } finally { Set-Busy $false }
})
$pullBtn.Add_Click({
    Set-Busy $true
    try { Do-Pull; Load-Status } finally { Set-Busy $false }
})
$form.Add_Shown({ Load-Status })

[void]$form.ShowDialog()
