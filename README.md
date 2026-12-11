# Taxi-Driver (nombre provisional)

App Android para **aprender a manejar** con una simulación 3D: auto automático, auto manual y moto 125cc, en una ciudad con semáforos, señales, rotonda, tráfico y peatones. 12 lecciones puntuadas sobre 100 (se aprueba con 80) y examen final con certificado de práctica. Español e inglés.

Motor: **Unity 6.3 LTS** (6000.3) con URP. Toda la ciudad, los vehículos y las pantallas se generan desde código (`Assets/TaxiDriver/Scripts`).

## Abrir y probar en tu equipo

1. Instala **Unity Hub** y el editor **Unity 6.3 LTS** con el módulo **Android Build Support** (incluye SDK, NDK y OpenJDK).
2. En Unity Hub: *Add > Add project from disk* y elige esta carpeta.
3. Al abrir, el menú **Taxi-Driver > Configurar proyecto** se ejecuta solo: crea URP, materiales, la escena `Assets/Scenes/Main.unity` y los ajustes de Android. Si algo falla, ejecútalo a mano.
4. Pulsa **Play** para probar en el editor con el teclado (ver abajo).
5. Para el teléfono: **Taxi-Driver > Compilar APK** → `Builds/TaxiDriver.apk`. Cópialo al Android (8.0 o superior) e instálalo.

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

El flujo `docs/ci/android.yml` compila el APK en GitHub. Para activarlo, cópialo a `.github/workflows/android.yml` desde la web de GitHub (Add file > Create new file), porque la app de Claude no tiene permiso para crear flujos. Necesita tres secretos del repo: `UNITY_LICENSE`, `UNITY_EMAIL` y `UNITY_PASSWORD` (guía: https://game.ci/docs/github/activation). El APK queda como artefacto descargable de la ejecución.

## Estructura

```
Assets/TaxiDriver/
  Scripts/Core        App, guardado, idiomas (Loc.cs), tema
  Scripts/World       ciudad, semáforos, tráfico, peatones
  Scripts/Vehicles    física, cámaras, entrada, audio
  Scripts/Lessons     catálogo de lecciones y evaluación de reglas
  Scripts/Rendering   materiales, texturas y mallas procedurales, posprocesado
  Scripts/UI          las 15 pantallas (UI Toolkit desde código)
  Scripts/Services    anuncios, compras y cuenta (de prueba)
  Editor              configuración del proyecto y compilación
  Resources           fuentes y modelo 3D
tools/compilecheck    comprobación del C# sin Unity (dotnet build)
```

## Pendiente

- Nombre definitivo de la app.
- Anuncios y pago reales: ver [docs/ANUNCIOS_Y_PAGOS.md](docs/ANUNCIOS_Y_PAGOS.md).
- Cuenta en la nube (ahora la cuenta es local).

## Créditos

- Modelo "Car Concept" © Khronos Group, CC BY 4.0 (ver [docs/licencias/CarConcept.md](docs/licencias/CarConcept.md)).
- Fuentes Inter y Space Grotesk, SIL Open Font License 1.1 (`docs/licencias/`).
