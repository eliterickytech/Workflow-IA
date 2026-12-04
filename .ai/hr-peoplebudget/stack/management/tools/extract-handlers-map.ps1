param(
  [string]$ApiPath,
  [string]$AppPath,
  [string]$RepoRoot,
  [string]$OutCsv = 'handlers-map.csv'
)

# Defaults relativos ao $PSScriptRoot. A arvore esperada:
#   <repo-root>/hr-workflow-ai/.ai/stack/management/tools/ (este script)
#   <repo-root>/hr-peoplebudget-management/PeopleBudget.Management.API
#   <repo-root>/hr-peoplebudget-management/PeopleBudget.Management.Application
if (-not $RepoRoot) {
  $RepoRoot = Resolve-Path (Join-Path $PSScriptRoot '..\..\..\..\..')
}
if (-not $ApiPath) {
  $ApiPath = Resolve-Path (Join-Path $RepoRoot 'hr-peoplebudget-management\PeopleBudget.Management.API')
}
if (-not $AppPath) {
  $AppPath = Resolve-Path (Join-Path $RepoRoot 'hr-peoplebudget-management\PeopleBudget.Management.Application')
}

# Helper: converte path absoluto em path relativo ao RepoRoot, com separadores
# normalizados para '/'. Mantem o CSV portavel entre maquinas.
# Implementacao manual porque [System.IO.Path]::GetRelativePath nao existe em
# Windows PowerShell 5.1.
$script:RepoRootNormalized = (Resolve-Path $RepoRoot).Path.TrimEnd('\','/')
function Convert-ToRepoRelative([string]$absolutePath) {
  if ([string]::IsNullOrEmpty($absolutePath)) { return '' }
  $abs = $absolutePath.TrimEnd('\','/')
  if ($abs.StartsWith($script:RepoRootNormalized, [System.StringComparison]::OrdinalIgnoreCase)) {
    $rel = $abs.Substring($script:RepoRootNormalized.Length).TrimStart('\','/')
    return $rel -replace '\\', '/'
  }
  # Fallback: arquivo fora do repo-root. Mantem absoluto mas normaliza separadores.
  return $absolutePath -replace '\\', '/'
}

Write-Host "RepoRoot: $RepoRoot"
Write-Host "API:      $ApiPath"
Write-Host "APP:      $AppPath"

# 1) Handlers por Request (Application)
$handlerList = @()
Get-ChildItem -Path $AppPath -Recurse -Filter *.cs -File |
  ForEach-Object {
    try {
      $c = Get-Content $_.FullName -Raw
    } catch {
      return
    }
    $m = [regex]::Matches($c, 'IRequestHandler<\s*([\w\.]+)\s*(?:,\s*[\w\.<>,\s]+)?\s*>')
    foreach($mm in $m){
      $reqType = $mm.Groups[1].Value
      if($reqType){
        $handlerList += [PSCustomObject]@{
          Request=$reqType
          HandlerFile=(Convert-ToRepoRelative $_.FullName)
          Handler=(Split-Path $_.FullName -Leaf)
        }
      }
    }
  }
$handlerList = $handlerList | Sort-Object Request -Unique

# 2) Usos dos Requests nos Controllers (API)
$results = @()
Get-ChildItem -Path $ApiPath -Recurse -Filter *.cs -File |
  Where-Object { $_.FullName -match '\\Controllers\\' } |
  ForEach-Object {
    $ctrlFile = $_.FullName
    try { $content = Get-Content $ctrlFile -Raw } catch { return }
    foreach($h in $handlerList){
      if($content -match [regex]::Escape($h.Request)){
        # tentar capturar um atributo HTTP próximo do uso de Send
        $httpAttr = ([regex]::Match($content, '\[(HttpGet|HttpPost|HttpPut|HttpPatch|HttpDelete)[^\]]*\]')).Value
        $sendLine = ([regex]::Match($content, '\.Send\([^\)]*\)')).Value
        $results += [PSCustomObject]@{
          Controller = (Split-Path $ctrlFile -Leaf)
          Http       = $httpAttr
          Request    = $h.Request
          Handler    = $h.Handler
          ControllerFile = (Convert-ToRepoRelative $ctrlFile)
          HandlerFile    = $h.HandlerFile
          SendCall   = $sendLine
        }
      }
    }
  }

# 3) Exportar CSV
$csvPath = if([IO.Path]::IsPathRooted($OutCsv)) { $OutCsv } else { Join-Path (Split-Path -Parent $PSCommandPath) $OutCsv }
$results | Sort-Object Controller, Request -Unique | Export-Csv -NoTypeInformation $csvPath
Write-Host "OK: $($results.Count) items -> $csvPath"