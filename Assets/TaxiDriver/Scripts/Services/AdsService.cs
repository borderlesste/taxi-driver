using System;
using UnityEngine;

namespace TaxiDriver
{
    /// <summary>
    /// Anuncios. Por ahora usa un proveedor de PRUEBA que muestra marcadores en pantalla.
    /// Para producción: implementar IAdsProvider con Google AdMob (Google Mobile Ads Unity plugin) o Unity LevelPlay
    /// y registrar el identificador de la app en el manifiesto. Ver docs/ANUNCIOS_Y_PAGOS.md.
    /// </summary>
    public interface IAdsProvider
    {
        void Init();
        void ShowBanner();
        void HideBanner();
        void ShowInterstitial(Action onClosed);
        bool IsTest { get; }
    }

    public static class AdsService
    {
        public static IAdsProvider Provider = new TestAdsProvider();
        public static bool Enabled => !App.Settings.adsRemoved;

        public static void Init() => Provider.Init();
        public static void ShowBanner() { if (Enabled) Provider.ShowBanner(); }
        public static void HideBanner() => Provider.HideBanner();

        public static void ShowInterstitial(Action onClosed)
        {
            if (!Enabled) { onClosed?.Invoke(); return; }
            Provider.ShowInterstitial(onClosed);
        }
    }

    /// <summary>Proveedor de prueba: el banner es el hueco reservado en la pantalla de inicio y el intersticial una tarjeta con cuenta atrás.</summary>
    public class TestAdsProvider : IAdsProvider
    {
        public bool IsTest => true;
        public void Init() { }
        public void ShowBanner() { }
        public void HideBanner() { }
        public void ShowInterstitial(Action onClosed)
        {
            if (App.Instance != null && App.Instance.UI != null) App.Instance.UI.ShowTestInterstitial(onClosed);
            else onClosed?.Invoke();
        }
    }
}
