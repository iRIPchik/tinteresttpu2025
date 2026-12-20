[CmdletBinding()]
param(
    [Parameter(Mandatory = $true)]
    [Guid]$RunId,

    [string]$ConfigurationDirectory = 'config.local'
)

$ErrorActionPreference = 'Stop'

$projectDirectory = (Resolve-Path (Join-Path $PSScriptRoot '..\..')).Path
$simulationProject = Join-Path $projectDirectory 'backend\SimulationService\SimulationService.csproj'
$resolvedConfigurationDirectory = Join-Path $projectDirectory "backend\SimulationService\$ConfigurationDirectory"

if (-not (Test-Path -LiteralPath $simulationProject)) {
    throw "SimulationService project not found: $simulationProject"
}

if (-not (Test-Path -LiteralPath $resolvedConfigurationDirectory)) {
    throw "Simulation configuration directory not found: $resolvedConfigurationDirectory"
}

$lunaKey = Read-Host 'Luna API key for SIM_MODEL_KEY' -MaskInput
if ([string]::IsNullOrWhiteSpace($lunaKey)) {
    throw 'A Luna key is required. The process was not started.'
}

# Deliberately use only SIM_MODEL_KEY. OPENAI_API_KEY and other host
# credentials are not consulted by SimulationService.
$previousModelKey = [Environment]::GetEnvironmentVariable('SIM_MODEL_KEY', 'Process')
$env:SIM_MODEL_KEY = $lunaKey

Push-Location $projectDirectory
try {
    dotnet run --project $simulationProject -- work $RunId
    if ($LASTEXITCODE -ne 0) {
        exit $LASTEXITCODE
    }
}
finally {
    if ($null -eq $previousModelKey) {
        Remove-Item Env:\SIM_MODEL_KEY -ErrorAction SilentlyContinue
    }
    else {
        $env:SIM_MODEL_KEY = $previousModelKey
    }
    Pop-Location
}
