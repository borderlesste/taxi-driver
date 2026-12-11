# Anuncios y pago único (pendiente de cuentas reales)

La app ya tiene el flujo completo con **proveedores de prueba**: un anuncio intersticial de prueba cada 2 lecciones, un espacio de banner en el inicio y la pantalla "Quitar anuncios" con compra y restauración simuladas. No se cobra nada ni se muestran anuncios reales.

## Qué hace falta para producción

| Pieza | Qué necesitas | Dónde se conecta en el código |
|---|---|---|
| Anuncios | Cuenta de **Google AdMob** (o Unity LevelPlay), id de la app y de los bloques banner e intersticial | `Scripts/Services/AdsService.cs`: crear una clase que implemente `IAdsProvider` y asignarla a `AdsService.Provider` |
| Pago único | Cuenta de **Google Play Console** (pago único de 25 USD), producto no consumible con id `remove_ads` | `Scripts/Services/PurchaseService.cs`: clase que implemente `IPurchaseProvider` con **Unity IAP** (paquete `com.unity.purchasing`) |
| Precio | Lo fijas en Play Console; la app lo muestra con `LocalizedPrice` | — |
| Privacidad | Política de privacidad publicada y formulario de consentimiento (UMP de Google) para anuncios en la UE | — |

## Pasos sugeridos

1. Crear la app en Play Console con el paquete `com.taxidriver.app` (o el definitivo cuando elijas nombre).
2. Subir un primer AAB a "Prueba interna" (menú *Taxi-Driver > Compilar AAB*), necesario para crear productos.
3. Crear el producto `remove_ads` (no consumible).
4. Instalar Unity IAP y el SDK de AdMob, implementar los dos proveedores y cambiar las asignaciones por defecto.
5. Probar con cuentas de prueba de Play y anuncios de prueba de AdMob antes de publicar.
