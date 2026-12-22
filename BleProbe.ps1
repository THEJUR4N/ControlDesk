[Console]::OutputEncoding=[System.Text.UTF8Encoding]::new($false)
$ErrorActionPreference='Stop'
try {
Add-Type -AssemblyName System.Runtime.WindowsRuntime
$null=[Windows.Devices.Bluetooth.BluetoothLEDevice,Windows.Devices.Bluetooth,ContentType=WindowsRuntime]
$null=[Windows.Devices.Enumeration.DeviceInformation,Windows.Devices.Enumeration,ContentType=WindowsRuntime]
$null=[Windows.Devices.Enumeration.DeviceInformationCollection,Windows.Devices.Enumeration,ContentType=WindowsRuntime]
$null=[Windows.Devices.Enumeration.DeviceInformationKind,Windows.Devices.Enumeration,ContentType=WindowsRuntime]
$m=[System.WindowsRuntimeSystemExtensions].GetMethods() | Where-Object {$_.Name -eq 'AsTask' -and $_.IsGenericMethodDefinition -and $_.GetParameters().Length -eq 1 -and $_.GetParameters()[0].ParameterType.Name -eq 'IAsyncOperation`1'} | Select-Object -First 1
function Await($op,[Type]$type) {
  $t=$m.MakeGenericMethod($type).Invoke($null,@($op))
  if (!$t.Wait(3700)) {throw 'Tiempo de espera de Windows agotado.'}
  return ,$t.Result
}
$filter=[Windows.Devices.Bluetooth.BluetoothLEDevice]::GetDeviceSelectorFromConnectionStatus('Connected')
$list=Await ([Windows.Devices.Enumeration.DeviceInformation]::FindAllAsync($filter,[string[]]@(),[Windows.Devices.Enumeration.DeviceInformationKind]::AssociationEndpoint)) ([Windows.Devices.Enumeration.DeviceInformationCollection])
$targets=@($list | Where-Object { $_.Name -match '(?i)Xbox.*(Controller|mando|control)|(?:mando|control).*Xbox' -and $_.Pairing.IsPaired })
if ($targets.Count -ne 1) {
   if($targets.Count -eq 0){'NONE|No se encontró un mando Xbox emparejado y conectado por Bluetooth LE.'}
   else {'AMBIGUOUS|Varios mandos Xbox BLE conectados. Apaga los otros antes de medir.'}
   exit
}
$d=Await ([Windows.Devices.Bluetooth.BluetoothLEDevice]::FromIdAsync($targets[0].Id)) ([Windows.Devices.Bluetooth.BluetoothLEDevice])
if ($null -eq $d) {'UNAVAILABLE|Windows no dio acceso al dispositivo.'; exit}
try {
  if ($d.ConnectionStatus.ToString() -ne 'Connected') {'NONE|El enlace BLE dejó de estar conectado.'; exit}
  $p=$d.GetConnectionParameters()
  if ($p.ConnectionInterval -lt 6 -or $p.ConnectionInterval -gt 3200) {'UNAVAILABLE|Windows no informó parámetros válidos.'; exit}
  $name=[Convert]::ToBase64String([Text.Encoding]::UTF8.GetBytes($targets[0].Name))
  'OK|{0}|{1}|{2}|{3}' -f [int]$p.ConnectionInterval,[int]$p.ConnectionLatency,[int]$p.LinkTimeout,$name
} finally { if($d -is [IDisposable]) { $d.Dispose() } }
} catch {
'UNAVAILABLE|Windows no expuso los parámetros BLE en esta sesión.'
}

