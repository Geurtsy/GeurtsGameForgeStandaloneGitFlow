#requires -Version 7.0
# IMPORTANT: Compatibility entry for the private transition feed; public distribution uses Publish-Release.ps1.
[CmdletBinding()]
param([switch]$Publish, [switch]$ResumeDraft)
& (Join-Path $PSScriptRoot 'Publish-Release.ps1') -Target Private -Publish:$Publish -ResumeDraft:$ResumeDraft
