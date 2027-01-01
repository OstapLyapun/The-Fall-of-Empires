param([ValidateSet('all','game','session')][string]$Suite='all')
$ErrorActionPreference='Stop'
$compiler="$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
$root=Split-Path $PSScriptRoot
$baseFiles=@('Valley','TerrainPlan','Session')
$groups=[ordered]@{
    game=@('SettlementTests','DefenseTests','RealmTests','TechTests','DiplomacyTests','BronzeTests','BotTests','HarbourTests')
    session=@('Verify','SessionTests')
}
Push-Location $root
try {
    foreach($group in $groups.Keys){
        if($Suite -ne 'all' -and $Suite -ne $group){continue}
        $names=if($group -eq 'game'){'Settlement','Realm','Progression','Landforms'}else{'LocalHost'}
        $files=($baseFiles+$names) | ForEach-Object {"Assets\FoE\Runtime\$_.cs"}
        foreach($name in $groups[$group]){
            $out=Join-Path ([IO.Path]::GetTempPath()) ("FoE-"+[guid]::NewGuid()+".exe")
            try {
                & $compiler /nologo /optimize+ "/out:$out" @files "Tests\$name.cs"
                if($LASTEXITCODE){throw "$name compilation failed"}
                $report=& $out
                if($LASTEXITCODE){$report;throw "$name failed"}
                "PASS $name"
            } finally {
                if(Test-Path -LiteralPath $out){Remove-Item -LiteralPath $out}
            }
        }
    }
} finally {Pop-Location}
