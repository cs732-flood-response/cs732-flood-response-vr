<#
 Creates the team GitHub repository from this folder (run once, from the project root, in PowerShell).
 Requirements: git, GitHub CLI (https://cli.github.com) logged in with `gh auth login`.
 Usage:  .\tools\Setup-GitHub.ps1 -RepoName cs732-flood-response/cs732-flood-response-vr -Visibility public
         (use -Visibility private if the instructor approved a private repository)
#>
param(
    [string]$RepoName = "cs732-flood-response-vr",
    [ValidateSet("public", "private")] [string]$Visibility = "public"
)
$ErrorActionPreference = "Stop"
Set-Location (Join-Path $PSScriptRoot "..")

if (Test-Path "03_AIBackend\.env") { Write-Warning ".env found - it is git-ignored, but double-check no keys are elsewhere." }
if (Select-String -Path (Get-ChildItem -Recurse -Include *.cs,*.py,*.json,*.md -Exclude *.env* | Where-Object { $_.FullName -notmatch "\\Library\\" }) -Pattern "sk-ant-" -Quiet) {
    throw "An Anthropic key pattern (sk-ant-) was found in the repository files. Remove it before pushing."
}

if (-not (Test-Path ".git")) {
    git init -b main
}
git add -A
git -c user.useConfigOnly=false commit -m "Initial import: Flood Response VR (Unity project, SANAD backend, documentation)" 2>$null
gh repo create $RepoName --$Visibility --source . --remote origin --push --description "CS732 VR + AI project (KAU): Flood Response VR - Flash flood in the old market street. Unity training simulation with a Claude-powered assistant and AI character."
Write-Host "`nRepository created and pushed. Check the repository page on github.com."
