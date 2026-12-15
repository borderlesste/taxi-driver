# Reconstrucción de Taxi-Driver para Android

La reconstrucción parte de [61ff5ca](https://github.com/borderlesste/taxi-driver/commit/61ff5ca). La versión 0.1.16 incluye los cambios del simulador y de compilación en [bf2d039](https://github.com/borderlesste/taxi-driver/commit/bf2d039383e37393ee48a44da29bfc7e90c00f00). La 0.1.17 añade las correcciones de cruces, memoria de mallas y firma local en [2c04835](https://github.com/borderlesste/taxi-driver/commit/2c048355bd44c0f2648b363e52a11592e8739ea3). Se trabajó directamente en `main`.

## Qué probar

En conducción libre toca un vecino o un auto, o usa **Seguir** bajo el minimapa. Sigue el punto azul hacia una vivienda, un café, una farmacia, un mercado, unas oficinas, un colegio o una panadería. Los vehículos señalizan, se apartan del carril y aparcan. Los peatones se detienen en el portal. Tras una pausa cambian de destino. No hace falta mantenerlos dentro de la cámara. El marcador indica la dirección en el borde del minimapa cuando salen de su alcance.

En Inicio, selecciona auto automático o manual y abre **Garaje 3D**. Desliza en horizontal o vertical para examinar el Marea GT, alterna con el Car Concept y toca **Conducir**. También se puede entrar directamente por **Conducción libre**. El automático permite probar la salida al ralentí, la distancia de frenado y el cambio de dirección. El manual permite practicar el embrague. El recorrido libre parte de la avenida y admite hasta 20 vehículos de tráfico, además de peatones. Muestra avisos y tiempo transcurrido sin asignar notas. La tarjeta amarilla sigue abriendo el curso puntuado.

| Área | Comportamiento que se puede observar |
| --- | --- |
| Conducción | Las ruedas delanteras giran con ángulos distintos en curva. La dirección se limita con la velocidad. La frenada reparte la carga entre ejes y modula la presión según el deslizamiento. El selector impide invertir la marcha mientras el coche sigue rodando en sentido contrario. |
| Tráfico | El cálculo de parada tiene en cuenta el parachoques. La velocidad de aproximación depende de la distancia y del movimiento del coche de delante. Los peatones comprueban el tiempo disponible para cruzar con semáforo. |
| Destinos | Hay 50 direcciones en 25 manzanas. Los peatones utilizan las aceras y los pasos de cebra. Si un desvío es necesario, el conductor conserva su reserva. El jugador puede obstaculizar un acceso o una salida con su vehículo. |
| Ciudad | Asfalto con relieve, huellas de rodadura, desagües, aceras, arbolado y fachadas con más profundidad. La luz y la niebla separan los planos a distancia. Las guías del circuito están cerca del suelo. |
| Cámaras | La posición de la cabina sigue la columna del volante del modelo. La mirada anticipa los giros a partir de la rotación del chasis. El botón de vista trasera funciona mientras se mantiene pulsado. |
| Sonido | El motor de cuatro tiempos sigue las revoluciones y la carga. Hay capas separadas para rodadura, viento y pérdida de adherencia. |

Se conserva el modelo [Car Concept](licencias/CarConcept.md). La portada se dibuja con una cámara temporal dentro del mundo 3D. Para limitar el coste en móvil se agrupa geometría estática y solo se usan los coches de tráfico más detallados en calidad alta. La ciudad sigue siendo procedural, las físicas son aproximadas y el sonido es sintético. Las puntuaciones sirven para practicar.

## Revisión del repositorio y compilación

La [ejecución 15](https://github.com/borderlesste/taxi-driver/actions/runs/48902471593) entregó binarios aunque falló el chequeo rápido. Se sustituyó una ruta temporal de DLL en `tools/compilecheck/compilecheck.csproj` por una dependencia NuGet con versión fija y se retiró la tolerancia a fallos del trabajo. La comprobación rápida usa referencias antiguas y un sustituto para los efectos URP. La compilación completa usa las bibliotecas del Editor.

Se fijó Unity 6000.3.27f2 dentro de la rama 6.3 LTS. El Editor local 6000.7.0f1 no pudo iniciar la importación por falta del cliente de licencias. Se usó el [flujo de GitHub Actions](https://github.com/borderlesste/taxi-driver/actions/runs/48908406235) con el módulo de Android. El flujo prepara los archivos de firma en un directorio temporal fuera de la caché. Solo publica el APK y el AAB como artefactos de la ejecución.

## Resultados de las pruebas

La [ejecución 16](https://github.com/borderlesste/taxi-driver/actions/runs/48908406235) terminó los dos trabajos correctamente. Unity registró `DynamicsChecks OK`, `TrafficChecks OK` y `SaveChecks OK`. Los dos formatos se generaron con cero errores. El APK y el AAB tienen el mismo certificado que el APK 15. En el Galaxy S9+ con Android 10 se comprobó el identificador y la huella del APK anterior, se instaló la versión 16 con `adb -d install -r` y Android confirmó el código de versión 16. No se borraron datos ni se desinstaló la aplicación.

La revisión posterior detectó que una vuelta de conducción libre generaba dos peatones en el mismo acceso. Se pasó de 18 entradas a 17 pasos únicos. El semáforo se evaluaba al entrar el centro del coche en el cruce. Ahora se interpola el instante en que el frente atraviesa la línea. El PARE requiere una velocidad de hasta 0,4 km/h en los 2 metros anteriores, sin temporizador. Son tolerancias elegidas para la simulación. Las mallas estáticas de la ciudad liberan su copia de CPU tras enviarse a la GPU y solo generan tangentes para los materiales con mapa de normales.

La [ejecución 17](https://github.com/borderlesste/taxi-driver/actions/runs/48961835295) confirmó los tres grupos de pruebas en Unity y generó los dos formatos sin errores. Se verificaron el cambio de fase de semáforo durante el cruce, la deduplicación de peatones y las paradas en los cuatro sentidos.

En una instalación limpia de la versión 16 se probó el arranque en inglés, el acceso como invitado, el cambio al español, la selección del automático, el arranque del motor, el avance en D, las tres cámaras, la pausa y la vuelta al inicio. El emulador con Android 17 (API 37) usó traducción de ARM64. Con Vulkan por software se registró un fallo de asignación de memoria y un cierre de Unity. Con OpenGL ES sobre la GPU anfitriona se llegó a la conducción. El rendimiento del emulador no permite estimar el de un teléfono.

La vista de cabina y la exterior mostraron el coche atravesado en la avenida. En [ae1aab1](https://github.com/borderlesste/taxi-driver/commit/ae1aab12b819b79f67078c7ab01451d970f6d56c) se sincronizan el cuerpo físico y la orientación visual al salir, se crea el tráfico directamente en su posición inicial y se compacta el velocímetro. El modelo del jugador lleva una matrícula de práctica generada localmente.

## Entrega 0.1.18

La [ejecución 18](https://github.com/borderlesste/taxi-driver/actions/runs/48962876846) pasó la comprobación de C# en 19 s. En el primer intento, Gradle no pudo resolver el complemento de Android 9.1.1. Se comprobó que su descriptor estaba disponible en Google Maven. Se repitió únicamente el trabajo fallido, con el mismo commit y las mismas dependencias. La segunda ejecución del trabajo duró 13 min 56 s. Los registros incluyen `DynamicsChecks OK`, `TrafficChecks OK`, `SaveChecks OK` y dos compilaciones con cero errores.

| Formato | Bytes | SHA-256 |
| --- | ---: | --- |
| APK | 47 916 948 | `b9dfaa06545505be1a8fcf944e74be322d59cdfa15da827e2b238da130cf9ceb` |
| AAB | 47 831 665 | `ab11d46a849a7d811bc7e0630aaaf6fec3710b9cb6660b865f3acc4d20a4d579` |

El APK usa `com.TaxiDriver.TaxiDriver`, versión 0.1.18, código 18, API mínima 26 y objetivo 36. Incluye IL2CPP para ARM64. `apksigner` verificó el APK y `jarsigner` verificó el AAB. El almacén de confianza de Java no pudo validar una cadena pública para el certificado de la aplicación. Se comprobó por separado con `keytool` que el certificado del AAB coincide con el del APK y con el APK 15 firmado anteriormente. No se publicó en Google Play.

## Deportivo y tráfico de la versión 0.1.19

El [cambio de juego](https://github.com/borderlesste/taxi-driver/commit/2a654c6262e36ce4736b21ddc999a5e5b979a24d) añade el **Marea GT**. Es un diseño propio con capó de fibra, tomas laterales, alerón, difusor, doble salida, luces por circuito y un habitáculo con volante a la izquierda. La carrocería tiene 21 mallas, 25 693 vértices y 34 466 triángulos. Dos generaciones consecutivas dieron el mismo SHA-256. glTF Validator 2.0.0-dev.3.10 devolvió cero errores y cero advertencias. Sus 21 notas corresponden a coordenadas de textura que el GLB deja disponibles para el montaje en Unity.

En `SportWheels.cs` se comparten las mallas de las cuatro ruedas. Las pinzas siguen la dirección sin girar con el disco. `VehicleSpec.cs` define un perfil simulado de 1 410 kg, 320 Nm a 4 500 rpm, cinco relaciones y propulsión trasera. La altura de cada eje se compensa según la carga estática. Las superficies usan materiales URP y dos mapas de reflexión sintéticos, uno para el estudio y otro para la ciudad. Los reflejos no reproducen los vehículos en movimiento.

Hay doce posiciones planificadas para el comienzo del recorrido libre. Nueve coches siguen circuitos de regreso a la avenida y otros ocho coches se distribuyen por los barrios. La simulación considera separación, velocidad relativa, ángulo muerto, peatones y espacio de salida. Ante una salida obstruida durante cinco segundos, el coche detenido puede elegir otra dirección permitida por su carril y volver a evaluar la prioridad. Las tres carrocerías urbanas comparten mallas y controlan sus luces por separado.

### Prueba aislada de circulación

Se ejecutó el código de planificación y avance de `TrafficCar` con `TrafficRules` y `CityLayout` en un banco temporal de C#. Se sustituyeron el reloj, las operaciones vectoriales y los cuerpos cinemáticos de Unity. Se usaron las doce salidas de `AvenueFlow` y ocho salidas adicionales con semillas controladas. Se midió la intersección de rectángulos orientados de 4,30 por 1,80 m en cada paso.

| Simulaciones | Duración de cada una | Frecuencia | Coches | Espera máxima por debajo de 0,1 m/s | Solapamientos entre coches de tráfico |
| ---: | ---: | ---: | ---: | ---: | ---: |
| 4 | 300 s | 30 Hz | 20 | 30 s | 0 |
| 10 | 600 s | 50 Hz | 20 | 37 s | 0 |

Este ensayo mantuvo al jugador parado en la salida y omitió los peatones. Es una prueba de trayectorias con semillas concretas. El comportamiento de las colisiones físicas, del renderizado y de los controles se debe evaluar por separado en el dispositivo.

### Prueba en el Galaxy S9+ con Android 10

La [ejecución 19](https://github.com/borderlesste/taxi-driver/actions/runs/49418864629) pasó la comprobación rápida de C# y los cuatro grupos de pruebas de Unity, incluidos `SportChecks` y `TrafficChecks`. Unity generó ambos formatos con cero errores. Se comparó el APK instalado en el Galaxy con el artefacto de la versión 16. Las huellas de los archivos eran idénticas. Se verificó que los certificados de la instalación anterior, el APK 19 y el AAB 19 coincidían antes de actualizar con `adb -d install -r`.

| Formato | Bytes | SHA-256 |
| --- | ---: | --- |
| APK | 48 630 886 | `ef51c824613d36e96d05f5f1681acec6007bff96ce951d931767037e4acb3d56` |
| AAB | 48 545 730 | `849317e80b872a45cfc65310a2b2360295fca8a27732a9cb1924bbb3e5225702` |

En la versión 16 el coche se presentaba atravesado en la avenida. En la versión 19 apareció en el carril derecho, orientado en el sentido de circulación. El inicio conservó el idioma, la transmisión manual, las tres estrellas y la segunda lección disponible. Se probó el selector de las dos carrocerías, la entrada desde el garaje, el arranque en punto muerto, las tres cámaras, la pausa y el regreso al inicio. En otra práctica, con transmisión automática, el coche llegó a 34 km/h en D2 y se detuvo en D1 detrás de la fila ante el semáforo rojo. Se restauró la selección manual. No se detectaron excepciones de Unity o AndroidRuntime en la salida del proceso durante esas comprobaciones.

La vista interior dejó a la vista los extremos de los pilares y la cámara de capó quedaba demasiado adelantada. Las pruebas de importación de mallas y de orientación de salida no detectaban estos problemas de encuadre.

## Cabina revisada en la versión 0.1.20

El [cambio de cabina](https://github.com/borderlesste/taxi-driver/commit/2296458337c4d4765a17b41d5749e76cb3ed0ce7) une el techo y los pilares, cubre el espacio hacia los pasos de rueda y mueve la cámara de capó. Se añadió un cuadro de instrumentos con la velocidad, la marcha y las revoluciones. La cámara de retrovisor solo genera imágenes cuando se mira hacia delante desde la cabina del GT. Su textura de 384 por 100 píxeles se actualiza como máximo a 8 Hz en calidad baja o 15 Hz en las demás. Estos límites son independientes de la frecuencia de la pantalla principal.

El modelo de esta entrega tiene 22 mallas, 28 974 vértices y 38 278 triángulos antes de montar las ruedas. La generación repetida produjo el mismo archivo. El validador de glTF registró cero errores, cero advertencias y 22 avisos informativos de coordenadas UV disponibles para Unity. Se ampliaron `SportChecks` para detectar la ausencia del retrovisor y `SaveChecks` para revisar la preferencia de carrocería en partidas anteriores y actuales.

### Paquetes de Android

La [ejecución 20](https://github.com/borderlesste/taxi-driver/actions/runs/49422411263) pasó la comprobación de C# en 15 segundos y el trabajo de Android en 13 minutos y 44 segundos. Unity registró `DynamicsChecks OK`, `SportChecks OK`, `TrafficChecks OK` y `SaveChecks OK`. Ambas compilaciones terminaron con cero errores.

| Formato | Bytes | SHA-256 |
| --- | ---: | --- |
| APK | 48 716 002 | `f3e19b68fd40bb45933b82d20e9497bdffa1cdb1be079d624970809325d6d52d` |
| AAB | 48 630 856 | `1a8d8767abaf572352883de85ccc6dbe6f0f100ca59c865191eb4efa1dee19e6` |

El APK contiene `com.TaxiDriver.TaxiDriver`, versión 0.1.20, código 20, API mínima 26 y objetivo 36, arquitectura ARM64. `apksigner` verificó la firma y `jarsigner` verificó la del AAB con la misma advertencia de cadena de confianza de Java que en la 18. Se verificó la coincidencia del certificado de ambos con el de la instalación anterior. El Galaxy S9+ confirmó la actualización sin desinstalar, el código 20 y el arranque. Se conservó el progreso visible en el menú. No se distribuyó en Google Play.

### Verificación de la versión 20 en Android

En el Galaxy S9+ con Android 10 se abrió el garaje, se giró el coche y se verificaron cuatro ángulos. En la cabina se ven los pilares unidos al techo, el tablero y el retrovisor. En la vista de capó se ve el frente del coche. En conducción libre se observó tráfico transversal y una fila ante el semáforo. El automático pasó de P a D, se registraron 21 km/h en D2 y se frenó hasta 0 km/h antes de seleccionar P. Tras volver al inicio quedó seleccionado el manual, con las tres estrellas y la segunda lección disponibles. No se observaron errores de Unity ni AndroidRuntime en los registros filtrados del proceso durante las pruebas.

En el emulador local con Android 17, traducción ARM64 y OpenGL ES, se actualizó la versión 18 a la 20. El retrovisor mostró el alejamiento del paso de cebra y el cambio de posición de otros coches. Se comprobó la transición de P a D1 y de 0 a 9 km/h en la cabina y el indicador principal. El volante puede tapar la parte inferior de los dígitos del cuadro interior. El indicador del HUD permanece visible. La traducción ARM64 ralentizó considerablemente el emulador.

### Medición de fluidez en el Galaxy

Se tomaron dos muestras breves con el APK de publicación, resolución de pantalla 2220 × 1080 en horizontal, coche del jugador detenido en la avenida y tráfico activo. Se leyeron los tiempos de presentación de la superficie de Unity con `dumpsys SurfaceFlinger --latency`, descartando el historial anterior a la muestra, duplicados y marcas sin presentar. Se midió la memoria del proceso con `dumpsys meminfo` al terminar cada muestra.

| Cámara | Intervalos | Duración | FPS medios | Mediana | Percentil 95 | PSS total |
| --- | ---: | ---: | ---: | ---: | ---: | ---: |
| Exterior | 182 | 8,63 s | 21,1 | 49,98 ms | 50,03 ms | 342 733 KiB |
| Cabina | 186 | 8,55 s | 21,8 | 49,97 ms | 50,03 ms | 343 836 KiB |

Hubo 3 y 2 intervalos superiores a 50,5 ms, respectivamente. Los máximos fueron de 66,66 y 66,75 ms. Una muestra por cámara no permite aislar la causa ni comparar rendimientos sostenidos, especialmente durante una sesión larga o con el teléfono caliente. En este dispositivo la práctica quedó por debajo de 30 FPS en ambas muestras. Como siguiente medición conviene trazar por separado la carga de dibujado de la ciudad, las sombras y la física durante un recorrido repetible. No se tomaron perfiles de CPU ni volcados de memoria. Las capturas y los ficheros de tiempos y memoria se guardaron en la carpeta local `Builds/TaxiDriver-0.1.20/Pruebas`.

## Comprobaciones reproducibles

1. Ejecutar `dotnet build tools/compilecheck/compilecheck.csproj -nologo`. Pasó localmente y en GitHub. La compilación local adicional con referencias de Unity 6000.7 terminó sin errores y con cuatro advertencias de API obsoleta.
2. En un Editor con licencia, ejecutar el método de compilación con `-tdChecks -tdBoth` como se indica en el [README](../README.md). Los cuatro conjuntos de pruebas se encuentran en `Assets/TaxiDriver/Editor`.
3. Comparar el identificador y el certificado con la versión instalada usando `aapt dump badging` y `apksigner verify --print-certs`. Verificar el AAB con `jarsigner -verify`. Actualizar con `adb -d install -r` sin desinstalar ni limpiar datos.
4. En el dispositivo, comparar el progreso antes y después, entrar en conducción libre, cambiar de cámara, arrancar, probar los pedales y volver al curso. Revisar los errores de Unity y AndroidRuntime del proceso del juego.

El [informe de seguridad](SEGURIDAD.md) explica las pruebas de persistencia y los límites de la revisión. El chequeo de paquetes NuGet se limita al proyecto auxiliar de C#. GitHub también advirtió del cambio de entorno Node.js de algunas acciones. Conviene revisar sus versiones antes de la próxima actualización del flujo.

Para el diagnóstico se consultaron las guías locales de Unity CLI (`SKILL.md`, `references/build-run-test.md`, `references/auth-license-cloud.md`), iluminación de escena (`light-scene/SKILL.md`, `references/diagnose.md`) y pruebas de Android (`android-emulator-qa/SKILL.md` y `android-performance/SKILL.md`).

## Itinerarios y rendimiento en el Galaxy S9+

La [compilación 21](https://github.com/borderlesste/taxi-driver/actions/runs/49516823069) incorpora los cambios de [1c1fa4b](https://github.com/borderlesste/taxi-driver/commit/1c1fa4b53ba8b0ef7f22cd7b60c787950c41e568). El tráfico deja de volver obligatoriamente a la avenida. Cada objetivo tiene una calle de llegada, una plaza a la derecha, una acera y una puerta situada en la fachada. Las distancias se calculan al inicializar el plano. Las reservas de estacionamiento y de acceso peatonal se gestionan por separado. Los recorridos siguen activos aunque el edificio o el vehículo estén fuera de cámara.

### Comprobaciones de movilidad

- `JourneyChecks` recorre los 120 tramos orientados hacia cada una de las 50 direcciones y las 2.450 combinaciones de dos direcciones distintas a pie. Verifica continuidad, disminución de la distancia en tramos, destino final, aceras y cruces señalizados. Se ejecuta desde `TrafficChecks` en Unity.
- El ensayo local adicional ejecutó diez sesiones de 600 segundos, cinco a 50 Hz y cinco a 30 Hz. Con 20 coches, 22 peatones y el jugador detenido, se registraron 930 estacionamientos y 635 llegadas a pie. Cada coche llegó al menos tres veces por sesión y cada peatón al menos dos. La mayor espera de un coche sin estacionar fue de 78 segundos. No se detectaron solapamientos de las cajas de los coches ni contactos con los peatones según las aproximaciones geométricas del ensayo.
- El ensayo reutiliza los métodos de decisión y movimiento con sustitutos de vectores, reloj y cuerpos cinemáticos. Los ocho coches adicionales tienen posiciones de prueba, la profundidad de los portales es aproximada y no intervienen el motor de colisiones de Unity ni los sensores físicos. El registro local `recorridos.html` muestra la primera sesión a intervalos de medio segundo. La simulación no garantiza que el tráfico avance ante un bloqueo permanente del jugador.
- En el teléfono, el panel mostró al peatón 1 en las oficinas. El auto 7 estacionó junto al colegio, se dirigió a la farmacia, volvió a estacionar y después salió hacia casa. El seguimiento se hizo con el panel y el minimapa. Durante una prueba con inclinación el coche del jugador se desvió hacia la acera al arrancar.

### Trabajo de dibujo y controles

Se agruparon el mobiliario urbano y las copas de los árboles por sectores, conservando las mallas y materiales. La cámara principal deja de dibujar la ciudad bajo los menús opacos. Los actores completamente tapados por un edificio conservan su simulación y sus sombras. La versión [c3034eb](https://github.com/borderlesste/taxi-driver/commit/c3034eba3e8d68073c27443f96a5d40d208eb868) protege además el alcance del retrovisor, comparte los semáforos opuestos de cada eje, evita dibujar suelo cubierto y ordena las superficies opacas por profundidad. La calibración espera al modo horizontal y filtra el ruido cerca del punto neutro. La meta son 60 FPS en todos los perfiles.

En el SM-G965U se repitió la lectura de `SurfaceFlinger` con el Marea GT automático parado al inicio de conducción libre. La pantalla estaba configurada a 2220 × 1080 en horizontal y la calidad en Media. Se conservan la escala de URP de 0,85, MSAA 2×, FXAA, sombras suaves a 80 m y los efectos de color y luz. Las temperaturas corresponden al sensor de batería. Las muestras difieren en estado térmico y actividad del tráfico, de modo que no aíslan el efecto de cada cambio.

| Versión | Batería al inicio y al final | Inicio | Exterior | Cabina |
| --- | --- | ---: | ---: | ---: |
| 20, repetición | 33,1 a 35,6 °C | 43,8 FPS | 44,8 FPS | 45,9 FPS |
| 21 | 38,9 a 39,2 °C | 59,9 FPS | 33,0 FPS | 32,1 FPS |
| 22 | 39,9 a 40,0 °C | 60,0 FPS | 33,0 FPS | 33,2 FPS |

En la 22, durante 8,61 segundos con el automático en marcha se contaron 284 intervalos de presentación. La media fue de 33,0 FPS y el percentil 95 de 49,98 ms. El coche avanzó recto a 8 km/h. Se comprobó el rechazo de P en movimiento y su aceptación con el vehículo detenido. El seguimiento mostró que el peatón 9 llegó al colegio y después a las oficinas, incluso cuando quedó detrás del jugador.

En otra sesión con cambio manual se midieron 601 intervalos durante 11,73 segundos. El promedio fue de 51,2 FPS y el percentil 95 de 33,33 ms. La lectura puntual de la GPU fue de 710 MHz frente a los 414 MHz vistos en la prueba del automático. Cambiaron la escena y las condiciones térmicas de Android. La temperatura de batería terminó en 40,2 °C. No se acreditaron 60 FPS sostenidos en conducción ni una mejora frente a la versión 20 en condiciones térmicas idénticas.

### Paquetes 0.1.22

La [ejecución 22](https://github.com/borderlesste/taxi-driver/actions/runs/49521514779) completó las pruebas de Unity, la comprobación de C# y la compilación de ambos paquetes. El APK ARM64 de publicación se instaló por actualización y se confirmó el código 22. Se verificaron los certificados de ambos archivos frente a la versión anterior. Java confirmó la firma del AAB y avisó de que no pudo establecer una cadena de confianza PKIX. Se conservaron los permisos de la versión 20. Los registros filtrados del proceso no mostraron excepciones de Unity ni de AndroidRuntime durante las pruebas.

| Archivo | Bytes | SHA-256 |
| --- | ---: | --- |
| TaxiDriver.apk | 48 789 234 | `dd3568a4384d01a9517d3ec4c1302b6c48a56f0a89db9231c56fa2dc7d88e0b4` |
| TaxiDriver.aab | 48 704 080 | `4b00f5f34d7e78e9527d0a09e7441da2929ad9667413f5da3e98227fb8102305` |

## Color, sombras y prueba de conducción 0.1.24

La [compilación 23](https://github.com/borderlesste/taxi-driver/actions/runs/49583876507) trasladó ACES y los ajustes de color a una tabla LogC de 48³ muestras. El shader de la tabla conserva el orden de ACES, balance de blancos, contraste y saturación. Está especializado para los efectos activos en `PostFX.cs`. Volver a comprobarlo si se incorporan curvas, mezcla de canales u otros ajustes. Se desactivó el cálculo de luces adicionales porque la escena solo tiene un sol y usa materiales emisivos para faros y señales. La configuración solicita prerrotación en Vulkan.

La cámara comprueba el cuerpo de cada actor y el volumen de su sombra hasta por debajo del suelo. Se preservan las sombras que pueden entrar en pantalla aunque el actor quede fuera. En cabina se mantiene un margen para el espejo. Cuando se descartan ambos, la simulación y la fase de marcha continúan. El peatón recupera su pose actual antes del siguiente dibujo visible.

La [compilación 24](https://github.com/borderlesste/taxi-driver/actions/runs/49589777808) conserva el primer tramo de la curva de la tabla lineal anterior para mantener información cerca de negro. `CityBuilder` agrupa la geometría opaca de cada manzana para la profundidad del sol, sin duplicar el sombreado en las mallas de color. Se conservan posiciones y normales. Este agrupamiento se limita a los materiales opacos sin recorte de alfa. Se mantienen las calidades de imagen, las distancias de sombra, los modelos, el antialiasing, el filtro gaussiano de bloom y los itinerarios.

### Verificación

- C# compiló en local y en GitHub. Las dos compilaciones de Unity aprobaron dinámica, coche, tráfico, guardado, 6.000 trayectos en coche y 2.450 a pie. Se comprobaron las ocho esquinas de la caja de cada tipo de actor y su proyección. En la 24 se validaron además las posiciones, normales e índices de dos edificios combinados para sombras.
- El [medidor](../tools/android/Measure-Drive.ps1) volvió a calcular 32,97 FPS en los 284 intervalos de la prueba en automático de la versión 22. La prueba reproducida de 601 intervalos en manual dio 51,24 FPS. Se probó por separado con entradas sintéticas regulares, marcas repetidas y una pérdida de solapamiento en el historial. Los registros brutos se guardan fuera del repositorio.
- Se hicieron capturas del punto de partida a 1480 × 720 en el mismo emulador Android 17 con traducción ARM64 y OpenGL ES. Se comparó un píxel de cada dos en cada eje, sin reescalar las imágenes. La tabla indica la media de las diferencias absolutas entre canales RGB de 8 bits con respecto a la versión 22. El reloj y el tráfico cambian de una toma a otra. Las mediciones son locales a los rectángulos indicados y no demuestran igualdad en toda la escena.

| Cámara y zona | Rectángulo [x0,y0,x1,y1) | 23 frente a 22 | 24 frente a 22 |
| --- | --- | ---: | ---: |
| Exterior, árbol | 944,82,1140,284 | 5,13 | 0,76 |
| Exterior, carrocería | 599,362,884,576 | 2,03 | 0,63 |
| Exterior, asfalto | 344,400,560,568 | 1,75 | 0,71 |
| Exterior, fachada | 316,152,464,266 | 0,65 | 0,43 |
| Cabina, asfalto | 581,309,886,369 | 0,63 | 0,77 |
| Cabina, tablero | 587,436,895,528 | 1,87 | 0,32 |
| Cabina, fachada | 311,146,456,250 | 0,73 | 0,38 |

En el emulador se inició el motor del automático, se pasó de P a D1 y se comprobó el desplazamiento a 8 km/h en cabina, capó y exterior con tráfico en marcha. El registro filtrado de Unity y AndroidRuntime no mostró excepciones durante la prueba.

### Paquetes, instalación y límites

El Galaxy S9+ conectado por USB aceptó las dos actualizaciones con `adb install -r`. El gestor de paquetes confirmó el código de versión 24. El teléfono mantuvo el bloqueo seguro activo. No se midieron FPS de conducción de las versiones 23 y 24 en el Galaxy ni se verificó allí la imagen con Vulkan. Queda pendiente la comparación en el dispositivo durante recorridos sostenidos a la misma calidad y temperatura inicial. Los resultados del emulador no permiten certificar 60 FPS en el Galaxy.

| Archivo | Bytes | SHA-256 |
| --- | ---: | --- |
| TaxiDriver.apk | 48 768 370 | `bb4b8c932835c6d1d30decc80052616bf7c48e76e81b018a6f756d741bde58e2` |
| TaxiDriver.aab | 48 683 251 | `b19f07000024185c53bc0e81015ecaf7d554d333676630a0315a2468f0d61d66` |

Las firmas del APK y el AAB coinciden con el certificado de publicación anterior. El APK ARM64 conserva los permisos y no habilita depuración. Java validó la firma del AAB y advirtió sobre el certificado autofirmado, la cadena PKIX y la falta de sello de tiempo. No se modificaron las credenciales ni se publicó en Google Play. Estas comprobaciones cubren los paquetes y los cambios gráficos de esta entrega.
