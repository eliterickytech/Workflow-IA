param(
  [string]$CsvPath,
  [string]$DetailsPath,
  [string]$RepoRoot
)

# Defaults relativos ao $PSScriptRoot (script vive em .ai/stack/management/tools/,
# CSV e MD vivem em ..\instructions\, RepoRoot e 5 niveis acima).
if (-not $RepoRoot) {
  $RepoRoot = Resolve-Path (Join-Path $PSScriptRoot '..\..\..\..\..')
}
if (-not $CsvPath) {
  $CsvPath = Join-Path $PSScriptRoot '..\instructions\handlers-map.csv'
}
if (-not $DetailsPath) {
  $DetailsPath = Join-Path $PSScriptRoot '..\instructions\handlers-details.md'
}

# Helper: resolve um path do CSV (que pode estar relativo ao RepoRoot) em absoluto.
function Resolve-HandlerPath([string]$pathFromCsv) {
  if ([string]::IsNullOrEmpty($pathFromCsv)) { return $null }
  if ([System.IO.Path]::IsPathRooted($pathFromCsv)) { return $pathFromCsv }
  return Join-Path $RepoRoot $pathFromCsv
}

function Get-HttpVerb([string]$http){ if($http -match '\[(Http\w+)'){ return ($matches[1].Substring(4)).ToUpper() } return 'GET' }
function EscapeRegex([string]$s){ return [Regex]::Escape($s) }

function ExtractPersistence([string]$code){
  $repos = @()
  $calls = @()
  foreach($m in [regex]::Matches($code, '(\b[\w\.]+Repository)')){ $name=$m.Groups[1].Value; if(-not $repos.Contains($name)){ $repos+=$name } }
  foreach($m in [regex]::Matches($code, '(\b[\w\.]+Repository)\.(\w+)\s*\(')){
    $calls += ($m.Groups[1].Value + '.' + $m.Groups[2].Value)
  }
  $reposStr = if($repos){ ($repos | Sort-Object -Unique) -join ', ' } else { '—' }
  $callsStr = if($calls){ ($calls | Sort-Object -Unique) -join '; ' } else { '—' }
  return @{ Repos=$reposStr; Calls=$callsStr }
}

function ExtractMessaging([string]$code){
  $uses = @()
  $topics = @()
  foreach($m in [regex]::Matches($code, '(Publish|PublishAsync|Enqueue|Send|SendAsync)\s*\(')){
    $uses += $m.Groups[1].Value
  }
  # procurar nomes de tópico em strings literais próximas
  foreach($m in [regex]::Matches($code, 'topic\s*=\s*"([\w\.-]+)"', 'IgnoreCase')){ $topics += $m.Groups[1].Value }
  foreach($m in [regex]::Matches($code, '"([a-z0-9][\w\.-]+)"\s*[,\)]\s*\)\s*;?', 'IgnoreCase')){ $lit=$m.Groups[1].Value; if($lit -match '\.' -and $lit.Length -le 64){ $topics += $lit } }
  $svc = @()
  foreach($m in [regex]::Matches($code, '(Google|PubSub|Publisher|IMessage|IRabbit|Rabbit)', 'IgnoreCase')){ $svc += $m.Groups[1].Value }
  $usesStr = if($uses){ ($uses | Sort-Object -Unique) -join ', ' } else { '' }
  $topicsStr = if($topics){ ($topics | Sort-Object -Unique) -join ', ' } else { '' }
  $svcStr = if($svc){ ($svc | Sort-Object -Unique) -join ', ' } else { '' }
  return @{ Uses=$usesStr; Topics=$topicsStr; Services=$svcStr }
}

if(-not (Test-Path $CsvPath)){ throw "CSV não encontrado: $CsvPath" }
if(-not (Test-Path $DetailsPath)){ throw "MD não encontrado: $DetailsPath" }

$csv = Import-Csv $CsvPath
$md = Get-Content $DetailsPath -Raw
$updated = $md

$processed = 0
foreach($row in $csv){
  $handlerFile = Resolve-HandlerPath $row.HandlerFile
  if(-not (Test-Path $handlerFile)){ continue }
  $code = Get-Content $handlerFile -Raw
  $verb = Get-HttpVerb $row.Http
  $req = $row.Request
  $handler = $row.Handler
  $headingPattern = "^###\s+HTTP\s+\w+\s+" + (EscapeRegex $req) + "\s+->\s+" + (EscapeRegex $handler) + "\s*$"
  $headingMatch = [regex]::Matches($updated, $headingPattern, 'Multiline')
  if($headingMatch.Count -eq 0){ continue }
  $p = ExtractPersistence $code
  $m = ExtractMessaging $code
  $persistLine = "- Persistência: Repos: $($p.Repos); Chamadas: $($p.Calls)."
  $msgLine = if([string]::IsNullOrWhiteSpace($m.Uses) -and [string]::IsNullOrWhiteSpace($m.Services)){
    "- Mensageria: Não utiliza mensageria (detectado)."
  } else {
    $topicsTxt = if([string]::IsNullOrWhiteSpace($m.Topics)) { 'tópicos não detectados (verificar no options/constantes).' } else { "tópicos: $($m.Topics)" }
    "- Mensageria: Usa $($m.Services) ($($m.Uses)); $topicsTxt"
  }
  # substituir as linhas dentro do bloco deste heading
  # localizar bloco até próxima linha que inicia com ###
  $start = $headingMatch[0].Index
  $rest = $updated.Substring($start)
  $nlIdx = $rest.IndexOf("`n### ")
  $blockLen = if($nlIdx -gt 0){ $nlIdx } else { $rest.Length }
  $block = $rest.Substring(0, $blockLen)
  $block2 = $block -replace "(?m)^-\s+Persistência:.*$", [Regex]::Escape($persistLine).Replace('\\','\')
  $block2 = $block2 -replace "(?m)^-\s+Mensageria:.*$", [Regex]::Escape($msgLine).Replace('\\','\')
  if($block2 -ne $block){
    $updated = $updated.Substring(0,$start) + $block2 + $rest.Substring($blockLen)
    $processed++
  }
}

$backup = "$DetailsPath.bak"
$updated | Out-File $DetailsPath -Encoding UTF8
Write-Host "Handlers enriquecidos: $processed; arquivo atualizado: $DetailsPath"