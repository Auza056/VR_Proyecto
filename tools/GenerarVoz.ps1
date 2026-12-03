# Genera la voz del tutorial guiado y del cierre del caso con una voz en español instalada en Windows (SAPI).
# Uso (desde la raíz del proyecto):  powershell -ExecutionPolicy Bypass -File tools\GenerarVoz.ps1
# Si no hay ninguna voz en español: Configuración > Hora e idioma > Voz > Agregar voces (por ejemplo, Español).
# Después abre Unity y ejecuta Hospital VR > Configurar didáctica (fase 2) para enlazar los clips.
Add-Type -AssemblyName System.Speech
$voz = New-Object System.Speech.Synthesis.SpeechSynthesizer
$espanol = $voz.GetInstalledVoices() | Where-Object { $_.Enabled -and $_.VoiceInfo.Culture.TwoLetterISOLanguageName -eq 'es' } | Select-Object -First 1
if (-not $espanol) { Write-Error 'No hay ninguna voz en español instalada. No se generó nada.'; exit 1 }
$voz.SelectVoice($espanol.VoiceInfo.Name)
$voz.Rate = -1
$carpeta = Join-Path $PSScriptRoot '..\Assets\VR\Learning\Tutorial\Voz'
New-Item -ItemType Directory -Force $carpeta | Out-Null

$textos = [ordered]@{
  'paso1'  = 'Primero, mira a tu alrededor. Si no es seguro, no te acerques: tu seguridad es lo primero.'
  'paso2'  = 'Háblale fuerte y dale dos toques suaves en los hombros. ¿Responde?'
  'paso3'  = 'Mira su pecho. ¿Sube y baja con normalidad? Si no, hay que actuar ya.'
  'paso4'  = 'Pide ayuda en voz alta o por teléfono. Cuanto antes llegue, mejor.'
  'paso5'  = 'Coloca las manos en el centro del pecho, con los brazos rectos y los hombros encima.'
  'paso6'  = 'Ahora comprime fuerte y rápido, siguiendo el ritmo. Deja que el pecho suba del todo.'
  'paso7'  = 'No pares. Sigue hasta que llegue la ayuda. Si te cansas, cambia con otra persona.'
  'paso8'  = '¡Ahora te toca a ti! ¿Quieres probarlo?'
  'cierre' = '¡Llegó la ambulancia! Tu ayuda le dio más posibilidades. Lo hiciste bien.'
}
foreach ($nombre in $textos.Keys) {
  $archivo = Join-Path $carpeta "$nombre.wav"
  $voz.SetOutputToWaveFile($archivo)
  $voz.Speak($textos[$nombre])
  Write-Host "Generado $archivo"
}
$voz.Dispose()
