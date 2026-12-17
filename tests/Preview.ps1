$ErrorActionPreference = "Stop"
Add-Type -AssemblyName System.Windows.Forms
$type = [Reflection.Assembly]::LoadFrom((Resolve-Path "$PSScriptRoot\..\MatePC-1.0-RC1.exe").Path).GetType("App")
function Read-AppField($form, $name) {
    $type.GetField($name, "NonPublic,Instance").GetValue($form)
}
function Invoke-AppButton($form) {
    $button = Read-AppField $form start
    $button.GetType().GetMethod("OnClick", [Reflection.BindingFlags]"NonPublic,Instance").Invoke($button, @([EventArgs]::Empty))
}
function Wait-AppEvents {
    for ($i=0; $i -lt 60; $i++) {
        [Windows.Forms.Application]::DoEvents()
        Start-Sleep -Milliseconds 15
    }
}
$pc = [Activator]::CreateInstance($type,$true)
$laptop = [Activator]::CreateInstance($type,$true)
try {
    $null = $pc.Handle
    $null = $laptop.Handle
    (Read-AppField $pc discoveryToggle).Checked = $false
    (Read-AppField $laptop discoveryToggle).Checked = $false
    (Read-AppField $pc role).SelectedIndex = 0
    (Read-AppField $pc remember).Checked = $false
    (Read-AppField $pc address).Text = "127.0.0.1"
    (Read-AppField $laptop role).SelectedIndex = 1
    (Read-AppField $laptop remember).Checked = $false
    (Read-AppField $laptop address).Text = "127.0.0.1"
    (Read-AppField $laptop secret).Text = (Read-AppField $pc secret).Text
    Invoke-AppButton $pc
    if (!(Read-AppField $pc active)) { throw (Read-AppField $pc status).Text }
    Invoke-AppButton $laptop
    $type.GetField("position","NonPublic,Instance").SetValue($pc,123)
    for ($wait = 0; $wait -lt 15 -and (Read-AppField $laptop position) -ne 123; $wait++) { Wait-AppEvents }
    if ((Read-AppField $laptop position) -ne 123) { throw (Read-AppField $laptop status).Text }
    Invoke-AppButton $pc
    Wait-AppEvents
    if ((Read-AppField $pc active) -or (Read-AppField $laptop active)) { throw "Still connected" }
    Write-Output "OK preview forms, sync and disconnect"
    (Read-AppField $pc audio).Checked = $true
    Invoke-AppButton $pc
    if ((Read-AppField $pc active) -or (Read-AppField $pc status).Text -notlike "*dos equipos*") { throw "Loopback audio guard failed" }
    Write-Output "OK same-PC audio blocked"
} finally {
    $pc.Dispose()
    $laptop.Dispose()
}













