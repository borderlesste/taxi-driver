# Seguridad del simulador Android

Revisión del 11 al 14 de diciembre de 2026 sobre `main`, base `61ff5ca`. El resultado de la compilación, las comprobaciones en Unity, la configuración final de CI y los permisos del nuevo artefacto se documentan en [REBUILD.md](REBUILD.md). Este informe distingue las pruebas del código de las del APK.

## 1. Arquitectura y riesgos observados

`App` lee una partida local por instalación. `AccountService` guarda un nombre y un correo opcionales. El perfil es compartido por quienes usan el mismo almacenamiento de la aplicación. Los certificados son de práctica. `AdsService` y `PurchaseService` usan proveedores de prueba. No hay cobros ni comprobantes de compra reales.

Se revisaron las áreas aplicables de OWASP Top 10 y ASVS sobre autorización, validación, protección de datos, errores, componentes y configuración. El código propio carece de servidor, panel web, base de datos remota, sesiones, contraseñas, vendedores, subida de archivos y webhooks. Las pruebas de permisos entre cuentas, RLS, cookies, CORS, CSRF, SQL, límites de API y pagos no aplican a esta versión. No se contactó ningún servicio de producción.

| Riesgo en la base revisada | Ubicación | Impacto |
| --- | --- | --- |
| Alto, condicional a usar firma privada | `.github/workflows/android.yml`, `Editor/BuildAndroid.cs` | Los parámetros de firma podían figurar entre los argumentos del proceso de compilación. Faltar la llave solicitada permitía continuar con una de depuración. No se confirmó exposición de credenciales. |
| Medio | `ProjectSettings/ProjectVersion.txt` | El editor declarado, 6000.3.0f1, precede a las correcciones de seguridad de octubre de 2026. El proceso de resolución de paquetes merece especial atención. |
| Medio | `Scripts/Services/AccountService.cs`, `Scripts/UI/LessonScreens.cs` | Cerrar sesión conservaba el nombre. Los certificados y el formulario de registro podían seguir mostrándolo en un dispositivo compartido. |
| Medio | `Scripts/Vehicles/PlayerInput.cs` | Los mecanismos de prueba podían dirigir el vehículo y emitir telemetría en versiones normales si existían archivos en el almacenamiento de la aplicación. Se requiere acceso local. |
| Medio | `Scripts/Core/SaveSystem.cs` | Nombre y correo persisten sin cifrado durante el registro local. [Unity documenta que PlayerPrefs no cifra los datos](https://docs.unity3d.com/jp/current/ScriptReference/PlayerPrefs.html). |
| Bajo | `Scripts/UI/OnboardingScreens.cs`, `Scripts/Core/SaveSystem.cs` | El formulario guardaba dos veces y antes de pasar por el servicio. La carga aceptaba ajustes y registros inconsistentes. Un certificado dañado podía interrumpir la visualización. Los avisos incluían el detalle de la excepción. |
| Bajo | `Editor/ProjectSetup.cs` | Se forzaba el permiso de Internet aun con servicios de prueba. Otras dependencias pueden solicitarlo por separado. |

## 2. Cambios en la aplicación

Las rutas de código siguientes parten de `Assets/TaxiDriver/`.

- `Scripts/Services/AccountService.cs` y `Scripts/UI/OnboardingScreens.cs` validan antes de escribir. Rechazan campos excesivos, caracteres de control, etiquetas y correos con estructura inválida. Al salir se vacían nombre y correo. El progreso y la preferencia de anuncios se conservan.
- `Scripts/Core/SaveSystem.cs` mantiene la clave y el formato v1. Restaura valores iniciales para ajustes fuera de rango y descarta en memoria registros inválidos antes de mostrarlos. Admite certificados con y sin puntuación, limita el historial a 100 intentos y calcula las estrellas a partir del mejor resultado. Un perfil inválido vuelve a invitado. Los avisos de lectura omiten datos y mensajes del analizador.
- `Scripts/Vehicles/PlayerInput.cs` restringe los guiones automáticos y la telemetría a `UNITY_EDITOR` o `DEVELOPMENT_BUILD`. Las trazas de pasos omiten el contenido del archivo.
- `ProjectSettings/ProjectVersion.txt` fija el Editor en 6000.3.27f2. `Editor/ProjectSetup.cs` deja de forzar el permiso de Internet. Los permisos efectivos dependen del manifiesto combinado.
- `.github/workflows/android.yml` limita los permisos del flujo a lectura de contenido, desactiva la persistencia de credenciales de checkout y usa archivos temporales de firma con permisos restringidos. Unity recibe la ruta del directorio. El paso de limpieza usa `always()` y el artefacto incluye solo APK y AAB. `Editor/BuildAndroid.cs` rechaza parámetros incompletos, la mezcla de métodos y los almacenes vacíos. En local se conserva la forma antigua por compatibilidad. Para evitar exponer valores en argumentos se recomienda usar exclusivamente `-tdSigningDir`.

## 3. Pruebas y evidencias

| Comprobación | Resultado y alcance |
| --- | --- |
| Preparación de firma del flujo | 18 de 18 casos sintéticos en Bash. El paso rechazó las 14 combinaciones parciales, Base64 inválido y un archivo de cero bytes. Con las cuatro entradas completas comunicó solo la ruta a Unity. Sin entradas avisó del uso de firma de depuración. |
| Selección de firma en Editor | 771 de 771 casos aislados con entradas sintéticas y sustitutos de los ajustes de Unity. Se aceptaron las 25 configuraciones completas y se rechazaron 745 inválidas. Solo la ausencia total de parámetros eligió la firma de depuración. Las pruebas cubren la selección del método, no la validez criptográfica de las entradas. |
| Compilación aislada con Roslyn | `SaveSystem`, `AccountService`, `LessonCatalog` y `Editor/SaveChecks.cs` compilaron sin errores ni advertencias con las referencias de Unity 6000.7.0f1 y, por separado, con UnityEngine.Modules 2021.3.33. Se sustituyó solo el acceso de `App.Settings` por `SaveSystem.Data`. |
| Datos sintéticos en memoria | `SaveChecks OK` y `PersistenceCheck OK` con PowerShell, Roslyn, System.Text.Json y un sustituto en memoria de PlayerPrefs. Se comprobaron JSON truncado, preferencias parciales, perfiles válidos e inválidos, 12 entradas negativas de nombre y correo, historial, certificados, un solo guardado al registrar, salida, recarga y avisos sin correo. No se abrió una partida real. |
| Preprocesado C# | Roslyn examinó Android normal, Android de desarrollo y Editor, cada uno con ambos sistemas de entrada por separado. En las seis combinaciones se conservaron los controles. Lectura de guiones y telemetría quedaron excluidas de ambas variantes Android normales. |
| Secretos y archivos | Se buscaron patrones de claves privadas, tokens, credenciales en URL y asignaciones sensibles en los archivos de texto versionados y las 16 revisiones locales alcanzables con `git rev-list --all`. La base contenía 60 archivos. Cero coincidencias y cero rutas históricas de llaves o copias sensibles según las extensiones examinadas. Ninguna de las siete variables de firma o licencia esperadas estaba definida en la sesión local. Esta comprobación por patrones excluye contenido binario y secretos externos. |
| Dependencias | Las 14 entradas de `Packages/manifest.json` usan versiones numéricas y el registro predeterminado. Se identificaron 11 módulos internos, glTFast 6.19.0, Input System 1.14.2 y URP 17.3.0. La base carecía de `packages-lock.json`. Se contrastó el editor con los boletines del proveedor. El análisis de vulnerabilidades de NuGet con dependencias transitivas no señaló paquetes del proyecto auxiliar de C#. No cubre los paquetes resueltos por Unity. |
| APK **anterior** 0.1.15 | Android SDK AAPT identificó `com.TaxiDriver.TaxiDriver`, API mínima 26 y objetivo 36, permisos de Internet, vibración, estado de red y permiso propio de receptor. El manifiesto no declaró `debuggable=true`. Esta inspección solo establece la referencia previa. |
| Unity 6.3 y Android 0.1.16 | La [ejecución 16](https://github.com/borderlesste/taxi-driver/actions/runs/48908406235) registró `SaveChecks OK` con el serializador de Unity. Android aceptó la actualización sobre el APK anterior firmado. En los metadatos IL2CPP del APK 15 se detectaron marcadores de las pruebas automáticas. La búsqueda de `autotest.txt` y `TDTEL` no encontró ninguno en la versión 16. |

La [versión 18](https://github.com/borderlesste/taxi-driver/actions/runs/48962876846) pasó las tres pruebas del Editor. El APK incluye IL2CPP para ARM64, sin `debuggable=true` ni los dos marcadores de prueba en los metadatos. Los permisos efectivos coinciden con los de la 15. Los hashes y el resultado de la verificación de ambas firmas se detallan en [REBUILD.md](REBUILD.md).

En `2296458` se repitió el examen de patrones de claves, tokens, credenciales en URL y asignaciones sensibles en texto. El resultado fue cero coincidencias en 21 revisiones y cero archivos históricos con las extensiones sensibles examinadas. No demuestra la ausencia de secretos en archivos binarios, servicios externos o registros privados de CI. El garaje solo añade una preferencia booleana al formato v1. Las mallas se incluyen en el paquete y se cargan localmente. El retrovisor utiliza una cámara virtual dentro de la simulación.

Para repetir la prueba con el serializador real, ejecutar el método `TaxiDriver.EditorTools.SaveChecks.Run` en el Editor o añadir `-executeMethod TaxiDriver.EditorTools.SaveChecks.Run` al comando de Unity en modo por lotes. La prueba incluida solo usa datos sintéticos. La comprobación adicional de persistencia se ejecutó en una sesión temporal con dobles de prueba.

La [ejecución 20](https://github.com/borderlesste/taxi-driver/actions/runs/49422411263) pasó los cuatro grupos de pruebas en Unity. `aapt` identificó los mismos permisos que en la entrega anterior, sin depuración habilitada y sin solicitar cámara ni micrófono. Los metadatos IL2CPP del APK contienen `MareaGT` y `GarageScreen`. No se encontraron los dos marcadores de automatización. Se verificó la firma de ambos paquetes y la actualización del Galaxy a la versión 20. Los resultados y la advertencia de Java acerca de la cadena de confianza figuran en [REBUILD.md](REBUILD.md).

## 4. Pendientes

- Las comprobaciones de la firma y del manifiesto se recogen en [REBUILD.md](REBUILD.md). No se probó una publicación en Google Play, la restauración en un segundo dispositivo ni el aislamiento de perfiles.
- En la versión 20 sigue presente el permiso de Internet en el manifiesto combinado. El código consulta la conectividad para mostrar la pantalla de desconexión. Conviene revisar qué componentes solicitan cada permiso antes de integrar anuncios, compras o cuentas en línea.
- El correo sigue siendo opcional mediante el modo invitado. La validación de formato no comprueba la titularidad. Alguien con acceso al almacenamiento de la app puede leer o modificar progreso, certificados y preferencias. Cerrar sesión conserva el historial común del dispositivo.
- No hay recuperación garantizada de una partida ilegible. La aplicación puede volver a guardar los valores iniciales en la siguiente pausa. La revisión no ejecutó migraciones, cambios de permisos remotos, revocaciones ni rotación de claves.

### Alcance de la revisión de trayectos

Se revisaron las adiciones entre `5474cdb` y `c3034eb`. Los identificadores que muestra `TripTracker` corresponden a índices temporales de personajes simulados. El cálculo de destinos ocurre en memoria, dentro del juego. No se persisten los movimientos ni se consulta la ubicación del teléfono. El registro de prueba visual se obtuvo fuera del APK, en un simulador local. La búsqueda dirigida en las líneas añadidas no encontró indicios de nuevas credenciales, almacenamiento, llamadas de red o acceso a código nativo. No cambiaron los paquetes, la firma ni los permisos definidos por el proyecto. La revisión de este cambio no detectó un riesgo nuevo que necesitase corregirse. Siguen pendientes las limitaciones de privacidad y recuperación descritas arriba.

## 5. Antes de publicar

1. Mantener al día el Editor. [Unity publicó correcciones de Brotli y eMudhra en 6000.3.27f2 para la rama 6.3](https://discussions.unity.com/t/unity-protection-addressing-the-emudra-and-brotli-security-vulnerabilities/1740774). No se encontró uso directo de Brotli o HttpClient en los scripts. Revisar también OpenJDK, paquetes resueltos, acciones de terceros y permisos del manifiesto final.
2. Reservar la firma real a un entorno restringido. Revisar accesos y alertas de CI y verificar el certificado esperado antes de distribuir. Si se confirma una filtración, evaluar el impacto con el titular y acordar la rotación antes de cambiar credenciales.
3. Minimizar los datos solicitados. Antes de introducir cuentas reales, separar perfiles, proteger almacenamiento y copias, autenticar en el servidor y validar allí los derechos de compra. Hasta entonces, usar datos ficticios en pruebas compartidas.

## 6. Estado final

Se probaron la validación del perfil local, el borrado del nombre y correo al salir, la selección de firma y la separación del código de pruebas. Las verificaciones del APK y de Unity complementan las pruebas aisladas. Permanecen riesgos de privacidad y recuperación en dispositivos compartidos. Este alcance no acredita la seguridad de una publicación comercial ni la de servicios en línea.
