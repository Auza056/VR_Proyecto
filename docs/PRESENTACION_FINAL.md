# Presentación final — revisión y checklist

Escena: `Assets/Scenes/HospitalWard.unity` (única en el build). Revisión del 15 de noviembre de 2026.

## Qué se corrigió en esta revisión

| Problema detectado | Cambio |
|---|---|
| El jugador quedaba ~1.65 m más alto con el Rift y había que agacharse para la RCP, hasta perder los Touch | `PlayerHeightCalibrator` solicita espacio de suelo y quita el desplazamiento fijo del `Camera Offset`. Ajuste manual ±5 cm y ALTURA REAL |
| Cortes de compresión al superponer las manos frente a los sensores | El detector tolera pérdidas de seguimiento de hasta 0.2 s (`trackingGraceTime`) |
| Cada participante aparecía donde estuviera en su sala real | Recentrado automático al detectar el visor, botón CENTRAR VISTA y recentrado al confirmar REINICIAR RECORRIDO |
| Demasiadas interfaces | Portada + un único menú con pestañas. Se eliminaron el letrero de pulso (ahora en la pantalla RCP) y los carteles flotantes del pasillo |
| No había menú principal | Portada: COMENZAR RECORRIDO, PRÁCTICA LIBRE, CÓMO SE JUEGA, altura, CENTRAR VISTA y SALIR |
| Aspecto plano y poco legible | Paneles redondeados opacos con borde, tipografía Inter en todos los paneles, botones con estados de color |
| Bordes y texto dentados en el visor | MSAA 4x. HDR activado solo para el bloom y el tonemapping del postprocesado (búfer de 32 bits, el más ligero) |
| Sala plana, sin sombras ni profundidad | Sombras suaves en la luz principal (18 m), SSAO moderado, Volume global (tonemapping Neutral, bloom suave, color), ambiente en degradado y una sonda de reflejos cocida. Sin lightmaps. Textos con acentos y signos en una fuente estática (nada se genera al ejecutar) |
| Posible parpadeo entre capas de los paneles | Plano cercano de la cámara de 0.01 a 0.05 m y lejano de 1000 a 120 m |
| Botones sin respuesta táctil | Vibración breve en el Touch que pulsa (`RcpTouchButton.hapticAmplitude`) |
| Sin visor no se podía usar | `DesktopSimulatorGate` estaba desactivado. Ahora activa el simulador de escritorio solo si a los 3 s no hay visor |

Verificado en el Editor: Edit Mode **21/21**, Play Mode **18/18**, consola sin errores ni advertencias, 0 scripts faltantes, 0 botones sin manos asignadas. Arranque comprobado en Play: portada visible, simulador activado sin visor y recentrado correcto.

## Fase 2 didáctica (diciembre 2026)

| Función | Qué hace |
|---|---|
| Pecho que se hunde | El pecho del paciente baja hasta unos 4-5 cm al comprimir: sigue al mando en la práctica y a las manos fantasma en el tutorial. Efecto visual; el recorrido del mando no es profundidad real y la zona de detección no se mueve |
| "Empuja un poco más hondo" | Aviso amable en la pantalla RCP si las últimas 5 compresiones fueron cortas (mediana del recorrido del mando por debajo de 4,5 cm). Se apaga al empujar más. No afecta a los resultados y no aparece en el reto sin ayudas |
| Cierre del caso | Al terminar con normalidad una práctica (no el reto ni un intento interrumpido): "¡Llegó la ambulancia! Tu ayuda le dio más posibilidades. Lo hiciste bien." Los resultados siguen visibles |
| Voz del tutorial | Un clip por paso y uno de cierre, sin costo en el visor. Se pausa con PAUSA y se corta al cambiar de paso. **Pendiente:** esta máquina no tenía voz en español, así que no hay clips; el tutorial funciona en silencio. Para añadirlos: instalar una voz en español en Windows, `tools/GenerarVoz.ps1` y `Hospital VR > Configurar didáctica (fase 2)` |

Verificado en el Editor: Edit Mode **30/30**, Play Mode **18/18**, consola limpia. Pendiente en el Rift: que el hundimiento del pecho y el aviso de profundidad se vean bien al comprimir con los Touch, y ajustar el umbral del aviso (`RcpPanelView.pushThreshold`) si resulta muy sensible o muy poco.

## Antes del día de la presentación (pendiente, requiere el Rift)

1. **Build listo.** Windows 64, solo HospitalWard, generado el 15/11/2026 con todos estos cambios. Descárgalo de [Releases](https://github.com/Auza056/VR_Proyecto/releases) (`HospitalVR_RCP_Windows.zip`), descomprime toda la carpeta y abre `VR_Proyecto.exe` con el software del Rift abierto y OpenXR activo.
2. **Probar con Rift y Touch físicos:**
   - Al ponerte el visor apareces frente al menú, a tu altura real.
   - Llegas al tórax de la camilla **de pie**, sin agacharte.
   - Las compresiones se cuentan sin cortes. El indicador de seguimiento perdido debe quedar en ~0 s.
   - El texto de la portada y de los resultados se lee bien.
   - La vibración al tocar botones resulta cómoda.
3. **Sensores del Rift:** colócalos a la altura de la cabeza o por encima, apuntando hacia la zona de la camilla. Si un sensor queda bajo, las manos lo tapan durante las compresiones.
4. Si la camilla queda muy alta o muy baja para alguien, usa SUBIR/BAJAR en la portada.

## Guion sugerido (5–7 min)

1. Portada: explicar el objetivo y abrir CÓMO SE JUEGA.
2. AJUSTES → DEMO · 30 s.
3. **TUTORIAL GUIADO** (botón de la portada, poco más de un minuto): modo espectador. Dos manos fantasma demuestran los ocho pasos (seguridad, respuesta, respiración, pedir ayuda, colocar las manos, comprimir, no parar y «¡Ahora tú!») mientras el participante solo mira, sin mover nada. El panel muestra cada paso con su «¿Por qué?», y se puede PAUSAR, pasar al SIGUIENTE o SALIR en cualquier momento. Al final elige PRACTICAR AHORA o volver al menú. Mientras comprime, el pecho del paciente se hunde al ritmo de las manos.
4. COMENZAR RECORRIDO → manual → INICIAR CASO → reconocer en la recepción → teléfono.
5. Práctica guiada de 30 s en la camilla, con el pulso visible en la esquina de la pantalla RCP. El pecho se hunde con tus manos y, si empujas poco, la pantalla sugiere empujar un poco más hondo. Al terminar aparece el cierre del caso.
6. INICIAR RETO (sin ayudas) → RESULTADOS para comparar.
7. REINICIAR RECORRIDO (tocar dos veces) para el siguiente participante: vuelve a la portada, recentrado y con la altura restablecida.

> Si hay poco tiempo, el tutorial guiado sustituye al manual y al caso del paso 4: el participante ve el procedimiento completo y pasa directo a PRACTICAR AHORA.

## Plan B

- **Si el Rift falla:** abre el ejecutable o el Editor sin visor. A los 3 s se activa el simulador de escritorio (controles en el README).
- **Si alguien queda desorientado:** CENTRAR VISTA en la portada o en Ajustes.

## Mejoras opcionales (no necesarias para presentar)

- Narración o audio guía en el recorrido fuera del tutorial (la del tutorial ya está preparada, falta generar los clips).
- Fundido al iniciar y al reiniciar.
- Pruebas automáticas específicas para la calibración de altura y el recentrado (hoy se verifican a mano en Play).
- Unificar también la fuente de los letreros del pasillo y de los nombres de pacientes (siguen en Liberation Sans).
