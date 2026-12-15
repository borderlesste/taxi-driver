# Taxi-Driver (nombre provisional)

App Android para **aprender a manejar** con una simulación 3D en español e inglés. Puedes conducir un auto automático, un auto manual o una moto de 125 cc en una ciudad con semáforos, señales, rotonda, tráfico y peatones. El curso incluye 12 lecciones en auto y 11 en moto, ya que la moto omite la marcha atrás. El examen final forma parte del curso y otorga un certificado de práctica. Se aprueba con 80 puntos sobre 100.

El proyecto usa **Unity 6.3 LTS** (6000.3.27f2) con URP. La ciudad, la simulación y las pantallas se construyen en `Assets/TaxiDriver/Scripts`. Los dos coches del jugador se importan desde glTF.

## Probar la conducción

- En **Inicio**, elige automático o manual y abre **Garaje 3D**. Desliza para girar la cámara. El **Marea GT** naranja tiene propulsión trasera. El **Car Concept** amarillo conserva la tracción delantera. La carrocería se guarda sin cambiar el progreso por transmisión.
- Toca **Conducir** en el garaje o **Conducción libre** en Inicio. Sales a la avenida con hasta 20 coches, cruces regulados y peatones. Las advertencias te ayudan a practicar sin cambiar las notas, las estrellas ni los desbloqueos del curso.
- En conducción libre, toca un auto o peatón en la calle, o abre **Seguir** bajo el minimapa y elige **Auto** o **Peatón**. El punto azul identifica a la persona o el vehículo. El verde marca el destino cuando queda dentro del mapa. Al llegar, el panel muestra **Estacionado** o **Llegó**. Puedes esperar su siguiente viaje o tocar **Soltar**. La dirección y los pedales siguen bajo tu control.
- Toca **Arrancar**. En automático, selecciona **D** y usa el freno para contener el avance al ralentí. En manual y moto, mantén el embrague, sube a primera y suéltalo mientras das gas. Desliza el dedo hacia arriba sobre el acelerador o el freno para aumentar la presión.
- El botón de cámara alterna entre la vista exterior, la cabina y el capó. La cabina del GT incluye un retrovisor y un cuadro de instrumentos. Mantén la flecha hacia abajo para mirar atrás desde cualquier vista. En pausa puedes reiniciar o volver al inicio.
- Para seguir el curso puntuado, toca la tarjeta amarilla de la siguiente lección.

## Abrir y probar en tu equipo

1. Instala **Unity Hub** y la versión indicada en [ProjectVersion.txt](ProjectSettings/ProjectVersion.txt) con el módulo **Android Build Support** (incluye SDK, NDK y OpenJDK).
2. En Unity Hub, selecciona *Add > Add project from disk* y elige esta carpeta.
3. Al abrir, **Taxi-Driver > Configurar proyecto** configura URP, los materiales, la escena `Assets/Scenes/Main.unity` y los ajustes de Android. Si algo falla, ejecútalo a mano.
4. Pulsa **Play** para probar en el editor con el teclado (ver abajo).
5. **Taxi-Driver > Compilar APK** genera `Builds/TaxiDriver.apk` para pruebas en Android ARM64 a partir de 8.0. Si ya tienes instalada una versión de GitHub, actualízala con el APK firmado del mismo flujo para conservar los datos.

### Controles de teclado (editor)

| Tecla | Acción |
|---|---|
| W / ↑ | Acelerar |
| S / ↓ | Frenar |
| A D / ← → | Girar |
| Shift izq. | Embrague |
| Espacio | Freno de mano |
| E / Q | Subir / bajar marcha (manual y moto) |
| 1 2 3 4 | P / R / N / D (automático) |
| Z / X | Intermitente izquierdo / derecho |
| I | Arrancar el motor |
| C | Cambiar cámara |

## Compilar sin instalar Unity (GitHub Actions)

El [flujo activo](.github/workflows/android.yml) se ejecuta desde [Actions](https://github.com/borderlesste/taxi-driver/actions/workflows/android.yml) manualmente o al subir cambios a `main` en los directorios definidos por el flujo. El archivo de `docs/ci` es una referencia histórica.

El trabajo `compile-check` verifica el código C# con NuGet. El trabajo `build` ejecuta las comprobaciones de dinámica, modelo 3D, tráfico y guardado en Unity con `-tdChecks`. La prueba de tráfico incluye 6.000 rutas en coche y 2.450 a pie. A continuación genera el APK y el AAB para Android ARM64 con IL2CPP. Descarga el artefacto de la ejecución correspondiente. Para instalar en el teléfono usa el APK. El AAB se reserva para distribución.

La compilación usa los secretos de licencia de Unity y las cuatro variables de firma enumeradas en la cabecera del flujo. Consulta la [guía de activación de GameCI](https://game.ci/docs/github/activation). Si faltan todos los datos de firma se genera una compilación de prueba. Si la configuración está incompleta el flujo se detiene. Para conservar una partida al actualizar hacen falta el mismo identificador y certificado de firma.

## Pruebas locales

```sh
dotnet build tools/compilecheck/compilecheck.csproj -nologo
```

La comprobación rápida usa referencias de UnityEngine 2021 y sustituye `PostFX`. La validación de URP y del editor requiere Unity. Para ejecutar las cuatro comprobaciones en el editor en modo por lotes antes de compilar ambos formatos, usa Unity CLI con licencia activa y el módulo Android instalado.

```sh
unity build . --target Android --execute-method TaxiDriver.EditorTools.BuildAndroid.Build --args "-tdChecks -tdBoth"
```

Consulta el [informe de reconstrucción](docs/REBUILD.md) y el [informe de seguridad](docs/SEGURIDAD.md) para los resultados y las limitaciones de las pruebas.

### Medir los fotogramas durante la conducción

El [medidor para PowerShell 7](tools/android/Measure-Drive.ps1) lee las presentaciones de la superficie de Unity con ADB por USB. Se probó el formato de la capa en el Galaxy S9+ con Android 10. Inicia la conducción libre, espera a que el coche se mueva y mantén la misma cámara, calidad, vehículo y recorrido en las dos versiones. Registra también la temperatura y el estado térmico de Android.

```powershell
./tools/android/Measure-Drive.ps1 -Adb "$env:LOCALAPPDATA/Android/Sdk/platform-tools/adb.exe" -Seconds 60 -Label avenida
./tools/android/Measure-Drive.ps1 -Replay Logs/avenida-frames.txt
```

La salida incluye FPS, percentiles del intervalo entre fotogramas, la pausa más larga y el porcentaje dentro de 17,5 ms. El presupuesto a 60 Hz es de 16,67 ms. Se admite un pequeño margen al contar presentaciones de un refresco. Si se pierde el solapamiento de las muestras, se descarta la captura. Los datos quedan en `Logs/`, fuera de Git. La herramienta no controla el coche ni distingue una parada de un trayecto.

## Estructura

```
Assets/TaxiDriver/
  Scripts/Core        App, guardado, idiomas (Loc.cs), tema
  Scripts/World       ciudad, semáforos, tráfico, peatones
  Scripts/Vehicles    física, cámaras, entrada, audio
  Scripts/Lessons     catálogo de lecciones y evaluación de reglas
  Scripts/Rendering   materiales, texturas y mallas procedurales, posprocesado
  Scripts/UI          pantallas y garaje interactivo (UI Toolkit desde código)
  Scripts/Services    anuncios, compras y cuenta (de prueba)
  Editor              configuración del proyecto y compilación
  Resources           fuentes y modelos 3D
tools/marea-gt.mjs    genera la carrocería GLB original del Marea GT con Node.js
tools/compilecheck    comprobación del C# sin Unity (dotnet build)
```

## Pendiente

- Nombre definitivo de la app.
- Anuncios y pago reales: ver [docs/ANUNCIOS_Y_PAGOS.md](docs/ANUNCIOS_Y_PAGOS.md).
- Cuenta en la nube (ahora la cuenta es local).

## Créditos

- Marea GT, llantas y modelos de tráfico urbano creados para este proyecto. Para regenerar la carrocería, ejecuta `node tools/marea-gt.mjs` en la raíz. Unity monta las ruedas, la matrícula y las luces.
- Modelo "Car Concept" © Khronos Group, CC BY 4.0 (ver [docs/licencias/CarConcept.md](docs/licencias/CarConcept.md)).
- Fuentes Inter y Space Grotesk, SIL Open Font License 1.1 (`docs/licencias/`).
