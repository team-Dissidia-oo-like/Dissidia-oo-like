# Stopフック: ticket/<ID>ブランチで作業中、直近のユーザー発言以降にNotionへの書き込みが無ければ
# 応答の終了をブロックし、「AIとの対話議事録」への記録を促す。
# 議事録をセッションの最後にまとめて書くと、要約で圧縮された記憶から書き起こすことになり精度が落ちるため、
# 1往復ごとに記録させる(CLAUDE.md「AIとの対話議事録」節参照)。
$ErrorActionPreference = 'Stop'
[Console]::InputEncoding = [System.Text.Encoding]::UTF8

try {
    $raw = [Console]::In.ReadToEnd()
    $hookInput = $raw | ConvertFrom-Json

    # ブロック後の再停止では必ず通す(無限ループ防止)
    if ($hookInput.stop_hook_active) { exit 0 }

    $cwd = $hookInput.cwd
    if (-not $cwd) { $cwd = (Get-Location).Path }

    $branch = (& git -C $cwd rev-parse --abbrev-ref HEAD 2>$null)
    if ($LASTEXITCODE -ne 0 -or $branch -notmatch '^ticket/\d+') { exit 0 }

    # 議事録ページが無いチケット用の除外マーカー(worktreeごとの.git配下に置かれ、コミットされない)
    $skipPath = (& git -C $cwd rev-parse --git-path ("claude-minutes-skip-" + ($branch -replace '/', '-')) 2>$null)
    if ($skipPath) {
        if (-not [System.IO.Path]::IsPathRooted($skipPath)) { $skipPath = Join-Path $cwd $skipPath }
        if (Test-Path $skipPath) { exit 0 }
    }

    $transcript = $hookInput.transcript_path
    if (-not $transcript -or -not (Test-Path $transcript)) { exit 0 }

    # 直近の(isMetaでない)ユーザー発言以降に、Notionへの書き込みツール呼び出しがあるか調べる
    $notionWriteTools = @('mcp__notion__notion-update-page', 'mcp__notion__notion-create-pages')
    $wroteSinceLastPrompt = $false
    foreach ($line in [System.IO.File]::ReadLines($transcript, [System.Text.Encoding]::UTF8)) {
        if (-not $line) { continue }
        try { $entry = $line | ConvertFrom-Json } catch { continue }
        if ($entry.isSidechain) { continue }
        if ($entry.type -eq 'user' -and -not $entry.isMeta) {
            $content = $entry.message.content
            $isPrompt = ($content -is [string]) -or (@($content | Where-Object { $_.type -eq 'text' }).Count -gt 0)
            if ($isPrompt) { $wroteSinceLastPrompt = $false }
        }
        elseif ($entry.type -eq 'assistant') {
            foreach ($part in @($entry.message.content)) {
                if ($part.type -eq 'tool_use' -and $notionWriteTools -contains $part.name) { $wroteSinceLastPrompt = $true }
            }
        }
    }
    if ($wroteSinceLastPrompt) { exit 0 }

    $reason = @"
[議事録フック] $branch で作業中ですが、直近のユーザー発言以降に「AIとの対話議事録」への記録がありません。
今回の1往復(プロンプトの要約・原文と回答)を、対象チケットの「AIとの対話議事録」子ページへ、ページ内の「書き方ルール」に従って追記してから終了してください。
対象チケットに議事録ページが存在しない場合は記録不要です。その場合は次のコマンドで除外マーカーを作成し、以降このブランチでは確認を省略させてください:
git -C "$cwd" rev-parse --git-path claude-minutes-skip-$($branch -replace '/', '-')  で得たパスに空ファイルを作成する
"@
    $json = @{ decision = 'block'; reason = $reason } | ConvertTo-Json -Compress
    # 標準出力の文字コードに依存しないよう、非ASCII文字は\uXXXXにエスケープして出力する
    $ascii = [regex]::Replace($json, '[^\x00-\x7F]', { param($m) '\u{0:x4}' -f [int][char]$m.Value })
    [Console]::Out.Write($ascii)
    exit 0
}
catch {
    # フック自体の不具合で作業を止めない
    exit 0
}
