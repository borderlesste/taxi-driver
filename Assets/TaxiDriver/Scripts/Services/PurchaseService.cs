using System;

namespace TaxiDriver
{
    /// <summary>
    /// Compra única "Quitar anuncios". Proveedor de PRUEBA hasta conectar Google Play Billing
    /// (paquete Unity IAP: com.unity.purchasing) con el producto no consumible "remove_ads".
    /// </summary>
    public interface IPurchaseProvider
    {
        void Init();
        string LocalizedPrice { get; }
        void BuyRemoveAds(Action<bool> done);
        void Restore(Action<bool> done);
        bool IsTest { get; }
    }

    public static class PurchaseService
    {
        public const string RemoveAdsId = "remove_ads";
        public static IPurchaseProvider Provider = new TestPurchaseProvider();

        public static void Init() => Provider.Init();

        public static void BuyRemoveAds(Action<bool> done)
        {
            Provider.BuyRemoveAds(ok =>
            {
                if (ok) { App.Settings.adsRemoved = true; SaveSystem.Save(); AdsService.HideBanner(); }
                done?.Invoke(ok);
            });
        }

        public static void Restore(Action<bool> done)
        {
            Provider.Restore(ok =>
            {
                if (ok) { App.Settings.adsRemoved = true; SaveSystem.Save(); }
                done?.Invoke(ok);
            });
        }
    }

    public class TestPurchaseProvider : IPurchaseProvider
    {
        public bool IsTest => true;
        public void Init() { }
        public string LocalizedPrice => "[PRECIO]";
        public void BuyRemoveAds(Action<bool> done) => done?.Invoke(true);
        public void Restore(Action<bool> done) => done?.Invoke(App.Settings.adsRemoved);
    }
}
