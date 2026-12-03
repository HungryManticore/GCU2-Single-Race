param(
    [Parameter(Mandatory = $true)]
    [string]$GameDir,
    [string]$Configuration = "Release"
)

$ErrorActionPreference = "Stop"
$project = Join-Path $PSScriptRoot "GCU2SingleRace.csproj"

dotnet build $project -c $Configuration -p:GameDir="$GameDir"
