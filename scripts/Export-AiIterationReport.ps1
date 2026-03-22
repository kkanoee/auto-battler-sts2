param(
    [string]$HtmlPath = "",
    [string]$PdfPath = ""
)

$ErrorActionPreference = "Stop"

$scriptRoot = Split-Path -Parent $MyInvocation.MyCommand.Path
if ([string]::IsNullOrWhiteSpace($HtmlPath)) {
    $HtmlPath = Join-Path $scriptRoot "..\\docs\\AI_ITERATION_REPORT.html"
}

if ([string]::IsNullOrWhiteSpace($PdfPath)) {
    $PdfPath = Join-Path $scriptRoot "..\\docs\\AI_ITERATION_REPORT.pdf"
}

$resolvedHtml = (Resolve-Path $HtmlPath).Path
$resolvedPdf = [System.IO.Path]::GetFullPath($PdfPath)
$pdfDirectory = Split-Path -Parent $resolvedPdf
if (-not (Test-Path $pdfDirectory)) {
    New-Item -ItemType Directory -Path $pdfDirectory -Force | Out-Null
}

$browserCandidates = @(
    "C:\\Program Files (x86)\\Microsoft\\Edge\\Application\\msedge.exe",
    "C:\\Program Files\\Microsoft\\Edge\\Application\\msedge.exe",
    "C:\\Program Files\\Google\\Chrome\\Application\\chrome.exe",
    "C:\\Program Files (x86)\\Google\\Chrome\\Application\\chrome.exe"
)

$browser = $browserCandidates | Where-Object { Test-Path $_ } | Select-Object -First 1
if (-not $browser) {
    throw "No Edge or Chrome executable found to export the PDF."
}

$uri = [System.Uri]::new($resolvedHtml).AbsoluteUri

& $browser `
    --headless `
    --disable-gpu `
    --print-to-pdf="$resolvedPdf" `
    $uri | Out-Null

if (-not (Test-Path $resolvedPdf)) {
    throw "PDF export failed: $resolvedPdf was not created."
}

Write-Output "AI iteration PDF updated: $resolvedPdf"
