# Crea Droplet.msi da Droplet.exe. Non serve installare nulla: usa Windows Installer e makecab, gia' inclusi in Windows.
# Si installa solo per l'utente, senza chiedere i permessi di amministratore, in %LOCALAPPDATA%\Programs\Droplet.
param([string]$Exe = "$PSScriptRoot\Droplet.exe", [string]$Out = "$PSScriptRoot\Droplet.msi", [string]$Version)
$ErrorActionPreference = 'Stop'
if (-not $Version) { $v = [Reflection.AssemblyName]::GetAssemblyName($Exe).Version; $Version = "$($v.Major).$($v.Minor).$($v.Build)" }
$upgrade = '{7C2C5B0E-3B0B-4C39-9E0C-6C1C9D0B5A41}' # sempre questo: e' cio' che fa riconoscere gli aggiornamenti
$product = "{$([guid]::NewGuid().ToString().ToUpper())}"; $package = "{$([guid]::NewGuid().ToString().ToUpper())}"

$tmp = Join-Path ([IO.Path]::GetTempPath()) ("droplet-msi-" + [guid]::NewGuid().ToString('N')); [void](New-Item -ItemType Directory $tmp)
Copy-Item $Exe "$tmp\DropletExe" # nel cab il file si chiama come la sua chiave
& "$env:WINDIR\System32\makecab.exe" /V0 /D CompressionType=LZX /D CompressionMemory=21 "$tmp\DropletExe" "$tmp\droplet.cab" | Out-Null
if ($LASTEXITCODE -ne 0) { throw 'makecab non riuscito' }

$wi = New-Object -ComObject WindowsInstaller.Installer
function Call($o, $name, $kind, $a) { $o.GetType().InvokeMember($name, $kind, $null, $o, $a) }
function Do-It($o, $name, $a) { Call $o $name 'InvokeMethod' $a }
if (Test-Path $Out) { Remove-Item $Out }
$db = Do-It $wi 'OpenDatabase' @($Out, 3)
function Sql([string]$q, $values, [string]$stream) {
  $view = Do-It $db 'OpenView' @($q)
  if ($null -ne $values) {
    $r = Do-It $wi 'CreateRecord' @([int]$values.Count)
    for ($i = 0; $i -lt $values.Count; $i++) {
      $x = $values[$i]; if ($null -eq $x) { continue }
      if ($x -is [IO.FileInfo]) { [void](Do-It $r 'SetStream' @([int]($i + 1), $x.FullName)) }
      elseif ($x -is [int]) { [void](Call $r 'IntegerData' 'SetProperty' @([int]($i + 1), $x)) }
      else { [void](Call $r 'StringData' 'SetProperty' @([int]($i + 1), [string]$x)) }
    }
    [void](Do-It $view 'Execute' @($r)); [void][Runtime.InteropServices.Marshal]::ReleaseComObject($r)
  } else { [void](Do-It $view 'Execute' @()) }
  [void](Do-It $view 'Close' @()); [void][Runtime.InteropServices.Marshal]::ReleaseComObject($view)
}
function Table([string]$name, [string]$columns, $rows) {
  Sql "CREATE TABLE ``$name`` ($columns)"
  foreach ($row in $rows) { Sql "INSERT INTO ``$name`` ($(([regex]::Matches(($columns -replace ' PRIMARY KEY.*', ''), '`\w+`') | % Value) -join ', ')) VALUES ($((@('?') * $row.Count) -join ', '))" $row }
}

Table 'Property' '`Property` CHAR(72) NOT NULL, `Value` LONGCHAR NOT NULL LOCALIZABLE PRIMARY KEY `Property`' @(
  @('ProductCode', $product), @('ProductName', 'Droplet'), @('ProductVersion', $Version), @('Manufacturer', 'paninogamer54'), @('ProductLanguage', '1040'), @('UpgradeCode', $upgrade),
  @('MSIINSTALLPERUSER', '1'), @('ALLUSERS', '2'), @('ARPPRODUCTICON', 'Droplet.ico'), @('ARPNOMODIFY', '1'), @('ARPNOREPAIR', '1'), @('ARPURLINFOABOUT', 'https://github.com/paninogamer54/Droplet'),
  @('SecureCustomProperties', 'VECCHIA;NUOVA'), @('MSIRESTARTMANAGERCONTROL', 'Disable'), @('MSIFASTINSTALL', '3')) # 3 = niente punto di ripristino di Windows: per un solo file faceva aspettare un minuto
Table 'Directory' '`Directory` CHAR(72) NOT NULL, `Directory_Parent` CHAR(72), `DefaultDir` CHAR(255) NOT NULL LOCALIZABLE PRIMARY KEY `Directory`' @(
  @('TARGETDIR', $null, 'SourceDir'), @('LocalAppDataFolder', 'TARGETDIR', '.'), @('Programmi', 'LocalAppDataFolder', 'Programs'), @('INSTALLDIR', 'Programmi', 'Droplet'), @('ProgramMenuFolder', 'TARGETDIR', '.'))
Table 'Component' '`Component` CHAR(72) NOT NULL, `ComponentId` CHAR(38), `Directory_` CHAR(72) NOT NULL, `Attributes` SHORT NOT NULL, `Condition` CHAR(255), `KeyPath` CHAR(72) PRIMARY KEY `Component`' @(
  , @('Programma', '{B5B3E6B0-0E0A-4B0D-8B53-2E0F1B7B7E11}', 'INSTALLDIR', 260, $null, 'Segno')) # 256 = 64 bit, 4 = la chiave e' nel registro
Table 'Feature' '`Feature` CHAR(38) NOT NULL, `Feature_Parent` CHAR(38), `Title` CHAR(64) LOCALIZABLE, `Description` CHAR(255) LOCALIZABLE, `Display` SHORT, `Level` SHORT NOT NULL, `Directory_` CHAR(72), `Attributes` SHORT NOT NULL PRIMARY KEY `Feature`' @(
  , @('Tutto', $null, 'Droplet', $null, 1, 1, 'INSTALLDIR', 0))
Table 'FeatureComponents' '`Feature_` CHAR(38) NOT NULL, `Component_` CHAR(72) NOT NULL PRIMARY KEY `Feature_`, `Component_`' @(, @('Tutto', 'Programma'))
Table 'File' '`File` CHAR(72) NOT NULL, `Component_` CHAR(72) NOT NULL, `FileName` CHAR(255) NOT NULL LOCALIZABLE, `FileSize` LONG NOT NULL, `Version` CHAR(72), `Language` CHAR(20), `Attributes` SHORT, `Sequence` SHORT NOT NULL PRIMARY KEY `File`' @(
  , @('DropletExe', 'Programma', 'Droplet.exe', [int](Get-Item $Exe).Length, [Diagnostics.FileVersionInfo]::GetVersionInfo($Exe).FileVersion, '0', 512, 1))
Table 'Media' '`DiskId` SHORT NOT NULL, `LastSequence` SHORT NOT NULL, `DiskPrompt` CHAR(64) LOCALIZABLE, `Cabinet` CHAR(255), `VolumeLabel` CHAR(32), `Source` CHAR(72) PRIMARY KEY `DiskId`' @(, @(1, 1, $null, '#droplet.cab', $null, $null))
Table 'Registry' '`Registry` CHAR(72) NOT NULL, `Root` SHORT NOT NULL, `Key` CHAR(255) NOT NULL LOCALIZABLE, `Name` CHAR(255) LOCALIZABLE, `Value` LONGCHAR LOCALIZABLE, `Component_` CHAR(72) NOT NULL PRIMARY KEY `Registry`' @(, @('Segno', 1, 'Software\Droplet', 'Cartella', '[INSTALLDIR]', 'Programma'))
Table 'RemoveFile' '`FileKey` CHAR(72) NOT NULL, `Component_` CHAR(72) NOT NULL, `FileName` CHAR(255) LOCALIZABLE, `DirProperty` CHAR(72) NOT NULL, `InstallMode` SHORT NOT NULL PRIMARY KEY `FileKey`' @(, @('Cartella', 'Programma', $null, 'INSTALLDIR', 2)) # solo se e' vuota
Table 'Icon' '`Name` CHAR(72) NOT NULL, `Data` OBJECT NOT NULL PRIMARY KEY `Name`' @(, @('Droplet.ico', (Get-Item "$PSScriptRoot\Droplet.ico")))
Table 'Shortcut' '`Shortcut` CHAR(72) NOT NULL, `Directory_` CHAR(72) NOT NULL, `Name` CHAR(128) NOT NULL LOCALIZABLE, `Component_` CHAR(72) NOT NULL, `Target` CHAR(72) NOT NULL, `Arguments` CHAR(255), `Description` CHAR(255) LOCALIZABLE, `Hotkey` SHORT, `Icon_` CHAR(72), `IconIndex` SHORT, `ShowCmd` SHORT, `WkDir` CHAR(72) PRIMARY KEY `Shortcut`' @(
  , @('Menu', 'ProgramMenuFolder', 'Droplet', 'Programma', '[INSTALLDIR]Droplet.exe', $null, 'Una notch per Windows', $null, 'Droplet.ico', 0, 1, 'INSTALLDIR'))
Table 'Upgrade' '`UpgradeCode` CHAR(38) NOT NULL, `VersionMin` CHAR(20), `VersionMax` CHAR(20), `Language` CHAR(255), `Attributes` LONG NOT NULL, `Remove` CHAR(255), `ActionProperty` CHAR(72) NOT NULL PRIMARY KEY `UpgradeCode`, `VersionMin`, `VersionMax`, `Language`, `Attributes`' @(
  @($upgrade, '0.0.0', $Version, $null, 513, $null, 'VECCHIA'), # anche la stessa versione: reinstallare funziona sempre
  @($upgrade, $Version, $null, $null, 2, $null, 'NUOVA'))
Table 'LaunchCondition' '`Condition` CHAR(255) NOT NULL, `Description` CHAR(255) NOT NULL LOCALIZABLE PRIMARY KEY `Condition`' @(
  @('NOT NUOVA', [string]"Hai gi$([char]0xE0) una versione pi$([char]0xF9) recente di Droplet."), @('VersionNT64', 'Droplet richiede Windows a 64 bit.'))
# 18 = esegue il file installato; +64 non si ferma se fallisce; 210 = parte e l'installer finisce senza aspettarlo
Table 'CustomAction' '`Action` CHAR(72) NOT NULL, `Type` SHORT NOT NULL, `Source` CHAR(72), `Target` CHAR(255), `ExtendedType` LONG PRIMARY KEY `Action`' @(
  @('Chiudi', 82, 'DropletExe', '--chiudi', $null), @('Dimentica', 82, 'DropletExe', '--disinstalla', $null), @('Apri', 210, 'DropletExe', $null, $null))
$seq = '`Action` CHAR(72) NOT NULL, `Condition` CHAR(255), `Sequence` SHORT PRIMARY KEY `Action`'
Table 'InstallExecuteSequence' $seq @(
  @('FindRelatedProducts', $null, 25), @('LaunchConditions', $null, 100), @('ValidateProductID', $null, 700), @('CostInitialize', $null, 800), @('FileCost', $null, 900), @('CostFinalize', $null, 1000),
  @('Chiudi', 'VECCHIA OR (REMOVE="ALL" AND UPGRADINGPRODUCTCODE)', 1390), # prima del controllo dei file in uso, che altrimenti dura 40 secondi
  @('InstallValidate', $null, 1400),
  @('RemoveExistingProducts', $null, 1450), @('InstallInitialize', $null, 1500),
  @('Dimentica', 'REMOVE="ALL" AND NOT UPGRADINGPRODUCTCODE', 1520),
  @('ProcessComponents', $null, 1600), @('UnpublishFeatures', $null, 1800), @('RemoveRegistryValues', $null, 2600), @('RemoveShortcuts', $null, 3200), @('RemoveFiles', $null, 3500), @('InstallFiles', $null, 4000), @('CreateShortcuts', $null, 4500), @('WriteRegistryValues', $null, 5000),
  @('RegisterUser', $null, 6000), @('RegisterProduct', $null, 6100), @('PublishFeatures', $null, 6300), @('PublishProduct', $null, 6400), @('InstallFinalize', $null, 6600), @('Apri', 'NOT Installed AND NOT (REMOVE="ALL") AND UILevel > 2', 6700))
Table 'InstallUISequence' $seq @(
  @('FindRelatedProducts', $null, 25), @('LaunchConditions', $null, 100), @('ValidateProductID', $null, 700), @('CostInitialize', $null, 800), @('FileCost', $null, 900), @('CostFinalize', $null, 1000), @('ExecuteAction', $null, 1300))
Sql 'INSERT INTO `_Streams` (`Name`, `Data`) VALUES (?, ?)' @('droplet.cab', (Get-Item "$tmp\droplet.cab"))

$sum = Call $db 'SummaryInformation' 'GetProperty' @(20)
foreach ($p in @(@(1, 1252), @(2, 'Installer di Droplet'), @(3, 'Droplet'), @(4, 'paninogamer54'), @(5, 'Installer'), @(6, "Droplet $Version"), @(7, 'x64;1040'), @(9, $package), @(14, 500), @(15, 10), @(18, 'installer.ps1'), @(19, 2))) { [void](Call $sum 'Property' 'SetProperty' $p) } # 10 = compresso e senza permessi di amministratore
[void](Do-It $sum 'Persist' @()); [void](Do-It $db 'Commit' @())
foreach ($o in $sum, $db, $wi) { [void][Runtime.InteropServices.Marshal]::ReleaseComObject($o) }
[GC]::Collect(); [GC]::WaitForPendingFinalizers()
foreach ($f in 'DropletExe', 'droplet.cab') { Remove-Item "$tmp\$f" }; Remove-Item $tmp
"$Out  $Version  $([math]::Round((Get-Item $Out).Length / 1KB)) KB"
