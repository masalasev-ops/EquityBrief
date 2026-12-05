# The Windows entry point for tools/schedule. The work is done by the one script;
# run-bash.ps1 is the only place that knows how to reach it.
& (Join-Path $PSScriptRoot 'run-bash.ps1') 'schedule' @args
exit $LASTEXITCODE
