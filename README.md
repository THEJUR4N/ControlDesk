# ControlDesk

Diagnóstico local de mandos XInput y teclados compatibles en Windows.

## Funciones

- Seguimiento de desconexiones y duración de consultas XInput; reintentos y ajuste adaptativo de la cadencia del observador.
- Estudio de centro y recorrido de los sticks, vista de zona muerta y comparación guiada Bluetooth/USB.
- Consulta opcional de parámetros Bluetooth LE que Windows expone; prueba explícita de teclado basada en eventos, sin almacenar los códigos de teclas.
- Apariencia personalizable; exportación de eventos a CSV local.

## Compilar y usar

Windows con .NET Framework 4.x, Windows Forms y PowerShell. No requiere descargar bibliotecas de terceros. En PowerShell, desde el directorio del proyecto, ejecuta:

```powershell
.uild.ps1
.in\ControlDesk.exe
```

Prueba del modelo de datos y sondeo sintético:

```powershell
$p=Start-Process .in\ControlDesk.exe -ArgumentList '--self-test' -WindowStyle Hidden -PassThru -Wait
$p.ExitCode
```

El código 0 indica que pasó la prueba. El último paso consulta XInput en modo lectura; no aplica cambios al mando. Hay también pruebas de interfaz (`--text-ui-test`, `--table-frame-test`).

## Límites y privacidad

La duración de XInput no equivale a la latencia total de un juego. El ajuste adaptativo cambia solo la cadencia de la aplicación, no el firmware, los parámetros de radio ni el sistema de seguridad. La lectura BLE depende de las capacidades de Windows y el transporte que declare el usuario. Los registros se escriben localmente en `%LOCALAPPDATA%/ControlDesk/Registros`; no incluyas registros personales al abrir incidencias. Las pruebas de teclado requieren que el usuario las inicie y no almacenan el contenido escrito. No se garantiza compatibilidad con todo mando, modo o dispositivo.

## Autoría y terceros

Concepto, dirección del proyecto, requisitos, decisiones de diseño y validación de uso: **JUR4N**. Código desarrollado con asistencia de IA mediante ChatGPT. Proyecto personal independiente: no afiliado, patrocinado ni aprobado por OpenAI, Microsoft, Sony, Xbox ni Epic Games. Los nombres de plataformas y dispositivos identifican únicamente compatibilidad. Los componentes del sistema operativo se usan por sus interfaces públicas y no se redistribuyen. No se incluye ningún logo de terceros ni se otorga una licencia de reutilización del código por defecto.
